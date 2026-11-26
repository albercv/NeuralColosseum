using System;
using System.Collections.Generic;
using System.Linq;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Running;

namespace ArenaDecision.Live
{
    /// <summary>Final statistics copied from the runner's event log and declarations, in finishing order.</summary>
    public sealed class MatchStats
    {
        public IReadOnlyList<FighterStats> Fighters { get; }
        public int Rounds { get; }

        private MatchStats(FighterStats[] fighters, int rounds)
        {
            Fighters = Array.AsReadOnly(fighters);
            Rounds = rounds;
        }

        public sealed class FighterStats
        {
            public SeatResult Result { get; }
            public double? MeanThinkSeconds { get; }
            public double? MeanConfidence { get; }
            public GameEvent Death { get; }
            public int DamageDealt { get; }
            public int DamageTaken { get; }
            public int Eliminations { get; }
            public int Crystals { get; }
            public int Potions { get; }
            public int Energy { get; }
            public int Traps { get; }
            public bool TookKey { get; }
            public ChestContent? OpenedChest { get; }
            public int DamagePoints { get; }
            public int EliminationPoints { get; }
            public int CrystalPoints { get; }
            public int TreasurePoints { get; }
            public int SurvivePoints { get; }
            public int LastStandingPoints { get; }
            public int DiplomacyPoints { get; }
            public int Proposed { get; }
            public int Accepted { get; }
            public int Betrayals { get; }
            public int TotalPoints => DamagePoints + EliminationPoints + CrystalPoints + TreasurePoints + SurvivePoints + LastStandingPoints + DiplomacyPoints;
            public IReadOnlyList<int> PointsByRound { get; }
            public IReadOnlyList<DeclaredPlan> Plans { get; }

            internal FighterStats(SeatResult result, Tally tally, bool model, bool human, IReadOnlyList<DeclaredPlan> plans)
            {
                Result = result;
                MeanThinkSeconds = model ? result.MeanThinkMs / 1000.0 : (double?)null;
                MeanConfidence = human ? (double?)null : result.MeanChosenProb;
                Death = tally.Death;
                DamageDealt = tally.DamageDealt; DamageTaken = tally.DamageTaken; Eliminations = tally.Eliminations;
                Crystals = tally.Crystals; Potions = tally.Potions; Energy = tally.Energy; Traps = tally.Traps;
                TookKey = tally.TookKey; OpenedChest = tally.OpenedChest;
                DamagePoints = tally.DamagePoints; EliminationPoints = tally.EliminationPoints; CrystalPoints = tally.CrystalPoints;
                TreasurePoints = tally.TreasurePoints; SurvivePoints = tally.SurvivePoints; LastStandingPoints = tally.LastStandingPoints;
                DiplomacyPoints = tally.DiplomacyPoints; Proposed = tally.Proposed; Accepted = tally.Accepted; Betrayals = tally.Betrayals;
                var points = (int[])tally.PointsByRound.Clone();
                for (int i = 1; i < points.Length; i++) points[i] += points[i - 1];
                PointsByRound = Array.AsReadOnly(points);
                Plans = plans == null ? Array.Empty<DeclaredPlan>() : Array.AsReadOnly(plans.ToArray());
            }
        }

        internal sealed class Tally
        {
            public GameEvent Death;
            public int DamageDealt, DamageTaken, Eliminations, Crystals, Potions, Energy, Traps;
            public bool TookKey;
            public ChestContent? OpenedChest;
            public int DamagePoints, EliminationPoints, CrystalPoints, TreasurePoints, SurvivePoints, LastStandingPoints;
            public int DiplomacyPoints, Proposed, Accepted, Betrayals;
            public readonly int[] PointsByRound;

            public Tally(int rounds) { PointsByRound = new int[rounds]; }
        }

        public static MatchStats Build(IReadOnlyList<GameEvent> events, IReadOnlyList<SeatResult> seats, RulesConfig rules,
            IReadOnlyList<bool> isModel = null, int humanId = -1, IReadOnlyList<IReadOnlyList<DeclaredPlan>> plans = null)
        {
            // The engine can finish after advancing its round counter, before announcing another round.
            int rounds = events.Where(e => e.Kind == GameEventKind.RoundStarted).Select(e => e.Round).DefaultIfEmpty(0).Max();
            var tallies = seats.ToDictionary(s => s.Seat, _ => new Tally(rounds));
            foreach (var e in events)
            {
                tallies.TryGetValue(e.ActorId, out var actor);
                var target = e.TargetId is int id ? tallies[id] : null;
                int amount = e.Amount ?? 0, points = 0;
                bool other = e.ActorId != e.TargetId;
                switch (e.Kind)
                {
                    case GameEventKind.Damaged:
                        target.DamageTaken += amount;
                        if (!other) break;
                        actor.DamageDealt += amount;
                        actor.DamagePoints += points = amount * rules.PointsPerDamage;
                        break;
                    case GameEventKind.Eliminated:
                        target.Death = e;
                        if (!other) break;
                        actor.Eliminations++;
                        actor.EliminationPoints += points = amount;
                        break;
                    case GameEventKind.PrizeTaken:
                        switch (e.Detail)
                        {
                            case nameof(PrizeKind.Crystal): actor.Crystals++; actor.CrystalPoints += points = amount; break;
                            case nameof(PrizeKind.Potion): actor.Potions++; break;
                            case nameof(PrizeKind.Energy): actor.Energy++; break;
                        }
                        break;
                    case GameEventKind.TrapTriggered: target.Traps++; break;
                    case GameEventKind.KeyTaken: actor.TookKey = true; break;
                    case GameEventKind.ChestOpened:
                        if (Enum.TryParse(e.Detail, out ChestContent content)) actor.OpenedChest = content;
                        actor.TreasurePoints += points = amount;
                        break;
                    case GameEventKind.PactProposed:
                        actor.Proposed++;
                        actor.DiplomacyPoints += points = amount;
                        break;
                    case GameEventKind.PactAccepted: actor.Accepted++; break;
                    case GameEventKind.Betrayal: actor.Betrayals++; break;
                    case GameEventKind.AllianceSettled:
                        int recipientDelta = Pact.SettlementRecipientDelta(e);
                        target.DiplomacyPoints += recipientDelta;
                        if (rounds > 0) target.PointsByRound[Math.Min(e.Round, rounds) - 1] += recipientDelta;
                        actor.DiplomacyPoints += points = amount;
                        break;
                    case GameEventKind.SurviveEnd: actor.SurvivePoints += points = amount; break;
                    case GameEventKind.LevelEnded:
                        if (actor != null) actor.LastStandingPoints += points = amount;
                        break;
                }
                if (points != 0 && rounds > 0) actor.PointsByRound[Math.Min(e.Round, rounds) - 1] += points;
            }

            var fighters = seats.OrderBy(s => s.Rank).ThenBy(s => s.Seat).Select(s =>
                new FighterStats(s, tallies[s.Seat], isModel != null && s.Seat < isModel.Count && isModel[s.Seat], s.Seat == humanId,
                    plans != null && s.Seat < plans.Count ? plans[s.Seat] : null)).ToArray();
            return new MatchStats(fighters, rounds);
        }
    }
}
