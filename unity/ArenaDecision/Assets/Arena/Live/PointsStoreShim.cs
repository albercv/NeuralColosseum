// shim: replaced by Task C at merge (delete this file; SqliteSettings/PointsSettings then live in the storage package)
#nullable enable
using System;
using System.Globalization;
using ArenaDecision.Core.Game;
using SQLite;

namespace ArenaDecision.Storage
{
    [Table("settings")]
    public sealed class SettingRow
    {
        [PrimaryKey, Column("key")] public string Key { get; set; } = "";
        [Column("value")] public string Value { get; set; } = "";
    }

    public sealed class SqliteSettings : IDisposable
    {
        private readonly SQLiteConnection _db;
        public SqliteSettings(string dbPath)
        {
            _db = new SQLiteConnection(dbPath, SQLiteOpenFlags.ReadWrite | SQLiteOpenFlags.Create | SQLiteOpenFlags.FullMutex);
            _db.CreateTable<SettingRow>();
        }
        public string? Get(string key) => _db.Find<SettingRow>(key)?.Value;
        public void Set(string key, string value) => _db.InsertOrReplace(new SettingRow { Key = key, Value = value });
        public void Dispose() => _db.Dispose();
    }

    public static class PointsSettings
    {
        private static int Read(SqliteSettings s, string key, int def) =>
            int.TryParse(s.Get(key), NumberStyles.None, CultureInfo.InvariantCulture, out var v) && v <= 1000 ? v : def;

        public static RulesConfig Load(SqliteSettings s)
        {
            var d = RulesConfig.Default;
            d.RoundAlivePoints = Read(s, "points.roundAlive", d.RoundAlivePoints);
            d.CrystalPoints = Read(s, "points.crystal", d.CrystalPoints);
            d.PointsPerDamage = Read(s, "points.damage", d.PointsPerDamage);
            d.KillPoints = Read(s, "points.kill", d.KillPoints);
            d.LastStandingPoints = Read(s, "points.lastStanding", d.LastStandingPoints);
            return d;
        }

        public static void Save(SqliteSettings s, RulesConfig c)
        {
            s.Set("points.roundAlive", c.RoundAlivePoints.ToString(CultureInfo.InvariantCulture));
            s.Set("points.crystal", c.CrystalPoints.ToString(CultureInfo.InvariantCulture));
            s.Set("points.damage", c.PointsPerDamage.ToString(CultureInfo.InvariantCulture));
            s.Set("points.kill", c.KillPoints.ToString(CultureInfo.InvariantCulture));
            s.Set("points.lastStanding", c.LastStandingPoints.ToString(CultureInfo.InvariantCulture));
        }
    }
}
