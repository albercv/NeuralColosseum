#nullable enable
using System.Collections.Generic;
using ArenaDecision.Core.Grid;

namespace ArenaDecision.Core.Game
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
        public HashSet<int> KnownTraps { get; } = new HashSet<int>();
        public int PoisonRoundsLeft { get; set; }
        public int PoisonSourceId { get; set; } = -1;
        public int ExhaustedTurnsLeft { get; set; }
        public int BonusApNextTurn { get; set; }
        /// <summary>From the chest: strike, heavy strike, shove and arrow deal double damage.</summary>
        public bool HasLegendaryWeapon { get; set; }
        public bool Alive { get; set; } = true;
        public bool CanProposePacts { get; set; }
        public bool IsHuman { get; set; }
        internal Dictionary<int, int> Wrath { get; } = new Dictionary<int, int>();
        public IReadOnlyDictionary<int, int> WrathAgainst => Wrath;
        public int Points { get; set; }
        public Dictionary<int, int> DamageTakenFrom { get; } = new Dictionary<int, int>();
        public Dictionary<int, int> DamageDealtTo { get; } = new Dictionary<int, int>();

        /// <summary>Triggered traps are seen by everyone; hidden ones only by whoever detected them.</summary>
        public bool Knows(Trap t) => t.Triggered || KnownTraps.Contains(t.Id);

        public Fighter(int id, string name, Coord pos, RulesConfig c)
        {
            Id = id; Name = name; Pos = pos;
            Hp = c.MaxHp; Ap = c.ActionPoints; Potions = c.StartPotions;
        }
    }
}
