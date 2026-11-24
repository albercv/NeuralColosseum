#nullable enable
using System;
using System.Collections.Generic;
using ArenaDecision.Core.Brains;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Prompt;

namespace ArenaDecision.Core.Running
{
    public interface IMatchObserver
    {
        void OnTurnStarted(int fighterId, TimeSpan load);
        void OnDecision(int fighterId, DecisionQuestion q, BrainChoice c, TimeSpan think);
        void OnEvents(IReadOnlyList<GameEvent> events);
    }
}
