#nullable enable
using System;
using System.Collections.Generic;
using ArenaDecision.Core.Brains;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Prompt;

namespace ArenaDecision.Core.Running
{
    public class InMemoryMatchStore : IMatchStore
    {
        public sealed class BatchRow { public long Id; public string Label = ""; }
        public sealed class MatchRow
        {
            public long Id; public long BatchId; public ulong Seed; public string RulesVersion = "";
            public IReadOnlyList<string> SeatNames = new string[0]; public string PointsText = "";
        }
        public sealed class TurnRow
        {
            public long Id; public long MatchId; public int Round; public int FighterId;
            public TimeSpan Load; public TimeSpan Think; public bool Failed; public string? Error;
        }
        public sealed class DecisionRow
        {
            public long TurnId; public int Step; public DecisionQuestion Question = null!;
            public BrainChoice? Choice; public TimeSpan Think; public string? Error;
        }
        public sealed class EventRow { public long MatchId; public GameEvent Event = null!; }
        public sealed class ResultRow { public long MatchId; public MatchResult Result = null!; }

        private long _next;
        public List<BatchRow> Batches { get; } = new List<BatchRow>();
        public List<MatchRow> Matches { get; } = new List<MatchRow>();
        public List<TurnRow> Turns { get; } = new List<TurnRow>();
        public List<DecisionRow> Decisions { get; } = new List<DecisionRow>();
        public List<EventRow> Events { get; } = new List<EventRow>();
        public List<ResultRow> Results { get; } = new List<ResultRow>();

        public long BeginBatch(string label) { var r = new BatchRow { Id = ++_next, Label = label }; Batches.Add(r); return r.Id; }

        public long BeginMatch(long batchId, ulong seed, string rulesVersion, IReadOnlyList<string> seatNames, string pointsText)
        {
            var r = new MatchRow { Id = ++_next, BatchId = batchId, Seed = seed, RulesVersion = rulesVersion, SeatNames = seatNames, PointsText = pointsText };
            Matches.Add(r); return r.Id;
        }

        public long RecordTurn(long matchId, int round, int fighterId, TimeSpan load)
        {
            var r = new TurnRow { Id = ++_next, MatchId = matchId, Round = round, FighterId = fighterId, Load = load };
            Turns.Add(r); return r.Id;
        }

        public virtual void RecordDecision(long turnId, int step, DecisionQuestion q, BrainChoice? c, TimeSpan think, string? error) =>
            Decisions.Add(new DecisionRow { TurnId = turnId, Step = step, Question = q, Choice = c, Think = think, Error = error });

        public void FinishTurn(long turnId, TimeSpan think, bool failed, string? error)
        {
            var t = Turns.Find(x => x.Id == turnId)!;
            t.Think = think; t.Failed = failed; t.Error = error;
        }

        public void RecordEvents(long matchId, IReadOnlyList<GameEvent> events)
        {
            foreach (var e in events) Events.Add(new EventRow { MatchId = matchId, Event = e });
        }

        public void EndMatch(long matchId, MatchResult r) => Results.Add(new ResultRow { MatchId = matchId, Result = r });
    }
}
