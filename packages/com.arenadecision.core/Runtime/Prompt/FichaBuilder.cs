#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Grid;

namespace ArenaDecision.Core.Prompt
{
    public static class FichaBuilder
    {
        public const int MaxChars = 4800;
        public const int MaxLast = 6;

        public static string RulesPrefix(RulesConfig c) => RulesPrefix(c, null);

        private static string RulesPrefix(RulesConfig c, MatchState? s)
        {
            return "RULES\n"
                + "You control one fighter in a grid arena, free-for-all.\n"
                + "GOAL: finish the match with the most points. Only fighters alive at the end can win: staying alive is the entry ticket, points decide the winner. "
                + "If you are eliminated, you cannot win, whatever your score. Tied leaders share the win.\n"
                + "The match ends after round " + c.MaxRounds + " or when at most one fighter is alive.\n"
                + (c.ModelsKnowPoints
                    ? "Points: " + Award(c.SurviveEndPoints) + " for surviving to the end, " + Award(c.CrystalPoints) + " per crystal, "
                        + Award(c.PointsPerDamage) + " per hp of damage to a rival, " + Award(c.KillPoints) + " per rival eliminated, "
                        + Award(c.LastStandingPoints) + " for being last alive, " + Award(c.ChestTreasurePoints) + " for opening a treasure chest.\n"
                    : "")
                + "Unused AP are lost at the end of your turn.\n"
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
                + "Prizes are taken by stepping on them: crystal" + PointsLabel(c.CrystalPoints, c) + ", potion +1 potion (max " + c.MaxPotions + "), energy +" + c.EnergyBonusAp
                + " AP next turn. Hidden traps trigger every time you step on them: spikes -" + c.SpikesDamage + " hp, poison -" + c.PoisonDamage + " hp per round for "
                + c.PoisonRounds + " rounds (Heal cures it), exhaustion " + c.ExhaustedAp + " AP per turn for " + c.ExhaustedTurns
                + " turns. A hint marks a hidden trap on a cell next to it (up, down, left or right). Detect traps " + c.DetectCost + " AP: reveals traps within "
                + c.DetectRange + " cells, only to you.\n"
                + "Hints: \"" + HintText(TrapKind.Spikes) + "\" = spikes, \"" + HintText(TrapKind.Poison) + "\" = poison, \"" + HintText(TrapKind.Exhaustion) + "\" = exhaustion.\n"
                + "A special chest may appear in the middle of the match: it blocks movement like a wall (not arrows) and the CHEST line shows what it holds. Step on its key to carry it, then Open chest "
                + c.OpenChestCost + " AP on a cell next to it (up, down, left or right): treasure" + PointsLabel(c.ChestTreasurePoints, c) + ", legendary weapon (double damage for strike, heavy strike, shove and arrow) or elixir (full hp, +"
                + Rules.ElixirPotions + " potions). The key drops where its carrier is eliminated.\n"
                + PactQuestions.RulesText(c)
                + (s != null && s.TurnOrder.Count > 0
                    ? "Turn order is fixed for the whole match: " + string.Join(", ", s.TurnOrder.Select(id => s.Fighters[id].Name)) + ".\n"
                    : "")
                + "Table: dist = distance to rival; hit_you = damage that rival did to you; you_hit = damage you did to it; state KEY = carries the chest key, LEGENDARY = double weapon damage.\n";
        }

        private static string Award(int points) => points == 0 ? "no points" : points.ToString("+0;-0");

        private static string PointsLabel(int points, RulesConfig c) =>
            !c.ModelsKnowPoints ? "" : points == 0 ? " (no points)" : " " + Award(points) + " points";

        public static string Build(MatchState s, int fighterId, RulesConfig c, FighterStrategy? strategy = null)
        {
            var me = s.Fighters[fighterId];
            var rules = RulesPrefix(c, s);
            var head = new StringBuilder(rules);
            head.Append("R").Append(s.Round).Append(" of ").Append(c.MaxRounds).Append(" · you are ").Append(me.Name).Append(" at ").Append(me.Pos.Name)
                .Append(" · hp ").Append(me.Hp).Append(" · AP ").Append(me.Ap).Append("/").Append(c.ActionPoints)
                .Append(" · potions ").Append(me.Potions).Append('\n');
            if (c.ModelsKnowPoints) // where you stand: playing safe only makes sense when you are ahead, and the model has to see that
            {
                var alive = s.Fighters.Where(f => f.Alive).OrderByDescending(f => f.Points).ToList();
                int place = 1 + alive.Count(f => f.Points > me.Points);
                head.Append("SCORE: ").Append(string.Join(", ", alive.Select(f => (f.Id == fighterId ? "you" : f.Name) + " " + f.Points)))
                    .Append(" · you are ").Append(place).Append(place == 1 ? "st" : place == 2 ? "nd" : place == 3 ? "rd" : "th")
                    .Append(" of ").Append(alive.Count).Append(" alive · rounds left after this one: ").Append(System.Math.Max(0, c.MaxRounds - s.Round)).Append('\n');
            }
            if (strategy is FighterStrategy plan) head.Append("YOUR STRATEGY: ").Append(StrategyPlan.Text(plan)).Append('\n');

            var st = new List<string>();
            if (me.Hp * 100 < c.MaxHp * 30) st.Add("LOW HP");
            int reach = Outcome.Danger(s, me, me.Pos, c);
            if (reach > 0) st.Add("in reach of " + reach + (reach == 1 ? " rival" : " rivals"));
            if (me.HasLegendaryWeapon) st.Add("LEGENDARY WEAPON (double damage)");
            if (me.Defending) st.Add("defending");
            if (me.BurnTurnsLeft > 0) st.Add("burning (" + me.BurnTurnsLeft + " turns left)");
            st.Add(s.Round >= me.FireballReadyRound ? "fireball ready" : "fireball ready in R" + me.FireballReadyRound);
            if (me.PoisonRoundsLeft > 0) st.Add("poisoned (" + me.PoisonRoundsLeft + (me.PoisonRoundsLeft == 1 ? " round)" : " rounds)"));
            if (me.ExhaustedTurnsLeft > 0) st.Add("exhausted (" + me.ExhaustedTurnsLeft + (me.ExhaustedTurnsLeft == 1 ? " more turn)" : " more turns)"));
            if (me.BonusApNextTurn > 0) st.Add("+" + me.BonusApNextTurn + " AP next turn");
            head.Append("STATUS: ").Append(string.Join(", ", st)).Append('\n');

            var dist = MapGenerator.Distances(s.Map, me.Pos, s.Chest?.Pos);
            int Steps(Coord x) => dist[x.X, x.Y];
            var prizes = s.Prizes.Where(p => Steps(p.Pos) >= 0).OrderBy(p => Steps(p.Pos)).ThenBy(p => p.Pos.X).ThenBy(p => p.Pos.Y).Take(5)
                .Select(p => p.Kind.ToString().ToLowerInvariant() + " " + p.Pos.Name + " (" + StepsText(Steps(p.Pos)) + ")").ToList();
            head.Append("PRIZES: ").Append(prizes.Count == 0 ? "none" : string.Join(", ", prizes)).Append('\n');
            if (s.Chest != null)
                head.Append("CHEST at ").Append(s.Chest.Pos.Name).Append(" (contains: ").Append(ChestText.Name(s.Chest.Contents)).Append(") · ")
                    .Append(s.KeyCarrierId < 0 ? "KEY at " + s.KeyPos!.Value.Name : "KEY: carried by " + (s.KeyCarrierId == me.Id ? "you" : s.Fighters[s.KeyCarrierId].Name)).Append('\n');
            var traps = s.Traps.Where(x => me.Knows(x) && Steps(x.Pos) >= 0).OrderBy(x => Steps(x.Pos)).ThenBy(x => x.Pos.X).ThenBy(x => x.Pos.Y).Take(5)
                .Select(x => x.Kind.ToString().ToLowerInvariant() + " " + x.Pos.Name + " (" + StepsText(Steps(x.Pos)) + ")").ToList();
            if (traps.Count > 0) head.Append("KNOWN TRAPS: ").Append(string.Join(", ", traps)).Append('\n');
            // Ruled: hints of traps the fighter already knows add nothing, so they stay out of HINTS.
            var hints = s.Traps.Where(x => !me.Knows(x) && Steps(x.HintPos) >= 0 && Steps(x.HintPos) <= c.HintRange)
                .OrderBy(x => Steps(x.HintPos)).ThenBy(x => x.HintPos.X).ThenBy(x => x.HintPos.Y)
                .Select(x => HintText(x.Kind) + " at " + x.HintPos.Name).ToList();
            if (hints.Count > 0) head.Append("HINTS: ").Append(string.Join(", ", hints)).Append('\n');

            head.Append("RIVAL  pos  hp  dist  hit_you  you_hit  state\n");
            foreach (var r in s.Fighters.Where(f => f.Id != me.Id))
            {
                if (!r.Alive) { head.Append(r.Name).Append("  eliminated\n"); continue; }
                var flags = new List<string>();
                if (r.Defending) flags.Add("DEFENDING");
                if (r.BurnTurnsLeft > 0) flags.Add("BURNING");
                if (s.KeyCarrierId == r.Id) flags.Add("KEY");
                if (r.HasLegendaryWeapon) flags.Add("LEGENDARY");
                me.DamageTakenFrom.TryGetValue(r.Id, out int hitYou);
                me.DamageDealtTo.TryGetValue(r.Id, out int youHit);
                head.Append(r.Name).Append("  ").Append(r.Pos.Name).Append("  ").Append(r.Hp).Append("  ").Append(me.Pos.Manhattan(r.Pos))
                    .Append("  ").Append(hitYou).Append("  ").Append(youHit).Append("  ")
                    .Append(flags.Count == 0 ? "-" : string.Join(",", flags)).Append('\n');
            }

            var diplomacy = DiplomacyLines(s, me, c);
            var betrayals = s.Events.Where(e => e.Kind == GameEventKind.Betrayal && e.TargetId.HasValue).ToArray();
            string history = betrayals.Length == 0 ? "" : "BETRAYALS: " + string.Join("; ", betrayals.Select(e =>
                s.Fighters[e.ActorId].Name + " betrayed " + s.Fighters[e.TargetId!.Value].Name + " in R" + e.Round)) + "\n";
            if (head.Length + diplomacy.Length + history.Length + 10 > MaxChars)
                history = BetrayalSummary(s, betrayals);
            if (head.Length + diplomacy.Length + history.Length + 10 > MaxChars)
            {
                diplomacy = DiplomacyLines(s, me, c, compact: true);
                history = BetrayalSummary(s, betrayals, compact: true);
            }
            if (head.Length + diplomacy.Length + history.Length + 10 > MaxChars)
                head.Remove(0, rules.Length).Insert(0, CompactRules(c, s));
            if (head.Length + diplomacy.Length + history.Length + 10 > MaxChars)
                history = PackedBetrayals(betrayals) ?? history;
            head.Append(diplomacy).Append(history);

            var last = s.Events.Where(e => (e.ActorId == me.Id || e.TargetId == me.Id) && Line(s, c, me, e) != null)
                .Select(e => Line(s, c, me, e)!).ToList();
            if (last.Count > MaxLast) last = last.GetRange(last.Count - MaxLast, MaxLast);

            // Drop the oldest LAST lines until the ficha fits the budget.
            while (true)
            {
                string text = head + (last.Count == 0 ? "LAST: none" : "LAST:\n" + string.Join("\n", last));
                if (text.Length <= MaxChars) return text;
                if (last.Count == 0) return text.Substring(0, MaxChars - 3) + "...";
                last.RemoveAt(0);
            }
        }

        private static string CompactRules(RulesConfig c, MatchState s)
        {
            string scores = c.ModelsKnowPoints
                ? $"Points (survive, crystal, damage/hp, kill, last alive, treasure): {c.SurviveEndPoints}, {c.CrystalPoints}, "
                    + $"{c.PointsPerDamage}, {c.KillPoints}, {c.LastStandingPoints}, {c.ChestTreasurePoints}.\n"
                : "";
            return "RULES\nMost points among survivors wins; ties share the win. End after R" + c.MaxRounds + " or at most one alive.\n"
                + scores + $"Turn: {c.ActionPoints} AP; unused AP lost. Distances Manhattan; steps around walls.\n"
                + $"Move {c.MoveCost} AP. Adjacent attacks (AP/dmg): strike {c.StrikeCost}/{c.StrikeDamage}, heavy {c.HeavyStrikeCost}/{c.HeavyStrikeDamage} "
                + $"(ignores defense), shove {c.ShoveCost}/{c.ShoveDamage} (pushes {c.ShoveDistance} cells, blocked by fighters or walls).\n"
                + $"Arrow {c.ArrowCost} AP/{c.ArrowDamage} dmg, range {c.ArrowMinRange}–{c.ArrowMaxRange}, walls block. "
                + $"Fireball {c.FireballCost} AP/{c.FireballDamage} dmg, range {c.FireballMaxRange}, 3x3 including self, "
                + $"burn {c.BurnDamage} hp for {c.BurnTurns} turns, cooldown {c.FireballCooldownRounds} rounds.\n"
                + $"Defend {c.DefendCost} AP halves damage until next turn. Heal {c.HealCost} AP: +{c.HealAmount} hp, uses potion, cures poison.\n"
                + $"Step onto prizes: crystal, potion (max {c.MaxPotions}), energy +{c.EnergyBonusAp} AP next turn. Detect {c.DetectCost} AP, range {c.DetectRange}. "
                + $"Nearby hints: cracked floor = spikes (-{c.SpikesDamage} hp), smell of sulphur = poison (-{c.PoisonDamage} hp for {c.PoisonRounds} rounds), "
                + $"heavy air = exhaustion ({c.ExhaustedAp} AP for {c.ExhaustedTurns} turns).\n"
                + $"Chest blocks movement. Step on key, then open from adjacent for {c.OpenChestCost} AP. Treasure, legendary (double weapon damage), "
                + $"or elixir (full hp, +{Rules.ElixirPotions} potions). Key drops on death.\n"
                + PactQuestions.RulesText(c)
                + "Turn order: " + string.Join(", ", s.TurnOrder.Select(id => s.Fighters[id].Name)) + ".\n"
                + "Table: hit_you = damage taken from rival; you_hit = damage done to rival.\n";
        }

        private static string DiplomacyLines(MatchState s, Fighter me, RulesConfig c, bool compact = false)
        {
            var text = new StringBuilder();
            string Name(int id) => s.Fighters[id].Name;
            string Id(int id) => compact ? "#" + (s.Fighters[id].Id + 1) : Name(id);
            int? leader = Rules.PointsLeader(s);
            if (leader.HasValue && (me.CanProposePacts || s.Proposals.Count > 0 || s.Agreements.Count > 0))
                text.Append("LEADER: ").Append(Name(leader.Value)).Append('\n');
            if (compact)
            {
                text.Append("PACT/WRATH IDs: ").Append(string.Join(", ", s.Fighters.Select(f => Id(f.Id) + "=" + f.Name))).Append('\n');
                if (s.Agreements.Any(p => p.Includes(me.Id) && p.LeaderId.HasValue))
                    text.Append("Your alliances: ")
                        .Append(PactQuestions.SettlementText("your partner", c)).Append('\n');
            }
            foreach (var p in s.Agreements.Where(p => p.Includes(me.Id)))
            {
                string partner = Id(p.PartnerOf(me.Id));
                int until = p.UntilRound!.Value;
                if (compact)
                {
                    text.Append("PACTS: ").Append(partner);
                    if (p.LeaderId is int target)
                        text.Append(" vs ").Append(Id(target)).Append(p.HitLeader(me.Id) ? " (you hit)" : " (you still must hit)");
                    else text.Append(" pact");
                    text.Append(" through R").Append(until).Append('\n');
                    continue;
                }
                text.Append("PACTS: ").Append(p.LeaderId.HasValue ? "alliance with " : "non-aggression pact with ").Append(partner);
                if (p.LeaderId.HasValue) text.Append(" against ").Append(Id(p.LeaderId.Value));
                text.Append(", until the end of round ").Append(until).Append('.');
                if (p.LeaderId.HasValue)
                {
                    text.Append(p.HitLeader(me.Id) ? " You have damaged the target." : " You have not damaged the target.");
                    text.Append(' ').Append(PactQuestions.Obligation(Id(p.LeaderId.Value), partner, until, c));
                }
                text.Append('\n');
            }
            var others = s.Agreements.Where(p => !p.Includes(me.Id)).Select(p => compact
                ? $"{p.ProposerId + 1}&{p.RecipientId + 1}" + (p.LeaderId is int target ? $">{target + 1}" : "") + $"/R{p.UntilRound}"
                : Id(p.ProposerId) + " & " + Id(p.RecipientId) + (p.LeaderId is int leaderId ? " vs " + Id(leaderId) : " pact") + " through R" + p.UntilRound);
            if (others.Any())
                text.Append(compact ? "PACTS (public, pair>target/end round): " : "PACTS (public, until end of listed round): ")
                    .Append(string.Join(compact ? " " : "; ", others)).Append('\n');
            foreach (var p in s.Proposals.Where(p => p.Includes(me.Id)))
                text.Append("PACTS: pending ").Append(p.ProposerId == me.Id ? "to " : "from ").Append(Id(p.PartnerOf(me.Id)))
                    .Append(" — ").Append(PactQuestions.Terms(s, p.Rounds, p.LeaderId)).Append('\n');
            foreach (var wrath in me.WrathAgainst)
                text.Append("WRATH: you must attack ").Append(Id(wrath.Key)).Append(", ").Append(wrath.Value).Append(" turns left\n");
            foreach (var rival in s.Fighters)
                if (rival.WrathAgainst.TryGetValue(me.Id, out int left))
                    text.Append("WRATH: ").Append(Id(rival.Id)).Append(" is in WRATH against you, ").Append(left).Append(" turns left\n");
            return text.ToString();
        }

        private static string BetrayalSummary(MatchState s, IReadOnlyList<GameEvent> events, bool compact = false)
        {
            if (events.Count == 0) return "";
            string names = compact ? "" : string.Join(", ", s.Fighters.Select(f => f.Name)) + " | ";
            return "BETRAYALS (actor>victim: rounds; IDs are roster positions): " + names
                + string.Join(compact ? " " : "; ", events.GroupBy(e => (e.ActorId, e.TargetId)).Select(g =>
                    (g.Key.ActorId + 1) + ">" + (g.Key.TargetId!.Value + 1) + ":R" + string.Join(",", g.Select(e => e.Round)))) + "\n";
        }

        private static string? PackedBetrayals(IReadOnlyList<GameEvent> events)
        {
            const string roundCodes = "123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmno";
            if (events.Count == 0 || events.Any(e => e.Round < 1 || e.Round > roundCodes.Length)) return null;
            return "BETRAYALS (actor>victim: round codes; rounds 1–50 in order = " + roundCodes + "): "
                + string.Join(" ", events.GroupBy(e => (e.ActorId, e.TargetId)).Select(g =>
                    (g.Key.ActorId + 1) + ">" + (g.Key.TargetId!.Value + 1) + ":" + new string(g.Select(e => roundCodes[e.Round - 1]).ToArray()))) + "\n";
        }

        private static string StepsText(int n) => n + (n == 1 ? " step" : " steps");

        private static string HintText(TrapKind k) =>
            k == TrapKind.Spikes ? "cracked floor" : k == TrapKind.Poison ? "smell of sulphur" : "heavy air";

        // Known traps near the fighter now (the event does not carry its position): a Detect that finds nothing new is not "the area is clear".
        private static string NoNewTraps(MatchState s, RulesConfig c, Fighter me)
        {
            int known = s.Traps.Count(t => me.Knows(t) && me.Pos.Manhattan(t.Pos) <= c.DetectRange);
            return known == 0 ? "no traps" : "no new traps (" + known + " known nearby)";
        }

        private static string? Line(MatchState s, RulesConfig c, Fighter meF, GameEvent e)
        {
            int me = meF.Id;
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
                case GameEventKind.TrapsDetected:
                    return e.ActorId == me ? r + "you detected " + (e.Amount > 0 ? e.Amount + (e.Amount == 1 ? " trap" : " traps") : NoNewTraps(s, c, meF)) : null;
                case GameEventKind.PrizeTaken:
                    if (e.ActorId != me) return null;
                    if (e.Detail == "Crystal") return r + "you picked up a crystal" + (c.ModelsKnowPoints ? " (" + Award(e.Amount ?? 0) + ")" : "");
                    return r + "you picked up " + (e.Detail == "Potion" ? "a potion" : "an energy boost");
                case GameEventKind.KeyTaken: return e.ActorId == me ? r + "you took the key" : null;
                case GameEventKind.KeyDropped: return e.ActorId == me ? r + "you dropped the key" : null;
                case GameEventKind.ChestOpened:
                    return e.ActorId == me && System.Enum.TryParse(e.Detail, out ChestContent contents) ? r + "you opened the chest: " + ChestText.Name(contents) : null;
                case GameEventKind.Eliminated: return r + Who(e.TargetId) + " eliminated by " + Who(e.ActorId);
                default: return null;
            }
        }
    }
}
