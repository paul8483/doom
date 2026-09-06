using UnityEngine;
using Doom.Game;
using Doom.Specials;

namespace Doom.MapBuild
{
    /// Drives one sector's floor or ceiling toward a target height over time.
    /// Supports the door cycle (open → wait → close) and one-shot floor/lift moves.
    public sealed class SectorMover : MonoBehaviour
    {
        public enum Surface { Floor, Ceiling }
        public enum Phase { MovingToTarget, Waiting, Returning, Stopped, Done }

        RuntimeSectorHeights heights;
        SectorGeometry geometry;
        int sector;
        Surface surface;
        float target;       // DOOM units
        float origin;       // DOOM units (for cycle return)
        float speedUnitsPerSec;
        bool cycle;         // door/lift: return to origin after a wait
        float waitSeconds;
        Phase phase;
        float waitTimer;
        System.Action onDone;
        SoundSystem sound;
        MoverSoundProfile sfx;
        Vector3 soundOrigin;
        object loopKey;
        bool stopPlayed;
        MoverBehavior behavior;
        bool crusherSlows;
        bool silentCrusher;
        CrusherDamageSystem crusherDamage;
        /// Perpetual plat in stasis (EV_StopPlat): the phase to resume from.
        Phase stasisPhase;

        // DOOM speeds (units/tic × 35 tics/sec). Normal door ≈ 2 u/tic, fast ≈ 8.
        public static float SpeedUnitsPerSec(MoveSpeed s) => s switch
        {
            MoveSpeed.Slow => 35f,    // ~1 u/tic
            MoveSpeed.Normal => 70f,  // ~2 u/tic
            MoveSpeed.Fast => 140f,   // ~4 u/tic
            MoveSpeed.Turbo => 280f,  // ~8 u/tic
            MoveSpeed.Crawl => 8.75f, // FLOORSPEED/4 — build8 stairs
            MoveSpeed.Half => 17.5f,  // PLATSPEED/2 — raise-and-change plats
            _ => 70f
        };

        public void Begin(RuntimeSectorHeights heights, SectorGeometry geometry, int sector,
                          Surface surface, float target, float speedUnitsPerSec,
                          bool cycle, float waitSeconds, System.Action onDone = null,
                          SoundSystem sound = null, MoverSoundProfile sfx = default,
                          Vector3 soundOrigin = default)
        {
            this.heights = heights; this.geometry = geometry; this.sector = sector;
            this.surface = surface; this.target = target; this.speedUnitsPerSec = speedUnitsPerSec;
            this.cycle = cycle; this.waitSeconds = waitSeconds; this.onDone = onDone;
            this.sound = sound; this.sfx = sfx;
            this.soundOrigin = soundOrigin;
            loopKey = this;
            stopPlayed = false;
            behavior = cycle ? MoverBehavior.Cycle : MoverBehavior.OneShot;
            crusherSlows = false;
            origin = Current();
            phase = Phase.MovingToTarget;
            PlayStartOrLoop();
        }

        /// Resume a mover from a save snapshot. Heights must already be applied.
        /// Waiting phase uses <paramref name="returnOrigin"/> as the post-wait goal
        /// (typically the WAD static height for that plane) and keeps the
        /// remaining <paramref name="waitTics"/>; <paramref name="fullWaitSeconds"/>
        /// is the dwell a cycle mover re-enters after reaching its target
        /// (VDOORWAIT / PLATWAIT) — it used to be zero, so a door restored
        /// mid-open closed the moment it finished opening. Cues resume the way
        /// vanilla thinkers do after a load: the motor loop of a floor / lift
        /// in motion starts at once (T_MoveFloor plays stnmov every 8 tics),
        /// one-shot door cues are not replayed, the next transition plays its
        /// own (close, stop). Before <paramref name="sound"/> was passed here,
        /// every restored mover ran silent to the end of its cycle.
        public void BeginFromSnapshot(
            RuntimeSectorHeights heights, SectorGeometry geometry, int sector,
            Surface surface, float targetHeight, float speedUnitsPerSec,
            MoverPhase moverPhase, int waitTics, float returnOrigin,
            MoverBehavior moverBehavior, bool moverCycle,
            System.Action onDone = null, float worldScale = 1f / 32f,
            SoundSystem sound = null, MoverSoundProfile sfx = default,
            Vector3 soundOrigin = default, float fullWaitSeconds = 0f,
            bool silentCrusher = false, int stasisDirection = 0)
        {
            this.heights = heights; this.geometry = geometry; this.sector = sector;
            this.surface = surface; this.speedUnitsPerSec = speedUnitsPerSec;
            this.onDone = onDone;
            this.sound = sound;
            this.sfx = sfx;
            this.soundOrigin = soundOrigin;
            loopKey = this;
            stopPlayed = false;
            behavior = moverBehavior;
            cycle = moverCycle;
            origin = returnOrigin;
            target = targetHeight;
            waitSeconds = Mathf.Max(0f, fullWaitSeconds);

            if (moverPhase == MoverPhase.Waiting)
            {
                phase = Phase.Waiting;
                waitTimer = Mathf.Max(0f, waitTics / 35f);
            }
            else
            {
                phase = moverPhase == MoverPhase.Returning ? Phase.Returning
                    : moverPhase == MoverPhase.Stopped ? Phase.Stopped
                    : Phase.MovingToTarget;
                if (phase != Phase.Stopped && !string.IsNullOrEmpty(sfx.LoopLump))
                    sound?.PlayLoop(sfx.LoopLump, loopKey, soundOrigin);
                if (phase == Phase.Stopped && behavior == MoverBehavior.Perpetual)
                {
                    // Stasis: the saved direction says where the plat resumes.
                    stasisPhase = stasisDirection > 0 ? Phase.Returning
                        : stasisDirection < 0 ? Phase.MovingToTarget : Phase.Waiting;
                    waitTimer = Mathf.Max(0f, waitTics / 35f);
                }
            }
            this.silentCrusher = silentCrusher;
            if (behavior == MoverBehavior.Crusher)
            {
                crusherSlows = speedUnitsPerSec <= 35.01f;
                crusherDamage = gameObject.AddComponent<CrusherDamageSystem>();
                crusherDamage.Begin(this, heights, geometry, sector, worldScale);
            }
        }

        public void BeginCrusher(
            RuntimeSectorHeights heights, SectorGeometry geometry, int sector,
            float targetHeight, float speedUnitsPerSec, bool cycle, bool slowsWhenCrushing,
            float worldScale, System.Action onDone = null,
            SoundSystem sound = null, bool silent = false,
            Vector3 soundOrigin = default)
        {
            Begin(heights, geometry, sector, Surface.Ceiling, targetHeight,
                speedUnitsPerSec, cycle, 0f, onDone, sound,
                silent ? default : MoverSoundProfile.FloorOrLift, soundOrigin);
            behavior = MoverBehavior.Crusher;
            crusherSlows = slowsWhenCrushing;
            silentCrusher = silent;
            crusherDamage = gameObject.AddComponent<CrusherDamageSystem>();
            crusherDamage.Begin(this, heights, geometry, sector, worldScale);
        }

        /// EV_DoPlat perpetualRaise: a floor that runs between
        /// <paramref name="low"/> and <paramref name="high"/> forever with a
        /// PLATWAIT dwell at each end. Modelled on the lift: target = low
        /// (MovingToTarget = down), origin = high (Returning = up), so the
        /// blocked-while-rising reversal and the pstart / pstop cues are the
        /// lift's. <paramref name="startUp"/> is vanilla's `P_Random()&1`.
        public void BeginPerpetual(
            RuntimeSectorHeights heights, SectorGeometry geometry, int sector,
            float low, float high, float speedUnitsPerSec, float waitSeconds, bool startUp,
            System.Action onDone = null, SoundSystem sound = null,
            MoverSoundProfile sfx = default, Vector3 soundOrigin = default)
        {
            Begin(heights, geometry, sector, Surface.Floor, low, speedUnitsPerSec,
                cycle: true, waitSeconds, onDone, sound, sfx, soundOrigin);
            behavior = MoverBehavior.Perpetual;
            origin = high;
            if (startUp) phase = Phase.Returning;
        }

        public bool IsPerpetual => behavior == MoverBehavior.Perpetual;
        public bool IsInStasis => IsPerpetual && phase == Phase.Stopped;

        /// EV_StopPlat: freeze in place, remembering the phase; no cue.
        public void EnterStasis()
        {
            if (!IsPerpetual || phase == Phase.Done || phase == Phase.Stopped) return;
            stasisPhase = phase;
            phase = Phase.Stopped;
            StopLoopOnly();
        }

        /// P_ActivateInStasis: resume exactly where EV_StopPlat froze it; no cue.
        public void LeaveStasis()
        {
            if (!IsInStasis) return;
            phase = stasisPhase;
        }

        public int SectorIndex => sector;
        public bool IsCrusher => behavior == MoverBehavior.Crusher;
        /// A crusher started by a silent special (141): no motor cues.
        public bool IsSilentCrusher => IsCrusher && silentCrusher;
        /// A door that opens, waits and closes (ceiling cycle mover).
        public bool IsCycleDoor => surface == Surface.Ceiling && cycle && !IsCrusher;
        public bool IsClosing => IsCycleDoor && phase == Phase.Returning;

        /// EV_VerticalDoor on a closing DR door (or T_VerticalDoor blocked while
        /// closing): head back up to the open height, then wait again.
        public void Reopen()
        {
            if (!IsCycleDoor || phase != Phase.Returning) return;
            phase = Phase.MovingToTarget;
            PlayStartOrLoop();
        }

        /// EV_VerticalDoor by a player on an open / opening DR door: close now.
        public void CloseEarly()
        {
            if (!IsCycleDoor) return;
            if (phase != Phase.Waiting && phase != Phase.MovingToTarget) return;
            phase = Phase.Returning;
            if (!string.IsNullOrEmpty(sfx.ReturnLump))
                sound?.PlayAt(sfx.ReturnLump, soundOrigin);
            else if (!string.IsNullOrEmpty(sfx.LoopLump))
                sound?.PlayLoop(sfx.LoopLump, loopKey, soundOrigin);
        }
        /// A down-wait-up plat (floor cycle mover that is not a crusher).
        public bool IsLift => surface == Surface.Floor && cycle && !IsCrusher;

        /// T_PlatRaise going up, blocked by an actor (`crushed` without
        /// crush): the plat heads back down with pstart, waits at the bottom
        /// and tries again. Until 2026-09-04 the port held the plane in place
        /// until the actor left — with a monster stuck on a raised pillar
        /// (E1M4 sector 63) that was forever.
        void ReverseLift()
        {
            if (!IsLift || phase != Phase.Returning) return;
            phase = Phase.MovingToTarget;
            PlayStartOrLoop();
        }

        public bool IsCrusherDescending =>
            IsCrusher && phase == Phase.MovingToTarget;
        public bool IsStopped => phase == Phase.Stopped;

        public void StopCrusher()
        {
            if (!IsCrusher || phase == Phase.Done) return;
            phase = Phase.Stopped;
            if (sound != null && !string.IsNullOrEmpty(sfx.LoopLump))
                sound.StopLoop(loopKey, sfx.StopLump);
            else
                StopLoopOnly();
        }

        public void ResumeCrusher()
        {
            if (!IsCrusher || phase != Phase.Stopped) return;
            phase = Current() <= target ? Phase.Returning : Phase.MovingToTarget;
            PlayStartOrLoop();
        }

        float Current() => surface == Surface.Floor ? heights.FloorRaw(sector) : heights.CeilRaw(sector);
        void Set(float v) { if (surface == Surface.Floor) heights.SetFloor(sector, v); else heights.SetCeil(sector, v); }

        void Update()
        {
            if (heights == null) return; // added but never begun (destroyed the same frame)
            if (phase == Phase.Done) { Destroy(this); return; }
            if (phase == Phase.Stopped) return;
            if (phase == Phase.Waiting)
            {
                waitTimer -= Time.deltaTime;
                if (waitTimer <= 0f)
                {
                    // T_PlatRaise after the wait: a perpetual plat at its low
                    // end goes up, at its high end goes down; a lift always
                    // returns up.
                    phase = behavior == MoverBehavior.Perpetual && Current() > target + 0.5f
                        ? Phase.MovingToTarget : Phase.Returning;
                    if (!string.IsNullOrEmpty(sfx.ReturnLump))
                        sound?.PlayAt(sfx.ReturnLump, soundOrigin);
                    else if (!string.IsNullOrEmpty(sfx.LoopLump))
                        sound?.PlayLoop(sfx.LoopLump, loopKey, soundOrigin);
                }
                return;
            }

            float goal = phase == Phase.Returning ? origin : target;
            float cur = Current();
            int before = Mathf.RoundToInt(cur);
            float actualSpeed = speedUnitsPerSec;
            if (crusherSlows && phase == Phase.MovingToTarget
                && crusherDamage != null && crusherDamage.IsObstructed)
                actualSpeed *= CrusherRules.CrushingSlowdown;
            float step = actualSpeed * Time.deltaTime;
            float next = Mathf.MoveTowards(cur, goal, step);

            // T_MovePlane without crush: a plane closing on an actor cannot
            // pass through it. A cycling door reverses (T_VerticalDoor: crushed
            // while closing → direction = 1, i.e. reopen); any other closing
            // ceiling or rising floor holds until the actor leaves. Crushers
            // keep their own damage path.
            if (behavior != MoverBehavior.Crusher &&
                (surface == Surface.Ceiling ? next < cur : next > cur))
            {
                float floorAfter = surface == Surface.Floor ? next : heights.FloorRaw(sector);
                float ceilAfter = surface == Surface.Ceiling ? next : heights.CeilRaw(sector);
                if (SectorOccupancy.HasActorTallerThan(geometry, sector, ceilAfter - floorAfter))
                {
                    if (surface == Surface.Ceiling && cycle && phase == Phase.Returning)
                        Reopen();
                    else if (IsLift && phase == Phase.Returning)
                        ReverseLift();
                    return;
                }
            }

            Set(next);

            if (Mathf.RoundToInt(next) != before)
                geometry?.RebuildSectorAndNeighbors(sector);

            if (Mathf.Approximately(next, goal))
            {
                if (behavior == MoverBehavior.Crusher && phase == Phase.MovingToTarget && cycle)
                {
                    phase = Phase.Returning;
                }
                else if (behavior == MoverBehavior.Crusher && phase == Phase.Returning && cycle)
                {
                    phase = Phase.MovingToTarget;
                }
                else if ((phase == Phase.MovingToTarget && cycle)
                         || (behavior == MoverBehavior.Perpetual && phase == Phase.Returning))
                {
                    // T_PlatRaise reaching the bottom (or, for a perpetual plat,
                    // either end): pstop, then wait. A door profile carries no
                    // stop cue, so doors stay silent here.
                    StopLoopOnly();
                    if (!string.IsNullOrEmpty(sfx.StopLump))
                        sound?.PlayAt(sfx.StopLump, soundOrigin);
                    phase = Phase.Waiting;
                    waitTimer = waitSeconds;
                }
                else
                {
                    Finish();
                }
            }
        }

        void OnDisable() => StopLoopOnly();
        void OnDestroy() => StopLoopOnly();

        void PlayStartOrLoop()
        {
            if (!string.IsNullOrEmpty(sfx.StartLump))
                sound?.PlayAt(sfx.StartLump, soundOrigin);
            if (!string.IsNullOrEmpty(sfx.LoopLump))
                sound?.PlayLoop(sfx.LoopLump, loopKey, soundOrigin);
        }

        void StopLoopOnly()
        {
            if (sound == null || loopKey == null) return;
            if (string.IsNullOrEmpty(sfx.LoopLump)) return;
            sound.StopLoop(loopKey, stopLump: null);
        }

        void Finish()
        {
            geometry?.RebuildSectorAndNeighbors(sector);
            // The stop cue is played explicitly: SoundSystem.StopLoop only
            // plays it while a loop is registered, and a lift (pstart/pstop,
            // no motor loop) has none — its top pstop used to vanish here.
            StopLoopOnly();
            if (!stopPlayed && !string.IsNullOrEmpty(sfx.StopLump))
            {
                sound?.PlayAt(sfx.StopLump, soundOrigin);
                stopPlayed = true;
            }
            phase = Phase.Done;
            onDone?.Invoke();
        }

        /// Capture authoritative mover state for save. Returns false if Done/uninitialized.
        public bool TryCapture(
            out int sectorIndex,
            out MoverPlane plane,
            out MoverPhase moverPhase,
            out int direction,
            out float targetHeight,
            out float speed,
            out int waitTics,
            out bool active,
            out MoverBehavior moverBehavior,
            out bool moverCycle,
            out float moverOrigin)
        {
            sectorIndex = sector;
            plane = surface == Surface.Floor ? MoverPlane.Floor : MoverPlane.Ceiling;
            targetHeight = target;
            speed = speedUnitsPerSec;
            waitTics = 0;
            direction = 0;
            moverPhase = MoverPhase.None;
            active = false;
            moverBehavior = behavior;
            moverCycle = cycle;
            moverOrigin = origin;

            if (heights == null || phase == Phase.Done)
                return false;

            active = true;
            float cur = Current();
            switch (phase)
            {
                case Phase.MovingToTarget:
                    moverPhase = MoverPhase.Moving;
                    direction = target >= cur ? 1 : -1;
                    break;
                case Phase.Returning:
                    moverPhase = MoverPhase.Returning;
                    direction = origin >= cur ? 1 : -1;
                    break;
                case Phase.Stopped:
                    moverPhase = MoverPhase.Stopped;
                    // A perpetual plat in stasis remembers where to resume.
                    direction = !IsPerpetual ? 0
                        : stasisPhase == Phase.Returning ? 1
                        : stasisPhase == Phase.MovingToTarget ? -1 : 0;
                    if (IsPerpetual && stasisPhase == Phase.Waiting)
                        waitTics = Mathf.Max(0, Mathf.RoundToInt(waitTimer * 35f));
                    break;
                case Phase.Waiting:
                    moverPhase = MoverPhase.Waiting;
                    waitTics = Mathf.Max(0, Mathf.RoundToInt(waitTimer * 35f));
                    direction = origin >= target ? 1 : -1;
                    break;
                default:
                    active = false;
                    return false;
            }

            return true;
        }
    }
}
