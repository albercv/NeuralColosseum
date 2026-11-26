#nullable enable
using System.Globalization;
using ArenaDecision.Core.Game;

namespace ArenaDecision.Storage
{
    public static class PointsSettings
    {
        private const string ModelsKnowPointsKey = "match.modelsKnowPoints";

        // Missing, non-integer or out-of-range (0-1000) values fall back to the default of that key only.
        private static int Read(SqliteSettings s, string key, int fallback) =>
            int.TryParse(s.Get(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) && v >= 0 && v <= 1000 ? v : fallback;

        public static RulesConfig Load(SqliteSettings s)
        {
            var c = RulesConfig.Default;
            c.SurviveEndPoints = Read(s, "points.surviveEnd", c.SurviveEndPoints); // an old points.roundAlive value is ignored
            c.CrystalPoints = Read(s, "points.crystal", c.CrystalPoints);
            c.PointsPerDamage = Read(s, "points.damage", c.PointsPerDamage);
            c.KillPoints = Read(s, "points.kill", c.KillPoints);
            c.LastStandingPoints = Read(s, "points.lastStanding", c.LastStandingPoints);
            c.ChestTreasurePoints = Read(s, "points.chestTreasure", c.ChestTreasurePoints);
            c.PactCostPerRound = Read(s, "points.pactPerRound", c.PactCostPerRound);
            c.AllianceCost = Read(s, "points.alliance", c.AllianceCost);
            c.AllianceFailPoints = Read(s, "points.allianceFail", c.AllianceFailPoints);
            c.ModelsKnowPoints = LoadModelsKnowPoints(s);
            return c;
        }

        public static void Save(SqliteSettings s, RulesConfig c)
        {
            foreach (var v in new[] { c.SurviveEndPoints, c.CrystalPoints, c.PointsPerDamage, c.KillPoints, c.LastStandingPoints, c.ChestTreasurePoints,
                c.PactCostPerRound, c.AllianceCost, c.AllianceFailPoints })
                if (v < 0 || v > 1000) throw new System.ArgumentOutOfRangeException(nameof(c), v, "points must be 0-1000");
            s.Set("points.surviveEnd", c.SurviveEndPoints.ToString(CultureInfo.InvariantCulture));
            s.Set("points.crystal", c.CrystalPoints.ToString(CultureInfo.InvariantCulture));
            s.Set("points.damage", c.PointsPerDamage.ToString(CultureInfo.InvariantCulture));
            s.Set("points.kill", c.KillPoints.ToString(CultureInfo.InvariantCulture));
            s.Set("points.lastStanding", c.LastStandingPoints.ToString(CultureInfo.InvariantCulture));
            s.Set("points.chestTreasure", c.ChestTreasurePoints.ToString(CultureInfo.InvariantCulture));
            s.Set("points.pactPerRound", c.PactCostPerRound.ToString(CultureInfo.InvariantCulture));
            s.Set("points.alliance", c.AllianceCost.ToString(CultureInfo.InvariantCulture));
            s.Set("points.allianceFail", c.AllianceFailPoints.ToString(CultureInfo.InvariantCulture));
        }

        public const int MinRounds = 5, MaxRoundsLimit = 50;

        /// <summary>match.maxRounds (5-50); missing or invalid falls back to RulesConfig.Default.MaxRounds.</summary>
        public static int LoadMaxRounds(SqliteSettings s) =>
            int.TryParse(s.Get("match.maxRounds"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) && v >= MinRounds && v <= MaxRoundsLimit
                ? v : RulesConfig.Default.MaxRounds;

        public static void SaveMaxRounds(SqliteSettings s, int rounds)
        {
            if (rounds < MinRounds || rounds > MaxRoundsLimit) throw new System.ArgumentOutOfRangeException(nameof(rounds), rounds, "rounds must be 5-50");
            s.Set("match.maxRounds", rounds.ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>Missing or invalid values leave scoring rules visible to models.</summary>
        public static bool LoadModelsKnowPoints(SqliteSettings s) => s.Get(ModelsKnowPointsKey) != "0";

        public static void SaveModelsKnowPoints(SqliteSettings s, bool modelsKnowPoints) =>
            s.Set(ModelsKnowPointsKey, modelsKnowPoints ? "1" : "0");
    }
}
