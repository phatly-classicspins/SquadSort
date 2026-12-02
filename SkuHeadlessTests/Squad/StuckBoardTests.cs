using ClassicSpins.PrototypeFramework.Domain;
using Game.Domain;
using NUnit.Framework;

namespace SqadSort.SkuHeadlessTests.Squad
{
    /// <summary>Squad Sort GDD §1.1 / §1.4 fail-safe: a board with no move left is lost even while the floor has free tiles.</summary>
    public sealed class StuckBoardTests
    {
        private static Board Load(string text) => new Board(LevelParser.Parse(text, requireFullSquads: false));

        // The blue walks into tube 1 and clears; that leaves the red on the floor with nowhere to go: tube 0 bars red and
        // tube 2 stays frozen (one squad cracked it, it needs two).
        private const string RedHasNowhereToGo = @"
plaza:
R#
tube 0 -1 up 4 no R : B
tube 1 -1 up 4 : B B B
tube 2 -1 up 4 ice 2 : G G G G";

        [Test]
        public void A_free_floor_with_no_move_left_is_out_of_space()
        {
            Board board = Load(RedHasNowhereToGo);

            MoveResult blue = board.TapTube(0);

            Assert.That(blue.ClearedTubes, Is.EqualTo(new[] { 1 }));
            Assert.That(board.PlazaFree, Is.EqualTo(1), "one floor tile is still free");
            Assert.That(board.State, Is.EqualTo(BoardState.OutOfSpace));
        }

        [Test]
        public void A_free_floor_with_a_container_group_left_is_still_playing()
        {
            Board board = Load(RedHasNowhereToGo + "\ntube 3 -1 up 4 : Y");

            board.TapTube(0);

            Assert.That(board.PlazaFree, Is.EqualTo(1));
            Assert.That(board.State, Is.EqualTo(BoardState.Playing), "the yellow can still walk out");
        }

        [Test]
        public void A_spare_tube_frees_a_stuck_board()
        {
            Board board = Load(RedHasNowhereToGo + "\nspare 3 -1 up");
            board.TapTube(0);
            Assert.That(board.State, Is.EqualTo(BoardState.OutOfSpace));

            Assert.That(board.AddSpareTube(), Is.GreaterThanOrEqualTo(0));

            Assert.That(board.State, Is.EqualTo(BoardState.Playing));
        }
    }
}
