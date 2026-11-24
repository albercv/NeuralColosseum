#nullable enable
using System.Linq;
using ArenaDecision.Core.Grid;

namespace ArenaDecision.Core.Rules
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
                    return "Move " + d + " (to " + actor.Pos.Step(Dir!.Value).Name + ")";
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
                default:
                    return "End turn";
            }
        }
    }
}
