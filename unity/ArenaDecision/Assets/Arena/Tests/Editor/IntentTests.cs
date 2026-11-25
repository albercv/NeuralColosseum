using System.Linq;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Grid;
using ArenaDecision.Live;
using NUnit.Framework;

namespace ArenaDecision.EditorTests
{
    public class IntentTests
    {
        private static readonly RulesConfig C = RulesConfig.Default;
        private static readonly string[] Names = { "Tevo", "Flash", "Ana" };

        // Three rows of 30 cells: a rival 25 columns away cannot hurt (strike budget 8 steps, arrow range 5).
        private static MatchState State(string me, string rival) => MatchState.ForTest(
            ArenaMap.FromAscii("..............................", "..............................", ".............................."), ("TEVO", me), ("FLASH", rival));

        private static GameAction Act(ActionKind k, Direction? d = null, int? t = null) => new GameAction(k, 0, d, t, 1);
        private static WhyFacts F(MatchState s, GameAction a) => IntentMap.Analyze(s, a, C);
        private static string Why(MatchState s, GameAction a, double p = 1) => SpanishText.Why(F(s, a), Names, p);

        [Test] public void Move_TowardPrize_IsPremioEvenWhenAlsoTowardRival()
        {
            var s = State("a1", "z1"); s.Prizes.Add(new Prize(Coord.Parse("e1"), PrizeKind.Crystal));
            Assert.AreEqual(Intent.Premio, F(s, Act(ActionKind.Move, Direction.East)).Intent);
            Assert.AreEqual("Se mueve a b1: se acerca al cristal (4 → 3) y ningún rival le alcanza allí", Why(s, Act(ActionKind.Move, Direction.East)));
        }

        [Test] public void Move_TowardRivalOnly_IsAcercarse()
        {
            var s = State("a1", "z1");
            Assert.AreEqual(Intent.Acercarse, F(s, Act(ActionKind.Move, Direction.East)).Intent);
            Assert.AreEqual("Se mueve a b1: se acerca a Flash (25 → 24) y ningún rival le alcanza allí", Why(s, Act(ActionKind.Move, Direction.East)));
        }

        [Test] public void Move_AwayFromRival_IsHuir()
        {
            var s = State("m1", "i1");
            Assert.AreEqual(Intent.Huir, F(s, Act(ActionKind.Move, Direction.East)).Intent);
            Assert.AreEqual("Se mueve a n1: se aleja de Flash (4 → 5), pero 1 rival puede atacarle allí · seguridad 71 %", Why(s, Act(ActionKind.Move, Direction.East), 0.71));
        }

        [Test] public void Move_PrizeBeatsRival()
        {
            var s = State("m1", "z1"); s.Prizes.Add(new Prize(Coord.Parse("a1"), PrizeKind.Potion)); // west is closer to the prize, east is closer to the rival
            Assert.AreEqual(Intent.Premio, F(s, Act(ActionKind.Move, Direction.West)).Intent);
            Assert.AreEqual(Intent.Acercarse, F(s, Act(ActionKind.Move, Direction.East)).Intent);
        }

        [Test] public void Move_WithNoRivalAndNothingToWin_IsEsperar()
        {
            var s = State("a1", "z1"); s.Fighters[1].Alive = false;
            Assert.AreEqual(Intent.Esperar, F(s, Act(ActionKind.Move, Direction.East)).Intent);
            Assert.AreEqual("Se mueve a b1: no se acerca a nada y ningún rival le alcanza allí", Why(s, Act(ActionKind.Move, Direction.East)));
        }

        [Test] public void Attacks_AreAtacar_WithExactSentences()
        {
            var s = State("c2", "d2");
            foreach (var k in new[] { ActionKind.Strike, ActionKind.HeavyStrike, ActionKind.Arrow, ActionKind.Shove, ActionKind.Fireball })
                Assert.AreEqual(Intent.Atacar, F(s, Act(k, k == ActionKind.Shove ? Direction.East : (Direction?)null, 1)).Intent, k.ToString());
            Assert.AreEqual("Golpea a Flash: 12 de daño (Flash 100 → 88), +12 puntos", Why(s, Act(ActionKind.Strike, null, 1)));
            Assert.AreEqual("Dispara a Flash: 9 de daño (Flash 100 → 91), +9 puntos", Why(s, Act(ActionKind.Arrow, null, 1)));
            Assert.AreEqual("Empuja a Flash: 4 de daño (Flash 100 → 96), +4 puntos", Why(s, Act(ActionKind.Shove, Direction.East, 1)));
            Assert.AreEqual("Bola de fuego sobre Flash: 14 de daño (Flash 100 → 86), +14 puntos, alcanza a 1 más · seguridad 40 %", Why(s, Act(ActionKind.Fireball, null, 1), 0.4)); // the caster stands in the blast
            s.Fighters[1].Hp = 22;
            Assert.AreEqual("Golpe pesado a Flash: lo elimina, +72 puntos", Why(s, Act(ActionKind.HeavyStrike, null, 1)));
        }

        [Test] public void NonMoveKinds_AndTheirSentences()
        {
            var s = State("c2", "z1"); s.Fighters[0].Hp = 22; s.Fighters[0].Ap = 6;
            Assert.AreEqual(Intent.Curarse, F(s, Act(ActionKind.Heal)).Intent);
            Assert.AreEqual("Se cura: +25 de vida (estaba en 22)", Why(s, Act(ActionKind.Heal)));
            Assert.AreEqual(Intent.Detectar, F(s, Act(ActionKind.Detect)).Intent);
            Assert.AreEqual(Intent.Defenderse, F(s, Act(ActionKind.Defend)).Intent);
            Assert.AreEqual(Intent.Esperar, F(s, Act(ActionKind.EndTurn)).Intent);
            Assert.AreEqual("Termina el turno con 6 PA sin usar", Why(s, Act(ActionKind.EndTurn)));
            s.Fighters[0].Ap = 0;
            Assert.AreEqual("Termina el turno", Why(s, Act(ActionKind.EndTurn)));
        }

        [Test] public void OddInput_GivesNoFactsAndNeverThrows()
        {
            var s = State("c2", "d2");
            Assert.IsNull(IntentMap.Analyze(null, Act(ActionKind.Strike, null, 1), C));
            Assert.IsNull(IntentMap.Analyze(s, null, C)); // kind-level option: no action
            Assert.IsNull(F(s, Act(ActionKind.Strike, null, 9)));  // target out of range
            Assert.IsNull(F(s, Act(ActionKind.Move)));              // move without direction
            Assert.IsNull(SpanishText.Why(null, Names, 1));
        }

        [Test] public void Distribution_TopThreeRoundedAndTieOrdered()
        {
            var c = new int[9]; c[(int)Intent.Atacar] = 6; c[(int)Intent.Premio] = 11; c[(int)Intent.Huir] = 3;
            Assert.AreEqual("premios 55 % · ataque 30 % · huida 15 %", SpanishText.Strategy(c));
            c = new int[9]; c[(int)Intent.Huir] = 1; c[(int)Intent.Esperar] = 1; c[(int)Intent.Atacar] = 1; c[(int)Intent.Curarse] = 1;
            Assert.AreEqual("ataque 25 % · huida 25 % · curación 25 %", SpanishText.Strategy(c)); // 4th (espera) cut, enum order breaks ties
            Assert.AreEqual("", SpanishText.Strategy(new int[9]));
            Assert.AreEqual("", SpanishText.Strategy(null));
        }
    }
}
