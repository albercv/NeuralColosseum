using System;
using System.Collections.Generic;
using System.Linq;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Grid;

namespace ArenaDecision.Live
{
    /// <summary>What a chosen action is for. Cofre = heading for the key/chest or opening the chest.</summary>
    public enum Intent { Atacar, Premio, Huir, Curarse, Detectar, Defenderse, Esperar, Acercarse, Cofre }

    /// <summary>Facts computed once from the state before the action (runner thread): they decide the intent and feed the Spanish sentence.</summary>
    public sealed class WhyFacts
    {
        public Intent Intent;
        public ActionKind Kind;
        public string Dest;                            // move: destination cell
        public PrizeKind? Prize; public int PrizeBefore, PrizeAfter;
        public bool ChestGoal, CarryingKey; public int ChestBefore, ChestAfter; public ChestContent? Opens; // key/chest steps (move); the chest's contents (OpenChest)
        public int RivalId = -1; public int RivalBefore, RivalAfter;
        public int DangerBefore, DangerAfter;
        public int TargetId = -1, Dmg, HpBefore, HpAfter, Points, Others, SelfDmg; // attack: first target; Others = rivals besides it a fireball hits; SelfDmg = what the caster takes from its own fireball
        public bool Kills, SelfKills, CuresPoison;
        public int Heal, Hp, Ap;
    }

    public static class IntentMap
    {
        /// <summary>Facts for a concrete action (null for kind-level options with no action: the target question that follows is the one counted). Never throws.</summary>
        public static WhyFacts Analyze(MatchState s, GameAction a, RulesConfig c)
        {
            try { return Analyze0(s, a, c); } catch (Exception) { return null; }
        }

        private static WhyFacts Analyze0(MatchState s, GameAction a, RulesConfig c)
        {
            if (s == null || a == null || c == null) return null;
            var me = s.Fighters[a.ActorId];
            var f = new WhyFacts { Kind = a.Kind, Hp = me.Hp, Ap = me.Ap };
            switch (a.Kind)
            {
                case ActionKind.Strike: case ActionKind.HeavyStrike: case ActionKind.Arrow: case ActionKind.Shove:
                {
                    var h = Outcome.Single(a, s, c);
                    f.Intent = Intent.Atacar; f.TargetId = h.Target.Id; f.Dmg = h.Dmg; f.HpBefore = h.Before; f.HpAfter = h.After; f.Kills = h.Kills; f.Points = h.Points(a.ActorId, c);
                    return f;
                }
                case ActionKind.Fireball:
                {
                    var hits = Outcome.Fireball(a, s, c);
                    var h = hits[0];
                    f.Intent = Intent.Atacar; f.TargetId = h.Target.Id; f.Dmg = h.Dmg; f.HpBefore = h.Before; f.HpAfter = h.After; f.Kills = h.Kills;
                    f.Points = hits.Sum(x => x.Points(a.ActorId, c));
                    f.Others = hits.Count(x => x.Target.Id != h.Target.Id && x.Target.Id != a.ActorId);
                    var self = hits.FirstOrDefault(x => x.Target.Id == a.ActorId && x.Target.Id != h.Target.Id);
                    if (self != null) { f.SelfDmg = self.Dmg; f.SelfKills = self.Kills; }
                    return f;
                }
                case ActionKind.Heal: f.Intent = Intent.Curarse; f.Heal = Math.Min(c.HealAmount, c.MaxHp - me.Hp); f.CuresPoison = me.PoisonRoundsLeft > 0; return f;
                case ActionKind.Detect: f.Intent = Intent.Detectar; return f;
                case ActionKind.Defend: f.Intent = Intent.Defenderse; return f;
                case ActionKind.Move: return Move(s, a, me, c, f);
                case ActionKind.OpenChest: f.Intent = Intent.Cofre; f.Opens = s.Chest?.Contents; return f;
                default: f.Intent = Intent.Esperar; return f;
            }
        }

        private static WhyFacts Move(MatchState s, GameAction a, Fighter me, RulesConfig c, WhyFacts f)
        {
            var dest = me.Pos.Step(a.Dir.Value);
            f.Dest = dest.Name;
            f.DangerBefore = Outcome.Danger(s, me, me.Pos, c);
            f.DangerAfter = Outcome.Danger(s, me, dest, c);
            if (PrizeHint.For(s, a) is PrizeHint ph) { f.Prize = ph.Prize.Kind; f.PrizeBefore = ph.Before; f.PrizeAfter = ph.After; }
            if (ChestHint.For(s, a) is ChestHint ch) { f.ChestGoal = true; f.CarryingKey = ch.Carrying; f.ChestBefore = ch.Before; f.ChestAfter = ch.After; }
            var h = MoveHint.For(s, a);
            if (h != null) { f.RivalId = h.Rival.Id; f.RivalBefore = h.Before; f.RivalAfter = h.After; }
            bool prizeCloser = f.Prize.HasValue && f.PrizeAfter < f.PrizeBefore, rivalCloser = h != null && h.After < h.Before, chestCloser = f.ChestGoal && f.ChestAfter < f.ChestBefore;
            // Closer to several targets: whichever is nearer after the move wins; ties go to Premio, then Cofre, then the rival.
            int best = Math.Min(prizeCloser ? f.PrizeAfter : int.MaxValue, Math.Min(chestCloser ? f.ChestAfter : int.MaxValue, rivalCloser ? h.After : int.MaxValue));
            f.Intent = prizeCloser && f.PrizeAfter == best ? Intent.Premio
                : chestCloser && f.ChestAfter == best ? Intent.Cofre
                : rivalCloser ? Intent.Acercarse
                : (h != null && h.After > h.Before) || f.DangerAfter < f.DangerBefore ? Intent.Huir
                : Intent.Esperar;
            return f;
        }

        /// <summary>Per-intent counts → percentages of the top `n` (rounded, zero counts skipped; ties keep enum order). Empty when there is nothing yet.</summary>
        public static List<KeyValuePair<Intent, int>> Distribution(int[] counts, int n = 3)
        {
            int total = counts == null ? 0 : counts.Sum();
            if (total == 0) return new List<KeyValuePair<Intent, int>>();
            return counts.Select((k, i) => new KeyValuePair<Intent, int>((Intent)i, k)).Where(p => p.Value > 0)
                .OrderByDescending(p => p.Value).ThenBy(p => (int)p.Key).Take(n)
                .Select(p => new KeyValuePair<Intent, int>(p.Key, (int)Math.Round(100.0 * p.Value / total, MidpointRounding.AwayFromZero))).ToList();
        }
    }
}
