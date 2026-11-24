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
                    break;
                }
                case ActionKind.Strike: DealDamage(s, me.Id, t!, c.StrikeDamage, false, c, "strike"); break;
                case ActionKind.HeavyStrike: DealDamage(s, me.Id, t!, c.HeavyStrikeDamage, true, c, "heavy"); break;
                case ActionKind.Arrow: DealDamage(s, me.Id, t!, c.ArrowDamage, false, c, "arrow"); break;
                case ActionKind.Shove:
                {
                    DealDamage(s, me.Id, t!, c.ShoveDamage, false, c, "shove");
                    if (t!.Alive)
                    {
                        var from = t.Pos;
                        var landing = ShoveLanding(s, t, a.Dir!.Value, c);
                        if (landing != from)
                        {
                            t.Pos = landing;
                            s.Events.Add(new GameEvent(GameEventKind.Pushed, s.Round, me.Id, t.Id, from, landing));
                        }
                    }
                    break;
                }
                case ActionKind.Fireball:
                {
                    var hit = s.Alive.Where(f => f.Pos.Chebyshev(t!.Pos) <= 1).OrderBy(f => f.Id).ToList();
                    foreach (var f in hit)
                    {
                        DealDamage(s, me.Id, f, c.FireballDamage, false, c, "fireball");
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
                    me.Hp += healed; me.Potions--;
                    s.Events.Add(new GameEvent(GameEventKind.Healed, s.Round, me.Id, amount: healed));
                    break;
                }
            }
            for (int i = start; i < s.Events.Count; i++) ev.Add(s.Events[i]);
            return ev;
        }

        public static int DealDamage(MatchState s, int sourceId, Fighter target, int raw, bool ignoresDefense, RulesConfig c, string detail)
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
            }
            if (target.Hp == 0 && target.Alive)
            {
                target.Alive = false;
                int pts = other ? c.KillPoints : 0;
                if (other) s.Fighters[sourceId].Points += pts;
                s.Events.Add(new GameEvent(GameEventKind.Eliminated, s.Round, sourceId, target.Id, amount: pts, detail: detail));
            }
            return dmg;
        }
    }
}
