#nullable enable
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
        public RulesConfig Rules { get; }

        public DecisionRequest(MatchState state, int fighterId, string ficha, DecisionQuestion question, RulesConfig rules)
        {
            State = state; FighterId = fighterId; Ficha = ficha; Question = question; Rules = rules;
        }
    }
}
