#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace ArenaDecision.Core.Game
{
    public static partial class Rules
    {
        public static IReadOnlyList<GameEvent> Apply(MatchState s, int fighterId, GameAction a, RulesConfig c)
        {
            if (a == null || a.ActorId != fighterId || !LegalActions(s, fighterId, c).Any(l => l.SameAs(a)))
                throw new InvalidOperationException("Illegal action for fighter " + fighterId);
            var me = s.Fighters[fighterId];
            var ev = new List<GameEvent>();
            int start = s.Events.Count;
            me.Ap -= a.Cost;
            var t = a.TargetId.HasValue ? s.Fighters[a.TargetId.Value] : null;
            switch (a.Kind)
            {
                case ActionKind.Move:
                {
                    var from = me.Pos;
                    me.Pos = from.Step(a.Dir!.Value);
                    s.Events.Add(new GameEvent(GameEventKind.Moved, s.Round, me.Id, null, from, me.Pos));
                    Enter(s, me, me.Id, c);
                    break;
                }
                case ActionKind.Strike: DealDamage(s, me.Id, t!, Weapon(me, c.StrikeDamage), false, c, "strike", pactAttack: true); break;
                case ActionKind.HeavyStrike: DealDamage(s, me.Id, t!, Weapon(me, c.HeavyStrikeDamage), true, c, "heavy", pactAttack: true); break;
                case ActionKind.Arrow: DealDamage(s, me.Id, t!, Weapon(me, c.ArrowDamage), false, c, "arrow", pactAttack: true); break;
                case ActionKind.Shove:
                {
                    DealDamage(s, me.Id, t!, Weapon(me, c.ShoveDamage), false, c, "shove", pactAttack: true);
                    if (t!.Alive)
                    {
                        var from = t.Pos;
                        var landing = ShoveLanding(s, t, a.Dir!.Value, c);
                        if (landing != from)
                        {
                            t.Pos = landing;
                            s.Events.Add(new GameEvent(GameEventKind.Pushed, s.Round, me.Id, t.Id, from, landing));
                            Enter(s, t, me.Id, c, shoved: true);
                        }
                    }
                    break;
                }
                case ActionKind.Fireball:
                {
                    var hit = s.Alive.Where(f => f.Pos.Chebyshev(t!.Pos) <= 1).OrderBy(f => f.Id).ToList();
                    foreach (var f in hit)
                    {
                        DealDamage(s, me.Id, f, c.FireballDamage, false, c, "fireball", pactAttack: true);
                        if (!f.Alive) continue;
                        f.BurnTurnsLeft = c.BurnTurns; f.BurnSourceId = me.Id;
                        s.Events.Add(new GameEvent(GameEventKind.Burned, s.Round, me.Id, f.Id, amount: c.BurnTurns));
                    }
                    me.FireballReadyRound = s.Round + c.FireballCooldownRounds;
                    break;
                }
                case ActionKind.Defend:
                    me.Defending = true;
                    s.Events.Add(new GameEvent(GameEventKind.Defended, s.Round, me.Id));
                    break;
                case ActionKind.Heal:
                {
                    int healed = Math.Min(c.HealAmount, c.MaxHp - me.Hp);
                    me.Hp += healed; me.Potions--; me.PoisonRoundsLeft = 0;
                    s.Events.Add(new GameEvent(GameEventKind.Healed, s.Round, me.Id, amount: healed));
                    break;
                }
                case ActionKind.OpenChest:
                {
                    var chest = s.Chest!;
                    int pts = 0;
                    if (chest.Contents == ChestContent.Treasure) { pts = c.ChestTreasurePoints; me.Points += pts; }
                    else if (chest.Contents == ChestContent.LegendaryWeapon) me.HasLegendaryWeapon = true;
                    else { me.Hp = c.MaxHp; me.Potions = Math.Min(c.MaxPotions, me.Potions + ElixirPotions); }
                    s.Chest = null; s.KeyCarrierId = -1; // chest and key vanish
                    s.Events.Add(new GameEvent(GameEventKind.ChestOpened, s.Round, me.Id, null, null, chest.Pos, pts, chest.Contents.ToString()));
                    break;
                }
                case ActionKind.Detect:
                {
                    int found = 0;
                    foreach (var tr in s.Traps)
                        if (!me.Knows(tr) && me.Pos.Manhattan(tr.Pos) <= c.DetectRange) { me.KnownTraps.Add(tr.Id); found++; }
                    s.Events.Add(new GameEvent(GameEventKind.TrapsDetected, s.Round, me.Id, amount: found));
                    break;
                }
            }
            EndPacts(s);
            EndWrath(s);
            for (int i = start; i < s.Events.Count; i++) ev.Add(s.Events[i]);
            return ev;
        }

        /// <summary>`f` has just entered its cell (own move or shove landing): takes the prize and/or key there and/or triggers the trap, credited to `sourceId`.</summary>
        private static void Enter(MatchState s, Fighter f, int sourceId, RulesConfig c, bool shoved = false)
        {
            var prize = s.Prizes.FirstOrDefault(p => p.Pos == f.Pos);
            if (prize != null)
            {
                s.Prizes.Remove(prize);
                int pts = 0;
                if (prize.Kind == PrizeKind.Crystal) { pts = c.CrystalPoints; f.Points += pts; }
                else if (prize.Kind == PrizeKind.Potion) f.Potions = Math.Min(c.MaxPotions, f.Potions + 1);
                else f.BonusApNextTurn += c.EnergyBonusAp;
                s.Events.Add(new GameEvent(GameEventKind.PrizeTaken, s.Round, f.Id, null, null, f.Pos, pts, prize.Kind.ToString()));
            }
            if (s.KeyPos == f.Pos)
            {
                s.KeyPos = null; s.KeyCarrierId = f.Id;
                s.Events.Add(new GameEvent(GameEventKind.KeyTaken, s.Round, f.Id, null, null, f.Pos));
            }
            var trap = s.Traps.FirstOrDefault(t => t.Pos == f.Pos);
            if (trap == null) return;
            trap.Triggered = true;
            int dmg = trap.Kind == TrapKind.Spikes ? Math.Min(c.SpikesDamage, f.Hp) : 0;
            s.Events.Add(new GameEvent(GameEventKind.TrapTriggered, s.Round, sourceId, f.Id, null, f.Pos, dmg, trap.Kind.ToString()));
            if (trap.Kind == TrapKind.Spikes) DealDamage(s, sourceId, f, c.SpikesDamage, true, c, "spikes", pactAttack: shoved);
            else if (trap.Kind == TrapKind.Poison) { f.PoisonRoundsLeft = c.PoisonRounds; f.PoisonSourceId = sourceId; }
            else f.ExhaustedTurnsLeft = c.ExhaustedTurns;
        }

        public static int DealDamage(MatchState s, int sourceId, Fighter target, int raw, bool ignoresDefense, RulesConfig c, string detail) =>
            DealDamage(s, sourceId, target, raw, ignoresDefense, c, detail, pactAttack: false);

        private static int DealDamage(MatchState s, int sourceId, Fighter target, int raw, bool ignoresDefense, RulesConfig c, string detail, bool pactAttack)
        {
            int dmg = target.Defending && !ignoresDefense ? raw / 2 : raw;
            dmg = Math.Min(dmg, target.Hp);
            target.Hp -= dmg;
            bool other = sourceId != target.Id;
            if (dmg > 0)
            {
                s.Events.Add(new GameEvent(GameEventKind.Damaged, s.Round, sourceId, target.Id, amount: dmg, detail: detail));
                if (other)
                {
                    var src = s.Fighters[sourceId];
                    src.Points += dmg * c.PointsPerDamage;
                    target.DamageTakenFrom[sourceId] = (target.DamageTakenFrom.TryGetValue(sourceId, out int x) ? x : 0) + dmg;
                    src.DamageDealtTo[target.Id] = (src.DamageDealtTo.TryGetValue(target.Id, out int y) ? y : 0) + dmg;
                }
                RecordPactDamage(s, sourceId, target, c, pactAttack);
            }
            if (target.Hp == 0 && target.Alive)
            {
                target.Alive = false;
                int pts = other ? c.KillPoints : 0;
                if (other) s.Fighters[sourceId].Points += pts;
                s.Events.Add(new GameEvent(GameEventKind.Eliminated, s.Round, sourceId, target.Id, amount: pts, detail: detail));
                if (s.KeyCarrierId == target.Id)
                {
                    s.KeyCarrierId = -1; s.KeyPos = target.Pos;
                    s.Events.Add(new GameEvent(GameEventKind.KeyDropped, s.Round, target.Id, null, null, target.Pos));
                }
                if (!pactAttack) { EndPacts(s); EndWrath(s); }
            }
            return dmg;
        }
    }
}
