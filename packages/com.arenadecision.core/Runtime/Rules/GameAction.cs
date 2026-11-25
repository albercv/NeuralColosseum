#nullable enable
using System;
using System.Linq;
using ArenaDecision.Core.Grid;

namespace ArenaDecision.Core.Game
{
    public sealed class GameAction
    {
        public ActionKind Kind { get; }
        public Direction? Dir { get; }
        public int? TargetId { get; }
        public int Cost { get; }
        /// <summary>Acting fighter; needed by Describe. Ignored by SameAs.</summary>
        public int ActorId { get; }

        public GameAction(ActionKind kind, int actorId, Direction? dir, int? targetId, int cost)
        {
            Kind = kind; ActorId = actorId; Dir = dir; TargetId = targetId; Cost = cost;
        }

        public bool SameAs(GameAction other) =>
            other != null && Kind == other.Kind && Dir == other.Dir && TargetId == other.TargetId;

        public string Describe(MatchState s) => Describe(s, RulesConfig.Default);

        public string Describe(MatchState s, RulesConfig c)
        {
            var actor = s.Fighters[ActorId];
            Fighter? t = TargetId.HasValue ? s.Fighters[TargetId.Value] : null;
            string d = Dir.HasValue ? Dir.Value.ToString().ToLowerInvariant() : "";
            switch (Kind)
            {
                case ActionKind.Move:
                    return "Move " + d + " (to " + actor.Pos.Step(Dir!.Value).Name + ")" + MoveHints(s, actor, c) + TrapWarning(s, actor, actor.Pos.Step(Dir!.Value));
                case ActionKind.Strike:
                    return "Strike " + t!.Name + " (" + Cost + " AP"
                        + (t.Defending ? " - " + t.Name + " is defending, half damage" : "") + HitText(s, c) + ")";
                case ActionKind.HeavyStrike:
                    return "Heavy strike " + t!.Name + " (" + Cost + " AP, ignores defense" + HitText(s, c) + ")";
                case ActionKind.Shove:
                {
                    var land = Rules.ShoveLanding(s, t!, Dir!.Value, c);
                    bool dies = Outcome.HitOn(t!, Rules.Weapon(actor, c.ShoveDamage), false).Kills; // a target killed by the shove itself is not pushed
                    var prize = land != t!.Pos ? s.Prizes.FirstOrDefault(x => x.Pos == land) : null;
                    return "Shove " + t!.Name + " " + d + " (" + Cost + " AP" + (dies ? "" : ", lands on " + land.Name + (land != t.Pos ? TrapWarning(s, actor, land) : "")
                        + (prize != null ? " - " + t.Name + " takes the " + prize.Kind.ToString().ToLowerInvariant() : "")
                        + (land != t.Pos && s.KeyPos == land ? " - " + t.Name + " takes the key" : "")) + HitText(s, c) + ")";
                }
                case ActionKind.Arrow:
                    return "Arrow at " + t!.Name + " (" + Cost + " AP, distance " + actor.Pos.Manhattan(t.Pos) + HitText(s, c) + ")";
                case ActionKind.Fireball:
                {
                    var also = s.Alive.Where(f => f.Id != t!.Id && f.Pos.Chebyshev(t.Pos) <= 1)
                        .OrderBy(f => f.Id != actor.Id).ThenBy(f => f.Id)
                        .Select(f => f.Id == actor.Id ? "you" : f.Name).ToList();
                    return "Fireball centered on " + t!.Name + " (" + Cost + " AP"
                        + (also.Count > 0 ? ", also hits: " + string.Join(", ", also) : "") + FireballText(s, c) + ")";
                }
                case ActionKind.Defend:
                    return "Defend (" + Cost + " AP, half damage until your next turn)";
                case ActionKind.Heal:
                    return "Heal (" + Cost + " AP" + (Math.Min(c.HealAmount, c.MaxHp - actor.Hp) > 0 ? ", +" + Math.Min(c.HealAmount, c.MaxHp - actor.Hp) + " hp" : "") + (actor.PoisonRoundsLeft > 0 ? ", cures poison" : "") + ", potions left " + (actor.Potions - 1) + ")";
                case ActionKind.OpenChest:
                    return "Open chest (" + Cost + " AP): " + ChestText.Option(s.Chest!.Contents, c, actor);
                case ActionKind.Detect:
                    return "Detect traps (" + Cost + " AP, reveals traps within " + c.DetectRange + " cells)";
                default:
                    return actor.Ap > 0 ? "End turn (" + actor.Ap + " AP left unused)" : "End turn";
            }
        }

        // " - KNOWN TRAP: spikes" when the cell holds a trap the actor knows; hidden traps are never named.
        private static string TrapWarning(MatchState s, Fighter actor, Coord cell)
        {
            var tr = s.Traps.FirstOrDefault(x => x.Pos == cell && actor.Knows(x));
            return tr == null ? "" : " - KNOWN TRAP: " + tr.Kind.ToString().ToLowerInvariant();
        }

        // ": 6 dmg, KEV hp 30 -> 24, +6 points" (kill: "hp 6 -> 0, ELIMINATES KEV, +56 points").
        private string HitText(MatchState s, RulesConfig c)
        {
            var h = Outcome.Single(this, s, c)!;
            return ": " + h.Dmg + " dmg" + (h.SpikesDmg > 0 ? " (" + (h.Dmg - h.SpikesDmg) + " shove + " + h.SpikesDmg + " spikes)" : "") + ", " + h.Target.Name + " hp " + h.Before + " -> " + h.After
                + (h.Kills ? ", ELIMINATES " + h.Target.Name : "") + (c.ModelsKnowPoints ? PointsSuffix(h.Points(ActorId, c)) : "")
                + (h.Poisons ? ", then poisoned (-" + c.PoisonDamage + " hp per round for " + c.PoisonRounds + " rounds)" : "");
        }

        // ": KEV -14 (hp 30 -> 16), you -14 (hp 61 -> 47), +14 points, burns 2 rounds"
        private string FireballText(MatchState s, RulesConfig c)
        {
            var hits = Outcome.Fireball(this, s, c);
            var parts = hits.Select(h => (h.Target.Id == ActorId ? "you" : h.Target.Name) + " -" + h.Dmg + " (hp " + h.Before + " -> " + h.After
                + (h.Kills ? (h.Target.Id == ActorId ? ", you die" : ", ELIMINATES " + h.Target.Name) : "") + ")");
            return ": " + string.Join(", ", parts) + (c.ModelsKnowPoints ? PointsSuffix(hits.Sum(h => h.Points(ActorId, c))) : "")
                + (hits.Any(h => !h.Kills) ? ", burns " + c.BurnTurns + (c.BurnTurns == 1 ? " round" : " rounds") : "");
        }

        private static string PointsSuffix(int points) => points == 0 ? "" : ", " + points.ToString("+0;-0") + " points";

        private string MoveHints(MatchState s, Fighter actor, RulesConfig c)
        {
            var parts = new System.Collections.Generic.List<string>();
            if (MoveHint.For(s, this) is MoveHint h) parts.Add(HintText(h.Rival.Name, h.Before, h.After));
            var dest = actor.Pos.Step(Dir!.Value);
            if (PrizeHint.For(s, this) is PrizeHint ph) parts.Add(HintText(ph.Prize.Kind.ToString().ToLowerInvariant() + " at " + ph.Prize.Pos.Name, ph.Before, ph.After));
            // Key on the floor: head for it; carrying it: head for the chest.
            if (ChestHint.For(s, this) is ChestHint ch) parts.Add(HintText((ch.Carrying ? "the chest at " : "the key at ") + ch.Goal.Name, ch.Before, ch.After));
            int danger = Outcome.Danger(s, actor, dest, c);
            parts.Add(danger == 0 ? "no rival can reach you there" : danger + (danger == 1 ? " rival" : " rivals") + " can attack you there");
            return " - " + string.Join("; ", parts);
        }

        private static string HintText(string what, int before, int after) =>
            after < before ? "closer to " + what + ": " + before + " -> " + after + " steps"
            : after > before ? "away from " + what + ": " + before + " -> " + after + " steps"
            : "same distance to " + what + ": " + before + " steps";
    }

    /// <summary>Path-step change a Move makes towards the nearest alive rival (by steps from the actor's current cell, ties to the lower id).</summary>
    public sealed class MoveHint
    {
        public Fighter Rival { get; }
        public int Before { get; }
        public int After { get; }
        private MoveHint(Fighter rival, int before, int after) { Rival = rival; Before = before; After = after; }

        public static MoveHint? For(MatchState s, GameAction move)
        {
            if (move.Kind != ActionKind.Move || !move.Dir.HasValue) return null;
            var actor = s.Fighters[move.ActorId];
            var fromActor = MapGenerator.Distances(s.Map, actor.Pos, s.Chest?.Pos); // one BFS ranks every rival
            Fighter? best = null; int bestSteps = 0;
            foreach (var r in s.Fighters)
            {
                if (r.Id == actor.Id || !r.Alive) continue;
                int d = fromActor[r.Pos.X, r.Pos.Y];
                if (d >= 0 && (best == null || d < bestSteps)) { best = r; bestSteps = d; }
            }
            if (best == null) return null;
            var dest = actor.Pos.Step(move.Dir.Value);
            if (!s.Map.InBounds(dest)) return null;
            int after = MapGenerator.Distances(s.Map, best.Pos, s.Chest?.Pos)[dest.X, dest.Y]; // steps from the rival: symmetric
            return after < 0 ? null : new MoveHint(best, bestSteps, after);
        }
    }

    /// <summary>Path-step change a Move makes towards the nearest prize (by steps from the actor's cell, ties by column then row).</summary>
    public sealed class PrizeHint
    {
        public Prize Prize { get; }
        public int Before { get; }
        public int After { get; }
        private PrizeHint(Prize p, int before, int after) { Prize = p; Before = before; After = after; }

        public static PrizeHint? For(MatchState s, GameAction move)
        {
            if (move.Kind != ActionKind.Move || !move.Dir.HasValue || s.Prizes.Count == 0) return null;
            var actor = s.Fighters[move.ActorId];
            var dest = actor.Pos.Step(move.Dir.Value);
            if (!s.Map.InBounds(dest)) return null;
            var from = MapGenerator.Distances(s.Map, actor.Pos, s.Chest?.Pos);
            var p = s.Prizes.Where(x => from[x.Pos.X, x.Pos.Y] >= 0)
                .OrderBy(x => from[x.Pos.X, x.Pos.Y]).ThenBy(x => x.Pos.X).ThenBy(x => x.Pos.Y).FirstOrDefault();
            if (p == null) return null;
            int after = MapGenerator.Distances(s.Map, p.Pos, s.Chest?.Pos)[dest.X, dest.Y];
            return after < 0 ? null : new PrizeHint(p, from[p.Pos.X, p.Pos.Y], after);
        }
    }

    /// <summary>Path-step change a Move makes towards the key on the floor, or the chest when the actor carries the key (the chest cell is blocked: steps to a cell next to it).</summary>
    public sealed class ChestHint
    {
        public Coord Goal { get; }
        public bool Carrying { get; }
        public int Before { get; }
        public int After { get; }
        private ChestHint(Coord g, bool carrying, int before, int after) { Goal = g; Carrying = carrying; Before = before; After = after; }

        public static ChestHint? For(MatchState s, GameAction move)
        {
            if (move.Kind != ActionKind.Move || !move.Dir.HasValue) return null;
            var actor = s.Fighters[move.ActorId];
            var dest = actor.Pos.Step(move.Dir.Value);
            bool carrying = s.KeyCarrierId == actor.Id;
            Coord? goal = carrying ? s.Chest?.Pos : s.KeyPos;
            if (!(goal is Coord g) || !s.Map.InBounds(dest)) return null;
            var d = MapGenerator.Distances(s.Map, g, s.Chest?.Pos); // symmetric: steps from the goal
            int off = carrying ? 1 : 0;
            int before = d[actor.Pos.X, actor.Pos.Y], after = d[dest.X, dest.Y];
            if (before < 0 || after < 0) return null;
            return new ChestHint(g, carrying, System.Math.Max(0, before - off), System.Math.Max(0, after - off));
        }
    }
}
