#nullable enable
using System.Collections.Generic;
using ArenaDecision.Core.Grid;

namespace ArenaDecision.Core.Game
{
    public static partial class Rules
    {
        private static readonly Direction[] Dirs = { Direction.North, Direction.East, Direction.South, Direction.West };

        public static IReadOnlyList<GameAction> LegalActions(MatchState s, int fighterId, RulesConfig c)
        {
            var list = new List<GameAction>();
            if (fighterId < 0 || fighterId >= s.Fighters.Count || !s.Fighters[fighterId].Alive) return list;
            var me = s.Fighters[fighterId];

            void Add(ActionKind k, Direction? dir, int? target, int cost)
            {
                if (me.Ap >= cost) list.Add(new GameAction(k, me.Id, dir, target, cost));
            }

            foreach (var d in Dirs)
            {
                var to = me.Pos.Step(d);
                if (s.Map.InBounds(to) && !s.Map.IsWall(to) && s.At(to) == null && to != s.Chest?.Pos) Add(ActionKind.Move, d, null, c.MoveCost);
            }
            foreach (var r in s.Alive)
            {
                if (r.Id == me.Id) continue;
                int dist = me.Pos.Manhattan(r.Pos);
                if (dist == 1)
                {
                    Add(ActionKind.Strike, null, r.Id, c.StrikeCost);
                    Add(ActionKind.HeavyStrike, null, r.Id, c.HeavyStrikeCost);
                    Add(ActionKind.Shove, DirectionOf(me.Pos, r.Pos), r.Id, c.ShoveCost);
                }
                if (dist >= c.ArrowMinRange && dist <= c.ArrowMaxRange && LineOfSight.Clear(s.Map, me.Pos, r.Pos))
                    Add(ActionKind.Arrow, null, r.Id, c.ArrowCost);
                if (dist <= c.FireballMaxRange && s.Round >= me.FireballReadyRound)
                    Add(ActionKind.Fireball, null, r.Id, c.FireballCost);
            }
            if (!me.Defending) Add(ActionKind.Defend, null, null, c.DefendCost);
            if (me.Potions > 0 && (me.Hp < c.MaxHp || me.PoisonRoundsLeft > 0)) Add(ActionKind.Heal, null, null, c.HealCost);
            Add(ActionKind.Detect, null, null, c.DetectCost);
            if (s.Chest != null && s.KeyCarrierId == me.Id && me.Pos.Manhattan(s.Chest.Pos) == 1) Add(ActionKind.OpenChest, null, null, c.OpenChestCost);
            if (me.Wrath.Count != 0) FilterWrath(s, me, list, c);
            if (me.Wrath.Count == 0 || list.Count == 0) list.Add(new GameAction(ActionKind.EndTurn, me.Id, null, null, 0));
            return list;
        }

        private static Direction DirectionOf(Coord from, Coord to)
        {
            if (to.X > from.X) return Direction.East;
            if (to.X < from.X) return Direction.West;
            return to.Y > from.Y ? Direction.North : Direction.South;
        }

        /// <summary>Elixir: potions given on top of full hp.</summary>
        public const int ElixirPotions = 2;
        /// <summary>The legendary weapon doubles strike, heavy strike, shove and arrow damage.</summary>
        public const int LegendaryFactor = 2;

        /// <summary>Raw damage of a weapon attack by `attacker` (fireball, burn and traps are never boosted).</summary>
        public static int Weapon(Fighter attacker, int raw) => attacker.HasLegendaryWeapon ? raw * LegendaryFactor : raw;

        public static Coord ShoveLanding(MatchState s, Fighter target, Direction dir, RulesConfig c)
        {
            var pos = target.Pos;
            for (int i = 0; i < c.ShoveDistance; i++)
            {
                var next = pos.Step(dir);
                if (!s.Map.InBounds(next) || s.Map.IsWall(next) || s.At(next) != null || next == s.Chest?.Pos) break;
                pos = next;
            }
            return pos;
        }
    }
}
