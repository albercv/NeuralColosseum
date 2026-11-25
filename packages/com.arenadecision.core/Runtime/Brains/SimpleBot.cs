#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Prompt;

namespace ArenaDecision.Core.Brains
{
    public sealed class SimpleBot : IBrain
    {
        public string Name => "SIMPLE";

        public Task<TimeSpan> PrepareAsync(CancellationToken ct) => Task.FromResult(TimeSpan.Zero);

        public Task<BrainChoice> ChooseAsync(DecisionRequest r, CancellationToken ct)
        {
            var intended = Intend(r);
            var opts = r.Question.Options;
            var pick = opts.FirstOrDefault(o => o.Action != null && o.Action.SameAs(intended))
                ?? opts.FirstOrDefault(o => o.Kind == intended.Kind)
                ?? opts.FirstOrDefault(o => o.Action != null && o.Action.Kind == ActionKind.EndTurn)
                ?? opts[0];
            var probs = opts.ToDictionary(o => o.Letter, o => o.Letter == pick.Letter ? 1.0 : 0.0);
            return Task.FromResult(new BrainChoice(pick.Letter, probs, 1.0,
                r.StrategyQuestion == null ? null : StrategyPlan.FixedChoice(FighterStrategy.Extermination)));
        }

        private static GameAction Intend(DecisionRequest r)
        {
            var s = r.State;
            var me = s.Fighters[r.FighterId];
            var legal = Rules.LegalActions(s, r.FighterId, r.Rules);
            var rivals = s.Alive.Where(f => f.Id != me.Id).OrderBy(f => f.Hp).ThenBy(f => f.Id).ToList();

            var adjacent = rivals.FirstOrDefault(f => f.Pos.Manhattan(me.Pos) == 1);
            if (adjacent != null)
            {
                var hit = legal.FirstOrDefault(a => a.Kind == ActionKind.HeavyStrike && a.TargetId == adjacent.Id)
                    ?? legal.FirstOrDefault(a => a.Kind == ActionKind.Strike && a.TargetId == adjacent.Id);
                if (hit != null) return hit;
            }
            if (rivals.Count > 0)
            {
                var goal = rivals[0].Pos;
                int d0 = me.Pos.Manhattan(goal);
                var move = legal.FirstOrDefault(a => a.Kind == ActionKind.Move && me.Pos.Step(a.Dir!.Value).Manhattan(goal) < d0);
                if (move != null) return move;
            }
            return legal.FirstOrDefault(a => a.Kind == ActionKind.EndTurn)
                ?? new GameAction(ActionKind.EndTurn, me.Id, null, null, 0);
        }
    }
}
