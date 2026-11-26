using System;
using System.Linq;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Grid;
using ArenaDecision.Core.Running;
using ArenaDecision.Live;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace ArenaDecision.Tests
{
    public class PactUiTests
    {
        private static readonly string[] Names = { "Flash", "Kev", "Cazador 2" };
        private static readonly RulesConfig Rules = RulesConfig.Default;

        private static GameEvent Event(GameEventKind kind, string detail = "", int? points = null, int actor = 0, int target = 1, int round = 7) =>
            new GameEvent(kind, round, actor, target, amount: points, detail: detail);

        private static LiveItem Item(GameEvent e) => new LiveItem { Kind = ItemKind.Event, Event = e };

        private static LiveItem Init() => new LiveItem
        {
            Kind = ItemKind.Init, Names = Names,
            Positions = new[] { Coord.Parse("a1"), Coord.Parse("b1"), Coord.Parse("c1") },
            Snap = new[]
            {
                new FighterSnap { Alive = true, Hp = 100, Points = 75 },
                new FighterSnap { Alive = true, Hp = 100, Points = 80 },
                new FighterSnap { Alive = true, Hp = 100, Points = 200 },
            },
        };

        [TestCase(GameEventKind.PactProposed, "2:-1:0", -50, "Flash propone a Kev un pacto de no agresión de 2 rondas (−50)")]
        [TestCase(GameEventKind.PactProposed, "1:2:0", -50, "Flash propone a Kev aliarse contra Cazador 2 (−50)")]
        [TestCase(GameEventKind.PactAccepted, "1:-1:8", null, "Kev acepta: pacto con Flash hasta el final de la ronda 8")]
        [TestCase(GameEventKind.PactAccepted, "1:2:8", null, "Kev acepta: alianza con Flash contra Cazador 2 hasta el final de la ronda 8")]
        [TestCase(GameEventKind.PactRejected, "1:-1:0", null, "Kev rechaza la propuesta de Flash")]
        [TestCase(GameEventKind.PactLapsed, "1:-1:0", null, "La propuesta de Flash a Kev caduca")]
        [TestCase(GameEventKind.PactEnded, "1:-1:8", null, "Termina el pacto entre Flash y Kev")]
        [TestCase(GameEventKind.Betrayal, "", 3, "◆ Flash traiciona a Kev: Kev entra en ira 3 turnos")]
        [TestCase(GameEventKind.AllianceSettled, "1:2:8:0:3", 0, "Alianza cumplida: Flash y Kev atacaron a Cazador 2")]
        [TestCase(GameEventKind.AllianceSettled, "1:2:8:100:2", -100, "Flash no cumple la alianza: da 100 puntos a Kev")]
        [TestCase(GameEventKind.AllianceSettled, "1:2:8:-100:0", -100, "Ni Flash ni Kev cumplen la alianza: pierden 100 puntos cada uno")]
        [TestCase(GameEventKind.AllianceSettled, "1:2:8:-8:0", -25, "Ni Flash ni Kev cumplen la alianza: Flash pierde 25 puntos y Kev pierde 8")]
        public void NoticesUseDisplayNamesAndActualPointDeltas(GameEventKind kind, string detail, int? points, string expected) =>
            Assert.AreEqual(expected, SpanishText.Notice(Event(kind, detail, points), Names, Rules));

        [Test]
        public void WrathEndHasANotice() =>
            Assert.AreEqual("Kev sale de la ira", SpanishText.Notice(Event(GameEventKind.WrathEnded, actor: 1, target: 0), Names, Rules));

        [Test]
        public void PlaybackRestoresDiplomacyAndPointsAcrossRoundCheckpoints()
        {
            var history = new PlaybackHistory();
            history.Append(Init());
            history.Append(Item(new GameEvent(GameEventKind.RoundStarted, 7, -1, amount: 7)));
            history.Append(Item(Event(GameEventKind.PactProposed, "1:2:0", -50)));
            history.Append(Item(Event(GameEventKind.PactAccepted, "1:2:8")));
            history.Append(Item(new GameEvent(GameEventKind.RoundStarted, 8, -1, amount: 8)));
            history.Append(Item(Event(GameEventKind.Betrayal, points: 3, round: 8)));
            history.Append(Item(Event(GameEventKind.WrathStarted, points: 3, actor: 1, target: 0, round: 8)));
            history.Append(Item(new GameEvent(GameEventKind.TurnEnded, 8, 1)));
            Assert.AreEqual(2, history.PreviousAction(3));
            Assert.AreEqual(3, history.NextAction(2));
            Assert.AreEqual(4, history.NextAction(3));
            Assert.AreEqual(6, history.NextAction(4));

            var pending = history.At(3);
            Assert.AreEqual(25, pending.Fighters[0].Points);
            Assert.AreEqual("Pend. → Kev", SpanishText.Diplomacy(pending, 0, Names, true));
            Assert.AreEqual("Pendiente de Flash: alianza contra Cazador 2", SpanishText.Diplomacy(pending, 1, Names, false));
            var active = history.At(5);
            Assert.AreEqual("Kev vs Cazador 2 · hasta R8", SpanishText.Diplomacy(active, 0, Names, true));
            Assert.AreEqual("Alianza con Flash contra Cazador 2 · hasta el final de la ronda 8", SpanishText.Diplomacy(active, 1, Names, false));
            Assert.IsFalse(active.Betrayed[0]);
            Assert.IsEmpty(active.Wrath[1]);
            var betrayed = history.At(8);
            Assert.IsTrue(betrayed.Betrayed[0]);
            Assert.IsEmpty(betrayed.Agreements);
            Assert.AreEqual("Ira → Flash (2)", SpanishText.Diplomacy(betrayed, 1, Names, true));
            Assert.AreEqual("Ira contra Flash · 2 turnos", SpanishText.Diplomacy(betrayed, 1, Names, false));
            Assert.AreEqual(75, history.At(2).Fighters[0].Points);
            Assert.IsEmpty(history.At(2).Proposals);
            Assert.AreEqual(1, history.At(5).Agreements.Count);
        }

        [Test]
        public void SettlementDeltasReachReplayChartAndStatsLine()
        {
            var history = new PlaybackHistory();
            history.Append(Init());
            var e = Event(GameEventKind.AllianceSettled, "1:2:8:25:2", -25, round: 8);
            var replay = history.Append(Item(e));
            Assert.AreEqual(50, replay.Fighters[0].Points);
            Assert.AreEqual(105, replay.Fighters[1].Points);
            var seats = new[] { new SeatResult(0, Names[0], 0, 3, true, 0, 0, 0, 0),
                new SeatResult(1, Names[1], 25, 1, true, 0, 0, 0, 0),
                new SeatResult(2, Names[2], 0, 2, true, 0, 0, 0, 0) };
            var events = new[] { new GameEvent(GameEventKind.RoundStarted, 7, -1, amount: 7), Event(GameEventKind.PactProposed, "1:2:0", -50),
                Event(GameEventKind.PactAccepted, "1:2:8"), new GameEvent(GameEventKind.PrizeTaken, 7, 0, amount: 75, detail: "Crystal"),
                new GameEvent(GameEventKind.RoundStarted, 8, -1, amount: 8), e, Event(GameEventKind.Betrayal, points: 3, round: 8) };
            var stats = MatchStats.Build(events, seats, Rules);
            foreach (var fighter in stats.Fighters)
            {
                Assert.AreEqual(fighter.Result.Points, fighter.TotalPoints);
                Assert.AreEqual(fighter.Result.Points, fighter.PointsByRound.Last());
            }
            var root = new VisualElement();
            var type = typeof(HudView).Assembly.GetType("ArenaDecision.Live.MatchStatsView");
            var view = Activator.CreateInstance(type, root, (Action)(() => {}), (Action)(() => {}));
            type.GetMethod("Present").Invoke(view, new object[] { "Ganador: Kev", stats, Names, null, true });
            Assert.IsTrue(root.Query<Label>(className: "stats-diplomacy").ToList().Any(label => label.text == "Propuestas 1 · Aceptadas 1 · ◆ 1"));
        }
    }
}
