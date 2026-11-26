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
using Xunit;

namespace ArenaDecision.Tests.Core
{
    public class ChestTests
    {
        private static readonly RulesConfig C = RulesConfig.Default;

        private static ArenaMap Open(int n) =>
            ArenaMap.FromAscii(Enumerable.Repeat(new string('.', n), n).ToArray());

        private static Coord P(string n) => Coord.Parse(n);

        private static GameAction Find(MatchState s, int id, ActionKind k, int? target = null, Direction? dir = null, RulesConfig? c = null) =>
            Rules.LegalActions(s, id, c ?? C).First(a => a.Kind == k && a.TargetId == target && (dir == null || a.Dir == dir));

        private static IReadOnlyList<GameEvent> Do(MatchState s, int id, ActionKind k, int? target = null, Direction? dir = null, RulesConfig? c = null) =>
            Rules.Apply(s, id, Find(s, id, k, target, dir, c), c ?? C);

        private static void Run(MatchEngine e) { while (e.BeginNextTurn() != null) e.EndTurn(); }

        private static MatchState WithChest(MatchState s, string chest, ChestContent k, string? key = null, int carrier = -1)
        {
            s.Chest = new Chest(P(chest), k); s.ChestSpawned = true;
            if (key != null) s.KeyPos = P(key);
            s.KeyCarrierId = carrier;
            return s;
        }

        // ---- spawn round ----

        [Fact] public void ChestRound_Range_ForFifteenAndNineRounds()
        {
            var seen15 = new HashSet<int>(); var seen9 = new HashSet<int>();
            for (ulong seed = 1; seed <= 400; seed++)
            {
                int r15 = PickupPlacer.DrawChestRound(new RulesConfig { MaxRounds = 15 }, new SeededRng(seed));
                int r9 = PickupPlacer.DrawChestRound(new RulesConfig { MaxRounds = 9 }, new SeededRng(seed));
                Assert.InRange(r15, 10, 13); Assert.InRange(r9, 6, 7);
                seen15.Add(r15); seen9.Add(r9);
            }
            Assert.Equal(new[] { 10, 11, 12, 13 }, seen15.OrderBy(x => x));
            Assert.Equal(new[] { 6, 7 }, seen9.OrderBy(x => x));
            Assert.Equal(4, PickupPlacer.DrawChestRound(new RulesConfig { MaxRounds = 5 }, new SeededRng(1)));
            Assert.InRange(PickupPlacer.DrawChestRound(new RulesConfig { MaxRounds = 50 }, new SeededRng(3)), 10, 48);
        }

        [Fact] public void Chest_AppearsAtTheStartOfItsRound_AndOnlyOnce()
        {
            foreach (int maxRounds in new[] { 15, 9 })
                for (ulong seed = 1; seed <= 30; seed++)
                {
                    var c = new RulesConfig { MaxRounds = maxRounds };
                    var s = MatchEngine.NewLevel1(new[] { "A", "B", "C" }, new SeededRng(seed));
                    var e = new MatchEngine(s, c, new SeededRng(seed));
                    Run(e);
                    var sp = Assert.Single(s.Events, x => x.Kind == GameEventKind.ChestSpawned);
                    Assert.Equal(e.ChestRound, sp.Round);
                    Assert.InRange(sp.Round, maxRounds == 15 ? 10 : 6, maxRounds == 15 ? 13 : 7);
                    Assert.True(s.Events.FindIndex(x => x.Kind == GameEventKind.RoundStarted && x.Round == sp.Round) < s.Events.IndexOf(sp));
                    Assert.Equal(sp.Round, s.Events.First(x => x.Kind == GameEventKind.TurnStarted && x.Round >= sp.Round).Round); // before the first turn of that round
                }
        }

        [Fact] public void Chest_NoSpawn_WhenNoKeyCellIsFarEnough()
        {
            var s = MatchState.ForTest(Open(5), ("A", "a1"), ("B", "e5"));
            s.Round = 10;
            Assert.False(PickupPlacer.TrySpawnChest(s, new RulesConfig { ChestKeyMinSteps = 20 }, new SeededRng(1)));
            Assert.Null(s.Chest); Assert.Null(s.KeyPos); Assert.True(s.ChestSpawned);
            Assert.DoesNotContain(s.Events, x => x.Kind == GameEventKind.ChestSpawned);
        }

        [Fact] public void Placement_Invariants_OverManySeedsAndPlayerCounts()
        {
            for (int players = 2; players <= 8; players++)
                for (ulong seed = 1; seed <= 60; seed++)
                {
                    var names = Enumerable.Range(0, players).Select(i => "P" + i).ToList();
                    var s = MatchEngine.NewLevel1(names, new SeededRng(seed));
                    s.Round = 10;
                    string why = players + "/" + seed;
                    Assert.True(PickupPlacer.TrySpawnChest(s, C, new SeededRng(seed * 7)), why);
                    var chest = s.Chest!; var key = s.KeyPos!.Value;
                    Assert.False(s.Map.IsWall(chest.Pos), why); Assert.False(s.Map.IsWall(key), why);
                    Assert.NotEqual(chest.Pos, key);
                    Assert.All(s.Fighters, f => { Assert.NotEqual(chest.Pos, f.Pos); Assert.NotEqual(key, f.Pos); });
                    Assert.All(s.Prizes, z => { Assert.NotEqual(chest.Pos, z.Pos); Assert.NotEqual(key, z.Pos); });
                    Assert.All(s.Traps, t => { Assert.NotEqual(chest.Pos, t.Pos); Assert.NotEqual(key, t.Pos); Assert.NotEqual(chest.Pos, t.HintPos); Assert.NotEqual(key, t.HintPos); });
                    Assert.True(MapGenerator.PathSteps(s.Map, chest.Pos, key) >= C.ChestKeyMinSteps, why);
                    // the chest never cuts the floor: every other floor cell stays reachable from a fighter
                    int floor = 0;
                    for (int x = 0; x < s.Map.Size; x++) for (int y = 0; y < s.Map.Height; y++) if (!s.Map.IsWall(new Coord(x, y))) floor++;
                    int reached = 0;
                    foreach (int d in MapGenerator.Distances(s.Map, s.Fighters[0].Pos, chest.Pos)) if (d >= 0) reached++;
                    Assert.Equal(floor - 1, reached);
                    var ev = Assert.Single(s.Events, x => x.Kind == GameEventKind.ChestSpawned);
                    Assert.Equal(chest.Pos, ev.To); Assert.Equal(key, ev.From); Assert.Equal(chest.Contents.ToString(), ev.Detail);
                    Assert.Equal(-1, ev.ActorId); Assert.Equal(10, ev.Round);
                }
        }

        [Fact] public void Placement_IsDeterministic_AndDrawsAllContents()
        {
            var seen = new HashSet<ChestContent>();
            for (ulong seed = 1; seed <= 60; seed++)
            {
                var a = MatchEngine.NewLevel1(new[] { "A", "B" }, new SeededRng(seed)); var b = MatchEngine.NewLevel1(new[] { "A", "B" }, new SeededRng(seed));
                PickupPlacer.TrySpawnChest(a, C, new SeededRng(seed + 100)); PickupPlacer.TrySpawnChest(b, C, new SeededRng(seed + 100));
                Assert.Equal(a.Chest!.Pos, b.Chest!.Pos); Assert.Equal(a.KeyPos, b.KeyPos); Assert.Equal(a.Chest.Contents, b.Chest.Contents);
                seen.Add(a.Chest.Contents);
            }
            Assert.Equal(3, seen.Count);
        }

        [Fact] public void LaterPrizes_NeverLandOnChestOrKey()
        {
            for (ulong seed = 1; seed <= 40; seed++)
            {
                var s = MatchEngine.NewLevel1(new[] { "A", "B" }, new SeededRng(seed));
                PickupPlacer.TrySpawnChest(s, C, new SeededRng(seed));
                for (int i = 0; i < 40; i++) PickupPlacer.TrySpawnPrize(s, new SeededRng(seed + (ulong)i));
                Assert.DoesNotContain(s.Prizes, z => z.Pos == s.Chest!.Pos || z.Pos == s.KeyPos);
            }
        }

        // ---- blocking ----

        [Fact] public void Chest_BlocksMovement_AndShoveStopsBeforeIt()
        {
            var s = WithChest(MatchState.ForTest(Open(8), ("A", "c4"), ("B", "d4")), "e4", ChestContent.Treasure, "a1");
            Assert.DoesNotContain(Rules.LegalActions(s, 1, C), a => a.Kind == ActionKind.Move && a.Dir == Direction.East);
            Assert.Contains(Rules.LegalActions(s, 1, C), a => a.Kind == ActionKind.Move && a.Dir == Direction.North);
            Assert.Equal(P("d4"), Rules.ShoveLanding(s, s.Fighters[1], Direction.East, C)); // chest is right behind
            var s2 = WithChest(MatchState.ForTest(Open(8), ("A", "c4"), ("B", "d4")), "f4", ChestContent.Treasure, "a1");
            Assert.Equal(P("e4"), Rules.ShoveLanding(s2, s2.Fighters[1], Direction.East, C)); // one free cell, then the chest
        }

        [Fact] public void PathSteps_GoAroundTheChest()
        {
            var s = WithChest(MatchState.ForTest(Open(5), ("A", "a3"), ("B", "e3")), "c3", ChestContent.Treasure, "a1");
            Assert.Equal(4, MapGenerator.Distances(s.Map, P("a3"))[4, 2]);
            Assert.Equal(6, MapGenerator.Distances(s.Map, P("a3"), P("c3"))[4, 2]);
        }

        // ---- key ----

        [Fact] public void Key_IsTakenByEntering_Move()
        {
            var s = WithChest(MatchState.ForTest(Open(8), ("A", "c4"), ("B", "h8")), "g1", ChestContent.Treasure, "d4");
            var ev = Do(s, 0, ActionKind.Move, dir: Direction.East);
            var k = Assert.Single(ev, x => x.Kind == GameEventKind.KeyTaken);
            Assert.Equal(0, k.ActorId); Assert.Equal(P("d4"), k.To);
            Assert.Equal(0, s.KeyCarrierId); Assert.Null(s.KeyPos);
        }

        [Fact] public void Key_IsTakenByTheVictim_WhenAShoveLandsOnIt()
        {
            var s = WithChest(MatchState.ForTest(Open(8), ("A", "c4"), ("B", "d4")), "g1", ChestContent.Treasure, "f4");
            var ev = Do(s, 0, ActionKind.Shove, 1);
            var k = Assert.Single(ev, x => x.Kind == GameEventKind.KeyTaken);
            Assert.Equal(1, k.ActorId); Assert.Equal(1, s.KeyCarrierId); Assert.Equal(P("f4"), s.Fighters[1].Pos);
        }

        [Fact] public void Key_DropsOnTheCarriersCell_WhenEliminated_AndCanBeTakenAgain()
        {
            var s = WithChest(MatchState.ForTest(Open(8), ("A", "c4"), ("B", "d4"), ("C", "d7")), "g1", ChestContent.Treasure, carrier: 1);
            s.Fighters[1].Hp = 5;
            var ev = Do(s, 0, ActionKind.Strike, 1).ToList();
            var drop = Assert.Single(ev, x => x.Kind == GameEventKind.KeyDropped);
            Assert.Equal(1, drop.ActorId); Assert.Equal(P("d4"), drop.To);
            Assert.True(ev.IndexOf(drop) > ev.FindIndex(x => x.Kind == GameEventKind.Eliminated));
            Assert.Equal(-1, s.KeyCarrierId); Assert.Equal(P("d4"), s.KeyPos);
            Do(s, 0, ActionKind.Move, dir: Direction.East);
            Assert.Equal(0, s.KeyCarrierId);
        }

        [Fact] public void Key_StaysWithItsCarrier_WhenSomeoneElseDies()
        {
            var s = WithChest(MatchState.ForTest(Open(8), ("A", "c4"), ("B", "h8"), ("C", "a8")), "g1", ChestContent.Treasure, carrier: 1);
            Rules.DealDamage(s, 2, s.Fighters[0], 999, true, C, "x");
            Assert.Equal(1, s.KeyCarrierId); Assert.DoesNotContain(s.Events, x => x.Kind == GameEventKind.KeyDropped);
            Rules.DealDamage(s, 1, s.Fighters[1], 999, true, C, "self"); // self-inflicted (trap, burn, poison) also drops it
            Assert.Equal(P("h8"), s.KeyPos);
        }

        // ---- open ----

        [Fact] public void OpenChest_Legality()
        {
            var s = WithChest(MatchState.ForTest(Open(8), ("A", "c4"), ("B", "h8")), "d4", ChestContent.Treasure, "a1");
            bool Has() => Rules.LegalActions(s, 0, C).Any(a => a.Kind == ActionKind.OpenChest);
            Assert.False(Has());                                      // no key
            s.KeyPos = null; s.KeyCarrierId = 1; Assert.False(Has()); // someone else holds it
            s.KeyCarrierId = 0; Assert.True(Has());
            s.Fighters[0].Ap = 1; Assert.False(Has()); s.Fighters[0].Ap = 2; Assert.True(Has());
            s.Fighters[0].Pos = P("c5"); Assert.False(Has());         // diagonal
            s.Fighters[0].Pos = P("b4"); Assert.False(Has());         // two cells away
            s.Fighters[0].Pos = P("d5"); Assert.True(Has());
            s.Fighters[0].Pos = P("e4"); Assert.True(Has());
            Assert.DoesNotContain(Rules.LegalActions(s, 1, C), a => a.Kind == ActionKind.OpenChest);
            s.Chest = null; Assert.False(Has());
        }

        [Fact] public void OpenChest_Treasure_GivesConfiguredPoints_AndChestAndKeyVanish()
        {
            var c = new RulesConfig { ChestTreasurePoints = 77 };
            var s = WithChest(MatchState.ForTest(Open(8), ("A", "c4"), ("B", "h8")), "d4", ChestContent.Treasure, carrier: 0);
            Assert.Equal(2, Find(s, 0, ActionKind.OpenChest, c: c).Cost);
            var ev = Do(s, 0, ActionKind.OpenChest, c: c);
            Assert.Equal(77, s.Fighters[0].Points); Assert.Equal(8, s.Fighters[0].Ap);
            var o = Assert.Single(ev); Assert.Equal(GameEventKind.ChestOpened, o.Kind);
            Assert.Equal(0, o.ActorId); Assert.Equal(P("d4"), o.To); Assert.Equal(77, o.Amount); Assert.Equal("Treasure", o.Detail);
            Assert.Null(s.Chest); Assert.Null(s.KeyPos); Assert.Equal(-1, s.KeyCarrierId);
            Assert.True(s.ChestSpawned); // never respawns
            Assert.Contains(Rules.LegalActions(s, 0, c), a => a.Kind == ActionKind.Move && a.Dir == Direction.East); // the cell is free again
        }

        [Fact] public void OpenChest_Elixir_FullHp_AndPotionsCapped()
        {
            var s = WithChest(MatchState.ForTest(Open(8), ("A", "c4"), ("B", "h8")), "d4", ChestContent.Elixir, carrier: 0);
            s.Fighters[0].Hp = 10; s.Fighters[0].Potions = 0;
            var o = Assert.Single(Do(s, 0, ActionKind.OpenChest));
            Assert.Equal(100, s.Fighters[0].Hp); Assert.Equal(2, s.Fighters[0].Potions); Assert.Equal(0, o.Amount); Assert.Equal("Elixir", o.Detail);
            var c = new RulesConfig { MaxPotions = 5 };
            var s2 = WithChest(MatchState.ForTest(Open(8), ("A", "c4"), ("B", "h8")), "d4", ChestContent.Elixir, carrier: 0);
            s2.Fighters[0].Potions = 4; Do(s2, 0, ActionKind.OpenChest, c: c);
            Assert.Equal(5, s2.Fighters[0].Potions);
            var s3 = WithChest(MatchState.ForTest(Open(8), ("A", "c4"), ("B", "h8")), "d4", ChestContent.Elixir, carrier: 0);
            s3.Fighters[0].Potions = 2; Do(s3, 0, ActionKind.OpenChest); // default cap is 2
            Assert.Equal(2, s3.Fighters[0].Potions);
        }

        [Fact] public void OpenChest_Legendary_SetsTheWeaponFlag_ForTheRestOfTheMatch()
        {
            var s = WithChest(MatchState.ForTest(Open(8), ("A", "c4"), ("B", "d5")), "d4", ChestContent.LegendaryWeapon, carrier: 0);
            var o = Assert.Single(Do(s, 0, ActionKind.OpenChest));
            Assert.True(s.Fighters[0].HasLegendaryWeapon); Assert.False(s.Fighters[1].HasLegendaryWeapon);
            Assert.Equal("LegendaryWeapon", o.Detail); Assert.Equal(0, o.Amount);
            Do(s, 0, ActionKind.Defend); Assert.True(s.Fighters[0].HasLegendaryWeapon);
        }

        [Fact] public void Legendary_DoubleDamage_PerWeapon()
        {
            MatchState Fresh() { var s = MatchState.ForTest(Open(10), ("A", "c4"), ("B", "d4"), ("C", "c8")); s.Fighters[0].HasLegendaryWeapon = true; return s; }
            var s1 = Fresh(); Do(s1, 0, ActionKind.Strike, 1); Assert.Equal(100 - 24, s1.Fighters[1].Hp); Assert.Equal(24, s1.Fighters[0].Points);
            var s2 = Fresh(); Do(s2, 0, ActionKind.HeavyStrike, 1); Assert.Equal(100 - 44, s2.Fighters[1].Hp);
            var s3 = Fresh(); Do(s3, 0, ActionKind.Shove, 1); Assert.Equal(100 - 8, s3.Fighters[1].Hp);
            var s4 = Fresh(); Do(s4, 0, ActionKind.Arrow, 2); Assert.Equal(100 - 18, s4.Fighters[2].Hp);
            var s5 = Fresh(); Do(s5, 0, ActionKind.Fireball, 1); Assert.Equal(100 - 14, s5.Fighters[1].Hp); // fireball is not a weapon hit
            var s6 = Fresh(); s6.Fighters[1].Defending = true; Do(s6, 0, ActionKind.Strike, 1); Assert.Equal(100 - 12, s6.Fighters[1].Hp); // defend halves the doubled hit
            var s7 = Fresh(); s7.Fighters[1].Defending = true; Do(s7, 0, ActionKind.HeavyStrike, 1); Assert.Equal(100 - 44, s7.Fighters[1].Hp);
            var s8 = Fresh(); s8.Fighters[1].Hp = 20; Do(s8, 0, ActionKind.Strike, 1); Assert.False(s8.Fighters[1].Alive); // 24 caps at hp
            Assert.Equal(20 + 50, s8.Fighters[0].Points);
            var s9 = Fresh(); s9.Fighters[1].HasLegendaryWeapon = false; s9.Fighters[1].Ap = 10; // a rival without it still deals 12
            Do(s9, 1, ActionKind.Strike, 0); Assert.Equal(100 - 12, s9.Fighters[0].Hp);
        }

        [Fact] public void Legendary_ShowsInOutcomeTexts()
        {
            var s = MatchState.ForTest(Open(10), ("A", "c4"), ("B", "d4"), ("C", "c7"));
            string Txt(ActionKind k, int t) => Find(s, 0, k, t).Describe(s, C);
            Assert.Contains(": 12 dmg, B hp 100 -> 88, +12 points", Txt(ActionKind.Strike, 1));
            s.Fighters[0].HasLegendaryWeapon = true;
            Assert.Contains(": 24 dmg, B hp 100 -> 76, +24 points", Txt(ActionKind.Strike, 1));
            Assert.Contains(": 44 dmg, B hp 100 -> 56, +44 points", Txt(ActionKind.HeavyStrike, 1));
            Assert.Contains(": 8 dmg, B hp 100 -> 92, +8 points", Txt(ActionKind.Shove, 1));
            Assert.Contains(": 18 dmg, C hp 100 -> 82, +18 points", Txt(ActionKind.Arrow, 2));
            Assert.Contains(": B -14 (hp 100 -> 86)", Txt(ActionKind.Fireball, 1)); // not boosted
            s.Fighters[1].Hp = 20;
            Assert.Contains("hp 20 -> 0, ELIMINATES B, +70 points", Txt(ActionKind.Strike, 1)); // capped at hp: 20 + 50 kill
        }

        [Fact] public void Describe_OpenChest_PerContent()
        {
            var s = WithChest(MatchState.ForTest(Open(8), ("A", "c4"), ("B", "h8")), "d4", ChestContent.LegendaryWeapon, carrier: 0);
            Assert.Equal("Open chest (2 AP): legendary weapon", Find(s, 0, ActionKind.OpenChest).Describe(s, C));
            s.Chest = new Chest(P("d4"), ChestContent.Treasure);
            Assert.Equal("Open chest (2 AP): treasure, +150 points", Find(s, 0, ActionKind.OpenChest).Describe(s, C));
            s.Chest = new Chest(P("d4"), ChestContent.Elixir);
            Assert.Equal("Open chest (2 AP): elixir (+1 potion)", Find(s, 0, ActionKind.OpenChest).Describe(s, C)); // default potions 1, cap 2
            s.Fighters[0].Hp = 40; s.Fighters[0].Potions = 0;
            Assert.Equal("Open chest (2 AP): elixir (hp 40 -> 100, +2 potions)", Find(s, 0, ActionKind.OpenChest).Describe(s, C));
            s.Fighters[0].Hp = 100; s.Fighters[0].Potions = 2;
            Assert.Equal("Open chest (2 AP): elixir (no effect now)", Find(s, 0, ActionKind.OpenChest).Describe(s, C));
        }

        // ---- survive end ----

        [Fact] public void SurviveEnd_PaidOnce_OnEveryEndPath()
        {
            // 1) round limit: everyone alive is paid once, nothing per round
            var s1 = MatchState.ForTest(Open(6), ("A", "a1"), ("B", "f6"), ("C", "a6"));
            Run(new MatchEngine(s1, new RulesConfig { MaxRounds = 5 }, new SeededRng(7)));
            Assert.Equal(3, s1.Events.Count(x => x.Kind == GameEventKind.SurviveEnd));
            Assert.All(s1.Fighters, f => Assert.Equal(50, f.Points));
            // 2) last standing by a kill: survive end first, then the last-standing bonus, both for the winner only
            var s2 = MatchState.ForTest(Open(5), ("A", "c2"), ("B", "c3"));
            var e2 = new MatchEngine(s2, C, new SeededRng(7));
            int first = e2.BeginNextTurn()!.Value; e2.EndTurn();
            int second = e2.BeginNextTurn()!.Value;
            s2.Fighters[first].Hp = 10; Do(s2, second, ActionKind.Strike, first); e2.EndTurn();
            var paid = Assert.Single(s2.Events, x => x.Kind == GameEventKind.SurviveEnd);
            Assert.Equal(second, paid.ActorId); Assert.Equal(50, paid.Amount);
            var end = Assert.Single(s2.Events, x => x.Kind == GameEventKind.LevelEnded);
            Assert.Equal(50, end.Amount); Assert.Equal(second, end.ActorId);
            Assert.True(s2.Events.IndexOf(paid) < s2.Events.IndexOf(end));
            Assert.Equal(10 + 50 + 50 + 50, s2.Fighters[second].Points);
            // 3) a burn kill while opening a turn
            var s3 = MatchState.ForTest(Open(6), ("A", "a1"), ("B", "c1"));
            var e3 = new MatchEngine(s3, C, new SeededRng(7));
            var b = s3.Fighters[e3.TurnOrder[0]]; var a = s3.Fighters[e3.TurnOrder[1]];
            b.Hp = 5; b.BurnTurnsLeft = 2; b.BurnSourceId = a.Id;
            Assert.Null(e3.BeginNextTurn());
            Assert.Equal(a.Id, Assert.Single(s3.Events, x => x.Kind == GameEventKind.SurviveEnd).ActorId);
            // 4) a poison kill at the end of a round
            var s5 = MatchState.ForTest(Open(6), ("A", "a1"), ("B", "f6"));
            var e5 = new MatchEngine(s5, C, new SeededRng(7));
            for (int i = 0; i < 2; i++) { e5.BeginNextTurn(); e5.EndTurn(); }
            s5.Fighters[1].Hp = 3; s5.Fighters[1].PoisonRoundsLeft = 2; s5.Fighters[1].PoisonSourceId = 0;
            Assert.Null(e5.BeginNextTurn());
            Assert.Equal(0, Assert.Single(s5.Events, x => x.Kind == GameEventKind.SurviveEnd).ActorId);
            // 5) everybody dead: nothing to pay, no winner
            var s4 = MatchState.ForTest(Open(5), ("A", "c2"), ("B", "c3"));
            var e4 = new MatchEngine(s4, C, new SeededRng(7));
            e4.BeginNextTurn();
            foreach (var f in s4.Fighters) { f.Alive = false; f.Hp = 0; }
            Assert.True(e4.TryFinishLevel());
            Assert.DoesNotContain(s4.Events, x => x.Kind == GameEventKind.SurviveEnd);
            Assert.Equal(-1, Assert.Single(s4.Events, x => x.Kind == GameEventKind.LevelEnded).ActorId);
        }

        [Fact] public void SurviveEnd_NotPaidBeforeTheEnd_NorToTheDead()
        {
            var s = MatchState.ForTest(Open(6), ("A", "a1"), ("B", "f6"), ("C", "a6"));
            s.Fighters[2].Alive = false; s.Fighters[2].Hp = 0;
            var e = new MatchEngine(s, new RulesConfig { MaxRounds = 5 }, new SeededRng(7));
            for (int i = 0; i < 6; i++) { e.BeginNextTurn(); e.EndTurn(); }
            Assert.DoesNotContain(s.Events, x => x.Kind == GameEventKind.SurviveEnd);
            Assert.All(s.Fighters, f => Assert.Equal(0, f.Points));
            Run(e);
            Assert.Equal(2, s.Events.Count(x => x.Kind == GameEventKind.SurviveEnd));
            Assert.Equal(0, s.Fighters[2].Points);
        }

        // ---- ficha / model text ----

        [Fact] public void Ficha_ChestLine_Variants_AndStatus()
        {
            var s = WithChest(MatchState.ForTest(Open(12), ("A", "c1"), ("Flash", "j9")), "k12", ChestContent.LegendaryWeapon, "f9");
            Assert.Contains("\nCHEST at k12 (contains: legendary weapon) · KEY at f9\n", FichaBuilder.Build(s, 0, C));
            s.KeyPos = null; s.KeyCarrierId = 1;
            Assert.Contains("\nCHEST at k12 (contains: legendary weapon) · KEY: carried by Flash\n", FichaBuilder.Build(s, 0, C));
            Assert.Contains("\nCHEST at k12 (contains: legendary weapon) · KEY: carried by you\n", FichaBuilder.Build(s, 1, C));
            s.Chest = new Chest(P("k12"), ChestContent.Treasure);
            Assert.Contains("(contains: treasure)", FichaBuilder.Build(s, 0, C));
            s.Chest = new Chest(P("k12"), ChestContent.Elixir);
            Assert.Contains("(contains: elixir)", FichaBuilder.Build(s, 0, C));
            s.Chest = null; s.KeyCarrierId = -1;
            Assert.DoesNotContain("CHEST at", FichaBuilder.Build(s, 0, C));
            Assert.DoesNotContain("LEGENDARY", FichaBuilder.Build(s, 0, C).Substring(FichaBuilder.RulesPrefix(C).Length));
            s.Fighters[0].HasLegendaryWeapon = true;
            Assert.Contains("LEGENDARY WEAPON (double damage)", FichaBuilder.Build(s, 0, C).Split('\n').First(l => l.StartsWith("STATUS")));
            Assert.DoesNotContain("LEGENDARY", FichaBuilder.Build(s, 1, C).Split('\n').First(l => l.StartsWith("STATUS")));
        }

        [Fact] public void Rules_ExplainTheChestInOneLine()
        {
            var l1 = Assert.Single(FichaBuilder.RulesPrefix(C).Split('\n'), l => l.StartsWith("A special chest"));
            Assert.Contains("blocks movement like a wall", l1); Assert.Contains("Open chest 2 AP on a cell next to it (up, down, left or right)", l1);
            Assert.Contains("treasure +150 points", l1); Assert.Contains("legendary weapon (double damage", l1); Assert.Contains("elixir (full hp, +2 potions)", l1);
        }

        [Fact] public void Rules_UseConfiguredPointsAndRounds()
        {
            var c = new RulesConfig { MaxRounds = 9, SurviveEndPoints = 3, CrystalPoints = 7, PointsPerDamage = 2, KillPoints = 11, LastStandingPoints = 13, ChestTreasurePoints = 17 };
            var lines = FichaBuilder.RulesPrefix(c).Split('\n');
            Assert.Contains("The match ends after round 9 or when at most one fighter is alive.", lines);
            Assert.Contains("Points: +3 for surviving to the end, +7 per crystal, +2 per hp of damage to a rival, +11 per rival eliminated, "
                + "+13 for being last alive, +17 for opening a treasure chest.", lines);
        }

        [Fact] public void MoveHints_KeyAndChest()
        {
            var s = WithChest(MatchState.ForTest(Open(12), ("A", "c4"), ("B", "l12")), "k1", ChestContent.Treasure, "f4");
            string East() => Find(s, 0, ActionKind.Move, dir: Direction.East).Describe(s, C);
            string West() => Find(s, 0, ActionKind.Move, dir: Direction.West).Describe(s, C);
            Assert.Contains("; closer to the key at f4: 3 -> 2 steps; ", East());
            Assert.Contains("; away from the key at f4: 3 -> 4 steps; ", West());
            s.KeyPos = null; s.KeyCarrierId = 0; // carrying: head for a cell next to the chest at k1 (11 steps to the chest cell, 10 to its side)
            Assert.Contains("closer to the chest at k1: 10 -> 9 steps", East());
            Assert.DoesNotContain("the key", East());
            s.KeyCarrierId = 1; // someone else carries it: no hint
            Assert.DoesNotContain("the key at", East()); Assert.DoesNotContain("the chest at", East());
            s.Chest = null; s.KeyCarrierId = -1;
            Assert.DoesNotContain("the key at", East()); Assert.DoesNotContain("the chest at", East());
        }

        [Fact] public void MoveHints_WalkAroundTheChest()
        {
            // chest between the fighter and the key: the step count is the detour, not the straight line
            var s = WithChest(MatchState.ForTest(Open(9), ("A", "a5"), ("B", "i1")), "b5", ChestContent.Treasure, "c5");
            Assert.Contains("closer to the key at c5: 4 -> 3 steps", Find(s, 0, ActionKind.Move, dir: Direction.North).Describe(s, C));
        }

        [Fact] public void Ficha_StaysWithinBudget_EightFightersOn20x20_WithChestLines()
        {
            var names = Enumerable.Range(0, 8).Select(i => "Fighter" + i).ToList();
            var s = MatchEngine.NewLevel1(names, new SeededRng(11));
            Assert.Equal(20, s.Map.Size);
            s.Round = 12;
            Assert.True(PickupPlacer.TrySpawnChest(s, C, new SeededRng(3)));
            s.KeyPos = null; s.KeyCarrierId = 3;
            foreach (var t in s.Traps) s.Fighters[0].KnownTraps.Add(t.Id);
            s.Fighters[0].HasLegendaryWeapon = true; s.Fighters[0].Hp = 20; s.Fighters[0].BurnTurnsLeft = 2; s.Fighters[0].PoisonRoundsLeft = 2;
            foreach (int who in new[] { 0, 3 }) for (int i = 0; i < 20; i++) s.Events.Add(new GameEvent(GameEventKind.Moved, 12, who, null, new Coord(1, 1), new Coord(1, 2)));
            foreach (int id in new[] { 0, 3 })
            {
                var f = FichaBuilder.Build(s, id, C, FighterStrategy.Stealth);
                Assert.True(f.Length <= FichaBuilder.MaxChars, f.Length.ToString());
                Assert.Contains("YOUR STRATEGY: stealth — stay away from rivals and score from prizes and the chest", f.Split('\n'));
                Assert.Contains("CHEST at " + s.Chest!.Pos.Name, f);
                Assert.Equal(FichaBuilder.MaxLast, f.Substring(f.IndexOf("LAST:", StringComparison.Ordinal)).Split('\n').Skip(1).Count(l => l.Length > 0)); // memory not pushed out
            }
        }

        // ---- bots, determinism, whole matches ----

        [Fact] public async Task BotMatches_SpawnChests_AndStayDeterministic()
        {
            int spawned = 0;
            for (ulong seed = 1; seed <= 25; seed++)
            {
                async Task<(MatchResult, InMemoryMatchStore)> Play()
                {
                    var store = new InMemoryMatchStore();
                    var r = await new MatchRunner(C, store, null, TimeSpan.FromSeconds(60)).RunAsync(1, seed,
                        new IBrain[] { new RandomBot(1), new RandomBot(2), new RandomBot(3), new SimpleBot() }, CancellationToken.None);
                    return (r, store);
                }
                var (a, store) = await Play(); var (b, _) = await Play();
                Assert.Equal(a.EventHash, b.EventHash);
                var ev = store.Events.Select(x => x.Event).ToList();
                int sp = ev.Count(x => x.Kind == GameEventKind.ChestSpawned);
                spawned += sp;
                Assert.True(sp <= 1);
                Assert.DoesNotContain(ev, x => x.Kind == GameEventKind.RoundAlive);
                Assert.True(ev.Count(x => x.Kind == GameEventKind.SurviveEnd) <= 4);
            }
            Assert.True(spawned > 0, "no chest spawned in 25 matches");
        }

        [Fact] public void SimpleBot_IgnoresTheChest()
        {
            var s = WithChest(MatchState.ForTest(Open(8), ("A", "c4"), ("B", "h8")), "d4", ChestContent.Treasure, carrier: 0);
            var q = QuestionBuilder.ForActions(s, Rules.LegalActions(s, 0, C), C, new SeededRng(1)).First;
            Assert.Contains(q.Options, o => o.Kind == ActionKind.OpenChest);
            var choice = new SimpleBot().ChooseAsync(new DecisionRequest(s, 0, "", q, C), CancellationToken.None).Result;
            Assert.NotEqual(ActionKind.OpenChest, q.Options.First(o => o.Letter == choice.Letter).Kind);
        }
    }
}
