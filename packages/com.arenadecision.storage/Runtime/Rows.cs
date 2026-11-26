#nullable enable
using SQLite;

namespace ArenaDecision.Storage
{
    [Table("batches")]
    public sealed class BatchRow
    {
        [PrimaryKey, AutoIncrement, Column("id")] public long Id { get; set; }
        [Column("label")] public string Label { get; set; } = "";
        [Column("created_at")] public string CreatedAt { get; set; } = "";
    }

    [Table("matches")]
    public sealed class MatchRow
    {
        [PrimaryKey, AutoIncrement, Column("id")] public long Id { get; set; }
        [Indexed, Column("batch_id")] public long BatchId { get; set; }
        [Column("seed")] public string Seed { get; set; } = "";
        [Column("rules_version")] public string RulesVersion { get; set; } = "";
        [Column("started_at")] public string StartedAt { get; set; } = "";
        [Column("ended_at")] public string? EndedAt { get; set; }
        [Column("event_hash")] public string? EventHash { get; set; }
        [Column("points_config")] public string? PointsConfig { get; set; }
    }

    [Table("settings")]
    public sealed class SettingRow
    {
        [PrimaryKey, Column("key")] public string Key { get; set; } = "";
        [Column("value")] public string Value { get; set; } = "";
    }

    [Table("seats")]
    public sealed class SeatRow
    {
        [PrimaryKey, AutoIncrement, Column("id")] public long Id { get; set; }
        [Indexed, Column("match_id")] public long MatchId { get; set; }
        [Column("seat")] public int Seat { get; set; }
        [Column("name")] public string Name { get; set; } = "";
    }

    [Table("turns")]
    public sealed class TurnRow
    {
        [PrimaryKey, AutoIncrement, Column("id")] public long Id { get; set; }
        [Indexed, Column("match_id")] public long MatchId { get; set; }
        [Column("round")] public int Round { get; set; }
        [Column("fighter_id")] public int FighterId { get; set; }
        [Column("load_ms")] public double LoadMs { get; set; }
        [Column("think_ms")] public double ThinkMs { get; set; }
        [Column("failed")] public bool Failed { get; set; }
        [Column("error")] public string? Error { get; set; }
    }

    [Table("decisions")]
    public sealed class DecisionRow
    {
        [PrimaryKey, AutoIncrement, Column("id")] public long Id { get; set; }
        [Indexed, Column("turn_id")] public long TurnId { get; set; }
        [Column("step")] public int Step { get; set; }
        [Column("question_name")] public string QuestionName { get; set; } = "";
        [Column("options")] public string Options { get; set; } = "";
        [Column("letter")] public string Letter { get; set; } = "";
        [Column("option_text")] public string? OptionText { get; set; }
        [Column("probabilities")] public string Probabilities { get; set; } = "";
        [Column("confidence")] public double Confidence { get; set; }
        [Column("think_ms")] public double ThinkMs { get; set; }
        [Column("error")] public string? Error { get; set; }
    }

    [Table("events")]
    public sealed class EventRow
    {
        [PrimaryKey, AutoIncrement, Column("id")] public long Id { get; set; }
        [Indexed, Column("match_id")] public long MatchId { get; set; }
        [Column("seq")] public int Seq { get; set; }
        [Column("round")] public int Round { get; set; }
        [Column("kind")] public string Kind { get; set; } = "";
        [Column("data")] public string Data { get; set; } = "";
    }

    [Table("results")]
    public sealed class ResultRow
    {
        [PrimaryKey, AutoIncrement, Column("id")] public long Id { get; set; }
        [Indexed, Column("match_id")] public long MatchId { get; set; }
        [Column("seat")] public int Seat { get; set; }
        [Column("name")] public string Name { get; set; } = "";
        [Column("points")] public int Points { get; set; }
        [Column("rank")] public int Rank { get; set; }
        [Column("alive")] public bool Alive { get; set; }
        [Column("decisions")] public int Decisions { get; set; }
        [Column("failures")] public int Failures { get; set; }
        [Column("mean_think_ms")] public double MeanThinkMs { get; set; }
        [Column("mean_chosen_prob")] public double MeanChosenProb { get; set; }
    }

    public sealed class DiplomacyCountRow
    {
        public string Name { get; set; } = "";
        public string Kind { get; set; } = "";
        public int Count { get; set; }
    }

    public sealed class StrategyCountRow
    {
        public string Name { get; set; } = "";
        public string Letter { get; set; } = "";
        public int Count { get; set; }
    }
}
