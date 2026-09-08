using NUnit.Framework;
using Doom.Map;
using Doom.Specials;

namespace Doom.Specials.Tests
{
    /// Pre-v6 saves: a mover caught mid-move must be recognized as a door or
    /// lift from its geometry, else it comes back one-shot (an opening door
    /// that never closes).
    public class LegacyMoverRulesTests
    {
        [Test]
        public void Ceiling_rising_to_the_door_open_height_is_a_door()
        {
            // Door sector 0 (ceiling at its floor = closed) next to a room with ceiling 128.
            var map = SpecialsTestMaps.TwoAdjacentSectors(floor0: 0, ceil0: 0, floor1: 0, ceil1: 128);
            Assert.That(LegacyMoverRules.InferCycle(map, null, 0, ceilingPlane: true, direction: 1, target: 124f), Is.True);
            Assert.That(LegacyMoverRules.InferCycle(map, null, 0, ceilingPlane: true, direction: 1, target: 96f), Is.False,
                "a ceiling heading somewhere else is a one-shot");
            Assert.That(LegacyMoverRules.InferCycle(map, null, 0, ceilingPlane: true, direction: -1, target: 0f), Is.False,
                "closing is not a cycle start");
        }

        [Test]
        public void Floor_sinking_to_a_lower_neighbour_is_a_lift()
        {
            // Lift sector 0 rests at 64 above a neighbour at 0.
            var map = SpecialsTestMaps.TwoAdjacentSectors(floor0: 64, ceil0: 256, floor1: 0, ceil1: 256);
            Assert.That(LegacyMoverRules.InferCycle(map, null, 0, ceilingPlane: false, direction: -1, target: 0f), Is.True);
            Assert.That(LegacyMoverRules.InferCycle(map, null, 0, ceilingPlane: false, direction: 1, target: 64f), Is.False,
                "a rising floor is a one-shot (raise-to-… kinds)");
            Assert.That(LegacyMoverRules.InferCycle(map, null, 0, ceilingPlane: false, direction: -1, target: 32f), Is.False,
                "lowering to a height that is no neighbour's floor is a one-shot");
        }

        [Test]
        public void Floor_lowering_to_a_neighbour_at_its_own_rest_height_is_not_a_lift()
        {
            var map = SpecialsTestMaps.TwoAdjacentSectors(floor0: 0, ceil0: 256, floor1: 0, ceil1: 256);
            Assert.That(LegacyMoverRules.InferCycle(map, null, 0, ceilingPlane: false, direction: -1, target: 0f), Is.False);
        }

        [Test]
        public void Invalid_sector_is_never_a_cycle()
        {
            var map = SpecialsTestMaps.TwoAdjacentSectors(0, 128, 0, 128);
            Assert.That(LegacyMoverRules.InferCycle(map, null, 9, true, 1, 124f), Is.False);
            Assert.That(LegacyMoverRules.InferCycle(null, null, 0, true, 1, 124f), Is.False);
        }
    }
}
