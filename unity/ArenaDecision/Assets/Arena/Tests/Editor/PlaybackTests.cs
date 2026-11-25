using System;
using System.Collections.Generic;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Grid;
using ArenaDecision.Core.Prompt;
using ArenaDecision.Live;
using NUnit.Framework;

namespace ArenaDecision.EditorTests
{
    public class PlaybackTests
    {
        private static readonly Coord A = new Coord(0, 0), B = new Coord(1, 0), C = new Coord(2, 0), D = new Coord(3, 0);

        private static LiveItem Event(GameEventKind kind, int round = 1, int actor = -1, int? target = null,
            Coord? from = null, Coord? to = null, int? amount = null, string detail = "") =>
            new LiveItem { Kind = ItemKind.Event, Event = new GameEvent(kind, round, actor, target, from, to, amount, detail) };

        [Test]
        public void StrategyFollowsActionAndRoundPlaybackAcrossAChange()
        {
            var history = new PlaybackHistory();
            history.Append(new LiveItem { Kind = ItemKind.Init, Names = new[] { "Flash", "Tú" }, Positions = new[] { A, D } });
            history.Append(Event(GameEventKind.RoundStarted, amount: 1));
            history.Append(new LiveItem { Kind = ItemKind.TurnStarting, FighterId = 0 });
            history.Append(new LiveItem { Kind = ItemKind.Decision, FighterId = 0, Action = ActionKind.Defend,
                Plan = new DeclaredPlan(FighterStrategy.Stealth, 0.64, 1) });
            history.Append(Event(GameEventKind.Defended, actor: 0));
            history.Append(Event(GameEventKind.RoundStarted, round: 6, amount: 6));
            history.Append(new LiveItem { Kind = ItemKind.TurnStarting, FighterId = 0 });
            history.Append(new LiveItem { Kind = ItemKind.Decision, FighterId = 0, Action = ActionKind.EndTurn,
                Plan = new DeclaredPlan(FighterStrategy.Extermination, 0.82, 6) });
            history.Append(Event(GameEventKind.TurnEnded, round: 6, actor: 0));
            history.Append(Event(GameEventKind.RoundStarted, round: 7, amount: 7));
            history.Append(new LiveItem { Kind = ItemKind.Decision, FighterId = 0, Action = ActionKind.EndTurn });

            Assert.AreEqual(FighterStrategy.Extermination, history.At(history.Head).Cards[0].Plan.Value.Strategy);
            int beforeChange = history.PreviousAction(9);
            Assert.AreEqual(7, beforeChange);
            var restored = history.At(beforeChange);
            Assert.AreEqual(FighterStrategy.Stealth, restored.Cards[0].Plan.Value.Strategy);
            Assert.AreEqual(0.64, restored.Cards[0].Plan.Value.Probability);
            Assert.IsNull(restored.Cards[1].Plan);
            int afterChange = history.NextAction(beforeChange);
            for (int i = beforeChange + 1; i <= afterChange; i++) history.ApplyAt(restored, i);
            Assert.AreEqual(FighterStrategy.Extermination, restored.Cards[0].Plan.Value.Strategy);
            Assert.AreEqual(0.82, restored.Cards[0].Plan.Value.Probability);
            Assert.AreEqual(FighterStrategy.Stealth, history.At(history.PreviousRound(9)).Cards[0].Plan.Value.Strategy);
            Assert.IsNull(history.At(3).Cards[0].Plan);
        }

        private static LiveItem[] Items()
        {
            var init = new[]
            {
                new FighterSnap { Pos = A, Hp = 100, Ap = 8, Alive = true },
                new FighterSnap { Pos = D, Hp = 100, Alive = true },
            };
            var afterMove = new[]
            {
                new FighterSnap { Pos = B, Hp = 80, Ap = 5, Points = 10, Poison = 1, Exhausted = 1, Bonus = 1, Alive = true, HasKey = true },
                init[1],
            };
            var afterChest = (FighterSnap[])afterMove.Clone();
            afterChest[0].HasKey = false;
            afterChest[0].Legendary = true;
            afterChest[1].Hp = 0;
            afterChest[1].Alive = false;
            var trap = new TrapSnap { Id = 1, Kind = TrapKind.Poison, Pos = B, Hint = A };
            var triggered = trap;
            triggered.Triggered = true;
            triggered.KnownMask = 1 << 1;
            var traps = new[] { triggered };
            var moved = Event(GameEventKind.Moved, actor: 0, from: A, to: B);
            moved.Snap = afterMove; moved.Traps = traps;
            var trigger = Event(GameEventKind.TrapTriggered, actor: 0, target: 0, to: B);
            trigger.Traps = traps;
            var detected = Event(GameEventKind.TrapsDetected, round: 2, actor: 1);
            detected.Traps = traps;
            var chestOpened = Event(GameEventKind.ChestOpened, round: 2, actor: 0);
            chestOpened.Snap = afterChest;
            return new[]
            {
                new LiveItem { Kind = ItemKind.Init, Names = new[] { "Flash", "KEV" }, Positions = new[] { A, D }, Snap = init, Traps = new[] { trap } },
                Event(GameEventKind.RoundStarted, amount: 1),
                Event(GameEventKind.PrizeSpawned, to: B, detail: "Crystal"),
                Event(GameEventKind.ChestSpawned, from: B, to: C, detail: "LegendaryWeapon"),
                new LiveItem { Kind = ItemKind.TurnStarting, FighterId = 0 },
                new LiveItem { Kind = ItemKind.TurnStarted, FighterId = 0, Seconds = 0.7f },
                new LiveItem { Kind = ItemKind.Decision, FighterId = 0, Action = ActionKind.Defend, Seconds = 1.5f, Why = "Se protege", Strategy = "Defensa" },
                Event(GameEventKind.Defended, actor: 0),
                new LiveItem { Kind = ItemKind.HumanChoice, Choices = new List<KeyValuePair<char, string>> { new KeyValuePair<char, string>('A', "Moverse") } },
                new LiveItem { Kind = ItemKind.Decision, FighterId = 0, KeepWhy = true, Seconds = 0.3f,
                    Top = new List<KeyValuePair<string, double>> { new KeyValuePair<string, double>("Moverse", 0.8) } },
                new LiveItem { Kind = ItemKind.Decision, FighterId = 0, Action = ActionKind.Move, Seconds = 0.5f, Why = "Se mueve", Strategy = "Movimiento" },
                moved,
                Event(GameEventKind.PrizeTaken, actor: 0, to: B),
                Event(GameEventKind.KeyTaken, actor: 0),
                trigger,
                new LiveItem { Kind = ItemKind.Decision, FighterId = 0, Action = ActionKind.EndTurn },
                Event(GameEventKind.TurnEnded, actor: 0),
                Event(GameEventKind.RoundStarted, round: 2, amount: 2),
                Event(GameEventKind.TurnStarted, round: 2, actor: 1),
                new LiveItem { Kind = ItemKind.TurnStarting, FighterId = 1 },
                new LiveItem { Kind = ItemKind.Decision, FighterId = 1, Action = ActionKind.Detect },
                detected,
                new LiveItem { Kind = ItemKind.TurnStarting, FighterId = 0 },
                new LiveItem { Kind = ItemKind.Decision, FighterId = 0, Action = ActionKind.OpenChest },
                chestOpened,
                Event(GameEventKind.Eliminated, round: 2, target: 1),
                Event(GameEventKind.SurviveEnd, round: 2, actor: 0, amount: 25),
                new LiveItem { Kind = ItemKind.Result, Text = "Flash" },
            };
        }

        private static PlaybackHistory Record(LiveItem[] items)
        {
            var history = new PlaybackHistory(humanId: 0);
            for (int i = 0; i < items.Length; i++) history.Append(items[i], i * 0.25f);
            return history;
        }

        [Test]
        public void EveryJumpAndRoundCheckpointMatchesAnIndependentFold()
        {
            var items = Items();
            var history = Record(items);
            var folded = new PlaybackState();
            for (int position = 0; position <= items.Length; position++)
            {
                if (position > 0) folded.Apply(items[position - 1], humanId: 0, (position - 1) * 0.25f);
                var jumped = history.At(position);
                Assert.AreEqual(folded.Init, jumped.Init, "Init at " + position);
                Assert.AreEqual(folded.Round, jumped.Round, "Round at " + position);
                Assert.AreEqual(folded.Active, jumped.Active);
                Assert.AreEqual(folded.BoardActive, jumped.BoardActive);
                Assert.AreEqual(folded.Following, jumped.Following);
                Assert.AreEqual(folded.Think, jumped.Think);
                Assert.AreEqual(folded.Overlay, jumped.Overlay);
                Assert.AreEqual(folded.OverlayRemaining, jumped.OverlayRemaining);
                Assert.AreEqual(folded.Terminal, jumped.Terminal);
                Assert.AreEqual(folded.SurvivePoints, jumped.SurvivePoints);
                CollectionAssert.AreEqual(folded.Fighters, jumped.Fighters);
                CollectionAssert.AreEqual(folded.Board, jumped.Board);
                CollectionAssert.AreEqual(folded.Cards, jumped.Cards);
                CollectionAssert.AreEqual(folded.Traps, jumped.Traps);
                CollectionAssert.AreEqual(folded.TrapViewers, jumped.TrapViewers);
                CollectionAssert.AreEquivalent(folded.Prizes, jumped.Prizes);
                CollectionAssert.AreEquivalent(folded.Survivors, jumped.Survivors);
                Assert.AreEqual(folded.Chest.Chest, jumped.Chest.Chest);
                Assert.AreEqual(folded.Chest.Contents, jumped.Chest.Contents);
                Assert.AreEqual(folded.Chest.KeyCell, jumped.Chest.KeyCell);
                Assert.AreEqual(folded.Chest.Carrier, jumped.Chest.Carrier);
            }
        }

        [Test]
        public void JumpHonoursWhatEachEventHasRevealed()
        {
            var history = Record(Items());

            var beforeMove = history.At(11);
            Assert.AreEqual(A, beforeMove.Board[0].Pos);
            Assert.AreEqual("Se protege", history.At(10).Cards[0].Why); // kind-level decision keeps the Why/Juego
            Assert.AreEqual("Defensa", history.At(10).Cards[0].Strategy);
            Assert.IsTrue(beforeMove.Board[0].Guard);
            Assert.AreEqual(0, beforeMove.Following);

            var moved = history.At(12);
            Assert.AreEqual(B, moved.Board[0].Pos);
            Assert.AreEqual(90f, moved.Board[0].Yaw);
            Assert.AreEqual(80, moved.Fighters[0].Hp);
            Assert.AreEqual(5, moved.Fighters[0].Ap);
            Assert.AreEqual(10, moved.Fighters[0].Points);
            Assert.AreEqual(1, moved.Fighters[0].Poison);
            Assert.AreEqual(1, moved.Fighters[0].Exhausted);
            Assert.AreEqual(1, moved.Fighters[0].Bonus);
            Assert.IsTrue(moved.Fighters[0].HasKey); // HUD uses the batch snapshot
            Assert.AreEqual(B, moved.Chest.KeyCell); // the board waits for the KeyTaken event
            Assert.IsTrue(moved.Prizes.ContainsKey(B));
            Assert.IsFalse(moved.Traps[0].Triggered);
            Assert.IsEmpty(PickupView.VisibleTraps(moved.Traps, humanId: 0));

            Assert.IsEmpty(history.At(13).Prizes);
            Assert.AreEqual(0, history.At(14).Chest.Carrier);
            Assert.IsTrue(history.At(15).Traps[0].Triggered);
            Assert.AreEqual(0, history.At(18).Traps[0].KnownMask);
            Assert.AreEqual(1 << 1, history.At(22).Traps[0].KnownMask);
            Assert.AreEqual(-1, history.At(22).Following);
            Assert.IsNull(history.At(25).Chest.Chest);
            Assert.IsTrue(history.At(25).Fighters[0].Legendary);
            Assert.IsFalse(history.At(25).Fighters[1].Alive);
            Assert.IsFalse(history.At(25).Board[1].Eliminated);
            Assert.IsTrue(history.At(26).Board[1].Eliminated);
            Assert.IsFalse(history.At(26).Board[0].Guard);
            Assert.AreEqual("Flash", history.At(history.Head).Terminal.Text);
        }

        [Test]
        public void ActionAndRoundStepsUsePlayedBoundariesAndSkipHistoricalRequests()
        {
            var history = Record(Items());
            Assert.AreEqual(6, history.PreviousAction(8));
            Assert.AreEqual(8, history.NextAction(6));
            Assert.AreEqual(10, history.PreviousAction(14));
            Assert.AreEqual(15, history.NextAction(10));
            Assert.AreEqual(15, history.NextAction(12)); // resume the rest of an action
            Assert.AreEqual(19, history.NextAction(15)); // a concrete EndTurn, through its events
            Assert.AreEqual(20, history.PreviousAction(22));
            Assert.AreEqual(2, history.PreviousRound(18));
            Assert.AreEqual(18, history.NextRound(2));
            Assert.AreEqual(history.Head, history.NextRound(18));
            Assert.AreEqual("R1 · Flash acción 2/3", history.PositionText(15, history.At(15)));
            Assert.AreEqual("R2", history.PositionText(18, history.At(18)));
            Assert.AreEqual("EN DIRECTO", history.PositionText(history.Head, history.At(history.Head)));

            var state = history.At(8);
            var item = history.ApplyAt(state, 9);
            Assert.AreEqual(ItemKind.HumanChoice, item.Kind);
            Assert.IsNull(item.Choices);
            Assert.IsNull(item.Request);
        }

        [Test]
        public void CheckpointCopiesKeepMutableStateIsolated()
        {
            var history = Record(Items());
            var changed = history.At(18);
            changed.Board[0].Pos = D;
            changed.Cards[0].Why = "cambiado";
            changed.Chest.Clear();
            changed.Survivors.Add(1);
            var checkpoint = history.At(18);
            Assert.AreEqual(B, checkpoint.Board[0].Pos);
            Assert.AreEqual(C, checkpoint.Chest.Chest);
            Assert.IsEmpty(checkpoint.Survivors);
            Assert.AreEqual(history.At(17).Cards[0].Why, checkpoint.Cards[0].Why);
        }
    }
}
