using System;
using System.IO;
using System.Linq;
using ArenaDecision.Core;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Grid;
using ArenaDecision.Core.Prompt;
using ArenaDecision.Live;
using ArenaDecision.Storage;
using NUnit.Framework;

namespace ArenaDecision.EditorTests
{
    /// <summary>Rules m3 on screen: «Abrir cofre» pad slot, Spanish texts and notices, chest/key board state, «Rondas» setting.</summary>
    public class ChestUiTests
    {
        private static readonly string[] Names = { "TÚ", "Flash", "Tevo" };
        private static readonly RulesConfig C = RulesConfig.Default;

        private static MatchState WithChest(ChestContent what = ChestContent.LegendaryWeapon)
        {
            var s = MatchState.ForTest(ArenaMap.FromAscii(".....", ".....", ".....", "....."), ("TÚ", "c2"), ("Flash", "a1"), ("Tevo", "e4"));
            s.Chest = new Chest(Coord.Parse("c3"), what); s.ChestSpawned = true; s.KeyCarrierId = 0; // the human carries the key, standing next to the chest
            return s;
        }

        private static GameEvent Ev(GameEventKind k, int actor, Coord? from = null, Coord? to = null, int? amount = null, string detail = "") =>
            new GameEvent(k, 11, actor, null, from, to, amount, detail);

        // ---- pad ----
        [Test]
        public void Pad_OpenChest_OwnSlot_KeyO_NotSharedWithEndTurn()
        {
            Assert.AreEqual("O", ActionPad.KeyLabel(PadSlot.OpenChest));
            Assert.AreEqual(1, ActionPad.Keys.Count(k => k.Key == UnityEngine.KeyCode.O));
            Assert.AreEqual(Enum.GetValues(typeof(PadSlot)).Length, ActionPad.Keys.Select(k => k.Value).Distinct().Count());
            var s = WithChest();
            var q = QuestionBuilder.ForActions(s, Rules.LegalActions(s, 0, C), C, new SeededRng(3)).First;
            var pad = ActionPad.From(q);
            Assert.IsTrue(pad.IsEnabled(PadSlot.OpenChest));
            char open = q.Options.First(o => (o.Kind ?? o.Action?.Kind) == ActionKind.OpenChest).Letter;
            char end = q.Options.First(o => (o.Kind ?? o.Action?.Kind) == ActionKind.EndTurn).Letter;
            Assert.AreEqual(open, pad.Direct(PadSlot.OpenChest));
            Assert.AreEqual(end, pad.Direct(PadSlot.EndTurn)); // one «Terminar turno», never two
        }

        [Test]
        public void Pad_OpenChest_DisabledWithoutTheKey()
        {
            var s = WithChest(); s.KeyCarrierId = -1;
            var pad = ActionPad.From(QuestionBuilder.ForActions(s, Rules.LegalActions(s, 0, C), C, new SeededRng(3)).First);
            Assert.IsFalse(pad.IsEnabled(PadSlot.OpenChest));
            Assert.IsTrue(pad.IsEnabled(PadSlot.EndTurn));
        }

        [Test]
        public void ActionDetail_OpenChest_KeepsTheContents()
        {
            Assert.AreEqual("2 PA · arma legendaria", EventPlayer.ActionDetail("Abrir cofre (2 PA): arma legendaria"));
            Assert.AreEqual("2 PA · elixir (vida 40 → 100, +2 frascos)", EventPlayer.ActionDetail("Abrir cofre (2 PA): elixir (vida 40 → 100, +2 frascos)"));
        }

        // ---- Spanish texts ----
        [Test]
        public void OpenChest_ShortAndLong_Spanish()
        {
            var s = WithChest();
            var a = new GameAction(ActionKind.OpenChest, 0, null, null, 2);
            var opt = new DecisionOption('A', "Open chest", a, ActionKind.OpenChest);
            Assert.AreEqual("Abrir cofre", SpanishText.Short(opt, Names));
            Assert.AreEqual("Abrir cofre (2 PA): arma legendaria", SpanishText.Long(opt, s, C, Names));
            s.Chest = new Chest(Coord.Parse("c3"), ChestContent.Treasure);
            Assert.AreEqual("Abrir cofre (2 PA): tesoro, +150 puntos", SpanishText.Long(opt, s, C, Names));
            s.Chest = new Chest(Coord.Parse("c3"), ChestContent.Elixir);
            s.Fighters[0].Hp = 40; s.Fighters[0].Potions = 1;
            Assert.AreEqual("Abrir cofre (2 PA): elixir (vida 40 → 100, +1 frasco)", SpanishText.Long(opt, s, C, Names));
            Assert.AreEqual("Abrir cofre", SpanishText.Short(new DecisionOption('A', "Open chest", null, ActionKind.OpenChest), Names)); // kind-level
        }

        [Test]
        public void Notices_EachNewEvent_DisplayNames()
        {
            Assert.AreEqual("¡Ha aparecido un cofre! Contiene: arma legendaria · la llave está en f9",
                SpanishText.Notice(Ev(GameEventKind.ChestSpawned, -1, Coord.Parse("f9"), Coord.Parse("k12"), detail: "LegendaryWeapon"), Names, C));
            Assert.AreEqual("¡Ha aparecido un cofre! Contiene: tesoro · la llave está en a1",
                SpanishText.Notice(Ev(GameEventKind.ChestSpawned, -1, Coord.Parse("a1"), Coord.Parse("c3"), detail: "Treasure"), Names, C));
            Assert.AreEqual("Flash coge la llave", SpanishText.Notice(Ev(GameEventKind.KeyTaken, 1, to: Coord.Parse("f9")), Names, C));
            Assert.AreEqual("Flash suelta la llave", SpanishText.Notice(Ev(GameEventKind.KeyDropped, 1, to: Coord.Parse("f9")), Names, C));
            Assert.AreEqual("Flash abre el cofre: arma legendaria", SpanishText.Notice(Ev(GameEventKind.ChestOpened, 1, to: Coord.Parse("k12"), detail: "LegendaryWeapon"), Names, C));
            Assert.AreEqual("Flash abre el cofre: tesoro (+150)", SpanishText.Notice(Ev(GameEventKind.ChestOpened, 1, to: Coord.Parse("k12"), amount: 150, detail: "Treasure"), Names, C));
            Assert.AreEqual("Flash abre el cofre: elixir", SpanishText.Notice(Ev(GameEventKind.ChestOpened, 1, to: Coord.Parse("k12"), detail: "Elixir"), Names, C));
        }

        [Test]
        public void Notices_TheSeatedHumansOwnEvents_AreSecondPerson()
        {
            Assert.AreEqual("Coges la llave", SpanishText.Notice(Ev(GameEventKind.KeyTaken, 0), Names, C, humanId: 0));
            Assert.AreEqual("Sueltas la llave", SpanishText.Notice(Ev(GameEventKind.KeyDropped, 0), Names, C, humanId: 0));
            Assert.AreEqual("Abres el cofre: arma legendaria", SpanishText.Notice(Ev(GameEventKind.ChestOpened, 0, detail: "LegendaryWeapon"), Names, C, humanId: 0));
            Assert.AreEqual("Flash coge la llave", SpanishText.Notice(Ev(GameEventKind.KeyTaken, 1), Names, C, humanId: 0)); // someone else
            Assert.AreEqual("TÚ coge la llave", SpanishText.Notice(Ev(GameEventKind.KeyTaken, 0), Names, C)); // no human seated: plain name
        }

        [Test]
        public void Card_Effects_KeyAndLegendaryWeapon()
        {
            Assert.AreEqual("Lleva la llave", SpanishText.Effects(0, 0, 0, hasKey: true));
            Assert.AreEqual("Arma legendaria", SpanishText.Effects(0, 0, 0, legendary: true));
            Assert.AreEqual("Lleva la llave · Arma legendaria · Veneno 2 rondas", SpanishText.Effects(2, 0, 0, true, true));
            Assert.AreEqual("", SpanishText.Effects(0, 0, 0));
        }

        // ---- chest / key on the board (pure state) ----
        [Test]
        public void ChestLine_FollowsTheKeyUntilTheChestClears()
        {
            var st = new ChestState();
            Assert.IsNull(SpanishText.ChestLine(st, Names, humanId: 1));
            st.Apply(Ev(GameEventKind.ChestSpawned, -1, Coord.Parse("f9"), Coord.Parse("k12"), detail: "LegendaryWeapon"));
            Assert.AreEqual("Cofre: arma legendaria · llave en f9", SpanishText.ChestLine(st, Names, humanId: 1));
            st.Apply(Ev(GameEventKind.KeyTaken, 1));
            Assert.AreEqual("Cofre: arma legendaria · la lleva Flash", SpanishText.ChestLine(st, Names));
            Assert.AreEqual("Cofre: arma legendaria · la lleva Flash", SpanishText.ChestLine(st, Names, humanId: 0));
            Assert.AreEqual("Cofre: arma legendaria · la llevas tú", SpanishText.ChestLine(st, Names, humanId: 1));
            st.Apply(Ev(GameEventKind.KeyDropped, 1, to: Coord.Parse("g9")));
            Assert.AreEqual("Cofre: arma legendaria · llave en g9", SpanishText.ChestLine(st, Names, humanId: 1));
            st.Apply(Ev(GameEventKind.ChestOpened, 1));
            Assert.IsNull(SpanishText.ChestLine(st, Names, humanId: 1));
        }

        [Test]
        public void ChestState_Spawn_Carry_Drop_Open()
        {
            var st = new ChestState();
            Assert.IsNull(st.Chest);
            Assert.IsTrue(st.Apply(Ev(GameEventKind.ChestSpawned, -1, Coord.Parse("f9"), Coord.Parse("k12"), detail: "Elixir")));
            Assert.AreEqual(Coord.Parse("k12"), st.Chest); Assert.AreEqual(Coord.Parse("f9"), st.KeyCell);
            Assert.AreEqual(ChestContent.Elixir, st.Contents); Assert.AreEqual(-1, st.Carrier);

            st.Apply(Ev(GameEventKind.KeyTaken, 2, to: Coord.Parse("f9")));
            Assert.IsNull(st.KeyCell); Assert.AreEqual(2, st.Carrier); Assert.IsNotNull(st.Chest);

            st.Apply(Ev(GameEventKind.KeyDropped, 2, to: Coord.Parse("g9")));
            Assert.AreEqual(Coord.Parse("g9"), st.KeyCell); Assert.AreEqual(-1, st.Carrier);

            st.Apply(Ev(GameEventKind.KeyTaken, 1, to: Coord.Parse("g9")));
            Assert.AreEqual(1, st.Carrier);
            Assert.IsTrue(st.Apply(Ev(GameEventKind.ChestOpened, 1, to: Coord.Parse("k12"), detail: "Elixir")));
            Assert.IsNull(st.Chest); Assert.IsNull(st.KeyCell); Assert.AreEqual(-1, st.Carrier); // both vanish
        }

        [Test]
        public void ChestState_IgnoresOtherEvents_AndClears()
        {
            var st = new ChestState();
            Assert.IsFalse(st.Apply(Ev(GameEventKind.Moved, 0)));
            Assert.IsFalse(ChestState.IsChestEvent(GameEventKind.PrizeTaken));
            Assert.IsTrue(ChestState.IsChestEvent(GameEventKind.KeyDropped));
            st.Apply(Ev(GameEventKind.ChestSpawned, -1, Coord.Parse("a1"), Coord.Parse("b2"), detail: "Treasure"));
            st.Clear();
            Assert.IsNull(st.Chest); Assert.IsNull(st.KeyCell);
            Assert.IsNull(SpanishText.ChestLine(st, Names));
        }

        // ---- rounds ----
        [TestCase(" 015 ", false, false)] [TestCase("30", false, true)] [TestCase("", false, true)]
        [TestCase("", true, false)] [TestCase("3", true, false)] [TestCase("30", true, false)]
        public void ShouldSyncRoundsField_OnlyWhenUnfocusedAndDifferent(string text, bool focused, bool expected)
        {
            Assert.AreEqual(expected, MatchConfig.ShouldSyncRoundsField(text, 15, focused));
        }

        [TestCase("5", true, 5)] [TestCase("15", true, 15)] [TestCase("50", true, 50)] [TestCase(" 12 ", true, 12)]
        [TestCase("4", false, 0)] [TestCase("51", false, 0)] [TestCase("", false, 0)] [TestCase("abc", false, 0)] [TestCase("-5", false, 0)] [TestCase("1.5", false, 0)]
        public void ParseRounds_Range5To50(string text, bool ok, int expected)
        {
            Assert.AreEqual(ok, MatchConfig.ParseRounds(text, out var n));
            if (ok) Assert.AreEqual(expected, n);
        }

        [Test]
        public void MatchConfig_Rounds_Default15_InvalidTextKeepsTheValue()
        {
            var c = MatchConfig.Default(new string[0]);
            Assert.AreEqual(15, c.Rounds);
            Assert.IsTrue(c.TrySetRounds("30")); Assert.AreEqual(30, c.Rounds);
            Assert.IsFalse(c.TrySetRounds("99")); Assert.AreEqual(30, c.Rounds);
            Assert.IsFalse(c.TrySetRounds("x")); Assert.AreEqual(30, c.Rounds);
        }

        [Test]
        public void Rounds_SaveAndLoad_ViaSqlite_FallbackWhenMissingOrBad()
        {
            string db = Path.Combine(Path.GetTempPath(), "rounds-" + Guid.NewGuid().ToString("N") + ".db");
            try
            {
                Assert.AreEqual(15, MatchConfig.LoadRounds(db)); // nothing saved
                MatchConfig.SaveRounds(db, 30);
                Assert.AreEqual(30, MatchConfig.LoadRounds(db));
                using (var s = new SqliteSettings(db)) Assert.AreEqual("30", s.Get("match.maxRounds"));
                Assert.Throws<ArgumentOutOfRangeException>(() => MatchConfig.SaveRounds(db, 4));
                Assert.Throws<ArgumentOutOfRangeException>(() => MatchConfig.SaveRounds(db, 51));
                using (var s = new SqliteSettings(db)) s.Set("match.maxRounds", "abc");
                Assert.AreEqual(15, MatchConfig.LoadRounds(db));
                Assert.AreEqual(15, MatchConfig.LoadRounds(Path.GetTempPath())); // unreadable db: default, no exception
            }
            finally { foreach (var f in new[] { db, db + "-wal", db + "-shm" }) if (File.Exists(f)) File.Delete(f); }
        }
    }
}
