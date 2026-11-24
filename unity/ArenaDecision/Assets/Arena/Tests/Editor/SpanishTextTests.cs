using System.Collections.Generic;
using System.Linq;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Grid;
using ArenaDecision.Core.Prompt;
using ArenaDecision.Live;
using NUnit.Framework;

namespace ArenaDecision.EditorTests
{
    public class SpanishTextTests
    {
        // Row 0 is the highest Y. KEV c3 (2,2), TÚ c2 (2,1) next to him, PPLX e3 (4,2).
        private static MatchState State() => MatchState.ForTest(ArenaMap.FromAscii(
            ".....", ".....", ".....", "....."), ("TÚ", "c2"), ("KEV", "c3"), ("PPLX", "e3"));

        private static string Long(MatchState s, ActionKind k, Direction? dir, int? target, int cost) =>
            SpanishText.Long(new DecisionOption('A', "x", new GameAction(k, 0, dir, target, cost), k), s, RulesConfig.Default);

        [Test]
        public void Long_Fireball_MentionsSelfWhenInBlast() =>
            Assert.AreEqual("Bola de fuego sobre KEV (5 PA · también te alcanza a ti)", Long(State(), ActionKind.Fireball, null, 1, 5));

        [Test]
        public void Long_Fireball_ListsOthersHitAndYou()
        {
            var s = MatchState.ForTest(ArenaMap.FromAscii(".....", ".....", ".....", "....."), ("TÚ", "c2"), ("KEV", "c3"), ("ANA", "d4"), ("PPLX", "e1"));
            Assert.AreEqual("Bola de fuego sobre KEV (5 PA · también alcanza a ANA y a ti)", Long(s, ActionKind.Fireball, null, 1, 5));
            s.Fighters[0].Pos = Coord.Parse("a1"); // out of the blast
            Assert.AreEqual("Bola de fuego sobre KEV (5 PA · también alcanza a ANA)", Long(s, ActionKind.Fireball, null, 1, 5));
        }

        [Test]
        public void Long_Shove_ShowsLanding() =>
            Assert.AreEqual("Empujar a KEV al este (2 PA · cae en d3)", Long(State(), ActionKind.Shove, Direction.East, 1, 2)); // PPLX on e3 blocks: KEV stops at d3

        [Test]
        public void Long_Arrow_ShowsDistance() =>
            Assert.AreEqual("Flecha a PPLX (3 PA · distancia 3)", Long(State(), ActionKind.Arrow, null, 2, 3));

        [Test]
        public void Long_Strike_DefendingTargetHalvesDamage()
        {
            var s = State();
            Assert.AreEqual("Golpe a KEV (2 PA)", Long(s, ActionKind.Strike, null, 1, 2));
            s.Fighters[1].Defending = true;
            Assert.AreEqual("Golpe a KEV (2 PA · se defiende: mitad de daño)", Long(s, ActionKind.Strike, null, 1, 2));
        }

        [Test]
        public void Long_OtherActions()
        {
            var s = State();
            Assert.AreEqual("Golpe pesado a KEV (4 PA · atraviesa la defensa)", Long(s, ActionKind.HeavyStrike, null, 1, 4));
            Assert.AreEqual("Defenderse (3 PA)", Long(s, ActionKind.Defend, null, null, 3));
            Assert.AreEqual("Curarse (3 PA · +25 vida)", Long(s, ActionKind.Heal, null, null, 3));
            Assert.AreEqual("Mover al norte (a c3)", Long(s, ActionKind.Move, Direction.North, null, 1));
            Assert.AreEqual("Terminar turno", Long(s, ActionKind.EndTurn, null, null, 0));
        }

        [Test]
        public void Options_TwoStepFirstQuestion_FallsBackToShortText()
        {
            var q = new DecisionQuestion("q", "i", new List<DecisionOption> { new DecisionOption('A', "Strike", null, ActionKind.Strike) });
            var o = SpanishText.Options(q, State(), RulesConfig.Default);
            Assert.AreEqual("Golpear…", o.Single().Value);
            Assert.AreEqual('A', o.Single().Key);
        }

        [Test]
        public void Failure_MapsKnownErrorsAndKeepsUnknown()
        {
            Assert.AreEqual("tiempo agotado", SpanishText.Failure("turn time limit"));
            Assert.AreEqual("el modelo tardó demasiado en cargar", SpanishText.Failure("preload time limit"));
            Assert.AreEqual("no se pudo cargar el modelo: boom", SpanishText.Failure("preload failed: boom"));
            Assert.AreEqual("Unknown letter 'Z'", SpanishText.Failure("Unknown letter 'Z'"));
        }
    }
}
