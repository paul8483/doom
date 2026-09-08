using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using Doom.Graphics;

namespace Doom.MapBuild.Rendering
{
    /// Session disk pack cache for Enhanced CPU results. Resolution order at
    /// warm: store → disk → compute. Pack path:
    /// <c>EnhancedCache/&lt;sha256&gt;-v&lt;pipeline&gt;.bin</c>. Errors are logged and
    /// treated as misses — never fatal.
    ///
    /// Memory model (2.2): the pack is never read whole. Binding scans the
    /// directory into an OFFSET INDEX (key → payload offset/length); a hit
    /// reads that one payload from the file and decodes it, keeping a small
    /// LRU of recently decoded results. Publishes wait in a pending map until
    /// a flush writes them; a flush copies every untouched payload from the
    /// old pack as raw bytes and encodes only the pending ones, so neither
    /// load nor flush ever holds more than one payload of pixels in managed
    /// memory (it used to hold the whole decoded pack for the session and a
    /// second copy of the file on load).
    public sealed class EnhancedDiskCache
    {
        public const string FolderName = "EnhancedCache";
        public const string FileExtension = ".bin";
        public const string TempExtension = ".bin.tmp";

        /// Decoded results kept after a disk read (hot-switch re-reads the
        /// same names); everything past this many falls back to the file.
        public const int DecodedLruCapacity = 64;

        public static EnhancedDiskCache Instance { get; } = new EnhancedDiskCache();

        static string rootOverride;
        static bool enabled =
#if UNITY_EDITOR
            false;
#else
            true;
#endif

        /// Directory of the pack on disk: where each key's payload lives.
        readonly ConcurrentDictionary<DiskKey, EnhancedCacheCodec.IndexEntry> index =
            new ConcurrentDictionary<DiskKey, EnhancedCacheCodec.IndexEntry>();

        /// Published this session, not yet written to the pack.
        readonly ConcurrentDictionary<DiskKey, EnhancedJobResult> pending =
            new ConcurrentDictionary<DiskKey, EnhancedJobResult>();

        /// Recently decoded disk hits (bounded).
        readonly Dictionary<DiskKey, LinkedListNode<KeyValuePair<DiskKey, EnhancedJobResult>>> lru =
            new Dictionary<DiskKey, LinkedListNode<KeyValuePair<DiskKey, EnhancedJobResult>>>();
        readonly LinkedList<KeyValuePair<DiskKey, EnhancedJobResult>> lruOrder =
            new LinkedList<KeyValuePair<DiskKey, EnhancedJobResult>>();
        readonly object lruLock = new object();

        /// Guards flush task management only — never held during encode / IO,
        /// so the main thread can always schedule without blocking on a write.
        readonly object ioLock = new object();

        /// Serializes actual pack writes (background worker vs FlushBlocking).
        readonly object writeLock = new object();

        /// Serializes reads of the pack file (hits come from worker threads too)
        /// and protects the reader handle across a flush's file replacement.
        readonly object readLock = new object();
        FileStream reader;

        byte[] wadHash;
        string packPath;
        string boundWadPath;
        volatile bool loaded;
        volatile bool dirty;
        volatile bool loadFailed;
        bool flushRequested;
        bool flushWorkerActive;
        Task loadTask;
        Task flushTask;
        long packFileBytes;

        EnhancedDiskCache() { }

        /// Player builds default on; Editor/PlayMode default off (CI cleanliness).
        public static bool Enabled => enabled;

        /// Keys the cache can serve: on disk plus pending publishes.
        public int Count
        {
            get
            {
                int n = index.Count;
                foreach (var kv in pending)
                    if (!index.ContainsKey(kv.Key)) n++;
                return n;
            }
        }

        /// Test seam: decoded results held in managed memory right now
        /// (pending publishes + the LRU), NOT the pack's directory.
        public int HeldResultCount
        {
            get
            {
                lock (lruLock) return pending.Count + lru.Count;
            }
        }

        /// Test seam: entries known from the pack file itself.
        public int IndexCount => index.Count;

        public bool IsLoaded => loaded;

        public string PackPath => packPath;

        public long PackFileBytes => packFileBytes;

        public byte[] WadHash => wadHash;

        /// Enable disk cache against an isolated root (PlayMode/EditMode tests).
        public static void EnableForTests(string rootDirectory)
        {
            if (string.IsNullOrEmpty(rootDirectory))
                throw new ArgumentException("Root directory is required.", nameof(rootDirectory));
            rootOverride = rootDirectory;
            enabled = true;
        }

        /// Disable writes/lookups and clear session state (test teardown).
        public static void ResetForTests()
        {
            Instance.ClearSession();
            rootOverride = null;
#if UNITY_EDITOR
            enabled = false;
#else
            enabled = true;
#endif
        }

        public static string ResolveRootDirectory()
        {
            if (!string.IsNullOrEmpty(rootOverride))
                return rootOverride;
#if UNITY_EDITOR
            return Path.Combine(Path.GetTempPath(), "doom-enhanced-cache");
#else
            return Path.Combine(Application.persistentDataPath, FolderName);
#endif
        }

        public static byte[] ComputeWadSha256(string wadPath)
        {
            if (string.IsNullOrEmpty(wadPath) || !File.Exists(wadPath))
                throw new FileNotFoundException("WAD not found for SHA-256.", wadPath);

            using var sha = SHA256.Create();
            using var fs = new FileStream(
                wadPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            return sha.ComputeHash(fs);
        }

        public static string ToHex(byte[] hash)
        {
            if (hash == null) throw new ArgumentNullException(nameof(hash));
            var sb = new StringBuilder(hash.Length * 2);
            for (int i = 0; i < hash.Length; i++)
                sb.Append(hash[i].ToString("x2"));
            return sb.ToString();
        }

        public static string BuildPackFileName(byte[] hash, int pipelineVersion) =>
            $"{ToHex(hash)}-v{pipelineVersion}{FileExtension}";

        /// Bind a WAD path and kick off a background pack load (if present).
        public void BindWad(string wadPath)
        {
            if (!enabled) return;
            if (string.IsNullOrEmpty(wadPath))
                throw new ArgumentException("WAD path is required.", nameof(wadPath));

            if (string.Equals(boundWadPath, wadPath, StringComparison.Ordinal)
                && wadHash != null
                && (loaded || loadTask != null))
            {
                return;
            }

            ClearSession();
            boundWadPath = wadPath;

            try
            {
                wadHash = ComputeWadSha256(wadPath);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"EnhancedDiskCache: SHA-256 failed: {e.Message}");
                loadFailed = true;
                loaded = true;
                return;
            }

            string root = ResolveRootDirectory();
            packPath = Path.Combine(
                root, BuildPackFileName(wadHash, EnhancedPipelineVersion.Value));

            loadTask = Task.Run(LoadPackSafe);
        }

        /// Yield until the background pack load finishes (or disk is disabled).
        public IEnumerator WaitUntilLoaded()
        {
            if (!enabled || loadTask == null)
            {
                loaded = true;
                yield break;
            }

            while (loadTask != null && !loadTask.IsCompleted)
                yield return null;

            // Ensure LoadPackSafe finished setting flags even if raced.
            if (!loaded && !loadFailed)
                loaded = true;
        }

        public bool TryGet(
            EnhancedJobKind kind,
            string itemId,
            EnhancedLayerConfig layers,
            out EnhancedJobResult result)
        {
            result = null;
            if (!enabled || !loaded || string.IsNullOrEmpty(itemId))
                return false;

            var key = new DiskKey(kind, itemId, ToFlags(layers));
            if (pending.TryGetValue(key, out result) && result != null && result.Success)
                return true;

            if (TryGetFromLru(key, out result))
                return true;

            if (index.TryGetValue(key, out var entry) && TryReadEntry(entry, out result))
            {
                Remember(key, result);
                return true;
            }

            result = null;
            return false;
        }

        /// Publish a successful CPU result into the pending set and mark dirty.
        public void Publish(
            EnhancedJobKind kind,
            string itemId,
            EnhancedLayerConfig layers,
            EnhancedJobResult result)
        {
            if (!enabled || string.IsNullOrEmpty(itemId))
                return;
            if (result == null || !result.Success)
                return;
            if (wadHash == null)
                return;

            var key = new DiskKey(kind, itemId, ToFlags(layers));
            pending[key] = result;
            Forget(key);
            dirty = true;
        }

        /// Fire-and-forget rewrite of the pack file (temp + atomic replace).
        /// Requests made while a write is in flight are queued: the worker loops
        /// until no dirty data remains, so no publish is silently dropped.
        public void ScheduleFlush()
        {
            if (!enabled || !dirty || wadHash == null || string.IsNullOrEmpty(packPath))
                return;

            lock (ioLock)
            {
                flushRequested = true;
                if (!flushWorkerActive)
                {
                    flushWorkerActive = true;
                    flushTask = Task.Run(FlushWorker);
                }
            }
        }

        /// True when no flush worker is running or pending (tests).
        public bool IsFlushIdle
        {
            get
            {
                lock (ioLock)
                {
                    return !flushWorkerActive
                        && (flushTask == null || flushTask.IsCompleted);
                }
            }
        }

        /// Synchronous flush for tests / measurement.
        public void FlushBlocking()
        {
            if (!enabled || wadHash == null || string.IsNullOrEmpty(packPath))
                return;

            Task pendingTask;
            lock (ioLock) pendingTask = flushTask;
            if (pendingTask != null)
            {
                try { pendingTask.Wait(); }
                catch { /* flush logged its own failure */ }
            }

            if (dirty)
            {
                dirty = false;
                if (!FlushOnce())
                    dirty = true;
            }
        }

        /// Wait until any scheduled flush completes (tests).
        public IEnumerator WaitUntilFlushCompletes()
        {
            while (!IsFlushIdle)
                yield return null;
        }

        void ClearSession()
        {
            index.Clear();
            pending.Clear();
            lock (lruLock)
            {
                lru.Clear();
                lruOrder.Clear();
            }
            CloseReader();
            wadHash = null;
            packPath = null;
            boundWadPath = null;
            loaded = false;
            dirty = false;
            loadFailed = false;
            packFileBytes = 0;
            loadTask = null;
            lock (ioLock)
            {
                flushRequested = false;
                flushWorkerActive = false;
                flushTask = null;
            }
        }

        // ── reads ───────────────────────────────────────────────────────────

        bool TryReadEntry(EnhancedCacheCodec.IndexEntry entry, out EnhancedJobResult result)
        {
            result = null;
            byte[] payload;
            try
            {
                lock (readLock)
                {
                    var fs = OpenReader();
                    if (fs == null) return false;
                    fs.Position = entry.PayloadOffset;
                    payload = new byte[entry.PayloadLength];
                    int read = 0;
                    while (read < payload.Length)
                    {
                        int n = fs.Read(payload, read, payload.Length - read);
                        if (n <= 0) return false;
                        read += n;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"EnhancedDiskCache: read failed: {e.Message}");
                return false;
            }

            if (!EnhancedCacheCodec.TryDecodePayload(payload, entry.Kind, out result, out string error))
            {
                Debug.LogWarning($"EnhancedDiskCache: bad payload for {entry.ItemId} ({error}); miss.");
                result = null;
                return false;
            }
            return result != null && result.Success;
        }

        /// Caller holds readLock.
        FileStream OpenReader()
        {
            if (reader != null) return reader;
            if (string.IsNullOrEmpty(packPath) || !File.Exists(packPath)) return null;
            reader = new FileStream(
                packPath, FileMode.Open, FileAccess.Read, FileShare.Read,
                bufferSize: 1 << 16, options: FileOptions.RandomAccess);
            return reader;
        }

        void CloseReader()
        {
            lock (readLock)
            {
                reader?.Dispose();
                reader = null;
            }
        }

        bool TryGetFromLru(DiskKey key, out EnhancedJobResult result)
        {
            lock (lruLock)
            {
                if (lru.TryGetValue(key, out var node))
                {
                    lruOrder.Remove(node);
                    lruOrder.AddFirst(node);
                    result = node.Value.Value;
                    return true;
                }
            }
            result = null;
            return false;
        }

        void Remember(DiskKey key, EnhancedJobResult result)
        {
            lock (lruLock)
            {
                if (lru.TryGetValue(key, out var existing))
                {
                    lruOrder.Remove(existing);
                    lru.Remove(key);
                }
                var node = lruOrder.AddFirst(new KeyValuePair<DiskKey, EnhancedJobResult>(key, result));
                lru[key] = node;
                while (lru.Count > DecodedLruCapacity)
                {
                    var last = lruOrder.Last;
                    lruOrder.RemoveLast();
                    lru.Remove(last.Value.Key);
                }
            }
        }

        void Forget(DiskKey key)
        {
            lock (lruLock)
            {
                if (lru.TryGetValue(key, out var node))
                {
                    lruOrder.Remove(node);
                    lru.Remove(key);
                }
            }
        }

        // ── load ────────────────────────────────────────────────────────────

        void LoadPackSafe()
        {
            try
            {
                CleanupStalePacks();

                if (string.IsNullOrEmpty(packPath) || !File.Exists(packPath))
                {
                    loaded = true;
                    return;
                }

                List<EnhancedCacheCodec.IndexEntry> scanned;
                string error;
                bool ok;
                try
                {
                    using var fs = new FileStream(
                        packPath, FileMode.Open, FileAccess.Read, FileShare.Read,
                        bufferSize: 1 << 16, options: FileOptions.SequentialScan);
                    packFileBytes = fs.Length;
                    ok = EnhancedCacheCodec.TryReadIndex(
                        fs, wadHash, EnhancedPipelineVersion.Value, out scanned, out error);
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"EnhancedDiskCache: read failed: {e.Message}");
                    loaded = true;
                    loadFailed = true;
                    return;
                }

                if (!ok)
                {
                    Debug.LogWarning(
                        $"EnhancedDiskCache: ignoring pack ({error}); will recompute.");
                    TryDeleteCorruptPack();
                    packFileBytes = 0;
                    loaded = true;
                    return;
                }

                for (int i = 0; i < scanned.Count; i++)
                {
                    var e = scanned[i];
                    index[new DiskKey(e.Kind, e.ItemId, e.LayerFlags)] = e;
                }

                loaded = true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"EnhancedDiskCache: load faulted: {e.Message}");
                loadFailed = true;
                loaded = true;
            }
        }

        // ── flush ───────────────────────────────────────────────────────────

        /// Background flush loop: claims dirty data, writes, and repeats until
        /// no publishes landed during the write. Exits on a failed write so a
        /// broken disk is retried only on the next ScheduleFlush, not spun on.
        void FlushWorker()
        {
            while (true)
            {
                lock (ioLock)
                {
                    if (!flushRequested && !dirty)
                    {
                        flushWorkerActive = false;
                        return;
                    }

                    flushRequested = false;
                }

                dirty = false;
                if (!FlushOnce())
                {
                    dirty = true;
                    lock (ioLock) flushWorkerActive = false;
                    return;
                }
            }
        }

        /// Snapshot of pending + every untouched pack entry → temp file →
        /// atomic replace. Old payloads are copied as raw bytes straight from
        /// the old pack (never decoded), pending ones are encoded; the index is
        /// rebuilt from the new layout and the flushed pending results are
        /// dropped from memory. Returns false on any IO failure (logged).
        bool FlushOnce()
        {
            lock (writeLock)
            {
                byte[] hash = wadHash;
                string path = packPath;
                if (hash == null || string.IsNullOrEmpty(path))
                    return true;

                try
                {
                    // Snapshot what this flush will write.
                    var toEncode = new List<KeyValuePair<DiskKey, EnhancedJobResult>>();
                    foreach (var kv in pending)
                        if (kv.Value != null && kv.Value.Success)
                            toEncode.Add(kv);
                    var toCopy = new List<KeyValuePair<DiskKey, EnhancedCacheCodec.IndexEntry>>();
                    foreach (var kv in index)
                        if (!pending.ContainsKey(kv.Key))
                            toCopy.Add(kv);

                    string root = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(root) && !Directory.Exists(root))
                        Directory.CreateDirectory(root);

                    string tempPath = path + ".tmp";
                    var newIndex = new Dictionary<DiskKey, EnhancedCacheCodec.IndexEntry>(
                        toCopy.Count + toEncode.Count);
                    try
                    {
                        long written;
                        lock (readLock)
                        {
                            using (var fs = new FileStream(
                                tempPath, FileMode.Create, FileAccess.Write, FileShare.None,
                                bufferSize: 1 << 16, options: FileOptions.None))
                            using (var w = new BinaryWriter(fs, Encoding.UTF8, leaveOpen: true))
                            {
                                EnhancedCacheCodec.WriteHeader(
                                    w, hash, EnhancedPipelineVersion.Value, toCopy.Count + toEncode.Count);

                                if (toCopy.Count > 0)
                                {
                                    var old = OpenReader();
                                    if (old == null)
                                        throw new IOException("pack vanished under an index that references it");
                                    var buffer = new byte[1 << 16];
                                    foreach (var kv in toCopy)
                                    {
                                        var e = kv.Value;
                                        EnhancedCacheCodec.WriteEntryHeader(w, e.Kind, e.LayerFlags, e.ItemId);
                                        w.Write(e.PayloadLength);
                                        w.Flush();
                                        long offset = fs.Position;
                                        old.Position = e.PayloadOffset;
                                        int left = e.PayloadLength;
                                        while (left > 0)
                                        {
                                            int n = old.Read(buffer, 0, Math.Min(buffer.Length, left));
                                            if (n <= 0)
                                                throw new IOException("pack truncated while copying " + e.ItemId);
                                            fs.Write(buffer, 0, n);
                                            left -= n;
                                        }
                                        newIndex[kv.Key] = new EnhancedCacheCodec.IndexEntry(
                                            e.Kind, e.ItemId, e.LayerFlags, offset, e.PayloadLength);
                                    }
                                }

                                foreach (var kv in toEncode)
                                {
                                    byte[] payload = EnhancedCacheCodec.EncodePayload(kv.Value);
                                    EnhancedCacheCodec.WriteEntryHeader(
                                        w, kv.Key.Kind, kv.Key.LayerFlags, kv.Key.ItemId);
                                    w.Write(payload.Length);
                                    w.Flush();
                                    long offset = fs.Position;
                                    fs.Write(payload, 0, payload.Length);
                                    newIndex[kv.Key] = new EnhancedCacheCodec.IndexEntry(
                                        kv.Key.Kind, kv.Key.ItemId, kv.Key.LayerFlags, offset, payload.Length);
                                }

                                w.Flush();
                                fs.Flush(flushToDisk: true);
                                written = fs.Length;
                            }

                            // The reader must let go of the old file before it is replaced.
                            reader?.Dispose();
                            reader = null;
                            ReplaceFile(tempPath, path);

                            foreach (var kv in newIndex)
                                index[kv.Key] = kv.Value;
                            foreach (var kv in toEncode)
                            {
                                // Drop only what this flush wrote; a newer publish
                                // for the same key stays pending for the next pass.
                                if (pending.TryGetValue(kv.Key, out var current) && ReferenceEquals(current, kv.Value))
                                    pending.TryRemove(kv.Key, out _);
                            }
                        }

                        packFileBytes = written;
                        return true;
                    }
                    catch (Exception e)
                    {
                        TryDelete(tempPath);
                        Debug.LogWarning($"EnhancedDiskCache: write failed: {e.Message}");
                        return false;
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"EnhancedDiskCache: flush faulted: {e.Message}");
                    return false;
                }
            }
        }

        /// Best-effort: drop packs for this WAD left by older pipeline versions
        /// (a version bump would otherwise leak a multi-hundred-MB file forever)
        /// plus our own orphaned .tmp/.bak files. Other WADs' packs are kept.
        void CleanupStalePacks()
        {
            try
            {
                byte[] hash = wadHash;
                string path = packPath;
                if (hash == null || string.IsNullOrEmpty(path))
                    return;

                string root = Path.GetDirectoryName(path);
                if (string.IsNullOrEmpty(root) || !Directory.Exists(root))
                    return;

                string keep = Path.GetFileName(path);
                string prefix = ToHex(hash) + "-v";
                foreach (string file in Directory.GetFiles(root))
                {
                    string name = Path.GetFileName(file);
                    if (!name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (string.Equals(name, keep, StringComparison.OrdinalIgnoreCase))
                        continue;

                    bool stalePack = name.EndsWith(
                        FileExtension, StringComparison.OrdinalIgnoreCase);
                    bool leftover =
                        name.EndsWith(TempExtension, StringComparison.OrdinalIgnoreCase)
                        || name.EndsWith(".bak", StringComparison.OrdinalIgnoreCase);
                    if (stalePack || leftover)
                        TryDelete(file);
                }
            }
            catch
            {
                // Best effort — never fail the load over cleanup.
            }
        }

        void TryDeleteCorruptPack()
        {
            try
            {
                CloseReader();
                if (!string.IsNullOrEmpty(packPath) && File.Exists(packPath))
                    File.Delete(packPath);
            }
            catch
            {
                // ignore
            }
        }

        static byte ToFlags(EnhancedLayerConfig layers) =>
            EnhancedCacheCodec.PackLayerFlags(
                layers.WorldDedither,
                layers.WorldUpscale4X,
                layers.SpritesUpscale4X,
                layers.UiUpscale4X);

        static void ReplaceFile(string source, string destination)
        {
            if (File.Exists(destination))
            {
                File.Replace(source, destination, destination + ".bak",
                    ignoreMetadataErrors: true);
                try { File.Delete(destination + ".bak"); }
                catch { /* ignore */ }
            }
            else
            {
                File.Move(source, destination);
            }
        }

        static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch
            {
                // ignore
            }
        }

        readonly struct DiskKey : IEquatable<DiskKey>
        {
            public readonly EnhancedJobKind Kind;
            public readonly string ItemId;
            public readonly byte LayerFlags;

            public DiskKey(EnhancedJobKind kind, string itemId, byte layerFlags)
            {
                Kind = kind;
                ItemId = itemId;
                LayerFlags = layerFlags;
            }

            public bool Equals(DiskKey other) =>
                Kind == other.Kind
                && LayerFlags == other.LayerFlags
                && string.Equals(ItemId, other.ItemId, StringComparison.Ordinal);

            public override bool Equals(object obj) =>
                obj is DiskKey other && Equals(other);

            public override int GetHashCode() =>
                HashCode.Combine(
                    (int)Kind,
                    ItemId != null ? StringComparer.Ordinal.GetHashCode(ItemId) : 0,
                    LayerFlags);
        }
    }
}
