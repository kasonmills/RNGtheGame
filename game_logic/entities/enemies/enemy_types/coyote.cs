namespace GameLogic.Entities.Enemies.EnemyTypes
{
    /// <summary>
    /// Coyote - fast pack hunters (groups of 2-5) that go after the most wounded. 15% of their
    /// bites cause Bleeding. May try to flee below 20% health. Mostly at night.
    /// Numbers in EnemyRoster.Coyote (enemy_roster.md, 2026-11-24; wolves renamed to coyotes 2026-12-01).
    /// </summary>
    public class Coyote : StandardEnemy
    {
        public Coyote(int level) : base(EnemyRoster.Coyote, level)
        {
        }
    }
}
