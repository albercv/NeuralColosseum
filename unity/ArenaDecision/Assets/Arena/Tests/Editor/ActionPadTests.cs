using System.Linq;
using ArenaDecision.Core;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Grid;
using ArenaDecision.Core.Prompt;
using ArenaDecision.Live;
using NUnit.Framework;

namespace ArenaDecision.EditorTests
{
    public class ActionPadTests
    {
        private static ArenaMap Open(int n) => ArenaMap.FromAscii(Enumerable.Repeat(new string('.', n), n).ToArray());

        private static ActionQuestionPlan Plan(MatchState s, ulong seed) =>
            QuestionBuilder.ForActions(s, Rules.LegalActions(s, 0, RulesConfig.Default), RulesConfig.Default, new SeededRng(seed));

        private static char LetterOf(DecisionQuestion q, ActionKind k, Direction? d = null, int? target = null) =>
            q.Options.First(o => o.Action != null && o.Action.Kind == k && (d == null || o.Action.Dir == d) && (target == null || o.Action.TargetId == target)).Letter;

        /// <summary>15 fighters around e5 with e6 and e4 free: two legal moves and well over 26 actions.</summary>
        internal static readonly string[] FreeNorthSouth = { "e5", "d5", "f5", "e7", "e3", "c5", "g5", "d6", "f6", "d4", "f4", "c6", "g6", "c4", "g4" };

        [Test]
        public void Moves_MapToTheirSlotsWhateverTheShuffledLetters()
        {
            for (ulong seed = 1; seed <= 8; seed++)
            {
                var s = MatchState.ForTest(Open(5), ("A", "c3"), ("B", "c5"));
                var q = Plan(s, seed).First;
                var pad = ActionPad.From(q);
                Assert.AreEqual(LetterOf(q, ActionKind.Move, Direction.North), pad.Direct(PadSlot.Up));
                Assert.AreEqual(LetterOf(q, ActionKind.Move, Direction.South), pad.Direct(PadSlot.Down));
                Assert.AreEqual(LetterOf(q, ActionKind.Move, Direction.West), pad.Direct(PadSlot.Left));
                Assert.AreEqual(LetterOf(q, ActionKind.Move, Direction.East), pad.Direct(PadSlot.Right));
            }
        }

        [Test]
        public void Detect_HasItsOwnSlot_KeyV_AndIsEnabledOnlyWhenOffered()
        {
            Assert.AreEqual("V", ActionPad.KeyLabel(PadSlot.Detect));
            Assert.AreEqual(1, ActionPad.Keys.Count(k => k.Key == UnityEngine.KeyCode.V));
            var s = MatchState.ForTest(Open(5), ("A", "c3"), ("B", "e5"));
            var q = Plan(s, 4).First;
            var pad = ActionPad.From(q);
            Assert.IsTrue(pad.IsEnabled(PadSlot.Detect));
            Assert.AreEqual(LetterOf(q, ActionKind.Detect), pad.Direct(PadSlot.Detect));
            Assert.AreEqual(LetterOf(q, ActionKind.EndTurn), pad.Direct(PadSlot.EndTurn)); // no longer shares «Terminar turno»
            s.Fighters[0].Ap = 2; // below DetectCost (3): not offered
            var poor = ActionPad.From(Plan(s, 4).First);
            Assert.IsFalse(poor.IsEnabled(PadSlot.Detect));
            Assert.IsTrue(poor.IsEnabled(PadSlot.EndTurn));
        }

        [Test]
        public void IllegalMove_SlotIsDisabled()
        {
            var s = MatchState.ForTest(Open(5), ("A", "a1"), ("B", "c3")); // corner: no south, no west
            var pad = ActionPad.From(Plan(s, 1).First);
            Assert.IsTrue(pad.IsEnabled(PadSlot.Up));
            Assert.IsTrue(pad.IsEnabled(PadSlot.Right));
            Assert.IsFalse(pad.IsEnabled(PadSlot.Down));
            Assert.IsFalse(pad.IsEnabled(PadSlot.Left));
            Assert.IsNull(pad.Direct(PadSlot.Down));
            Assert.IsEmpty(pad.Targets(PadSlot.Down));
        }

        [Test]
        public void SingleTarget_IsDirect_SeveralTargets_AreListed()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c3"), ("B", "c4"), ("C", "e3"), ("D", "a3"));
            var q = Plan(s, 2).First;
            var pad = ActionPad.From(q);
            Assert.AreEqual(LetterOf(q, ActionKind.Strike, null, 1), pad.Direct(PadSlot.Strike)); // only B is adjacent
            Assert.IsEmpty(pad.Targets(PadSlot.Strike));
            Assert.IsNull(pad.Direct(PadSlot.Arrow));
            var t = pad.Targets(PadSlot.Arrow);
            CollectionAssert.AreEquivalent(Rules.LegalActions(s, 0, RulesConfig.Default).Where(a => a.Kind == ActionKind.Arrow).Select(a => a.TargetId.Value).ToArray(), t.Select(x => x.TargetId).ToArray());
            foreach (var x in t) Assert.AreEqual(LetterOf(q, ActionKind.Arrow, null, x.TargetId), x.Letter);
        }

        [Test]
        public void EndTurn_IsAlwaysEnabled_AndUnavailableKindsAreDisabled()
        {
            var s = MatchState.ForTest(Open(5), ("A", "a1"), ("B", "e5"));
            var q = Plan(s, 3).First;
            var pad = ActionPad.From(q);
            Assert.IsTrue(pad.IsEnabled(PadSlot.EndTurn));
            Assert.AreEqual(LetterOf(q, ActionKind.EndTurn), pad.Direct(PadSlot.EndTurn));
            Assert.IsFalse(pad.IsEnabled(PadSlot.Strike));
        }

        [Test]
        public void TwoStepFirstQuestion_KindLevelOptionsAreDirect()
        {
            string[] cells = { "e5", "e6", "e4", "d5", "f5", "e7", "e3", "c5", "g5", "d6", "f6", "d4" };
            var s = MatchState.ForTest(Open(9), cells.Select((c, i) => ("P" + i, c)).ToArray());
            var plan = Plan(s, 3);
            Assert.IsTrue(plan.IsTwoStep);
            var pad = ActionPad.From(plan.First);
            var strike = plan.First.Options.First(o => o.Kind == ActionKind.Strike);
            Assert.IsNull(strike.Action);
            Assert.AreEqual(strike.Letter, pad.Direct(PadSlot.Strike));
            Assert.IsFalse(pad.IsEnabled(PadSlot.Up), "all four neighbours are occupied: no moves");
            var second = ActionPad.From(plan.Second(ActionKind.Strike, new SeededRng(5)));
            Assert.AreEqual(4, second.Targets(PadSlot.Strike).Count);
            Assert.IsNull(second.Direct(PadSlot.Strike));
        }

        [Test]
        public void TwoStepFirstQuestion_MoveKindLevel_EnablesOnlyTheLegalDirections()
        {
            var s = MatchState.ForTest(Open(9), FreeNorthSouth.Select((c, i) => ("P" + i, c)).ToArray());
            var plan = Plan(s, 3);
            Assert.IsTrue(plan.IsTwoStep);
            var kind = plan.First.Options.First(o => o.Kind == ActionKind.Move && o.Action == null);
            var legalDirs = Rules.LegalActions(s, 0, RulesConfig.Default).Where(a => a.Kind == ActionKind.Move).Select(a => a.Dir.Value).ToArray();
            CollectionAssert.AreEquivalent(new[] { Direction.North, Direction.South }, legalDirs);
            var pad = ActionPad.From(plan.First, legalDirs);
            Assert.IsTrue(pad.IsEnabled(PadSlot.Up));
            Assert.AreEqual(kind.Letter, pad.Direct(PadSlot.Up));
            Assert.IsTrue(pad.IsEnabled(PadSlot.Down));
            Assert.IsFalse(pad.IsEnabled(PadSlot.Left));
            Assert.IsFalse(pad.IsEnabled(PadSlot.Right));
            var second = ActionPad.From(plan.Second(ActionKind.Move, new SeededRng(5)));
            Assert.IsTrue(second.IsEnabled(PadSlot.Up) && second.IsEnabled(PadSlot.Down));
            Assert.IsFalse(second.IsEnabled(PadSlot.Left));
        }

        private static DecisionQuestion SecondQuestion(ActionKind kind, string cells0 = null)
        {
            string[] cells = cells0 == null ? FreeNorthSouth : cells0.Split(',');
            var s = MatchState.ForTest(Open(9), cells.Select((c, i) => ("P" + i, c)).ToArray());
            return Plan(s, 3).Second(kind, new SeededRng(5));
        }

        [Test]
        public void FollowUp_MoveKind_SubmitsTheMoveInThePressedDirection()
        {
            var q = SecondQuestion(ActionKind.Move);
            var f = ActionPad.FollowUp(PadSlot.Up, q);
            Assert.AreEqual(LetterOf(q, ActionKind.Move, Direction.North), f.Submit);
            Assert.IsNull(f.Open);
            Assert.IsNull(ActionPad.FollowUp(PadSlot.Left, q).Submit, "a direction without a move shows the pad");
        }

        [Test]
        public void FollowUp_AttackKind_OpensItsTargetRow()
        {
            var q = SecondQuestion(ActionKind.Arrow);
            var f = ActionPad.FollowUp(PadSlot.Arrow, q);
            Assert.AreEqual(PadSlot.Arrow, f.Open);
            Assert.IsNull(f.Submit);
            Assert.IsNull(ActionPad.FollowUp(PadSlot.Strike, q).Open, "a slot the question does not have");
        }

        [Test]
        public void FollowUp_StalePendingOnAnActionQuestion_DoesNothing()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c3"), ("B", "c5"));
            var q = Plan(s, 1).First; // name "action"
            var f = ActionPad.FollowUp(PadSlot.Up, q);
            Assert.IsNull(f.Submit);
            Assert.IsNull(f.Open);
            Assert.IsNull(ActionPad.FollowUp(null, SecondQuestion(ActionKind.Move)).Submit);
        }

        [Test]
        public void KeyTable_MatchesTheControls()
        {
            var expected = new[]
            {
                (UnityEngine.KeyCode.UpArrow, PadSlot.Up), (UnityEngine.KeyCode.DownArrow, PadSlot.Down), (UnityEngine.KeyCode.LeftArrow, PadSlot.Left), (UnityEngine.KeyCode.RightArrow, PadSlot.Right),
                (UnityEngine.KeyCode.G, PadSlot.Strike), (UnityEngine.KeyCode.P, PadSlot.HeavyStrike), (UnityEngine.KeyCode.E, PadSlot.Shove), (UnityEngine.KeyCode.F, PadSlot.Arrow),
                (UnityEngine.KeyCode.B, PadSlot.Fireball), (UnityEngine.KeyCode.D, PadSlot.Defend), (UnityEngine.KeyCode.C, PadSlot.Heal), (UnityEngine.KeyCode.V, PadSlot.Detect), (UnityEngine.KeyCode.O, PadSlot.OpenChest), (UnityEngine.KeyCode.T, PadSlot.EndTurn),
            };
            CollectionAssert.AreEquivalent(expected, ActionPad.Keys.Select(k => (k.Key, k.Value)).ToArray());
            Assert.AreEqual("G", ActionPad.KeyLabel(PadSlot.Strike));
            Assert.AreEqual("T", ActionPad.KeyLabel(PadSlot.EndTurn));
        }
    }
}
