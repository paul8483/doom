using NUnit.Framework;
using Doom.MapBuild.Rendering;

namespace Doom.Game.Tests
{
    /// P_UpdateSpecials frame arithmetic: `basepic + (leveltime / speed + i) % numpics`
    /// — 8 tics per frame, and a surface built on frame i runs i frames ahead.
    public class TextureAnimationCadenceTests
    {
        [Test]
        public void Frames_hold_for_eight_tics_then_hard_cut()
        {
            for (int tic = 0; tic < 8; tic++)
                Assert.That(AnimatedSurfaceSystem.FrameIndex(tic, 8, 0, 3), Is.Zero, $"tic {tic}");
            Assert.That(AnimatedSurfaceSystem.FrameIndex(8, 8, 0, 3), Is.EqualTo(1));
            Assert.That(AnimatedSurfaceSystem.FrameIndex(15, 8, 0, 3), Is.EqualTo(1));
            Assert.That(AnimatedSurfaceSystem.FrameIndex(16, 8, 0, 3), Is.EqualTo(2));
            Assert.That(AnimatedSurfaceSystem.FrameIndex(24, 8, 0, 3), Is.Zero, "wraps");
        }

        [Test]
        public void Surface_placed_on_a_later_frame_runs_ahead()
        {
            // E1M9 has a sidedef on SFALL4 next to SFALL1 walls: at leveltime 0 it
            // shows frame 3 and at tic 8 wraps to frame 0 while SFALL1 walls show 1.
            Assert.That(AnimatedSurfaceSystem.FrameIndex(0, 8, 3, 4), Is.EqualTo(3));
            Assert.That(AnimatedSurfaceSystem.FrameIndex(8, 8, 3, 4), Is.Zero);
            Assert.That(AnimatedSurfaceSystem.FrameIndex(8, 8, 0, 4), Is.EqualTo(1));
            Assert.That(AnimatedSurfaceSystem.FrameIndex(8, 8, 1, 3), Is.EqualTo(2), "NUKAGE2 pool");
        }

        [Test]
        public void Degenerate_inputs_never_index_out_of_range()
        {
            Assert.That(AnimatedSurfaceSystem.FrameIndex(100, 0, 0, 3), Is.EqualTo(100 % 3), "speed clamps to 1");
            Assert.That(AnimatedSurfaceSystem.FrameIndex(100, 8, 0, 0), Is.Zero, "no frames");
            Assert.That(AnimatedSurfaceSystem.FrameIndex(-8, 8, 0, 4), Is.InRange(0, 3));
        }
    }
}
