#nullable enable
using System.Globalization;
using ArenaDecision.Core.Game;

namespace ArenaDecision.Storage
{
    public static class PointsSettings
    {
        // Missing, non-integer or out-of-range (0-1000) values fall back to the default of that key only.
        private static int Read(SqliteSettings s, string key, int fallback) =>
            int.TryParse(s.Get(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) && v >= 0 && v <= 1000 ? v : fallback;

        public static RulesConfig Load(SqliteSettings s)
        {
            var c = RulesConfig.Default;
            c.RoundAlivePoints = Read(s, "points.roundAlive", c.RoundAlivePoints);
            c.CrystalPoints = Read(s, "points.crystal", c.CrystalPoints);
            c.PointsPerDamage = Read(s, "points.damage", c.PointsPerDamage);
            c.KillPoints = Read(s, "points.kill", c.KillPoints);
            c.LastStandingPoints = Read(s, "points.lastStanding", c.LastStandingPoints);
            return c;
        }

        public static void Save(SqliteSettings s, RulesConfig c)
        {
            foreach (var v in new[] { c.RoundAlivePoints, c.CrystalPoints, c.PointsPerDamage, c.KillPoints, c.LastStandingPoints })
                if (v < 0 || v > 1000) throw new System.ArgumentOutOfRangeException(nameof(c), v, "points must be 0-1000");
            s.Set("points.roundAlive", c.RoundAlivePoints.ToString(CultureInfo.InvariantCulture));
            s.Set("points.crystal", c.CrystalPoints.ToString(CultureInfo.InvariantCulture));
            s.Set("points.damage", c.PointsPerDamage.ToString(CultureInfo.InvariantCulture));
            s.Set("points.kill", c.KillPoints.ToString(CultureInfo.InvariantCulture));
            s.Set("points.lastStanding", c.LastStandingPoints.ToString(CultureInfo.InvariantCulture));
        }
    }
}
