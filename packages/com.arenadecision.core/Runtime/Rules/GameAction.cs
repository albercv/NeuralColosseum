#nullable enable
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
                    return "Move " + d + " (to " + actor.Pos.Step(Dir!.Value).Name + ")" + MoveHints(s, actor) + TrapWarning(s, actor, actor.Pos.Step(Dir!.Value));
                case ActionKind.Strike:
                    return "Strike " + t!.Name + " (" + Cost + " AP)"
                        + (t.Defending ? " - " + t.Name + " is defending, half damage" : "");
                case ActionKind.HeavyStrike:
                    return "Heavy strike " + t!.Name + " (" + Cost + " AP, ignores defense)";
                case ActionKind.Shove:
                {
                    var land = Rules.ShoveLanding(s, t!, Dir!.Value, c);
                    return "Shove " + t!.Name + " " + d + " (" + Cost + " AP, lands on " + land.Name + (land != t.Pos ? TrapWarning(s, actor, land) : "") + ")";
                }
                case ActionKind.Arrow:
                    return "Arrow at " + t!.Name + " (" + Cost + " AP, distance " + actor.Pos.Manhattan(t.Pos) + ")";
                case ActionKind.Fireball:
                {
                    var also = s.Alive.Where(f => f.Id != t!.Id && f.Pos.Chebyshev(t.Pos) <= 1)
                        .OrderBy(f => f.Id != actor.Id).ThenBy(f => f.Id)
                        .Select(f => f.Id == actor.Id ? "you" : f.Name).ToList();
                    return "Fireball centered on " + t!.Name + " (" + Cost + " AP"
                        + (also.Count > 0 ? ", also hits: " + string.Join(", ", also) : "") + ")";
                }
                case ActionKind.Defend:
                    return "Defend (" + Cost + " AP, half damage until your next turn)";
                case ActionKind.Heal:
                    return "Heal (" + Cost + " AP" + (actor.Hp < c.MaxHp || actor.PoisonRoundsLeft == 0 ? ", +" + c.HealAmount + " hp" : "") + (actor.PoisonRoundsLeft > 0 ? ", cures poison" : "") + ", potions left " + (actor.Potions - 1) + ")";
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

        private string MoveHints(MatchState s, Fighter actor)
        {
            var parts = new System.Collections.Generic.List<string>();
            if (MoveHint.For(s, this) is MoveHint h) parts.Add(HintText(h.Rival.Name, h.Before, h.After));
            var dest = actor.Pos.Step(Dir!.Value);
            if (s.Map.InBounds(dest) && s.Prizes.Count > 0)
            {
                var from = MapGenerator.Distances(s.Map, actor.Pos);
                var p = s.Prizes.Where(x => from[x.Pos.X, x.Pos.Y] >= 0)
                    .OrderBy(x => from[x.Pos.X, x.Pos.Y]).ThenBy(x => x.Pos.X).ThenBy(x => x.Pos.Y).FirstOrDefault();
                if (p != null)
                {
                    int after = MapGenerator.Distances(s.Map, p.Pos)[dest.X, dest.Y];
                    if (after >= 0) parts.Add(HintText(p.Kind.ToString().ToLowerInvariant() + " at " + p.Pos.Name, from[p.Pos.X, p.Pos.Y], after));
                }
            }
            return parts.Count == 0 ? "" : " - " + string.Join("; ", parts);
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
            var fromActor = MapGenerator.Distances(s.Map, actor.Pos); // one BFS ranks every rival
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
            int after = MapGenerator.Distances(s.Map, best.Pos)[dest.X, dest.Y]; // steps from the rival: symmetric
            return after < 0 ? null : new MoveHint(best, bestSteps, after);
        }
    }
}
