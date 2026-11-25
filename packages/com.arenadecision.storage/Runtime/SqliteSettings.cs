#nullable enable
using System;
using SQLite;

namespace ArenaDecision.Storage
{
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
}
