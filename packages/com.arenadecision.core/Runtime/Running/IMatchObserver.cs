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
        /// <summary>Right before the brain preload (R16: HUD loading overlay).</summary>
        void OnTurnStarting(int fighterId);
        void OnTurnStarted(int fighterId, TimeSpan load);
        /// <summary>A strategy declaration is reported immediately before its paired action decision, with no additional think time.</summary>
        void OnDecision(int fighterId, DecisionQuestion q, BrainChoice c, TimeSpan think);
        /// <summary>Right after a turn is recorded as failed (preload or brain error).</summary>
        void OnTurnFailed(int fighterId, string error);
        void OnEvents(IReadOnlyList<GameEvent> events);
    }
}
