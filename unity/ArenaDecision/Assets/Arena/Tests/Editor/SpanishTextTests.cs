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
            Assert.AreEqual("Empujar a KEV hacia la derecha (2 PA · cae en d3)", Long(State(), ActionKind.Shove, Direction.East, 1, 2)); // PPLX on e3 blocks: KEV stops at d3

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
            Assert.AreEqual("Detectar trampas (3 PA · descubre las trampas a 2 casillas o menos)", Long(s, ActionKind.Detect, null, null, 3));
            s.Fighters[0].Hp = 50; s.Fighters[0].PoisonRoundsLeft = 2;
            Assert.AreEqual("Curarse (3 PA · +25 vida · cura el veneno)", Long(s, ActionKind.Heal, null, null, 3));
            s.Fighters[0].Hp = 100;
            Assert.AreEqual("Curarse (3 PA · cura el veneno)", Long(s, ActionKind.Heal, null, null, 3));
            s.Fighters[0].Hp = 100; s.Fighters[0].PoisonRoundsLeft = 0;
            var far = MatchState.ForTest(ArenaMap.FromAscii(".....", ".....", ".....", "....."), ("TÚ", "c1"), ("KEV", "c3"));
            Assert.AreEqual("Mover arriba (a c2) · te acercas a KEV: 2 → 1 pasos", Long(far, ActionKind.Move, Direction.North, null, 1)); // a legal move
            Assert.AreEqual("Terminar turno (te quedan 10 PA sin usar)", Long(s, ActionKind.EndTurn, null, null, 0));
            s.Fighters[0].Ap = 0;
            Assert.AreEqual("Terminar turno", Long(s, ActionKind.EndTurn, null, null, 0));
        }

        [Test]
        public void Directions_AreSpanishRelative()
        {
            var s = MatchState.ForTest(ArenaMap.FromAscii(".....", ".....", ".....", "....."), ("TÚ", "c2"), ("KEV", "c4"));
            Assert.AreEqual("Mover arriba (a c3) · te acercas a KEV: 2 → 1 pasos", Long(s, ActionKind.Move, Direction.North, null, 1));
            Assert.AreEqual("Mover abajo (a c1) · te alejas de KEV: 2 → 3 pasos", Long(s, ActionKind.Move, Direction.South, null, 1));
            Assert.AreEqual("Mover izquierda (a b2) · te alejas de KEV: 2 → 3 pasos", Long(s, ActionKind.Move, Direction.West, null, 1));
            Assert.AreEqual("Mover derecha (a d2) · te alejas de KEV: 2 → 3 pasos", Long(s, ActionKind.Move, Direction.East, null, 1));
        }

        private static string Short(ActionKind k, Direction dir, int? target) =>
            SpanishText.Short(new DecisionOption('A', "x", new GameAction(k, 0, dir, target, 1), k), new[] { "TÚ", "KEV", "PPLX" });

        [Test]
        public void Short_MoveAndShove_UseSpanishDirections()
        {
            Assert.AreEqual("Mover arriba", Short(ActionKind.Move, Direction.North, null));
            Assert.AreEqual("Mover izquierda", Short(ActionKind.Move, Direction.West, null));
            Assert.AreEqual("Empujar a KEV hacia arriba", Short(ActionKind.Shove, Direction.North, 1));
            Assert.AreEqual("Empujar a KEV hacia la derecha", Short(ActionKind.Shove, Direction.East, 1));
        }

        [Test]
        public void Long_UsesDisplayNames()
        {
            var s = State();
            var o = new DecisionOption('A', "x", new GameAction(ActionKind.Strike, 0, null, 1, 2), ActionKind.Strike);
            var names = new[] { "TÚ", "Flash", "Azar" };
            Assert.AreEqual("Golpe a Flash (2 PA)", SpanishText.Long(o, s, RulesConfig.Default, names));
            var fire = new DecisionOption('B', "x", new GameAction(ActionKind.Fireball, 0, null, 1, 5), ActionKind.Fireball);
            Assert.AreEqual("Bola de fuego sobre Flash (5 PA · también te alcanza a ti)", SpanishText.Long(fire, s, RulesConfig.Default, names));
            var far = MatchState.ForTest(ArenaMap.FromAscii(".....", ".....", ".....", "....."), ("TÚ", "c1"), ("KEV", "c3"));
            var mv = new DecisionOption('C', "x", new GameAction(ActionKind.Move, 0, Direction.North, null, 1), ActionKind.Move);
            Assert.AreEqual("Mover arriba (a c2) · te acercas a Flash: 2 → 1 pasos", SpanishText.Long(mv, far, RulesConfig.Default, names));
        }

        [Test]
        public void Options_UseDisplayNames()
        {
            var q = new DecisionQuestion("q", "i", new List<DecisionOption> { new DecisionOption('A', "x", new GameAction(ActionKind.Strike, 0, null, 1, 2), ActionKind.Strike) });
            var o = SpanishText.Options(q, State(), RulesConfig.Default, new[] { "TÚ", "Flash", "Azar" });
            Assert.AreEqual("Golpe a Flash (2 PA)", o.Single().Value);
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
        public void Long_Move_HintCloserAwayAndNoRival()
        {
            var s = State(); // TÚ c2, KEV c3 (1 step), PPLX e3
            Assert.AreEqual("Mover abajo (a c1) · te alejas de KEV: 1 → 2 pasos", Long(s, ActionKind.Move, Direction.South, null, 1));
            s.Fighters[1].Alive = false; s.Fighters[2].Alive = false;
            Assert.AreEqual("Mover abajo (a c1)", Long(s, ActionKind.Move, Direction.South, null, 1));
        }

        [Test]
        public void Long_Move_HintUsesPathAroundWall()
        {
            var s = MatchState.ForTest(ArenaMap.FromAscii("..#..", "..#..", "..#..", "..#..", "....."), ("TÚ", "b3"), ("KEV", "d3"));
            Assert.AreEqual("Mover abajo (a b2) · te acercas a KEV: 6 → 5 pasos", Long(s, ActionKind.Move, Direction.South, null, 1));
        }

        [Test]
        public void Failure_HttpErrorsShowInSpanish()
        {
            Assert.AreEqual("no se puede conectar con Ollama (HTTP request failed: Connection refused)", SpanishText.Failure("HTTP request failed: Connection refused"));
            Assert.AreEqual("el modelo no está instalado en Ollama (HTTP 404: model 'm:1b' not found)", SpanishText.Failure("HTTP 404: model 'm:1b' not found"));
            Assert.AreEqual("Ollama tardó demasiado en responder (HTTP request timed out: x)", SpanishText.Failure("HTTP request timed out: x"));
            Assert.AreEqual("Ollama devolvió un error (HTTP 500: boom)", SpanishText.Failure("HTTP 500: boom"));
            // Every model turn starts with a preload, so a dead Ollama mid-match arrives wrapped.
            Assert.AreEqual("no se pudo cargar el modelo: no se puede conectar con Ollama (HTTP request failed: Connection refused)",
                SpanishText.Failure("preload failed: HTTP request failed: Connection refused"));
            Assert.AreEqual("no se pudo cargar el modelo: el modelo no está instalado en Ollama (HTTP 404: model 'm:1b' not found)",
                SpanishText.Failure("preload failed: HTTP 404: model 'm:1b' not found"));
        }

        [Test]
        public void Error_MalformedUrl_SaysSo() =>
            Assert.AreEqual("la dirección de Ollama no es válida: foo bar", SpanishText.Error(new System.UriFormatException("Invalid URI"), "foo bar"));

        [Test]
        public void Failure_MapsKnownErrorsAndKeepsUnknown()
        {
            Assert.AreEqual("tiempo agotado", SpanishText.Failure("turn time limit"));
            Assert.AreEqual("el modelo tardó demasiado en cargar", SpanishText.Failure("preload time limit"));
            Assert.AreEqual("no se pudo cargar el modelo: boom", SpanishText.Failure("preload failed: boom"));
            Assert.AreEqual("Unknown letter 'Z'", SpanishText.Failure("Unknown letter 'Z'"));
        }
    
        private const string Url = "http://localhost:11434";

        [Test]
        public void Error_ConnectionRefused_SaysCannotConnectWithUrlAndDetail()
        {
            var inner = new System.Net.Http.HttpRequestException("Connection refused");
            var e = new ArenaDecision.Ollama.DecisionFailedException("HTTP request failed: Connection refused", inner);
            Assert.AreEqual("no se puede conectar con Ollama en " + Url + " (HTTP request failed: Connection refused)", SpanishText.Error(e, Url, "m:1b"));
            Assert.AreEqual("no se puede conectar con Ollama en " + Url + " (x)", SpanishText.Error(new System.Net.Http.HttpRequestException("x"), Url));
        }

        [Test]
        public void Error_Http404OnModel_SaysModelNotInstalled()
        {
            var e = new ArenaDecision.Ollama.DecisionFailedException("HTTP 404: model 'm:1b' not found");
            Assert.AreEqual("el modelo m:1b no está instalado en Ollama (HTTP 404: model 'm:1b' not found)", SpanishText.Error(e, Url, "m:1b"));
            StringAssert.StartsWith("error inesperado", SpanishText.Error(e, Url)); // no model: not a missing-model case
        }

        [Test]
        public void Error_Timeouts_SayOllamaTookTooLong()
        {
            var a = new ArenaDecision.Ollama.DecisionFailedException("HTTP request timed out: The request was canceled");
            var b = new System.OperationCanceledException("A task was canceled.");
            Assert.AreEqual("Ollama tardó demasiado en responder (" + a.Message + ")", SpanishText.Error(a, Url));
            Assert.AreEqual("Ollama tardó demasiado en responder (A task was canceled.)", SpanishText.Error(b, Url, "m:1b"));
        }

        [Test]
        public void Error_Anything_Else_IsUnexpectedWithDetail() =>
            Assert.AreEqual("error inesperado (boom)", SpanishText.Error(new System.InvalidOperationException("boom"), Url));

        [Test]
        public void Long_ShoveWest_ReadsHaciaLaIzquierda_WithNickname()
        {
            var s = MatchState.ForTest(ArenaMap.FromAscii(".....", ".....", ".....", "....."), ("TÚ", "c2"), ("KEV", "b2"));
            var o = new DecisionOption('A', "x", new GameAction(ActionKind.Shove, 0, Direction.West, 1, 2), ActionKind.Shove);
            StringAssert.StartsWith("Empujar a Flash hacia la izquierda (2 PA", SpanishText.Long(o, s, RulesConfig.Default, new[] { "TÚ", "Flash" }));
        }

        [Test]
        public void Long_FireballAlsoHits_UsesNicknames()
        {
            var s = MatchState.ForTest(ArenaMap.FromAscii(".....", ".....", ".....", "....."), ("TÚ", "a1"), ("KEV", "c3"), ("ANA", "d4"));
            var o = new DecisionOption('A', "x", new GameAction(ActionKind.Fireball, 0, null, 1, 5), ActionKind.Fireball);
            Assert.AreEqual("Bola de fuego sobre Flash (5 PA · también alcanza a Azar)", SpanishText.Long(o, s, RulesConfig.Default, new[] { "TÚ", "Flash", "Azar" }));
        }

        [Test]
        public void LegacyFont_HasNorthArrowGlyph() =>
            Assert.IsTrue(UnityEngine.Resources.GetBuiltinResource<UnityEngine.Font>("LegacyRuntime.ttf").HasCharacter('↑'));

        [Test]
        public void PadMoveHint_UsesNicknames()
        {
            var s = MatchState.ForTest(ArenaMap.FromAscii(".....", ".....", ".....", "....."), ("TÚ", "c1"), ("KEV", "c3"));
            string d = MatchFeed.MoveDetail(s, new GameAction(ActionKind.Move, 0, Direction.North, null, 1), new[] { "TÚ", "Flash" });
            StringAssert.Contains("Flash", d);
            StringAssert.DoesNotContain("KEV", d);
        }

        [Test]
        public void ActionDetail_NamesTheTarget_WithNickname()
        {
            var s = MatchState.ForTest(ArenaMap.FromAscii(".....", ".....", ".....", "....."), ("TÚ", "c2"), ("KEV", "c3"));
            var names = new[] { "TÚ", "Flash" };
            string D(ActionKind k, Direction? dir) => EventPlayer.ActionDetail(SpanishText.Long(new DecisionOption('A', "x", new GameAction(k, 0, dir, 1, 3), k), s, RulesConfig.Default, names));
            Assert.AreEqual("a Flash · 3 PA · distancia 1", D(ActionKind.Arrow, null));
            Assert.AreEqual("a Flash · 3 PA", D(ActionKind.Strike, null));
            Assert.AreEqual("a Flash · 3 PA · atraviesa la defensa", D(ActionKind.HeavyStrike, null));
            StringAssert.StartsWith("sobre Flash · 3 PA", D(ActionKind.Fireball, null));
            StringAssert.StartsWith("a Flash hacia la derecha · 3 PA · cae en", D(ActionKind.Shove, Direction.East));
            Assert.AreEqual("3 PA", EventPlayer.ActionDetail("Defenderse (3 PA)"));
        }

        [Test]
        public void HumanItem_CrowdedState_HasMoveDirsAndDetails()
        {
            string[] cells = ActionPadTests.FreeNorthSouth;
            var s = MatchState.ForTest(ArenaMap.FromAscii(Enumerable.Repeat(new string('.', 9), 9).ToArray()), cells.Select((c, i) => ("P" + i, c)).ToArray());
            var q = QuestionBuilder.ForActions(s, Rules.LegalActions(s, 0, RulesConfig.Default), RulesConfig.Default, new ArenaDecision.Core.SeededRng(3)).First;
            var names = cells.Select((c, i) => i == 1 ? "Flash" : "P" + i).ToArray();
            var item = MatchFeed.HumanItem(new HumanRequest { FighterId = 0, Question = q, State = s }, names);
            CollectionAssert.AreEquivalent(new[] { Direction.North, Direction.South }, item.MoveDirs);
            CollectionAssert.AreEquivalent(new[] { PadSlot.Up, PadSlot.Down }, item.Details.Keys);
            Assert.IsTrue(item.Details.Values.Any(d => d.Contains("e6")));
        }

        [Test]
        public void Hints_AreTheSpanishHintTexts()
        {
            Assert.AreEqual("suelo agrietado", SpanishText.Hint(TrapKind.Spikes));
            Assert.AreEqual("olor a azufre", SpanishText.Hint(TrapKind.Poison));
            Assert.AreEqual("aire pesado", SpanishText.Hint(TrapKind.Exhaustion));
        }

        private static GameEvent Ev(GameEventKind k, int actor, int? target = null, int? amount = null, string detail = "") =>
            new GameEvent(k, 1, actor, target, null, null, amount, detail);

        [Test]
        public void Notices_UseDisplayNames()
        {
            var n = new[] { "Flash", "Tevo", "Tevito" };
            var c = RulesConfig.Default;
            Assert.AreEqual("Flash recoge un cristal (+50)", SpanishText.Notice(Ev(GameEventKind.PrizeTaken, 0, amount: 50, detail: "Crystal"), n, c));
            Assert.AreEqual("Flash recoge un frasco", SpanishText.Notice(Ev(GameEventKind.PrizeTaken, 0, amount: 0, detail: "Potion"), n, c));
            Assert.AreEqual("Flash recoge energía (+3 PA)", SpanishText.Notice(Ev(GameEventKind.PrizeTaken, 0, amount: 0, detail: "Energy"), n, c));
            Assert.AreEqual("Tevo pisa pinchos (−15)", SpanishText.Notice(Ev(GameEventKind.TrapTriggered, 1, 1, 15, "Spikes"), n, c));
            Assert.AreEqual("Tevo pisa veneno", SpanishText.Notice(Ev(GameEventKind.TrapTriggered, 1, 1, 0, "Poison"), n, c));
            Assert.AreEqual("Tevo cae en una trampa de agotamiento", SpanishText.Notice(Ev(GameEventKind.TrapTriggered, 0, 1, 0, "Exhaustion"), n, c)); // shoved by Flash
            Assert.AreEqual("Tevito detecta 2 trampas", SpanishText.Notice(Ev(GameEventKind.TrapsDetected, 2, amount: 2), n, c));
            Assert.AreEqual("Tevito detecta 1 trampa", SpanishText.Notice(Ev(GameEventKind.TrapsDetected, 2, amount: 1), n, c));
            Assert.AreEqual("Tevito no detecta trampas nuevas", SpanishText.Notice(Ev(GameEventKind.TrapsDetected, 2, amount: 0), n, c));
            Assert.IsNull(SpanishText.Notice(Ev(GameEventKind.Moved, 0), n, c));
        }

        [Test]
        public void Notices_WithAHumanSeated_SecondPersonForTheHuman_AndNoCountForRivals()
        {
            var n = new[] { "TÚ", "Flash", "Tevito" };
            var c = RulesConfig.Default;
            Assert.AreEqual("Recoges un cristal (+50)", SpanishText.Notice(Ev(GameEventKind.PrizeTaken, 0, amount: 50, detail: "Crystal"), n, c, 0));
            Assert.AreEqual("Recoges energía (+3 PA)", SpanishText.Notice(Ev(GameEventKind.PrizeTaken, 0, amount: 0, detail: "Energy"), n, c, 0));
            Assert.AreEqual("Pisas pinchos (−15)", SpanishText.Notice(Ev(GameEventKind.TrapTriggered, 0, 0, 15, "Spikes"), n, c, 0));
            Assert.AreEqual("Caes en veneno", SpanishText.Notice(Ev(GameEventKind.TrapTriggered, 1, 0, 0, "Poison"), n, c, 0));
            Assert.AreEqual("Detectas 2 trampas", SpanishText.Notice(Ev(GameEventKind.TrapsDetected, 0, amount: 2), n, c, 0));
            Assert.AreEqual("No detectas trampas nuevas", SpanishText.Notice(Ev(GameEventKind.TrapsDetected, 0, amount: 0), n, c, 0));
            Assert.AreEqual("Flash usa Detectar", SpanishText.Notice(Ev(GameEventKind.TrapsDetected, 1, amount: 2), n, c, 0)); // no count leaks
            Assert.AreEqual("Flash usa Detectar", SpanishText.Notice(Ev(GameEventKind.TrapsDetected, 1, amount: 0), n, c, 0));
            Assert.AreEqual("Flash recoge un cristal (+50)", SpanishText.Notice(Ev(GameEventKind.PrizeTaken, 1, amount: 50, detail: "Crystal"), n, c, 0));
            Assert.AreEqual("Flash detecta 2 trampas", SpanishText.Notice(Ev(GameEventKind.TrapsDetected, 1, amount: 2), n, c)); // spectator: the count stays
        }

        [Test]
        public void Long_MoveAndShove_WarnAboutAKnownTrap_NotAboutAHiddenOne()
        {
            var s = State(); // TÚ c2, KEV c3, PPLX e3
            var trap = new Trap(5, Coord.Parse("b2"), TrapKind.Spikes, Coord.Parse("b3"));
            s.Traps.Add(trap);
            Assert.AreEqual("Mover izquierda (a b2)", Long(s, ActionKind.Move, Direction.West, null, 1).Split(new[] { " · " }, System.StringSplitOptions.None)[0]);
            StringAssert.DoesNotContain("TRAMPA", Long(s, ActionKind.Move, Direction.West, null, 1));
            s.Fighters[0].KnownTraps.Add(5);
            StringAssert.EndsWith(" · TRAMPA CONOCIDA: pinchos", Long(s, ActionKind.Move, Direction.West, null, 1));
            s.Traps.Add(new Trap(6, Coord.Parse("d3"), TrapKind.Poison, Coord.Parse("d4")));
            s.Fighters[0].KnownTraps.Add(6);
            Assert.AreEqual("Empujar a KEV hacia la derecha (2 PA · cae en d3 · TRAMPA CONOCIDA: veneno)", Long(s, ActionKind.Shove, Direction.East, 1, 2));
        }

        [Test]
        public void RoundAliveNotice_UsesTheConfiguredValue_AndHidesAtZero()
        {
            Assert.AreEqual("+10 por seguir vivo", SpanishText.RoundAliveNotice(10));
            Assert.AreEqual("+7 por seguir vivo", SpanishText.RoundAliveNotice(7));
            Assert.IsNull(SpanishText.RoundAliveNotice(0));
        }

        [Test]
        public void Effects_ShowPoisonExhaustionAndBonusAp()
        {
            Assert.AreEqual("", SpanishText.Effects(0, 0, 0));
            Assert.AreEqual("Veneno 2 rondas · Agotado · +3 PA", SpanishText.Effects(2, 1, 3));
            Assert.AreEqual("Veneno 1 ronda", SpanishText.Effects(1, 0, 0));
        }

        [Test]
        public void Long_Detect_HasCostAndRange() =>
            Assert.AreEqual("Detectar trampas (3 PA · descubre las trampas a 2 casillas o menos)", Long(State(), ActionKind.Detect, null, null, 3));
    }
}
