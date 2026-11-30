using System.Linq;
using ClassicSpins.PrototypeFramework.Domain;
using Game.Domain;
using NUnit.Framework;

namespace SqadSort.SkuHeadlessTests.Squad
{
    /// <summary>Locked Container (Squad Sort GDD §1.4): a frozen tube that thaws after a number of squads clear.</summary>
    public sealed class LockedContainerTests
    {
        private static Board Load(string text) => new Board(LevelParser.Parse(text, requireFullSquads: false));

        // Tube 2 is frozen for 2 squads and holds a red the reds need; reds and blues can each clear once.
        private const string TwoSquadsToThaw = @"
plaza:
####
tube 0 -1 up 4 : R R R
tube 1 -1 up 4 : B B B
tube 2 -1 up 4 ice 2 : G G G R
tube 3 -1 up 4 : B
tube 4 -1 up 4 : G";

        [Test]
        public void The_text_format_reads_the_ice_count()
        {
            LevelDefinition level = LevelParser.Parse(TwoSquadsToThaw, requireFullSquads: false);
            Assert.That(level.Tubes.Select(t => t.Ice), Is.EqualTo(new[] { 0, 0, 2, 0, 0 }));
        }

        [Test]
        public void A_frozen_tube_cannot_be_tapped_and_takes_no_one()
        {
            Board board = Load(TwoSquadsToThaw);
            Tube ice = board.Tubes[2];

            Assert.That(ice.Frozen, Is.True);
            Assert.That(ice.IsActive, Is.False);
            Assert.That(board.TapTube(2).Reject, Is.EqualTo(RejectReason.NotTappable));
            Assert.That(board.Accepts(ice, SquadColor.Red), Is.False, "red at its front still cannot walk in");
            Assert.That(board.TapTube(0).Accepted, Is.True);
            Assert.That(ice.Count, Is.EqualTo(4), "the reds went to the floor, not into the frozen tube");
        }

        [Test]
        public void Each_squad_that_clears_cracks_the_ice_by_one_and_at_zero_it_breaks()
        {
            Board board = Load(TwoSquadsToThaw);

            MoveResult blue = board.TapTube(1);   // three blues walk into tube 3: a blue squad
            Assert.That(blue.ClearedTubes, Is.EqualTo(new[] { 3 }));
            Assert.That(blue.IcedTubes, Is.EqualTo(new[] { 2 }));
            Assert.That(board.Tubes[2].Ice, Is.EqualTo(1));
            Assert.That(board.Tubes[2].Frozen, Is.True);

            board.TapTube(0);                     // three reds out onto the floor
            MoveResult green = board.TapTube(4);  // the lone green also out: no squad yet
            Assert.That(green.IcedTubes, Is.Empty, "no squad cleared, the ice holds");
            Assert.That(board.Tubes[2].Ice, Is.EqualTo(1));
        }

        [Test]
        public void A_thawed_tube_plays_as_a_normal_tube()
        {
            Board board = Load(@"
plaza:
####
tube 0 -1 up 4 : B B B
tube 1 -1 up 4 : B
tube 2 -1 up 4 ice 1 : R R R
tube 3 -1 up 4 : R");

            MoveResult r = board.TapTube(0);

            Assert.That(r.ClearedTubes, Is.EqualTo(new[] { 1 }));
            Assert.That(r.IcedTubes, Is.EqualTo(new[] { 2 }));
            Assert.That(board.Tubes[2].Frozen, Is.False);
            Assert.That(board.Tubes[2].IsActive, Is.True);
            Assert.That(board.TapTube(2).ClearedTubes, Is.EqualTo(new[] { 3 }), "its reds now walk out and complete");
            Assert.That(board.State, Is.EqualTo(BoardState.Won));
        }

        [Test]
        public void A_hidden_front_buddy_stays_hidden_under_the_ice_and_reveals_when_it_breaks()
        {
            Board board = Load(@"
plaza:
####
tube 0 -1 up 4 : B B B
tube 1 -1 up 4 : B
tube 2 -1 up 4 ice 1 : R ?G");

            Assert.That(board.Tubes[2].Top.Hidden, Is.True);
            MoveResult r = board.TapTube(0);
            Assert.That(board.Tubes[2].Top.Hidden, Is.False);
            Assert.That(r.RevealedBuddies, Is.EqualTo(new[] { board.Tubes[2].Top.Id }));
        }

        [Test]
        public void Undo_puts_the_ice_back()
        {
            Board board = Load(TwoSquadsToThaw);
            BoardSnapshot before = board.Snapshot();

            board.TapTube(1);
            Assert.That(board.Tubes[2].Ice, Is.EqualTo(1));
            board.Restore(before);

            Assert.That(board.Tubes[2].Ice, Is.EqualTo(2));
        }

        [Test]
        public void Shuffle_and_Remove_leave_a_frozen_tube_alone()
        {
            Board board = Load(@"
plaza:
R###
tube 0 -1 up 4 : R R
tube 1 -1 up 4 ice 1 : R G");

            Assert.That(board.Shuffle(1, new Pcg32(3)).Reject, Is.EqualTo(RejectReason.NotTappable));
            Assert.That(board.Remove(board.Tubes[1].Top.Id).Accepted, Is.False, "a frozen buddy cannot be tapped");
            Assert.That(board.Remove(board.Plaza[0].Occupant.Id).Accepted, Is.False, "the frozen red is out of reach, so no squad of 4");
        }

        [Test]
        public void A_full_floor_with_only_a_frozen_tube_able_to_take_a_colour_is_out_of_space()
        {
            Board board = Load(@"
plaza:
##
tube 0 -1 up 4 : B R G
tube 1 -1 up 4 ice 1 : G");

            board.TapTube(0);
            MoveResult r = board.TapTube(0);

            Assert.That(r.State, Is.EqualTo(BoardState.OutOfSpace), "the greens could only go into the frozen tube");
        }
    }
}
