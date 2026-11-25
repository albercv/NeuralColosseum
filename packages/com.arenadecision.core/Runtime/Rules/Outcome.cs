#nullable enable
using System.Collections.Generic;
using System.Linq;
using ArenaDecision.Core.Grid;

namespace ArenaDecision.Core.Game
{
    /// <summary>What one hit does to one fighter, computed like Rules.DealDamage (defend halves unless ignored, capped at the target's hp).</summary>
    public sealed class Hit
    {
        public Fighter Target { get; }
        public int Dmg { get; }
        public int Before { get; }
        public int After { get; }
        public bool Kills => After == 0;
        /// <summary>Part of Dmg that came from a known spikes trap under a shoved fighter (0 otherwise).</summary>
        public int SpikesDmg { get; }
        /// <summary>A known poison trap under a shoved fighter that survives the hit.</summary>
        public bool Poisons { get; }
        public Hit(Fighter target, int dmg, int spikesDmg = 0, bool poisons = false)
        { Target = target; Dmg = dmg; Before = target.Hp; After = target.Hp - dmg; SpikesDmg = spikesDmg; Poisons = poisons; }
        /// <summary>Points the actor earns: nothing for hurting itself.</summary>
        public int Points(int actorId, RulesConfig c) =>
            Target.Id == actorId ? 0 : Dmg * c.PointsPerDamage + (Kills ? c.KillPoints : 0);
    }

    /// <summary>Pure outcome maths shared by the English option text and the Spanish pad: the game computes, the model chooses.</summary>
    public static class Outcome
    {
        public static Hit HitOn(Fighter target, int raw, bool ignoresDefense) =>
            new Hit(target, System.Math.Min(target.Defending && !ignoresDefense ? raw / 2 : raw, target.Hp));

        /// <summary>The hit of a single-target attack (strike, heavy strike, arrow, shove), or null for other kinds.</summary>
        public static Hit? Single(GameAction a, MatchState s, RulesConfig c)
        {
            if (!a.TargetId.HasValue) return null;
            var t = s.Fighters[a.TargetId.Value];
            var me = s.Fighters[a.ActorId]; // a legendary weapon doubles the weapon attacks
            switch (a.Kind)
            {
                case ActionKind.Strike: return HitOn(t, Rules.Weapon(me, c.StrikeDamage), false);
                case ActionKind.HeavyStrike: return HitOn(t, Rules.Weapon(me, c.HeavyStrikeDamage), true);
                case ActionKind.Arrow: return HitOn(t, Rules.Weapon(me, c.ArrowDamage), false);
                case ActionKind.Shove: return Shove(a, s, t, c);
                default: return null;
            }
        }

        // A shove also triggers the landing trap, but only a trap the actor knows is counted: an unknown one must stay invisible.
        private static Hit Shove(GameAction a, MatchState s, Fighter t, RulesConfig c)
        {
            var h = HitOn(t, Rules.Weapon(s.Fighters[a.ActorId], c.ShoveDamage), false);
            if (h.Kills || !a.Dir.HasValue) return h;
            var land = Rules.ShoveLanding(s, t, a.Dir.Value, c);
            var trap = land == t.Pos ? null : s.Traps.FirstOrDefault(x => x.Pos == land && s.Fighters[a.ActorId].Knows(x));
            if (trap == null) return h;
            if (trap.Kind == TrapKind.Spikes) return new Hit(t, h.Dmg + System.Math.Min(c.SpikesDamage, h.After), System.Math.Min(c.SpikesDamage, h.After));
            return trap.Kind == TrapKind.Poison ? new Hit(t, h.Dmg, 0, true) : h;
        }

        /// <summary>Everyone alive in the 3x3 around the target: the target first, then the actor, then by id.</summary>
        public static List<Hit> Fireball(GameAction a, MatchState s, RulesConfig c)
        {
            var t = s.Fighters[a.TargetId!.Value];
            return s.Alive.Where(f => f.Pos.Chebyshev(t.Pos) <= 1)
                .OrderBy(f => f.Id != t.Id).ThenBy(f => f.Id != a.ActorId).ThenBy(f => f.Id)
                .Select(f => HitOn(f, c.FireballDamage, false)).ToList();
        }

        /// <summary>How many alive rivals of `me` could hurt a fighter standing on `cell` next turn with full AP: a strike (walk to a neighbour cell, walls block, fighters do not) or an arrow. Fireball ignored.</summary>
        public static int Danger(MatchState s, Fighter me, Coord cell, RulesConfig c)
        {
            int budget = c.ActionPoints - c.StrikeCost;
            int n = 0;
            int[,]? d = null; // one BFS from the cell serves every rival (distances are symmetric)
            foreach (var r in s.Alive)
            {
                if (r.Id == me.Id) continue;
                int man = r.Pos.Manhattan(cell);
                if (man >= c.ArrowMinRange && man <= c.ArrowMaxRange && c.ArrowCost <= c.ActionPoints && LineOfSight.Clear(s.Map, r.Pos, cell)) { n++; continue; }
                if (budget < 0) continue;
                d ??= MapGenerator.Distances(s.Map, cell, s.Chest?.Pos);
                int k = d[r.Pos.X, r.Pos.Y]; // the cell is floor, so the best neighbour is one step closer
                if (k >= 1 && k - 1 <= budget) n++;
            }
            return n;
        }
    }
}
