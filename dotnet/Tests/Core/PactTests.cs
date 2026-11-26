using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ArenaDecision.Core;
using ArenaDecision.Core.Brains;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Grid;
using ArenaDecision.Core.Prompt;
using ArenaDecision.Core.Running;
using ArenaDecision.Storage;
using SQLite;
using Xunit;

namespace ArenaDecision.Tests.Core
{
    public class PactTests
    {
        private static readonly RulesConfig C = RulesConfig.Default;
        private static ArenaMap Open(int n = 12) => ArenaMap.FromAscii(Enumerable.Repeat(new string('.', n), n).ToArray());

        private static MatchState Arena(string partnerCell = "b1")
        {
            var s = MatchState.ForTest(Open(), ("Flash", "a1"), ("Kev", partnerCell), ("Cazador 2", "c1"), ("Human", "l12"));
            s.Round = 7;
            s.Fighters[0].CanProposePacts = true;
            s.Fighters[0].Points = 75;
            s.Fighters[1].Points = 80;
            s.Fighters[2].Points = 200;
            s.Fighters[3].IsHuman = true;
            return s;
        }

        private static void Accept(MatchState s, int rounds = 1, int? leader = null)
        {
            Assert.True(Rules.ProposePact(s, 0, 1, rounds, leader, C));
            Rules.AnswerPact(s, 1, Assert.Single(s.Proposals), true);
        }

        private static IReadOnlyList<GameEvent> Hit(MatchState s, int source, int target, ActionKind kind, RulesConfig c)
        {
            s.Fighters[source].Ap = c.ActionPoints;
            return Rules.Apply(s, source, Rules.LegalActions(s, source, c).Single(a => a.Kind == kind && a.TargetId == target), c);
        }

        [Fact]
        public void CostsAvailabilityPendingLimitsAndHumanExclusion()
        {
            var s = Arena();
            var f = s.Fighters[0];
            f.Points = 24;
            Assert.Empty(Rules.PactRecipients(s, 0, C));
            Assert.False(Rules.ProposePact(s, 0, 1, 1, null, C));
            f.Points = 49;
            Assert.Equal(new[] { 1, 2 }, Rules.PactRecipients(s, 0, C));
            var q = PactQuestions.Offer(s, 0, 1, C, out var offers);
            Assert.Equal((1, (int?)null), Assert.Single(offers));
            Assert.Contains("costs 25 points", Assert.Single(q.Options).Text);
            Assert.False(Rules.ProposePact(s, 0, 1, 2, null, C));
            Assert.False(Rules.ProposePact(s, 0, 1, 1, 2, C));
            Assert.False(Rules.ProposePact(s, 1, 0, 1, null, C));
            Assert.False(Rules.ProposePact(s, 0, 3, 1, null, C));
            s.Fighters[3].CanProposePacts = true;
            s.Fighters[3].Points = 100;
            Assert.False(Rules.ProposePact(s, 3, 0, 1, null, C));
            f.Points = 125;
            Assert.True(Rules.ProposePact(s, 0, 1, 3, null, C));
            Assert.Equal(50, f.Points);
            Assert.Equal(-75, Assert.Single(s.Events).Amount);
            Assert.False(Rules.ProposePact(s, 0, 1, 1, null, C));
            Assert.False(Rules.ProposePact(s, 0, 2, 1, null, C));
            Rules.AnswerPact(s, 1, Assert.Single(s.Proposals), false);
            Assert.Equal(GameEventKind.PactRejected, s.Events.Last().Kind);
            Assert.Equal(50, f.Points);
            Accept(s);
            Assert.DoesNotContain(1, Rules.PactRecipients(s, 0, C));
        }

        [Fact]
        public void UniquePositiveLeaderAndPairEligibilityAreCheckedAtProposal()
        {
            var s = Arena();
            Assert.Equal(2, Rules.PointsLeader(s));
            Assert.False(Rules.ProposePact(s, 0, 2, 1, 2, C));
            Assert.False(Rules.ProposePact(s, 0, 1, 2, 2, C));
            s.Fighters[0].Points = 200;
            Assert.Null(Rules.PointsLeader(s));
            Assert.False(Rules.ProposePact(s, 0, 1, 1, 2, C));
            s.Fighters[0].Points = 201;
            Assert.Null(Rules.AllianceLeader(s, 0, 1));
            s.Fighters[0].Points = 100;
            Assert.True(Rules.ProposePact(s, 0, 1, 1, 2, C));
            s.Fighters[1].Points = 300;
            Rules.AnswerPact(s, 1, Assert.Single(s.Proposals), true);
            Assert.Equal(2, Assert.Single(s.Agreements).LeaderId);
            foreach (var f in s.Fighters) f.Points = 0;
            Assert.Null(Rules.PointsLeader(s));
        }

        [Theory]
        [InlineData(1)] [InlineData(2)] [InlineData(3)]
        public void ExpiryUsesAcceptanceRoundAndIncludesTheWholeLastRound(int rounds)
        {
            var s = Arena();
            Assert.True(Rules.ProposePact(s, 0, 1, rounds, null, C));
            s.Round++;
            var proposal = Assert.Single(s.Proposals);
            Assert.Contains("until the end of round " + (8 + rounds), PactQuestions.Reply(s, proposal, C).Instructions);
            Rules.AnswerPact(s, 1, proposal, true);
            Assert.Equal(8 + rounds, Pact.FromEvent(s.Events.Last())!.UntilRound);
            var engine = new MatchEngine(s, C, new SeededRng(11));
            while (engine.BeginNextTurn().HasValue)
            {
                if (s.Round > 8 + rounds) break;
                Assert.Single(s.Agreements);
                engine.EndTurn();
            }
            Assert.Empty(s.Agreements);
            Assert.Equal(8 + rounds, Assert.Single(s.Events, e => e.Kind == GameEventKind.PactEnded).Round);
        }

        [Theory]
        [InlineData(0)] [InlineData(1)] [InlineData(2)]
        public void DeathLapsesPendingAndEndsActiveAllianceWithoutSettlement(int dead)
        {
            foreach (bool accepted in new[] { false, true })
            {
                var s = Arena();
                Assert.True(Rules.ProposePact(s, 0, 1, 1, 2, C));
                if (accepted) Rules.AnswerPact(s, 1, Assert.Single(s.Proposals), true);
                Rules.DealDamage(s, 3, s.Fighters[dead], 1000, true, C, "burn");
                Assert.Empty(s.Proposals);
                Assert.Empty(s.Agreements);
                Assert.Equal(25, s.Fighters[0].Points);
                Assert.Equal(accepted ? GameEventKind.PactEnded : GameEventKind.PactLapsed, s.Events.Last().Kind);
                Assert.DoesNotContain(s.Events, e => e.Kind == GameEventKind.AllianceSettled);
            }
        }

        [Theory]
        [InlineData(true, true, 0, 0)]
        [InlineData(false, true, -25, 25)]
        [InlineData(true, false, 80, -80)]
        [InlineData(false, false, -25, -80)]
        public void SettlementRecordsBothPointDeltasAndCapsLosses(bool first, bool second, int delta0, int delta1)
        {
            var s = Arena();
            var c = new RulesConfig { MaxRounds = 8, PointsPerDamage = 0, SurviveEndPoints = 0 };
            Accept(s, leader: 2);
            if (first) Hit(s, 0, 2, ActionKind.Arrow, c);
            if (second) Hit(s, 1, 2, ActionKind.Strike, c);
            Assert.Equal(first, Assert.Single(s.Agreements).HitLeader(0));
            Assert.Equal(second, Assert.Single(s.Agreements).HitLeader(1));

            var engine = new MatchEngine(s, c, new SeededRng(1));
            while (engine.BeginNextTurn().HasValue) engine.EndTurn();
            Assert.Equal(25 + delta0, s.Fighters[0].Points);
            Assert.Equal(80 + delta1, s.Fighters[1].Points);
            var settled = Assert.Single(s.Events, e => e.Kind == GameEventKind.AllianceSettled);
            Assert.Equal(8, settled.Round);
            Assert.Equal(delta0, settled.Amount);
            Assert.Equal(delta1, Pact.SettlementRecipientDelta(settled));
            Assert.Equal(first, Pact.FromEvent(settled)!.ProposerHitLeader);
            Assert.Equal(second, Pact.FromEvent(settled)!.RecipientHitLeader);
        }

        [Theory]
        [InlineData(ActionKind.Strike, "b1", 1)]
        [InlineData(ActionKind.HeavyStrike, "b1", 1)]
        [InlineData(ActionKind.Arrow, "d1", 1)]
        [InlineData(ActionKind.Shove, "b1", 1)]
        [InlineData(ActionKind.Fireball, "b1", 2)]
        public void AttacksBetrayEvenWithAnIndirectFireballHit(ActionKind kind, string cell, int target)
        {
            var s = Arena(cell);
            Accept(s);
            s.Fighters[0].Ap = C.ActionPoints;
            var q = QuestionBuilder.ForActions(s, Rules.LegalActions(s, 0, C), C, new SeededRng(5)).First;
            Assert.Contains("breaks your pact with Kev: betrayal, Kev gets WRATH against you",
                q.Options.Single(o => o.Kind == kind && o.Action?.TargetId == target).Text);
            var events = Hit(s, 0, target, kind, C);
            Assert.Empty(s.Agreements);
            var betrayal = Assert.Single(events, e => e.Kind == GameEventKind.Betrayal);
            Assert.Equal(0, betrayal.ActorId);
            Assert.Equal(1, betrayal.TargetId);
            Assert.Equal(3, s.Fighters[1].WrathAgainst[0]);
        }

        [Fact]
        public void DelayedDamageDoesNotBetray()
        {
            var s = Arena();
            Accept(s, rounds: 3);
            Rules.DealDamage(s, 0, s.Fighters[1], 5, true, C, "burn");
            Rules.DealDamage(s, 0, s.Fighters[1], 5, true, C, "poison");
            Assert.Single(s.Agreements);
            Assert.Empty(s.Fighters[1].WrathAgainst);
            Assert.DoesNotContain(s.Events, e => e.Kind == GameEventKind.Betrayal);
        }

        [Fact]
        public async Task WrathWithOneLegalActionIsPlayedWithoutAOneOptionQuestion()
        {
            var flash = new Model("Flash");
            var kev = new Model("Kev");
            var runner = new MatchRunner(new RulesConfig { MaxRounds = 1 }, new InMemoryMatchStore(), null, TimeSpan.FromSeconds(5))
            {
                StateFactory = (names, _) =>
                {
                    // A corridor: Kev, in WRATH against Flash far away, can only step towards it until it is in range.
                    var s = MatchState.ForTest(ArenaMap.FromAscii(new[] { "............" }), (names[0], "a1"), (names[1], "b1"));
                    s.Fighters[0].CanProposePacts = true;
                    s.Fighters[0].Points = C.PactCostPerRound;
                    Accept(s);
                    Hit(s, 0, 1, ActionKind.Strike, C);
                    s.Fighters[0].Pos = Coord.Parse("l1");
                    return s;
                }
            };
            await runner.RunAsync(1, 1, new IBrain[] { flash, kev }, CancellationToken.None);
            Assert.NotEmpty(kev.Calls);
            Assert.All(kev.Calls, call => Assert.True(call.Request.Question.Options.Count >= 2, call.Request.Question.Name));
        }

        [Fact]
        public void WrathFiltersDirectAreaAndWalkingActionsForExactlyThreeTurns()
        {
            var s = Arena();
            s.Fighters[1].Pos = Coord.Parse("b2");
            Accept(s);
            Hit(s, 0, 1, ActionKind.Fireball, C);
            var engine = new MatchEngine(s, C, new SeededRng(21));
            for (int remaining = 3; remaining > 0;)
            {
                int? id = engine.BeginNextTurn();
                Assert.NotNull(id);
                if (id == 1)
                {
                    Assert.Equal(remaining--, s.Fighters[1].WrathAgainst[0]);
                    var actions = Rules.LegalActions(s, 1, C);
                    Assert.Contains(actions, a => a.Kind == ActionKind.Fireball && a.TargetId == 0);
                    Assert.Contains(actions, a => a.Kind == ActionKind.Move && a.Dir == Direction.West);
                    Assert.Contains(actions, a => a.Kind == ActionKind.Move && a.Dir == Direction.South);
                    Assert.DoesNotContain(actions, a => a.Kind == ActionKind.Move && a.Dir == Direction.North);
                    Assert.DoesNotContain(actions, a => a.Kind == ActionKind.Defend || a.Kind == ActionKind.EndTurn);
                    s.Fighters[1].Ap = 0;
                    Assert.Equal(ActionKind.EndTurn, Assert.Single(Rules.LegalActions(s, 1, C)).Kind);
                }
                engine.EndTurn();
            }
            Assert.Empty(s.Fighters[1].WrathAgainst);
            Assert.Contains(Rules.LegalActions(s, 1, C), a => a.Kind == ActionKind.EndTurn);
            Assert.Single(s.Events, e => e.Kind == GameEventKind.WrathEnded);
        }

        [Fact]
        public void WrathEndsOnTheBetrayersDeath()
        {
            var s = Arena();
            Accept(s);
            Hit(s, 0, 1, ActionKind.Strike, C);
            Rules.DealDamage(s, 3, s.Fighters[0], 999, true, C, "burn");
            Assert.Empty(s.Fighters[1].WrathAgainst);
            Assert.Equal(GameEventKind.WrathEnded, s.Events.Last().Kind);
        }

        [Fact]
        public void FichaAndOptionsDiscloseTermsWrathAndPublicHistoryWithOrWithoutScores()
        {
            var s = Arena();
            Accept(s, leader: 2);
            Hit(s, 0, 2, ActionKind.Arrow, C);
            s.Fighters[0].Ap = C.ActionPoints;
            var options = QuestionBuilder.ForActions(s, Rules.LegalActions(s, 0, C), C, new SeededRng(15)).First.Options;
            Assert.Contains(options, o => o.Text.Contains("the leader your alliance with Kev targets"));
            s.Events.Add(new GameEvent(GameEventKind.Betrayal, 6, 1, 2));
            var f = FichaBuilder.Build(s, 0, C);
            Assert.Contains("PACTS: alliance with Kev against Cazador 2, until the end of round 8. You have damaged the target.", f);
            Assert.Contains("you give Kev 100 points", f);
            Assert.Contains("Kev betrayed Cazador 2 in R6", f);
            Assert.Contains("Flash & Kev vs Cazador 2 through R8", FichaBuilder.Build(s, 3, C));
            var hidden = new RulesConfig { ModelsKnowPoints = false, PactCostPerRound = 735, AllianceCost = 736, AllianceFailPoints = 737 };
            f = FichaBuilder.Build(s, 0, hidden);
            Assert.Contains("costs points", f);
            Assert.Contains("you both lose points", f);
            Assert.DoesNotContain("737", f);
            Assert.DoesNotContain("SCORE:", f);
            Hit(s, 0, 1, ActionKind.Shove, C);
            Assert.Contains("Kev is in WRATH against you, 3 turns left", FichaBuilder.Build(s, 0, C));
            Assert.Contains("WRATH: you must attack Flash, 3 turns left", FichaBuilder.Build(s, 1, C));
        }

        [Fact]
        public void EightFighterFichaKeepsDiplomacyAndFitsTheBudget()
        {
            string[] names = { "Flash", "Kev", "Cazador 2", "Nébula", "Cleo", "Azar", "Lince", "Sombra" };
            var rng = new SeededRng(7);
            var s = MatchEngine.NewLevel1(names, rng);
            _ = new MatchEngine(s, C, rng);
            s.Round = 7;
            foreach (var f in s.Fighters) { f.Points = 500; f.CanProposePacts = true; }
            s.Fighters[2].Points = 1000;
            for (int id = 0; id < 8; id++)
                for (int other = id + 1; other < 8; other++)
                {
                    Assert.True(Rules.ProposePact(s, id, other, 1, id == 2 || other == 2 ? null : 2, C));
                    Rules.AnswerPact(s, other, Assert.Single(s.Proposals), true);
                }
            for (int round = 1; round <= 50; round++)
                for (int id = 0; id < 8; id++)
                    s.Events.Add(new GameEvent(GameEventKind.Betrayal, round, id, (id + 1 + round % 7) % 8));
            var f0 = FichaBuilder.Build(s, 0, C);
            Assert.InRange(f0.Length, 1, FichaBuilder.MaxChars);
            Assert.Contains("RIVAL  pos", f0);
            Assert.Equal(7, f0.Split('\n').Count(l => l.StartsWith("PACTS:")));
            Assert.Contains("PACTS (public", f0);
            Assert.Contains("BETRAYALS", f0);
            const string roundCodes = "123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmno";
            Assert.Contains("1>3:" + new string(new[] { 1, 8, 15, 22, 29, 36, 43, 50 }.Select(r => roundCodes[r - 1]).ToArray()), f0);
            Assert.EndsWith("LAST: none", f0);
        }

        private sealed class Model : IModelBrain
        {
            public string Name { get; }
            public List<(int Round, DecisionRequest Request)> Calls { get; } = new();
            public bool Propose { get; set; }
            public bool Attack { get; set; }
            public Model(string name) { Name = name; }
            public Task<TimeSpan> PrepareAsync(CancellationToken ct) => Task.FromResult(TimeSpan.Zero);
            public Task<BrainChoice> ChooseAsync(DecisionRequest r, CancellationToken ct)
            {
                Calls.Add((r.State.Round, r));
                var replies = r.DiplomacyQuestions.ToDictionary(q => q.Name,
                    q => Choice(Propose && r.State.Round == 1 && q.Name == PactQuestions.ToName ? 'B' : 'A'));
                var move = r.Question.Options.FirstOrDefault(o => o.Kind == ActionKind.Move)
                    ?? r.Question.Options[0];
                var selected = r.Question.Name == PactQuestions.OfferName ? r.Question.Options[0]
                    : Attack && r.State.Round == 1 && r.State.Fighters[r.FighterId].Ap == C.ActionPoints && r.DiplomacyQuestions.Count > 0 ? move
                    : r.Question.Options.FirstOrDefault(o => o.Kind == ActionKind.EndTurn) ?? r.Question.Options[0];
                return Task.FromResult(new BrainChoice(selected.Letter, Choice(selected.Letter).Probabilities, 1,
                    r.StrategyQuestion == null ? null : Choice('D'), replies));
            }
        }

        private static BrainChoice Choice(char letter) => new BrainChoice(letter, new Dictionary<char, double> { [letter] = 1 }, 1);

        private static MatchRunner Runner(IMatchStore store, int maxRounds = 2) =>
            new MatchRunner(new RulesConfig { MaxRounds = maxRounds }, store, null, TimeSpan.FromSeconds(5))
            {
                StateFactory = (names, _) =>
                {
                    var s = MatchState.ForTest(Open(), (names[0], "a1"), (names[1], "l12"));
                    s.Fighters[0].Points = 25;
                    return s;
                }
            };

        [Fact]
        public async Task TwoStepRunnerStoresQuestionsAndPaysBeforeFirstAction()
        {
            var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".db");
            var from = new Model("Flash") { Propose = true, Attack = true };
            var to = new Model("Kev");
            try
            {
                using var store = new SqliteMatchStore(path);
                long batch = store.BeginBatch("diplomacy");
                await Runner(store).RunAsync(batch, 1, new[] { from, to }, CancellationToken.None);
                Assert.Equal("action", from.Calls[0].Request.Question.Name);
                Assert.NotNull(from.Calls[0].Request.StrategyQuestion);
                Assert.Equal(PactQuestions.ToName, Assert.Single(from.Calls[0].Request.DiplomacyQuestions).Name);
                // 25 points buy only the 1-round pact: picking Kev picked it, no second request (a question needs two options).
                Assert.DoesNotContain(from.Calls, call => call.Request.Question.Name == PactQuestions.OfferName);
                // Kev answers in a request of its own, before its first action.
                int replyAt = to.Calls.FindIndex(call => call.Request.Question.Name.StartsWith(PactQuestions.ReplyPrefix));
                var reply = to.Calls[replyAt].Request.Question;
                Assert.Empty(to.Calls[replyAt].Request.DiplomacyQuestions);
                Assert.Equal("action", to.Calls[replyAt + 1].Request.Question.Name);
                Assert.Equal("pact_reply_0", reply.Name);
                Assert.Contains("Flash proposes a non-aggression pact for 1 round", reply.Instructions);
                using var db = new SQLiteConnection(path, SQLiteOpenFlags.ReadOnly);
                var decisions = db.Query<DecisionRow>("select * from decisions order by id");
                Assert.Contains(decisions, d => d.QuestionName == PactQuestions.ToName && d.OptionText == "Kev" && d.Step == 1);
                Assert.Contains(decisions, d => d.QuestionName == PactQuestions.OfferName && d.Step == 2);
                Assert.Contains(decisions, d => d.QuestionName == reply.Name && d.OptionText == "accept");
                var events = db.Query<EventRow>("select * from events order by seq");
                var proposed = Assert.Single(events, e => e.Kind == nameof(GameEventKind.PactProposed));
                Assert.True(proposed.Seq < events.First(e => e.Kind == nameof(GameEventKind.Moved)).Seq);
                Assert.Contains("|-25|1:-1:0", proposed.Data);
                Assert.Contains(store.DiplomacyCounts(batch), c => c.Name == "Flash" && c.Kind == "PactAccepted" && c.Count == 1);
            }
            finally
            {
                foreach (var f in new[] { path, path + "-wal", path + "-shm" }) System.IO.File.Delete(f);
            }
        }

        [Theory]
        [InlineData(true)] [InlineData(false)]
        public async Task BotsAnswerDeterministicallyWithoutChangingTheirActionDraws(bool random)
        {
            async Task<(InMemoryMatchStore Store, MatchResult Result)> Run(bool propose)
            {
                var store = new InMemoryMatchStore();
                var from = new Model("Flash") { Propose = propose };
                IBrain bot = random ? new RandomBot(37) : new SimpleBot();
                var result = await Runner(store, 2).RunAsync(1, 1, new[] { from, bot }, CancellationToken.None);
                return (store, result);
            }
            var baseline = await Run(false);
            var withPact = await Run(true);
            var reply = Assert.Single(withPact.Store.Decisions, d => d.Question.Name == "pact_reply_0");
            Assert.Equal(random ? 'A' : 'B', reply.Choice!.Letter);
            Assert.Equal(TimeSpan.Zero, reply.Think);
            Assert.Equal(baseline.Result.Seats[1].Decisions, withPact.Result.Seats[1].Decisions);
            var baselineMoves = baseline.Store.Events.Select(e => e.Event).Where(e => e.ActorId == 1 && e.Kind == GameEventKind.Moved);
            var pactMoves = withPact.Store.Events.Select(e => e.Event).Where(e => e.ActorId == 1 && e.Kind == GameEventKind.Moved);
            Assert.Equal(baselineMoves.Select(EventLog.Serialize), pactMoves.Select(EventLog.Serialize));
        }
    }
}
