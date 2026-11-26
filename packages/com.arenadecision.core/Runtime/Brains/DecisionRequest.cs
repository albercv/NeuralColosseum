#nullable enable
using System;
using System.Collections.Generic;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Prompt;

namespace ArenaDecision.Core.Brains
{
    public sealed class DecisionRequest
    {
        public MatchState State { get; }
        public int FighterId { get; }
        public string Ficha { get; }
        public DecisionQuestion Question { get; }
        public DecisionQuestion? StrategyQuestion { get; }
        public IReadOnlyList<DecisionQuestion> DiplomacyQuestions { get; }
        public RulesConfig Rules { get; }

        public DecisionRequest(MatchState state, int fighterId, string ficha, DecisionQuestion question, RulesConfig rules,
            DecisionQuestion? strategyQuestion = null, IReadOnlyList<DecisionQuestion>? diplomacyQuestions = null)
        {
            State = state; FighterId = fighterId; Ficha = ficha; Question = question; Rules = rules;
            StrategyQuestion = strategyQuestion;
            DiplomacyQuestions = diplomacyQuestions ?? Array.Empty<DecisionQuestion>();
        }
    }
}
