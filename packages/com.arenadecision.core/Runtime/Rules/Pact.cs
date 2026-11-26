#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ArenaDecision.Core.Grid;

namespace ArenaDecision.Core.Game
{
    /// <summary>A proposal, or an accepted agreement when UntilRound is set. A leader ID denotes an alliance.</summary>
    public sealed class Pact
    {
        public int ProposerId { get; }
        public int RecipientId { get; }
        public int Rounds { get; }
        public int? LeaderId { get; }
        public int? UntilRound { get; }
        public bool ProposerHitLeader { get; internal set; }
        public bool RecipientHitLeader { get; internal set; }

        public bool HitLeader(int fighterId) => fighterId == ProposerId ? ProposerHitLeader : RecipientHitLeader;

        internal Pact(int proposerId, int recipientId, int rounds, int? leaderId, int? untilRound = null)
        {
            ProposerId = proposerId; RecipientId = recipientId; Rounds = rounds; LeaderId = leaderId; UntilRound = untilRound;
        }

        public bool Includes(int id) => id == ProposerId || id == RecipientId;
        public int PartnerOf(int id) => id == ProposerId ? RecipientId : ProposerId;

        // Pact events consistently identify the proposer as actor, including the recipient's replies.
        internal GameEvent Event(GameEventKind kind, int round, int? amount = null) =>
            new GameEvent(kind, round, ProposerId, RecipientId, amount: amount,
                detail: FormattableString.Invariant($"{Rounds}:{LeaderId ?? -1}:{UntilRound ?? 0}"));

        public static Pact? FromEvent(GameEvent e)
        {
            bool pactEvent = e.Kind >= GameEventKind.PactProposed && e.Kind <= GameEventKind.PactEnded;
            if ((!pactEvent && e.Kind != GameEventKind.AllianceSettled) || !e.TargetId.HasValue) return null;
            var parts = e.Detail.Split(':');
            if (parts.Length != (e.Kind == GameEventKind.AllianceSettled ? 5 : 3)
                || !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int rounds)
                || !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int leader)
                || !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int until)) return null;
            return new Pact(e.ActorId, e.TargetId.Value, rounds, leader < 0 ? (int?)null : leader, until == 0 ? (int?)null : until)
            {
                ProposerHitLeader = parts.Length == 5 && (parts[4] == "1" || parts[4] == "3"),
                RecipientHitLeader = parts.Length == 5 && (parts[4] == "2" || parts[4] == "3"),
            };
        }

        public static int SettlementRecipientDelta(GameEvent e)
        {
            if (e.Kind != GameEventKind.AllianceSettled) return 0;
            var parts = e.Detail.Split(':');
            return parts.Length == 5 && int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int delta) ? delta : 0;
        }
    }

    public static partial class Rules
    {
        public static int? PointsLeader(MatchState s)
        {
            var top = s.Alive.OrderByDescending(f => f.Points).Take(2).ToArray();
            return top.Length > 0 && top[0].Points > 0 && (top.Length == 1 || top[0].Points > top[1].Points) ? top[0].Id : (int?)null;
        }

        public static IEnumerable<int> PactRecipients(MatchState s, int proposerId, RulesConfig c)
        {
            var proposer = s.Fighters[proposerId];
            if (!proposer.Alive || proposer.IsHuman || !proposer.CanProposePacts || proposer.Points < c.PactCostPerRound
                || s.PendingPacts.Any(p => p.ProposerId == proposerId)) yield break;

            foreach (var r in s.Alive)
                if (r.Id != proposerId && !r.IsHuman && !s.ActivePacts.Any(p => p.Includes(proposerId) && p.Includes(r.Id)))
                    yield return r.Id;
        }

        public static int? AllianceLeader(MatchState s, int proposerId, int recipientId)
        {
            int? leader = PointsLeader(s);
            return leader == proposerId || leader == recipientId ? null : leader;
        }

        public static bool ProposePact(MatchState s, int proposerId, int recipientId, int rounds, int? leaderId, RulesConfig c)
        {
            if (!PactRecipients(s, proposerId, c).Contains(recipientId) || rounds < 1 || rounds > 3
                || (leaderId.HasValue && (rounds != 1 || leaderId != AllianceLeader(s, proposerId, recipientId)))) return false;
            int cost = leaderId.HasValue ? c.AllianceCost : rounds * c.PactCostPerRound;
            if (s.Fighters[proposerId].Points < cost) return false;
            var pact = new Pact(proposerId, recipientId, rounds, leaderId);
            s.PendingPacts.Add(pact);
            s.Fighters[proposerId].Points -= cost;
            s.Events.Add(pact.Event(GameEventKind.PactProposed, s.Round, -cost));
            return true;
        }

        public static void AnswerPact(MatchState s, int recipientId, Pact proposal, bool accept)
        {
            if (proposal.RecipientId != recipientId || !s.PendingPacts.Remove(proposal)) return;
            if (!CanAnswer(s, proposal)) s.Events.Add(proposal.Event(GameEventKind.PactLapsed, s.Round));
            else if (!accept) s.Events.Add(proposal.Event(GameEventKind.PactRejected, s.Round));
            else
            {
                var pact = new Pact(proposal.ProposerId, recipientId, proposal.Rounds, proposal.LeaderId, s.Round + proposal.Rounds);
                s.ActivePacts.Add(pact);
                s.Events.Add(pact.Event(GameEventKind.PactAccepted, s.Round));
                // Reciprocal proposals can cross; the first acceptance settles the pair.
                LapsePacts(s);
            }
        }

        private static bool CanAnswer(MatchState s, Pact p) =>
            PartiesAlive(s, p) && !s.ActivePacts.Any(a => a.Includes(p.ProposerId) && a.Includes(p.RecipientId));

        private static void LapsePacts(MatchState s)
        {
            foreach (var p in s.PendingPacts.Where(p => !CanAnswer(s, p)).ToArray())
            {
                s.PendingPacts.Remove(p);
                s.Events.Add(p.Event(GameEventKind.PactLapsed, s.Round));
            }
        }

        private static bool PartiesAlive(MatchState s, Pact p) =>
            s.Fighters[p.ProposerId].Alive && s.Fighters[p.RecipientId].Alive
            && (!p.LeaderId.HasValue || s.Fighters[p.LeaderId.Value].Alive);

        // Passing the rules marks the end of a round. Death cleanup also runs after each action.
        internal static void EndPacts(MatchState s, RulesConfig? roundEnd = null)
        {
            if (s.PendingPacts.Count != 0) LapsePacts(s);
            if (s.ActivePacts.Count == 0) return;
            foreach (var p in s.ActivePacts.Where(p => !PartiesAlive(s, p)
                || (roundEnd != null && p.UntilRound <= s.Round)).ToArray())
            {
                s.ActivePacts.Remove(p);
                s.Events.Add(p.Event(GameEventKind.PactEnded, s.Round));
                if (roundEnd != null && p.LeaderId.HasValue && PartiesAlive(s, p)) SettleAlliance(s, p, roundEnd);
            }
        }

        private static void SettleAlliance(MatchState s, Pact p, RulesConfig c)
        {
            var proposer = s.Fighters[p.ProposerId];
            var recipient = s.Fighters[p.RecipientId];
            int proposerLoss = p.ProposerHitLeader ? 0 : Math.Min(c.AllianceFailPoints, proposer.Points);
            int recipientLoss = p.RecipientHitLeader ? 0 : Math.Min(c.AllianceFailPoints, recipient.Points);
            int proposerDelta = -proposerLoss + (p.ProposerHitLeader ? recipientLoss : 0);
            int recipientDelta = -recipientLoss + (p.RecipientHitLeader ? proposerLoss : 0);
            proposer.Points += proposerDelta;
            recipient.Points += recipientDelta;
            int fulfilled = (p.ProposerHitLeader ? 1 : 0) + (p.RecipientHitLeader ? 2 : 0);
            s.Events.Add(new GameEvent(GameEventKind.AllianceSettled, s.Round, p.ProposerId, p.RecipientId, amount: proposerDelta,
                detail: FormattableString.Invariant($"{p.Rounds}:{p.LeaderId}:{p.UntilRound}:{recipientDelta}:{fulfilled}")));
        }

        internal static void RecordPactDamage(MatchState s, int actorId, Fighter victim, RulesConfig c, bool action)
        {
            if (actorId == victim.Id || s.ActivePacts.Count == 0) return;
            foreach (var alliance in s.ActivePacts.Where(p => p.LeaderId == victim.Id && p.Includes(actorId)))
            {
                if (actorId == alliance.ProposerId) alliance.ProposerHitLeader = true;
                else alliance.RecipientHitLeader = true;
            }
            if (!action) return;
            var pact = s.ActivePacts.FirstOrDefault(p => p.Includes(actorId) && p.Includes(victim.Id));
            if (pact == null) return;
            s.ActivePacts.Remove(pact);
            s.Events.Add(new GameEvent(GameEventKind.Betrayal, s.Round, actorId, victim.Id, amount: c.WrathTurns));
            if (c.WrathTurns <= 0) return;
            victim.Wrath[actorId] = c.WrathTurns;
            s.Events.Add(new GameEvent(GameEventKind.WrathStarted, s.Round, victim.Id, actorId, amount: c.WrathTurns));
        }

        internal static void EndWrath(MatchState s)
        {
            foreach (var f in s.Fighters.Where(f => f.Wrath.Count != 0))
                foreach (int id in f.Wrath.Keys.Where(id => !f.Alive || !s.Fighters[id].Alive).ToArray())
                    LeaveWrath(s, f, id);
        }

        internal static void SpendWrathTurn(MatchState s, Fighter fighter)
        {
            if (fighter.Wrath.Count == 0) return;
            foreach (int id in fighter.Wrath.Keys.ToArray())
                if (--fighter.Wrath[id] == 0) LeaveWrath(s, fighter, id);
        }

        private static void LeaveWrath(MatchState s, Fighter fighter, int id)
        {
            fighter.Wrath.Remove(id);
            s.Events.Add(new GameEvent(GameEventKind.WrathEnded, s.Round, fighter.Id, id));
        }

        private static void FilterWrath(MatchState s, Fighter me, List<GameAction> actions, RulesConfig c)
        {
            var targets = me.Wrath.Keys.Select(id => s.Fighters[id]).Where(f => f.Alive).ToArray();
            if (targets.Length == 0) return;
            var distances = targets.Select(t => MapGenerator.Distances(s.Map, t.Pos, s.Chest?.Pos)).ToArray();
            actions.RemoveAll(a =>
            {
                if (a.Kind == ActionKind.Move)
                {
                    var dest = me.Pos.Step(a.Dir!.Value);
                    return !distances.Any(d => d[dest.X, dest.Y] >= 0 && d[dest.X, dest.Y] < d[me.Pos.X, me.Pos.Y]);
                }
                return !targets.Any(t => a.TargetId == t.Id || (a.Kind == ActionKind.Fireball
                    && t.Pos.Chebyshev(s.Fighters[a.TargetId!.Value].Pos) <= 1 && Outcome.HitOn(t, c.FireballDamage, false).Dmg > 0));
            });
        }
    }
}
