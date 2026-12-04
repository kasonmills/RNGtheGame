using Xunit;
using GameLogic.Items;
using GameLogic.Progression;
using GameLogic.Systems;

namespace GameLogic.Tests
{
    /// <summary>
    /// Unit tests for LevelingSystem - the one XP curve (rewritten 2026-12-04 with the curve; the
    /// old helpers it tested were deleted as unused).
    /// </summary>
    public class LevelingSystemTests
    {
        [Theory]
        [InlineData(1, 69)]
        [InlineData(2, 138)]
        [InlineData(10, 690)]
        [InlineData(39, 2691)]
        public void XPToNextLevel_Is69TimesTheLevel(int level, int expected)
        {
            Assert.Equal(expected, LevelingSystem.XPToNextLevel(level));
        }

        [Fact]
        public void XPToNextLevel_AtTheCap_IsZero()
        {
            Assert.Equal(0, LevelingSystem.XPToNextLevel(LevelCaps.MaxLevel));
        }

        [Fact]
        public void XPToNextLevel_BelowLevel1_CountsAsLevel1()
        {
            Assert.Equal(LevelingSystem.XPToNextLevel(1), LevelingSystem.XPToNextLevel(0));
        }

        [Fact]
        public void XPToNextLevel_GrowsEveryLevel()
        {
            for (int level = 1; level < LevelCaps.MaxLevel - 1; level++)
            {
                Assert.True(LevelingSystem.XPToNextLevel(level + 1) > LevelingSystem.XPToNextLevel(level));
            }
        }

        [Theory]
        [InlineData(DifficultyLevel.Normal, 0.8f)]
        [InlineData(DifficultyLevel.Hard, 1.0f)]
        [InlineData(DifficultyLevel.Difficult, 1.1f)]   // was 1.3 (lowered 2026-12-04)
        [InlineData(DifficultyLevel.Unfair, 1.15f)]     // was 1.6
        public void GetDifficultyMultiplier_ReturnsEachDifficultysXP(DifficultyLevel difficulty, float expected)
        {
            Assert.Equal(expected, LevelingSystem.GetDifficultyMultiplier(difficulty));
        }
    }
}
