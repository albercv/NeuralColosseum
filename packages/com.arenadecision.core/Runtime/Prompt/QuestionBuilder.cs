#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using ArenaDecision.Core.Game;

namespace ArenaDecision.Core.Prompt
{
    public sealed class ActionQuestionPlan
    {
        private readonly MatchState _s;
        private readonly RulesConfig _c;
        private readonly IReadOnlyList<GameAction> _legal;

        public DecisionQuestion First { get; }
        public bool IsTwoStep { get; }

        internal ActionQuestionPlan(MatchState s, RulesConfig c, IReadOnlyList<GameAction> legal, DecisionQuestion first, bool twoStep)
        {
            _s = s; _c = c; _legal = legal; First = first; IsTwoStep = twoStep;
        }

        public DecisionQuestion Second(ActionKind kind, SeededRng shuffleRng)
        {
            var actions = _legal.Where(a => a.Kind == kind).ToList();
            if (actions.Count < 2) throw new InvalidOperationException("Kind " + kind + " has fewer than 2 legal actions");
            return QuestionBuilder.Make("target", "Pick which one.", actions, a => new DecisionOption(' ', a.Describe(_s, _c), a, a.Kind), shuffleRng);
        }
    }

    public static class QuestionBuilder
    {
        public const int MaxOptions = 26;
        /// <summary>Option texts are cut here (never reached by real games: the longest Move option with three hints is far shorter).</summary>
        public const int MaxOptionChars = 400;
        private const string ActionInstructions = "Pick the action that best helps you stay alive and finish with the most points among survivors.";

        public static ActionQuestionPlan ForActions(MatchState s, IReadOnlyList<GameAction> legal, RulesConfig c, SeededRng shuffleRng)
        {
            if (legal.Count < 2) throw new ArgumentException("Need at least 2 legal actions", nameof(legal));
            if (legal.Count <= MaxOptions)
                return new ActionQuestionPlan(s, c, legal, Make("action", ActionInstructions, legal,
                    a => new DecisionOption(' ', a.Describe(s, c), a, a.Kind), shuffleRng), false);

            var kinds = legal.Select(a => a.Kind).Distinct().ToList();
            var first = Make("action", ActionInstructions, kinds, k =>
            {
                var of = legal.Where(a => a.Kind == k).ToList();
                if (of.Count == 1) return new DecisionOption(' ', of[0].Describe(s, c), of[0], k);
                return new DecisionOption(' ', Label(k) + " - choose which next (" + of.Count + " options)", null, k);
            }, shuffleRng);
            return new ActionQuestionPlan(s, c, legal, first, true);
        }

        // Letters are assigned after shuffling.
        internal static DecisionQuestion Make<T>(string name, string instr, IEnumerable<T> items, Func<T, DecisionOption> make, SeededRng rng)
        {
            var list = items.ToList();
            rng.Shuffle(list);
            var opts = list.Select((x, i) =>
            {
                var o = make(x);
                return new DecisionOption((char)('A' + i), o.Text.Length > MaxOptionChars ? o.Text.Substring(0, MaxOptionChars - 3) + "..." : o.Text, o.Action, o.Kind);
            }).ToList();
            return new DecisionQuestion(name, instr, opts);
        }

        private static string Label(ActionKind k)
        {
            switch (k)
            {
                case ActionKind.Move: return "Move";
                case ActionKind.Strike: return "Strike an adjacent rival";
                case ActionKind.HeavyStrike: return "Heavy strike an adjacent rival (ignores defense)";
                case ActionKind.Shove: return "Shove an adjacent rival";
                case ActionKind.Arrow: return "Shoot an arrow";
                case ActionKind.Fireball: return "Cast a fireball";
                case ActionKind.Detect: return "Detect traps";
                case ActionKind.OpenChest: return "Open chest";
                default: return k.ToString();
            }
        }
    }
}
