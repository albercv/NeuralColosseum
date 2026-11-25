using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Grid;
using ArenaDecision.Core.Prompt;

namespace ArenaDecision.Live
{
    public enum PadSlot { Up, Down, Left, Right, Strike, HeavyStrike, Shove, Arrow, Fireball, Defend, Heal, Detect, OpenChest, EndTurn }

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
                case ActionKind.Detect: return PadSlot.Detect;
                case ActionKind.OpenChest: return PadSlot.OpenChest;
                default: return PadSlot.EndTurn;
            }
        }

        /// <summary>One table for the buttons' key labels and the input: arrows = move; G golpe, P golpe pesado, E empujón, F flecha, B bola de fuego, D defenderse, C curarse, V detectar, O abrir cofre, T terminar turno.</summary>
        public static readonly KeyValuePair<KeyCode, PadSlot>[] Keys =
        {
            new KeyValuePair<KeyCode, PadSlot>(KeyCode.UpArrow, PadSlot.Up), new KeyValuePair<KeyCode, PadSlot>(KeyCode.DownArrow, PadSlot.Down),
            new KeyValuePair<KeyCode, PadSlot>(KeyCode.LeftArrow, PadSlot.Left), new KeyValuePair<KeyCode, PadSlot>(KeyCode.RightArrow, PadSlot.Right),
            new KeyValuePair<KeyCode, PadSlot>(KeyCode.G, PadSlot.Strike), new KeyValuePair<KeyCode, PadSlot>(KeyCode.P, PadSlot.HeavyStrike),
            new KeyValuePair<KeyCode, PadSlot>(KeyCode.E, PadSlot.Shove), new KeyValuePair<KeyCode, PadSlot>(KeyCode.F, PadSlot.Arrow),
            new KeyValuePair<KeyCode, PadSlot>(KeyCode.B, PadSlot.Fireball), new KeyValuePair<KeyCode, PadSlot>(KeyCode.D, PadSlot.Defend),
            new KeyValuePair<KeyCode, PadSlot>(KeyCode.C, PadSlot.Heal), new KeyValuePair<KeyCode, PadSlot>(KeyCode.V, PadSlot.Detect), new KeyValuePair<KeyCode, PadSlot>(KeyCode.O, PadSlot.OpenChest), new KeyValuePair<KeyCode, PadSlot>(KeyCode.T, PadSlot.EndTurn),
        };

        /// <summary>Target keys 1-7 (top row and keypad).</summary>
        public static bool TargetKeyDown(int index) => Input.GetKeyDown(KeyCode.Alpha1 + index) || Input.GetKeyDown(KeyCode.Keypad1 + index);

        public static string KeyLabel(PadSlot s) => Keys.First(k => k.Value == s).Key.ToString();

        public sealed class Follow { public char? Submit; public PadSlot? Open; }

        /// <summary>What the second question of a two-step turn needs after `pending` (the slot that answered the kind-level option): a direction submits its move, an attack kind opens its target row; stale or unrelated: nothing.</summary>
        public static Follow FollowUp(PadSlot? pending, DecisionQuestion q)
        {
            var f = new Follow();
            if (!(pending is PadSlot s) || q.Name != "target") return f;
            var pad = From(q);
            if (IsMove(s)) f.Submit = pad.Direct(s);
            else if (pad.IsEnabled(s)) f.Open = s;
            return f;
        }

        /// <summary>`moveDirs`: the directions with a legal move; a kind-level «Moverse…» enables only those slots (null = all four).</summary>
        public static ActionPad From(DecisionQuestion q, IEnumerable<Direction> moveDirs = null)
        {
            var p = new ActionPad();
            foreach (var o in q.Options)
            {
                var kind = o.Kind ?? o.Action?.Kind;
                if (kind == null) continue;
                if (kind != ActionKind.Move) p.Add(KindSlot(kind.Value), o);
                else if (o.Action?.Dir is Direction d) p.Add(DirSlot(d), o);
                else foreach (var d2 in moveDirs ?? new[] { Direction.North, Direction.South, Direction.West, Direction.East }) p.Add(DirSlot(d2), o); // «Moverse…»: the direction comes with the next question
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
