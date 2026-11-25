#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ArenaDecision.Core.Game;

namespace ArenaDecision.Core.Prompt
{
    public static class FichaBuilder
    {
        public const int MaxChars = 4800;
        public const int MaxLast = 6;

        public static string RulesPrefix(RulesConfig c)
        {
            return "RULES\n"
                + "You control one fighter in a grid arena, free-for-all.\n"
                + "GOAL: win the match in as few rounds as possible: eliminate every rival. The match ends after round " + c.MaxRounds
                + ". Every AP you leave unused and every move that does not bring you closer to a rival is wasted. Points: damage dealt "
                + c.PointsPerDamage + " per hp, kill +" + c.KillPoints + ", last standing +" + c.LastStandingPoints + ".\n"
                + "Each turn you have " + c.ActionPoints + " AP. Distances are Manhattan. Steps = shortest walking path around walls.\n"
                + "Move " + c.MoveCost + " AP. Strike " + c.StrikeCost + " AP, " + c.StrikeDamage + " dmg, adjacent. Heavy strike " + c.HeavyStrikeCost + " AP, "
                + c.HeavyStrikeDamage + " dmg, adjacent. Arrow " + c.ArrowCost + " AP, " + c.ArrowDamage + " dmg, distance " + c.ArrowMinRange + "-" + c.ArrowMaxRange
                + ", walls block arrows.\n"
                + "Fireball " + c.FireballCost + " AP, " + c.FireballDamage + " dmg, distance up to " + c.FireballMaxRange
                + ", 3x3 area hits everyone in it including you, and burns (-" + c.BurnDamage + " hp for " + c.BurnTurns + " turns); cooldown "
                + c.FireballCooldownRounds + " rounds.\n"
                + "Shove " + c.ShoveCost + " AP, " + c.ShoveDamage + " dmg, adjacent, pushes " + c.ShoveDistance + " cells; stops at walls, fighters and the edge.\n"
                + "Defend " + c.DefendCost + " AP: halves damage until your next turn, except heavy strike.\n"
                + "Heal " + c.HealCost + " AP: +" + c.HealAmount + " hp, uses a potion.\n"
                + "Table: dist = distance to rival; hit_you = damage that rival did to you; you_hit = damage you did to it.\n";
        }

        public static string Build(MatchState s, int fighterId, RulesConfig c)
        {
            var me = s.Fighters[fighterId];
            var head = new StringBuilder(RulesPrefix(c));
            head.Append("R").Append(s.Round).Append(" of ").Append(c.MaxRounds).Append(" · you are ").Append(me.Name).Append(" at ").Append(me.Pos.Name)
                .Append(" · hp ").Append(me.Hp).Append(" · AP ").Append(me.Ap).Append("/").Append(c.ActionPoints)
                .Append(" · potions ").Append(me.Potions).Append('\n');

            var st = new List<string>();
            if (me.Defending) st.Add("defending");
            if (me.BurnTurnsLeft > 0) st.Add("burning (" + me.BurnTurnsLeft + " turns left)");
            st.Add(s.Round >= me.FireballReadyRound ? "fireball ready" : "fireball ready in R" + me.FireballReadyRound);
            head.Append("STATUS: ").Append(string.Join(", ", st)).Append('\n');

            head.Append("RIVAL  pos  hp  dist  hit_you  you_hit  state\n");
            foreach (var r in s.Fighters.Where(f => f.Id != me.Id))
            {
                if (!r.Alive) { head.Append(r.Name).Append("  eliminated\n"); continue; }
                var flags = new List<string>();
                if (r.Defending) flags.Add("DEFENDING");
                if (r.BurnTurnsLeft > 0) flags.Add("BURNING");
                me.DamageTakenFrom.TryGetValue(r.Id, out int hitYou);
                me.DamageDealtTo.TryGetValue(r.Id, out int youHit);
                head.Append(r.Name).Append("  ").Append(r.Pos.Name).Append("  ").Append(r.Hp).Append("  ").Append(me.Pos.Manhattan(r.Pos))
                    .Append("  ").Append(hitYou).Append("  ").Append(youHit).Append("  ")
                    .Append(flags.Count == 0 ? "-" : string.Join(",", flags)).Append('\n');
            }

            var last = s.Events.Where(e => (e.ActorId == me.Id || e.TargetId == me.Id) && Line(s, me.Id, e) != null)
                .Select(e => Line(s, me.Id, e)!).ToList();
            if (last.Count > MaxLast) last = last.GetRange(last.Count - MaxLast, MaxLast);

            // Drop the oldest LAST lines until the ficha fits the budget.
            while (true)
            {
                string text = head + (last.Count == 0 ? "LAST: none" : "LAST:\n" + string.Join("\n", last));
                if (text.Length <= MaxChars || last.Count == 0) return text;
                last.RemoveAt(0);
            }
        }

        private static string? Line(MatchState s, int me, GameEvent e)
        {
            string Who(int? id) => id == me ? "you" : id.HasValue && id.Value >= 0 && id.Value < s.Fighters.Count ? s.Fighters[id.Value].Name : "fire";
            string r = "R" + e.Round + " ";
            switch (e.Kind)
            {
                case GameEventKind.Moved: return r + Who(e.ActorId) + " " + e.From + "->" + e.To;
                case GameEventKind.Damaged: return r + Who(e.ActorId) + " " + e.Detail + "->" + Who(e.TargetId) + " -" + e.Amount;
                case GameEventKind.Pushed: return r + Who(e.ActorId) + " shoved " + Who(e.TargetId) + " " + e.From + "->" + e.To;
                case GameEventKind.Defended: return r + Who(e.ActorId) + " defended";
                case GameEventKind.Healed: return r + Who(e.ActorId) + " healed +" + e.Amount;
                case GameEventKind.Burned: return r + Who(e.ActorId) + " burned " + Who(e.TargetId);
                case GameEventKind.Eliminated: return r + Who(e.TargetId) + " eliminated by " + Who(e.ActorId);
                default: return null;
            }
        }
    }
}
