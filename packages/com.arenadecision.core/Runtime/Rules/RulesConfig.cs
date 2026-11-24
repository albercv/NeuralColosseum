#nullable enable
namespace ArenaDecision.Core.Rules
{
    public sealed class RulesConfig
    {
        public int MaxHp { get; set; } = 100;
        public int ActionPoints { get; set; } = 10;
        public int StartPotions { get; set; } = 1;
        public int MoveCost { get; set; } = 1;
        public int StrikeCost { get; set; } = 2;
        public int StrikeDamage { get; set; } = 12;
        public int HeavyStrikeCost { get; set; } = 4;
        public int HeavyStrikeDamage { get; set; } = 22;
        public int ArrowCost { get; set; } = 3;
        public int ArrowDamage { get; set; } = 9;
        public int ArrowMinRange { get; set; } = 2;
        public int ArrowMaxRange { get; set; } = 5;
        public int FireballCost { get; set; } = 5;
        public int FireballDamage { get; set; } = 14;
        public int FireballMaxRange { get; set; } = 3;
        /// <summary>Cast in round R, ready again in R + this.</summary>
        public int FireballCooldownRounds { get; set; } = 3;
        public int BurnDamage { get; set; } = 5;
        public int BurnTurns { get; set; } = 2;
        public int ShoveCost { get; set; } = 2;
        public int ShoveDamage { get; set; } = 4;
        public int ShoveDistance { get; set; } = 2;
        public int DefendCost { get; set; } = 3;
        public int HealCost { get; set; } = 3;
        public int HealAmount { get; set; } = 25;
        public int PointsPerDamage { get; set; } = 1;
        public int KillPoints { get; set; } = 100;
        public int LastStandingPoints { get; set; } = 50;
        public int MaxRounds { get; set; } = 15;

        public static RulesConfig Default => new RulesConfig();
    }
}
