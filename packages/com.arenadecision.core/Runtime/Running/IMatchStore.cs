#nullable enable
using System;
using System.Collections.Generic;
using ArenaDecision.Core.Brains;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Prompt;

namespace ArenaDecision.Core.Running
{
    public interface IMatchStore
    {
        long BeginBatch(string label);
        long BeginMatch(long batchId, ulong seed, string rulesVersion, IReadOnlyList<string> seatNames, string pointsText);
        long RecordTurn(long matchId, int round, int fighterId, TimeSpan load);
        void RecordDecision(long turnId, int step, DecisionQuestion q, BrainChoice? c, TimeSpan think, string? error);
        void FinishTurn(long turnId, TimeSpan think, bool failed, string? error);
        void RecordEvents(long matchId, IReadOnlyList<GameEvent> events);
        void EndMatch(long matchId, MatchResult r);
    }
}
