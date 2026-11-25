using System.Collections.Generic;
using System.Linq;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Grid;
using ArenaDecision.Core.Prompt;

namespace ArenaDecision.Live
{
    public enum PadSlot { Up, Down, Left, Right, Strike, HeavyStrike, Shove, Arrow, Fireball, Defend, Heal, EndTurn }

    /// <summary>An option behind a pad slot that needs a target pick (Dir: Shove only, so «Empujón» can tell directions apart).</summary>
    public sealed class PadTarget { public char Letter; public int TargetId; public Direction? Dir; }

    /// <summary>Fixed-position view of a question for the human: every slot keeps its place whatever letters the (shuffled) question gave its options.</summary>
    public sealed class ActionPad
    {
        private readonly Dictionary<PadSlot, List<DecisionOption>> _by = new Dictionary<PadSlot, List<DecisionOption>>();

        public static PadSlot DirSlot(Direction d) => d == Direction.North ? PadSlot.Up : d == Direction.South ? PadSlot.Down : d == Direction.West ? PadSlot.Left : PadSlot.Right;
        public static Direction SlotDir(PadSlot s) => s == PadSlot.Up ? Direction.North : s == PadSlot.Down ? Direction.South : s == PadSlot.Left ? Direction.West : Direction.East;
        public static bool IsMove(PadSlot s) => s <= PadSlot.Right;

        private static PadSlot KindSlot(ActionKind k)
        {
            switch (k)
            {
                case ActionKind.Strike: return PadSlot.Strike;
                case ActionKind.HeavyStrike: return PadSlot.HeavyStrike;
                case ActionKind.Shove: return PadSlot.Shove;
                case ActionKind.Arrow: return PadSlot.Arrow;
                case ActionKind.Fireball: return PadSlot.Fireball;
                case ActionKind.Defend: return PadSlot.Defend;
                case ActionKind.Heal: return PadSlot.Heal;
                default: return PadSlot.EndTurn;
            }
        }

        public static ActionPad From(DecisionQuestion q)
        {
            var p = new ActionPad();
            foreach (var o in q.Options)
            {
                var kind = o.Kind ?? o.Action?.Kind;
                if (kind == null) continue;
                if (kind != ActionKind.Move) p.Add(KindSlot(kind.Value), o);
                else if (o.Action?.Dir is Direction d) p.Add(DirSlot(d), o);
                else foreach (var s in new[] { PadSlot.Up, PadSlot.Down, PadSlot.Left, PadSlot.Right }) p.Add(s, o); // «Moverse…»: the direction comes with the next question
            }
            return p;
        }

        private void Add(PadSlot s, DecisionOption o)
        {
            if (!_by.TryGetValue(s, out var l)) _by[s] = l = new List<DecisionOption>();
            l.Add(o);
        }

        public bool IsEnabled(PadSlot s) => _by.ContainsKey(s);

        /// <summary>The letter to submit when the slot maps to exactly one option (or to a kind-level one that opens the second question); null otherwise.</summary>
        public char? Direct(PadSlot s)
        {
            if (!_by.TryGetValue(s, out var l)) return null;
            var kindLevel = l.FirstOrDefault(o => o.Action == null);
            if (kindLevel != null) return kindLevel.Letter;
            return l.Count == 1 ? l[0].Letter : (char?)null;
        }

        /// <summary>The options to choose a target from when the slot has several; empty when Direct answers it.</summary>
        public IReadOnlyList<PadTarget> Targets(PadSlot s) =>
            !IsEnabled(s) || Direct(s) != null ? new List<PadTarget>()
            : _by[s].Select(o => new PadTarget { Letter = o.Letter, TargetId = o.Action.TargetId ?? -1, Dir = o.Action.Dir }).ToList();
    }
}
