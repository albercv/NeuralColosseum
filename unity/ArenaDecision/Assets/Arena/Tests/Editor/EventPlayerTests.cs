using System.Collections.Concurrent;
using ArenaDecision.Live;
using NUnit.Framework;

namespace ArenaDecision.EditorTests
{
    public class EventPlayerTests
    {
        [Test]
        public void TryDequeueCurrent_DropsItemsOfOldGenerations()
        {
            var q = new ConcurrentQueue<LiveItem>();
            q.Enqueue(new LiveItem { Gen = 1, Text = "old" });
            q.Enqueue(new LiveItem { Gen = 2, Text = "old2" });
            q.Enqueue(new LiveItem { Gen = 3, Text = "now" });
            q.Enqueue(new LiveItem { Gen = 3, Text = "now2" });
            q.Enqueue(new LiveItem { Gen = 2, Text = "late" });
            Assert.IsTrue(EventPlayer.TryDequeueCurrent(q, 3, out var it));
            Assert.AreEqual("now", it.Text);
            Assert.IsTrue(EventPlayer.TryDequeueCurrent(q, 3, out it));
            Assert.AreEqual("now2", it.Text);
            Assert.IsFalse(EventPlayer.TryDequeueCurrent(q, 3, out it)); // the late item of the old match is dropped, not returned
            Assert.IsNull(it);
            Assert.IsTrue(q.IsEmpty);
        }

        [Test]
        public void BoardLabels_FollowCoordName()
        {
            for (int x = 0; x < 20; x++)
            for (int y = 0; y < 20; y++)
                Assert.AreEqual(new ArenaDecision.Core.Grid.Coord(x, y), ArenaDecision.Core.Grid.Coord.Parse(ArenaView.ColumnLabel(x) + ArenaView.RowLabel(y)));
        }

        [TestCase(1, "1º")]
        [TestCase(2, "2º")]
        [TestCase(8, "8º")]
        public void HudTurnPosition_UsesSpanishOrdinalBadge(int position, string expected)
        {
            Assert.AreEqual(expected, HudView.TurnPositionText(position));
        }

        [Test]
        public void HudButtons_AreNotFocusable()
        {
            var root = new UnityEngine.UIElements.VisualElement();
            var st = ArenaDecision.Core.Game.MatchState.ForTest(ArenaDecision.Core.Grid.ArenaMap.FromAscii(".....", ".....", ".....", ".....", "....."), ("A", "c3"), ("B", "c4"));
            var pad = ActionPad.From(ArenaDecision.Core.Prompt.QuestionBuilder.ForActions(st, ArenaDecision.Core.Game.Rules.LegalActions(st, 0, ArenaDecision.Core.Game.RulesConfig.Default), ArenaDecision.Core.Game.RulesConfig.Default, new ArenaDecision.Core.SeededRng(1)).First);
            Assert.IsFalse(HudView.PadButton(root, pad, PadSlot.Up, s => null, s => { }).focusable);
            Assert.IsFalse(HudView.PadButton(root, pad, PadSlot.Strike, s => null, s => { }).focusable);
            Assert.IsFalse(HudView.TargetButton(0, "x", () => { }).focusable);
            Assert.IsFalse(HudView.AddButton(root, "top-btn", "Abandonar", () => { }).focusable);
        }
    }
}
