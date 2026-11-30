using System;
using System.Linq;
using Game.Domain;
using NUnit.Framework;

namespace SqadSort.SkuHeadlessTests.Squad
{
    /// <summary>Restricted Container (Squad Sort GDD §1.4): a container that one colour can never enter.</summary>
    public sealed class RestrictedContainerTests
    {
        private static Board Load(string text) => new Board(LevelParser.Parse(text, requireFullSquads: false));

        [Test]
        public void The_text_format_reads_the_blocked_colour_alongside_ice()
        {
            LevelDefinition level = LevelParser.Parse(@"
plaza:
####
tube 0 -1 up 4 no R : G G
tube 1 -1 up 4 ice 2 no B : G
tube 2 -1 up 4 : R", requireFullSquads: false);

            Assert.That(level.Tubes.Select(t => t.Blocked), Is.EqualTo(new SquadColor?[] { SquadColor.Red, SquadColor.Blue, null }));
            Assert.That(level.Tubes[1].Ice, Is.EqualTo(2));
        }

        [Test]
        public void A_restricted_container_cannot_start_holding_its_blocked_colour()
            => Assert.Throws<FormatException>(() => LevelParser.Parse(@"
plaza:
####
tube 0 -1 up 4 no R : G R", requireFullSquads: false));

        [Test]
        public void The_blocked_colour_skips_it_and_walks_out_to_the_floor()
        {
            Board board = Load(@"
plaza:
####
tube 0 -1 up 4 : G R R
tube 1 -1 up 4 no R :");

            MoveResult r = board.TapTube(0);

            Assert.That(r.Accepted, Is.True);
            Assert.That(board.Tubes[1].IsEmpty, Is.True, "the empty container refuses red");
            Assert.That(board.Plaza.Count(c => !c.IsFree), Is.EqualTo(2), "the reds stand on the floor instead");
            Assert.That(r.BlockedTube, Is.EqualTo(1), "the sign flashes: that is why they did not go in");
        }

        [Test]
        public void Other_colours_follow_the_normal_entry_rule()
        {
            Board board = Load(@"
plaza:
####
tube 0 -1 up 4 : R G G
tube 1 -1 up 4 no R : G");

            MoveResult r = board.TapTube(0);

            Assert.That(board.Tubes[1].Count, Is.EqualTo(3), "the greens join the green front");
            Assert.That(r.BlockedTube, Is.EqualTo(-1));
        }

        [Test]
        public void Its_own_front_group_still_walks_out()
        {
            Board board = Load(@"
plaza:
####
tube 0 -1 up 4 no R : G G");

            Assert.That(board.TapTube(0).Accepted, Is.True);
            Assert.That(board.Tubes[0].IsEmpty, Is.True);
        }

        [Test]
        public void A_floor_colour_with_only_a_restricted_container_left_has_nowhere_to_go()
        {
            Board board = Load(@"
plaza:
R###
tube 0 -1 up 4 no R :
tube 1 -1 up 4 : G");

            MoveResult r = board.TapPlaza(0);

            Assert.That(r.Reject, Is.EqualTo(RejectReason.NoDestination));
            Assert.That(r.BlockedTube, Is.EqualTo(0));
            Assert.That(board.MovePlazaToTube(0, 0).Reject, Is.EqualTo(RejectReason.WrongDestination));
        }

        [Test]
        public void Remove_never_targets_a_container_for_its_blocked_colour()
        {
            Board board = Load(@"
plaza:
R###
tube 0 -1 up 4 no R : G
tube 1 -1 up 4 : R R G
tube 2 -1 up 4 : R");

            MoveResult r = board.Remove(board.Plaza[0].Occupant.Id);

            Assert.That(r.Accepted, Is.True);
            Assert.That(r.ClearedTubes, Is.EqualTo(new[] { 1 }), "the reds gather in the container that may hold them");
        }

        [Test]
        public void A_full_floor_where_only_the_restricted_container_fits_a_colour_is_out_of_space()
        {
            Board board = Load(@"
plaza:
##
tube 0 -1 up 4 : B R R
tube 1 -1 up 4 no R :");

            board.TapTube(0);

            Assert.That(board.State, Is.EqualTo(BoardState.OutOfSpace), "the reds can only stand on the floor; the blue cannot leave");
        }
    }
}
