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
                    return "Move " + d + " (to " + actor.Pos.Step(Dir!.Value).Name + ")" + (MoveHint.For(s, this) is MoveHint h
                        ? h.After < h.Before ? " - closer to " + h.Rival.Name + ": " + h.Before + " -> " + h.After + " steps"
                        : h.After > h.Before ? " - away from " + h.Rival.Name + ": " + h.Before + " -> " + h.After + " steps"
                        : " - same distance to " + h.Rival.Name + ": " + h.Before + " steps" : "");
                case ActionKind.Strike:
                    return "Strike " + t!.Name + " (" + Cost + " AP)"
                        + (t.Defending ? " - " + t.Name + " is defending, half damage" : "");
                case ActionKind.HeavyStrike:
                    return "Heavy strike " + t!.Name + " (" + Cost + " AP, ignores defense)";
                case ActionKind.Shove:
                    return "Shove " + t!.Name + " " + d + " (" + Cost + " AP, lands on "
                        + Rules.ShoveLanding(s, t, Dir!.Value, c).Name + ")";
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
                    return "Heal (" + Cost + " AP, +" + c.HealAmount + " hp, potions left " + (actor.Potions - 1) + ")";
                case ActionKind.Detect:
                    return "Detect traps (" + Cost + " AP, reveals traps within " + c.DetectRange + " cells)";
                default:
                    return actor.Ap > 0 ? "End turn (" + actor.Ap + " AP left unused)" : "End turn";
            }
        }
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
