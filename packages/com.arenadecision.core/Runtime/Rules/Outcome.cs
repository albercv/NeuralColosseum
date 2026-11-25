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
        public Hit(Fighter target, int dmg) { Target = target; Dmg = dmg; Before = target.Hp; After = target.Hp - dmg; }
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
                case ActionKind.Shove: return HitOn(t, Rules.Weapon(me, c.ShoveDamage), false);
                default: return null;
            }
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
            foreach (var r in s.Alive)
            {
                if (r.Id == me.Id) continue;
                int man = r.Pos.Manhattan(cell);
                if (man >= c.ArrowMinRange && man <= c.ArrowMaxRange && c.ArrowCost <= c.ActionPoints && LineOfSight.Clear(s.Map, r.Pos, cell)) { n++; continue; }
                if (budget < 0) continue;
                var d = MapGenerator.Distances(s.Map, r.Pos, s.Chest?.Pos);
                foreach (var nb in new[] { new Coord(cell.X + 1, cell.Y), new Coord(cell.X - 1, cell.Y), new Coord(cell.X, cell.Y + 1), new Coord(cell.X, cell.Y - 1) })
                    if (s.Map.InBounds(nb) && d[nb.X, nb.Y] >= 0 && d[nb.X, nb.Y] <= budget) { n++; break; }
            }
            return n;
        }
    }
}
