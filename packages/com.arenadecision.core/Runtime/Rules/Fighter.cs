#nullable enable
using System.Collections.Generic;
using ArenaDecision.Core.Grid;

namespace ArenaDecision.Core.Rules
{
    public sealed class Fighter
    {
        public int Id { get; }
        public string Name { get; }
        public Coord Pos { get; set; }
        public int Hp { get; set; }
        public int Ap { get; set; }
        public int Potions { get; set; }
        public bool Defending { get; set; }
        public int BurnTurnsLeft { get; set; }
        public int BurnSourceId { get; set; } = -1;
        public int FireballReadyRound { get; set; } = 1;
        public bool Alive { get; set; } = true;
        public int Points { get; set; }
        public Dictionary<int, int> DamageTakenFrom { get; } = new Dictionary<int, int>();
        public Dictionary<int, int> DamageDealtTo { get; } = new Dictionary<int, int>();

        public Fighter(int id, string name, Coord pos, RulesConfig c)
        {
            Id = id; Name = name; Pos = pos;
            Hp = c.MaxHp; Ap = c.ActionPoints; Potions = c.StartPotions;
        }
    }
}
