using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Domain;
using NUnit.Framework;

namespace SqadSort.SkuHeadlessTests.Squad
{
    /// <summary>Every level in the shipped level pack parses, lays out without overlaps, and is winnable without boosters.</summary>
    public sealed class ShippedLevelTests
    {
        private static LevelPack _pack;

        private static LevelPack Pack => _pack ??= LevelPackParser.Parse(
            File.ReadAllText(RepoLayout.Path("Assets", "SqadSort", "Resources", "Levels", "levels_all.json")));

        private static IEnumerable<int> LevelNumbers() => Enumerable.Range(1, Pack.Levels.Count);

        private static LevelDefinition Load(int number) => Pack.Levels[number - 1];

        /// <summary>Pack levels the solver cannot decide within its budget — not proven unsolvable, not proven solvable.
        /// Reported as Ignored, never as a pass. Empty: every pack level is decided with the one-tap moves.</summary>
        private static readonly HashSet<int> Undecided = new HashSet<int>();

        /// <summary>Pack levels that need more than the solver's default budget. Empty since the designer's 40-level set
        /// (2026-11-30) replaced the 100 Android levels.</summary>
        private static readonly Dictionary<int, int> BigBudget = new Dictionary<int, int>();

        [Test]
        public void ThereAreLevels() => Assert.That(Pack.Levels.Count, Is.GreaterThanOrEqualTo(8));

        [Test]
        public void Level_2_plays_the_three_guided_taps_and_is_won()
        {
            // the level 2 guide (GameplayScreen.TutorialL2): out to the floor, into the matching container, from the floor
            var board = new Board(Load(2));
            MoveResult outToFloor = board.TapTube(0);
            Assert.That(outToFloor.Moves.All(m => m.To.Kind == LocationKind.Plaza), Is.True, "the blues have nowhere to go but the floor");
            Assert.That(board.TapTube(1).ClearedTubes, Has.Count.EqualTo(1), "the greens join the green container and clear");
            int cell = board.Plaza.First(c => !c.IsFree).Index;
            Assert.That(board.TapPlaza(cell).State, Is.EqualTo(BoardState.Won), "the blues on the floor join the last blues");
        }

        [Test]
        public void The_first_locked_container_comes_at_its_unlock_level()
        {
            int first = LevelNumbers().First(n => Load(n).Tubes.Any(t => t.Ice > 0));
            Assert.That(first, Is.EqualTo(new Game.Application.EconomyTuning().LockedLevel), "its popup and tutorial point at the ice");
        }

        [Test]
        public void The_first_restricted_container_comes_at_its_unlock_level()
        {
            int first = LevelNumbers().First(n => Load(n).Tubes.Any(t => t.Blocked.HasValue));
            Assert.That(first, Is.EqualTo(new Game.Application.EconomyTuning().RestrictedLevel), "its popup and tutorial point at the sign");
        }

        [TestCaseSource(nameof(LevelNumbers))]
        public void LevelLaysOutWithoutOverlaps(int number)
        {
            LevelDefinition level = Load(number);
            var used = new HashSet<GridPos>(level.PlazaCells);
            var board = new Board(level);

            foreach (Tube t in board.Tubes)
            {
                for (int s = 0; s < t.Capacity; s++)
                    Assert.That(used.Add(t.CellOf(s)), Is.True, $"{level.Name}: tube {t.Index} slot {s} at {t.CellOf(s)} overlaps");
                Assert.That(level.PlazaCells.Any(p => p.ManhattanTo(t.Mouth) == 1), Is.True, $"{level.Name}: tube {t.Index} mouth {t.Mouth} does not touch the plaza");
            }

            if (level.SpareMouth.HasValue)
            {
                int spare = board.AddSpareTube();
                Tube s = board.Tubes[spare];
                for (int i = 0; i < s.Capacity; i++)
                    Assert.That(used.Add(s.CellOf(i)), Is.True, $"{level.Name}: spare tube overlaps at {s.CellOf(i)}");
            }
        }

        [TestCaseSource(nameof(LevelNumbers))]
        public void LevelIsSolvableWithoutBoosters(int number)
        {
            LevelDefinition level = Load(number);
            if (Undecided.Contains(number)) Assert.Ignore($"{level.Name}: too big for the solver's budget — play-test it by hand.");
            LevelSolver.Solution s = BigBudget.TryGetValue(number, out int budget) ? LevelSolver.Solve(level, budget) : LevelSolver.Solve(level);

            Assert.That(s.Exhausted, Is.False, $"{level.Name}: search budget ran out after {s.StatesVisited} states");
            Assert.That(s.Solvable, Is.True, $"{level.Name}: no solution ({s.StatesVisited} states)");
            TestContext.Out.WriteLine($"{level.Name}: solved in {s.Moves} taps, {s.StatesVisited} states");
        }
    }
}
