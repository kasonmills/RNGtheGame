using System.Linq;
using Xunit;
using GameLogic.Entities.Enemies.EnemyTypes;
using GameLogic.Systems;
using GameLogic.World;

namespace GameLogic.Tests
{
    /// <summary>
    /// The encounter-size roll (built 2026-12-16, decided 2026-11-23): the touched enemy's kind
    /// fills its group - the roster's range, the top +1 every 10 player levels and +1 / +2 on
    /// Difficult / Unfair, never above 8; enemies that always come alone stay alone.
    /// </summary>
    public class EncounterSizeTests
    {
        [Fact]
        public void TheTop_GrowsWithLevelAndDifficulty()
        {
            Assert.Equal(4, EncounterSize.GetMaxGroupSize(EnemyRoster.Goblin, 1, DifficultyLevel.Normal));
            Assert.Equal(5, EncounterSize.GetMaxGroupSize(EnemyRoster.Goblin, 10, DifficultyLevel.Normal));
            Assert.Equal(6, EncounterSize.GetMaxGroupSize(EnemyRoster.Goblin, 10, DifficultyLevel.Difficult));
            Assert.Equal(7, EncounterSize.GetMaxGroupSize(EnemyRoster.Goblin, 10, DifficultyLevel.Unfair));
        }

        [Fact]
        public void TheTop_NeverPasses8()
        {
            Assert.Equal(EncounterSize.MaxEnemiesPerFight, EncounterSize.GetMaxGroupSize(EnemyRoster.Coyote, 40, DifficultyLevel.Unfair));
        }

        [Fact]
        public void AnEnemyThatComesAlone_StaysAlone()
        {
            Assert.Equal(1, EncounterSize.GetMaxGroupSize(EnemyRoster.Dragon, 40, DifficultyLevel.Unfair));
            var rng = new RNGManager(seed: 1);
            Assert.Single(EncounterSize.BuildGroup(new Dragon(35), 40, DifficultyLevel.Unfair, rng));
        }

        [Fact]
        public void BuildGroup_IsTheTouchedEnemysKind_WithinItsRange()
        {
            var rng = new RNGManager(seed: 7);
            for (int i = 0; i < 50; i++)
            {
                var touched = new Coyote(5);
                var group = EncounterSize.BuildGroup(touched, 5, DifficultyLevel.Normal, rng);

                Assert.Same(touched, group[0]);
                Assert.InRange(group.Count, 2, 5);
                Assert.All(group, enemy => Assert.IsType<Coyote>(enemy));
                Assert.All(group, enemy => Assert.Equal(5, enemy.Level));
            }
        }

        [Fact]
        public void ANightEnemysGroup_IsNightToo()
        {
            var touched = new Spider(6);
            DayNightCycle.MakeNightEnemy(touched);

            var group = EncounterSize.BuildGroup(touched, 6, DifficultyLevel.Normal, new RNGManager(seed: 3));

            Assert.True(group.Count >= 2);
            Assert.All(group, enemy => Assert.True(enemy.IsNightEnemy));
        }

        [Fact]
        public void ADragling_FightsAlone()
        {
            Assert.Single(EncounterSize.BuildGroup(new Dragling(21), 20, DifficultyLevel.Normal, new RNGManager(seed: 2)));
        }
    }
}
