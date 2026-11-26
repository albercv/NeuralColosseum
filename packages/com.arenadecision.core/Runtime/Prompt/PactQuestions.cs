#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using ArenaDecision.Core.Game;

namespace ArenaDecision.Core.Prompt
{
    public static class PactQuestions
    {
        public const string ToName = "pact_to";
        public const string OfferName = "pact_offer";
        public const string ReplyPrefix = "pact_reply_";

        public static bool IsDiplomacy(string name) =>
            name == ToName || name == OfferName || name.StartsWith(ReplyPrefix, StringComparison.Ordinal);

        public static DecisionQuestion To(MatchState s, IReadOnlyList<int> recipients) =>
            Make(ToName, "Do you want to propose a pact or an alliance? To whom?",
                new[] { "nobody" }.Concat(recipients.Select(id => s.Fighters[id].Name)));

        public static DecisionQuestion Offer(MatchState s, int proposer, int recipient, RulesConfig c,
            out (int Rounds, int? Leader)[] offers)
        {
            var partner = s.Fighters[recipient].Name;
            var points = s.Fighters[proposer].Points;
            int? leader = Rules.AllianceLeader(s, proposer, recipient);
            var available = Enumerable.Range(1, 3).Where(n => n * c.PactCostPerRound <= points)
                .Select(n => (Rounds: n, Leader: (int?)null)).ToList();
            if (leader.HasValue && c.AllianceCost <= points) available.Add((1, leader));

            int answerRound = s.Round + (s.TurnOrder.TakeWhile(id => id != proposer).Contains(recipient) ? 1 : 0);
            offers = available.ToArray();
            return Make(OfferName, "What do you propose to " + partner + "? Pay now, no refund. " + BetrayalRule(c),
                available.Select(o => Terms(s, o.Rounds, o.Leader) + " ("
                    + Cost(o.Leader.HasValue ? c.AllianceCost : o.Rounds * c.PactCostPerRound, c)
                    + "), active until the end of round " + (answerRound + o.Rounds) + " if accepted"
                    + (o.Leader.HasValue ? ". " + Obligation(s.Fighters[o.Leader.Value].Name, partner, answerRound + 1, c) : "")));
        }

        public static DecisionQuestion Reply(MatchState s, Pact p, RulesConfig c)
        {
            int until = s.Round + p.Rounds;
            string proposer = s.Fighters[p.ProposerId].Name;
            return Make(ReplyPrefix + p.ProposerId, proposer + " proposes " + (p.LeaderId.HasValue ? "an " : "a ") + Terms(s, p.Rounds, p.LeaderId)
                + ", active until the end of round " + until + " if accepted. Accept or reject before your action. "
                + BetrayalRule(c) + (p.LeaderId.HasValue ? " " + Obligation(s.Fighters[p.LeaderId.Value].Name, proposer, until, c) : ""),
                new[] { "accept", "reject" });
        }

        public static string Terms(MatchState s, int rounds, int? leader) =>
            (leader.HasValue ? "alliance against " + s.Fighters[leader.Value].Name : "non-aggression pact")
            + " for " + rounds + (rounds == 1 ? " round" : " rounds");

        public static string Cost(int points, RulesConfig c) => c.ModelsKnowPoints ? "costs " + points + " points" : "costs points";

        public static string BetrayalRule(RulesConfig c) =>
            "If you damage a fighter you have an active pact or alliance with, you betray it: the pact ends and it gets WRATH: on each of its next "
            + c.WrathTurns + " turns it can only attack you or move towards you.";

        public static string Obligation(string target, string partner, int until, RulesConfig c) =>
            "Both must damage " + target + " by the end of round " + until + ". " + SettlementText(partner, c);

        internal static string SettlementText(string partner, RulesConfig c)
        {
            string points = c.ModelsKnowPoints ? c.AllianceFailPoints + " points" : "points";
            return "If only you fail, you give "
                + partner + " " + points + "; if only " + partner + " fails, you receive " + points
                + "; if neither of you does, you both lose " + points + ". Losses are capped at each fighter's score.";
        }

        internal static string RulesText(RulesConfig c)
        {
            string points = c.ModelsKnowPoints ? c.AllianceFailPoints + " points" : "points";
            return "Diplomacy: models pick a rival or nobody, then an affordable offer. A non-aggression pact lasts 1, 2 or 3 rounds ("
                + Cost(c.PactCostPerRound, c) + " per round); an alliance lasts 1 round (" + Cost(c.AllianceCost, c)
                + "). Only two non-leaders can ally against the unique positive points leader, fixed when proposed. "
                + "Humans cannot join. Pay to propose, no refunds. One outgoing offer at a time. Recipients accept or reject on their next turn. "
                + "Azar (RANDOM) accepts; Cazador (SIMPLE) rejects. Accepted in round R, it lasts until the end of round R + duration. Pacts are voluntary. " + BetrayalRule(c)
                + " Old burn and poison ticks cannot betray. Both allies must damage their target before expiry. If one fails, it gives "
                + points + " to the other; if both fail, each loses " + points
                + ". Losses are capped at your score. No settlement on betrayal or if an ally or the target dies early.\n";
        }

        internal static IEnumerable<string> Hints(MatchState s, GameAction action, RulesConfig c)
        {
            var mine = s.Agreements.Where(p => p.Includes(action.ActorId)).ToArray();
            if (mine.Length == 0 || !action.TargetId.HasValue) yield break;
            var single = Outcome.Single(action, s, c);
            var hits = action.Kind == ActionKind.Fireball ? Outcome.Fireball(action, s, c)
                : single == null ? Enumerable.Empty<Hit>() : new[] { single };
            var damaged = hits.Where(h => h.Dmg > 0).Select(h => h.Target.Id).ToArray();
            string Partner(Pact p) => s.Fighters[p.PartnerOf(action.ActorId)].Name;
            var broken = mine.Where(p => damaged.Contains(p.PartnerOf(action.ActorId))).ToArray();
            if (broken.Length == 1)
            {
                string partner = Partner(broken[0]);
                yield return "breaks your " + (broken[0].LeaderId.HasValue ? "alliance" : "pact") + " with " + partner
                    + ": betrayal, " + partner + " gets WRATH against you";
            }
            else if (broken.Length > 1)
                yield return "breaks your agreements with " + string.Join(", ", broken.Select(Partner))
                    + ": betrayal, they get WRATH against you";
            var allies = mine.Where(p => p.LeaderId.HasValue && damaged.Contains(p.LeaderId.Value)).Select(Partner).ToArray();
            if (allies.Length > 0)
                yield return "the leader your alliance" + (allies.Length == 1 ? " with " : "s with ")
                    + string.Join(", ", allies) + (allies.Length == 1 ? " targets" : " target");
        }

        private static DecisionQuestion Make(string name, string instructions, IEnumerable<string> options) =>
            new DecisionQuestion(name, instructions, options.Select((text, i) => new DecisionOption((char)('A' + i), text, null, null)).ToArray());
    }
}
