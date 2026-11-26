#nullable enable
using System.Collections.Generic;
using System.Linq;
using ArenaDecision.Core.Grid;

namespace ArenaDecision.Core.Game
{
    /// <summary>Turn and round flow: fixed order, turn start (AP, defend, burn) and level end.</summary>
    public sealed class MatchEngine
    {
        private readonly MatchState _s;
        private readonly RulesConfig _c;
        private readonly SeededRng _rng;
        private readonly IReadOnlyList<int> _order;
        private int _pos;               // next position inside the current round
        private bool _roundAnnounced;
        private bool _over;
        private readonly SeededRng _chestRng; // own stream: the chest never shifts the prize/turn randomness

        /// <summary>Round at whose start the chest appears.</summary>
        public int ChestRound { get; }

        public IReadOnlyList<int> TurnOrder => _order;
        public int CurrentFighterId { get; private set; } = -1;
        public bool LevelOver => _over;

        public MatchEngine(MatchState s, RulesConfig c, SeededRng gameRng)
        {
            _s = s; _c = c; _rng = gameRng;
            var order = s.Fighters.Select(f => f.Id).ToList();
            gameRng.Shuffle(order);
            _order = s.TurnOrder = order.AsReadOnly();
            _chestRng = gameRng.Fork(2);
            ChestRound = PickupPlacer.DrawChestRound(c, _chestRng);
        }

        public static MatchState NewLevel1(IReadOnlyList<string> names, SeededRng gameRng)
        {
            var map = MapGenerator.Generate(1, names.Count, gameRng);
            var c = RulesConfig.Default;
            var fighters = new List<Fighter>();
            for (int i = 0; i < names.Count; i++) fighters.Add(new Fighter(i, names[i], map.Spawns[i], c));
            var state = new MatchState(map, fighters) { Round = 1, Level = 1 };
            PickupPlacer.PlaceInitial(state, gameRng);
            return state;
        }

        public int? BeginNextTurn()
        {
            int n = _order.Count;
            while (true)
            {
                if (_over || TryFinishLevel()) return null;
                if (_pos >= n)
                {
                    EndRound();
                    _s.Round++; _pos = 0; _roundAnnounced = false;
                    if (TryFinishLevel()) return null;
                }
                if (!_roundAnnounced)
                {
                    Emit(GameEventKind.RoundStarted, -1, amount: _s.Round);
                    _roundAnnounced = true;
                    if (_s.Round == 1) // the initial prizes are public: log them so a stored match can rebuild them
                        foreach (var pz in _s.Prizes)
                            _s.Events.Add(new GameEvent(GameEventKind.PrizeSpawned, 1, -1, null, null, pz.Pos, null, pz.Kind.ToString()));
                    if (_c.PrizeEveryRounds > 0 && _s.Round % _c.PrizeEveryRounds == 0 && _s.Round < _c.MaxRounds
                        && _s.Prizes.Count < _s.Fighters.Count + 2)
                        PickupPlacer.TrySpawnPrize(_s, _rng);
                    if (_s.Round == ChestRound && !_s.ChestSpawned) PickupPlacer.TrySpawnChest(_s, _c, _chestRng);
                }
                var f = _s.Fighters[_order[_pos]];
                _pos++;
                if (!f.Alive) continue;

                f.Ap = (f.ExhaustedTurnsLeft > 0 ? _c.ExhaustedAp : _c.ActionPoints) + f.BonusApNextTurn;
                f.BonusApNextTurn = 0;
                if (f.ExhaustedTurnsLeft > 0) f.ExhaustedTurnsLeft--;
                f.Defending = false;
                CurrentFighterId = f.Id;
                Emit(GameEventKind.TurnStarted, f.Id);
                if (f.BurnTurnsLeft > 0)
                {
                    f.BurnTurnsLeft--;
                    Emit(GameEventKind.BurnTick, f.BurnSourceId, f.Id, f.BurnTurnsLeft);
                    Rules.DealDamage(_s, f.BurnSourceId, f, _c.BurnDamage, true, _c, "burn");
                }
                if (!f.Alive) { Emit(GameEventKind.TurnEnded, f.Id); continue; }
                return f.Id;
            }
        }

        /// <summary>Round end: poison ticks (after the burn ticks of the turns).</summary>
        private void EndRound()
        {
            foreach (var f in _s.Fighters)
            {
                if (!f.Alive || f.PoisonRoundsLeft <= 0) continue;
                f.PoisonRoundsLeft--;
                Emit(GameEventKind.PoisonTick, f.PoisonSourceId, f.Id, f.PoisonRoundsLeft);
                Rules.DealDamage(_s, f.PoisonSourceId, f, _c.PoisonDamage, true, _c, "poison");
            }
            Rules.EndPacts(_s, _c);
        }

        public void EndTurn()
        {
            Emit(GameEventKind.TurnEnded, CurrentFighterId);
            if (CurrentFighterId >= 0)
            {
                var fighter = _s.Fighters[CurrentFighterId];
                fighter.Ap = 0;
                Rules.SpendWrathTurn(_s, fighter);
            }
            TryFinishLevel();
        }

        /// <summary>Idempotent: ends the level once when ≤1 is alive or the round limit has passed.</summary>
        public bool TryFinishLevel()
        {
            if (_over) return true;
            var alive = _s.Alive.ToList();
            if (alive.Count > 1 && _s.Round <= _c.MaxRounds) return false;
            _over = true;
            if (_c.SurviveEndPoints != 0) // paid once, to everyone alive, before LastStanding
                foreach (var f in alive)
                {
                    f.Points += _c.SurviveEndPoints;
                    _s.Events.Add(new GameEvent(GameEventKind.SurviveEnd, System.Math.Min(_s.Round, _c.MaxRounds), f.Id, null, null, null, _c.SurviveEndPoints)); // last played round
                }
            int winner = -1, bonus = 0;
            if (alive.Count == 1)
            {
                winner = alive[0].Id; bonus = _c.LastStandingPoints; alive[0].Points += bonus;
            }
            Emit(GameEventKind.LevelEnded, winner, amount: bonus);
            return true;
        }

        private void Emit(GameEventKind k, int actor, int? target = null, int? amount = null) =>
            _s.Events.Add(new GameEvent(k, _s.Round, actor, target, null, null, amount));
    }
}
