#nullable enable
namespace ArenaDecision.Core.Game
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
        public int PactCostPerRound { get; set; } = 25;
        public int AllianceCost { get; set; } = 50;
        public int AllianceFailPoints { get; set; } = 100;
        public int WrathTurns { get; set; } = 3;
        public int KillPoints { get; set; } = 50;
        public int LastStandingPoints { get; set; } = 50;
        /// <summary>Paid once, at the end of the match, to every fighter still alive (before LastStanding).</summary>
        public int SurviveEndPoints { get; set; } = 50;
        public int ChestTreasurePoints { get; set; } = 150;
        public int OpenChestCost { get; set; } = 2;
        /// <summary>The key spawns at least this many walking steps from the chest.</summary>
        public int ChestKeyMinSteps { get; set; } = 6;
        public int CrystalPoints { get; set; } = 50;
        public int DetectCost { get; set; } = 3;
        public int DetectRange { get; set; } = 2;
        public int HintRange { get; set; } = 3;
        public int SpikesDamage { get; set; } = 15;
        public int PoisonDamage { get; set; } = 5;
        public int PoisonRounds { get; set; } = 3;
        public int ExhaustedAp { get; set; } = 5;
        public int ExhaustedTurns { get; set; } = 2;
        public int EnergyBonusAp { get; set; } = 3;
        public int MaxPotions { get; set; } = 2;
        public int PrizeEveryRounds { get; set; } = 3;
        public int MaxRounds { get; set; } = 15;
        public bool ModelsKnowPoints { get; set; } = true;

        /// <summary>Per-match points text stored with the match.</summary>
        public string PointsText() =>
            "surviveEnd=" + SurviveEndPoints + ";crystal=" + CrystalPoints + ";damage=" + PointsPerDamage
            + ";kill=" + KillPoints + ";lastStanding=" + LastStandingPoints
            + ";chestTreasure=" + ChestTreasurePoints + ";pactPerRound=" + PactCostPerRound + ";alliance=" + AllianceCost + ";allianceFail=" + AllianceFailPoints + ";rounds=" + MaxRounds
            + ";modelsKnowPoints=" + (ModelsKnowPoints ? "1" : "0");

        public static RulesConfig Default => new RulesConfig();
    }
}
