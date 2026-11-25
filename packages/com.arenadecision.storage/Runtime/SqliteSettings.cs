#nullable enable
using System;
using System.IO;
using SQLite;

namespace ArenaDecision.Storage
{
    public sealed class SqliteSettings : IDisposable
    {
        private readonly SQLiteConnection _db;

        public SqliteSettings(string dbPath)
        {
            var dir = Path.GetDirectoryName(Path.GetFullPath(dbPath));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            _db = new SQLiteConnection(dbPath, SQLiteOpenFlags.ReadWrite | SQLiteOpenFlags.Create | SQLiteOpenFlags.FullMutex);
            try { _db.CreateTable<SettingRow>(); } catch { _db.Dispose(); throw; }
        }

        public string? Get(string key) => _db.Find<SettingRow>(key)?.Value;

        public void Set(string key, string value) => _db.InsertOrReplace(new SettingRow { Key = key, Value = value });

        public void Dispose() => _db.Dispose();
    }
}
