using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Grid;
using ArenaDecision.Core.Prompt;

namespace ArenaDecision.Live
{
    /// <summary>Wall-clock model loading, published by the runner even when playback is paused or behind.</summary>
    public sealed class TurnLoad
    {
        private readonly long _start = Stopwatch.GetTimestamp();
        private float _measured = -1f;

        public float Seconds
        {
            get
            {
                float measured = Volatile.Read(ref _measured);
                return measured >= 0f ? measured : (float)((Stopwatch.GetTimestamp() - _start) / (double)Stopwatch.Frequency);
            }
        }

        internal void Finish(TimeSpan duration) => Volatile.Write(ref _measured, (float)duration.TotalSeconds);
    }

    public struct BoardFighter
    {
        public Coord Pos;
        public float Yaw;
        public bool Eliminated, Guard, Burning;
    }

    public readonly struct DeclaredPlan
    {
        public FighterStrategy Strategy { get; }
        public double Probability { get; }
        public int Round { get; }

        public DeclaredPlan(FighterStrategy strategy, double probability, int round)
        {
            Strategy = strategy; Probability = probability; Round = round;
        }
    }

    public struct PlaybackCard
    {
        public List<KeyValuePair<string, double>> Top;
        public string Why, Strategy;
        public DeclaredPlan? Plan;
    }

    /// <summary>Persistent presentation at an item boundary. Applying items has no scene, clock or input dependencies.</summary>
    public sealed class PlaybackState
    {
        public LiveItem Init { get; private set; }
        public FighterSnap[] Fighters { get; private set; }
        public BoardFighter[] Board { get; private set; } = Array.Empty<BoardFighter>();
        public PlaybackCard[] Cards { get; private set; } = Array.Empty<PlaybackCard>();
        public List<Pact> Proposals { get; private set; } = new List<Pact>();
        public List<Pact> Agreements { get; private set; } = new List<Pact>();
        public Dictionary<int, int>[] Wrath { get; private set; } = Array.Empty<Dictionary<int, int>>();
        public bool[] Betrayed { get; private set; } = Array.Empty<bool>();
        public TrapSnap[] Traps { get; private set; }
        public FighterSnap[] TrapViewers { get; private set; }
        public Dictionary<Coord, PrizeKind> Prizes { get; private set; } = new Dictionary<Coord, PrizeKind>();
        public ChestState Chest { get; private set; } = new ChestState();
        public int Round { get; private set; }
        public int Active { get; private set; } = -1;
        public int BoardActive { get; private set; } = -1;
        public int Following { get; private set; } = -1;
        public float Think { get; private set; }
        public LiveItem Overlay { get; private set; }
        public float OverlayRemaining => _overlayUntil - _at;
        public LiveItem Terminal { get; private set; }
        public int? SurvivePoints { get; private set; }
        public HashSet<int> Survivors { get; private set; } = new HashSet<int>();

        private float _at, _overlayUntil;
        private bool _fireballStarted;

        public void Apply(LiveItem it, int humanId, float at = 0f)
        {
            _at = at;
            if (at >= _overlayUntil) Overlay = null;
            if (it.Snap != null) Fighters = it.Snap;
            if (it.Traps != null)
            {
                Traps = PickupView.Reveal(it.Traps, Traps, it.Event);
                TrapViewers = it.Snap;
            }
            switch (it.Kind)
            {
                case ItemKind.Init:
                    Init = it;
                    Board = new BoardFighter[it.Positions.Length];
                    Cards = new PlaybackCard[Board.Length];
                    Wrath = new Dictionary<int, int>[Board.Length];
                    Betrayed = new bool[Board.Length];
                    for (int i = 0; i < Board.Length; i++)
                    {
                        Board[i] = new BoardFighter { Pos = it.Positions[i], Yaw = 180f };
                        Wrath[i] = new Dictionary<int, int>();
                    }
                    break;
                case ItemKind.TurnStarting:
                    Active = it.FighterId;
                    SetBoardActive(Active);
                    Following = Active == humanId ? humanId : -1;
                    Think = 0;
                    SetOverlay(it, float.PositiveInfinity);
                    break;
                case ItemKind.TurnStarted:
                    SetOverlay(it.Seconds < 0.05f ? null : it, at + 1.2f);
                    break;
                case ItemKind.TurnFailed:
                    SetOverlay(it, at + 3f);
                    break;
                case ItemKind.Decision:
                    Think += it.Seconds;
                    ref var card = ref Cards[it.FighterId];
                    card.Top = it.Top;
                    if (!it.KeepWhy) { card.Why = it.Why; card.Strategy = it.Strategy; }
                    if (it.Plan.HasValue) card.Plan = it.Plan;
                    break;
                case ItemKind.Event:
                    ApplyEvent(it.Event, humanId, it.More);
                    if (it.Snap == null) ApplyDiplomacyPoints(it.Event);
                    break;
                case ItemKind.Result:
                case ItemKind.Failed:
                    Terminal = it;
                    Following = -1;
                    Overlay = null;
                    break;
            }
        }

        private void SetOverlay(LiveItem item, float until) { Overlay = item; _overlayUntil = until; }

        private void SetBoardActive(int id)
        {
            BoardActive = id;
            Board[id].Guard = false;
        }

        private void ApplyEvent(GameEvent e, int humanId, bool more)
        {
            // A runner snapshot is after the whole batch. Board positions and deaths advance with their own events.
            Chest.Apply(e);
            switch (e.Kind)
            {
                case GameEventKind.PactProposed:
                    if (Pact.FromEvent(e) is Pact proposal) Proposals.Add(proposal);
                    break;
                case GameEventKind.PactAccepted:
                case GameEventKind.PactRejected:
                case GameEventKind.PactLapsed:
                    Proposals.RemoveAll(p => p.ProposerId == e.ActorId && p.RecipientId == e.TargetId);
                    if (e.Kind == GameEventKind.PactAccepted && Pact.FromEvent(e) is Pact accepted) Agreements.Add(accepted);
                    break;
                case GameEventKind.PactEnded:
                case GameEventKind.Betrayal:
                    Agreements.RemoveAll(p => p.Includes(e.ActorId) && p.Includes(e.TargetId.Value));
                    if (e.Kind == GameEventKind.Betrayal)
                    {
                        Betrayed[e.ActorId] = true;
                        if (e.Amount.GetValueOrDefault() > 0) Wrath[e.TargetId.Value][e.ActorId] = e.Amount.Value;
                    }
                    break;
                case GameEventKind.WrathStarted: Wrath[e.ActorId][e.TargetId.Value] = e.Amount.Value; break;
                case GameEventKind.WrathEnded: Wrath[e.ActorId].Remove(e.TargetId.Value); break;
                case GameEventKind.TurnEnded:
                    var wrath = Wrath[e.ActorId];
                    if (wrath.Count != 0)
                        foreach (int id in new List<int>(wrath.Keys))
                            if (--wrath[id] == 0) wrath.Remove(id);
                    break;
                case GameEventKind.RoundStarted: Round = e.Amount ?? 0; break;
                case GameEventKind.TurnStarted: SetBoardActive(e.ActorId); break;
                case GameEventKind.Moved:
                    Face(e.ActorId, e.To.Value);
                    Board[e.ActorId].Pos = e.To.Value;
                    break;
                case GameEventKind.Pushed: Board[e.TargetId.Value].Pos = e.To.Value; break;
                case GameEventKind.Damaged:
                    bool fireball = e.Detail == "fireball";
                    if (AnimationMap.ImpactAt(e.Detail) > 0f && (!fireball || !_fireballStarted) &&
                        e.ActorId != e.TargetId && !Board[e.ActorId].Eliminated)
                    {
                        Face(e.ActorId, Board[e.TargetId.Value].Pos);
                        if (fireball) _fireballStarted = true;
                    }
                    if (fireball && !more) _fireballStarted = false;
                    break;
                case GameEventKind.Defended: Board[e.ActorId].Guard = true; break;
                case GameEventKind.Burned: Board[e.TargetId.Value].Burning = true; break;
                case GameEventKind.BurnTick:
                    if ((e.Amount ?? 1) <= 0) Board[e.TargetId.Value].Burning = false;
                    break;
                case GameEventKind.Eliminated:
                    ref var fighter = ref Board[e.TargetId.Value];
                    fighter.Eliminated = true;
                    fighter.Guard = fighter.Burning = false;
                    if (e.TargetId == humanId) Following = -1;
                    break;
                case GameEventKind.PrizeSpawned:
                    if (Enum.TryParse(e.Detail, out PrizeKind kind) && !Prizes.ContainsKey(e.To.Value)) Prizes.Add(e.To.Value, kind);
                    break;
                case GameEventKind.PrizeTaken: Prizes.Remove(e.To.Value); break;
                case GameEventKind.SurviveEnd: SurvivePoints = e.Amount; Survivors.Add(e.ActorId); break;
            }
        }

        private void ApplyDiplomacyPoints(GameEvent e)
        {
            if (Fighters == null || (e.Kind != GameEventKind.PactProposed && e.Kind != GameEventKind.AllianceSettled)) return;
            Fighters = (FighterSnap[])Fighters.Clone();
            Fighters[e.ActorId].Points += e.Amount.GetValueOrDefault();
            if (e.Kind == GameEventKind.AllianceSettled) Fighters[e.TargetId.Value].Points += Pact.SettlementRecipientDelta(e);
        }

        private void Face(int id, Coord to)
        {
            var from = Board[id].Pos;
            if (!from.Equals(to)) Board[id].Yaw = (float)(Math.Atan2(to.X - from.X, to.Y - from.Y) * 180.0 / Math.PI);
        }

        internal PlaybackState Copy()
        {
            // Items, their snapshots and the option lists are immutable after enqueueing.
            var copy = (PlaybackState)MemberwiseClone();
            copy.Board = (BoardFighter[])Board.Clone();
            copy.Cards = (PlaybackCard[])Cards.Clone();
            copy.Proposals = new List<Pact>(Proposals);
            copy.Agreements = new List<Pact>(Agreements);
            copy.Betrayed = (bool[])Betrayed.Clone();
            copy.Wrath = Array.ConvertAll(Wrath, entries => new Dictionary<int, int>(entries));
            copy.Prizes = new Dictionary<Coord, PrizeKind>(Prizes);
            copy.Chest = Chest.Copy();
            copy.Survivors = new HashSet<int>(Survivors);
            return copy;
        }
    }

    /// <summary>Main-thread log. Position 0 is empty, position k includes the first k played items.</summary>
    public sealed class PlaybackHistory
    {
        private sealed class Turn
        {
            public int Fighter, Round, Actions;
        }

        private struct Entry
        {
            public LiveItem Item;
            public float At;
            public Turn Turn;
            public int Action;
        }

        private sealed class Span
        {
            public int Start, End;
        }

        private readonly List<Entry> _entries = new List<Entry>();
        private readonly List<KeyValuePair<int, PlaybackState>> _rounds = new List<KeyValuePair<int, PlaybackState>>();
        private readonly List<Span> _actions = new List<Span>();
        private readonly PlaybackState _head = new PlaybackState();
        private readonly int _humanId;
        private Turn _turn;
        private Span _openAction;

        public PlaybackHistory(int humanId = -1) { _humanId = humanId; }

        public int Head => _entries.Count;

        public PlaybackState Append(LiveItem item, float at = 0f)
        {
            // A request carries a live MatchState and can only be opened on its first pass.
            if (item.Kind == ItemKind.HumanChoice) item = new LiveItem { Kind = ItemKind.HumanChoice };
            _head.Apply(item, _humanId, at);
            int position = Head + 1;
            if (item.Kind == ItemKind.TurnStarting)
                _turn = new Turn { Fighter = item.FighterId, Round = _head.Round };
            if (item.Kind == ItemKind.Decision || item.Kind == ItemKind.TurnStarting)
                _openAction = null;
            if (item.Kind == ItemKind.Decision && item.Action.HasValue)
            {
                if (_turn != null) _turn.Actions++;
                _actions.Add(_openAction = new Span { Start = position, End = position });
            }
            if (item.Kind == ItemKind.Event)
            {
                if (item.Event.Kind == GameEventKind.PactProposed || item.Event.Kind == GameEventKind.PactAccepted
                    || item.Event.Kind == GameEventKind.PactRejected)
                {
                    _openAction = null;
                    _actions.Add(new Span { Start = position, End = position });
                }
                else if (_openAction != null) _openAction.End = position;
                else if (item.Event.Kind == GameEventKind.PactLapsed || item.Event.Kind == GameEventKind.Betrayal)
                    _actions.Add(new Span { Start = position, End = position });
            }
            _entries.Add(new Entry { Item = item, At = at, Turn = _turn, Action = _turn?.Actions ?? 0 });
            if (item.Event?.Kind == GameEventKind.RoundStarted)
                _rounds.Add(new KeyValuePair<int, PlaybackState>(position, _head.Copy()));
            return _head;
        }

        public LiveItem ApplyAt(PlaybackState state, int position)
        {
            var entry = _entries[position - 1];
            state.Apply(entry.Item, _humanId, entry.At);
            return entry.Item;
        }

        public PlaybackState At(int position)
        {
            int start = 0;
            PlaybackState state = null;
            for (int i = _rounds.Count - 1; i >= 0; i--)
            {
                if (_rounds[i].Key > position) continue;
                start = _rounds[i].Key;
                state = _rounds[i].Value.Copy();
                break;
            }
            if (state == null) state = new PlaybackState();
            for (int i = start + 1; i <= position; i++) ApplyAt(state, i);
            return state;
        }

        public int PreviousAction(int position)
        {
            // Before the concrete decision, which also lets a left/right pair replay the same action.
            int i = NextSpan(position, byEnd: false) - 1;
            return i < 0 ? position : _actions[i].Start - 1;
        }

        public int NextAction(int position)
        {
            int i = NextSpan(position, byEnd: true);
            return i == _actions.Count ? position : _actions[i].End;
        }

        private int NextSpan(int position, bool byEnd)
        {
            int lo = 0, hi = _actions.Count;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if ((byEnd ? _actions[mid].End : _actions[mid].Start) <= position) lo = mid + 1;
                else hi = mid;
            }
            return lo;
        }

        public int PreviousRound(int position)
        {
            for (int i = _rounds.Count - 1; i >= 0; i--)
                if (_rounds[i].Key < position) return _rounds[i].Key;
            return position;
        }

        public int NextRound(int position)
        {
            foreach (var round in _rounds)
                if (round.Key > position) return round.Key;
            return Head;
        }

        public string PositionText(int position, PlaybackState state)
        {
            if (position == Head) return "EN DIRECTO";
            string round = "R" + state.Round;
            if (position == 0) return round;
            var entry = _entries[position - 1];
            if (entry.Turn == null || entry.Turn.Round != state.Round) return round;
            string name = state.Init.Names[entry.Turn.Fighter];
            return round + " · " + name + (entry.Action > 0 ? " acción " + entry.Action + "/" + entry.Turn.Actions : "");
        }
    }

    internal static class PlaybackSpeed
    {
        public const int Normal = 2;
        private static readonly float[] Values = { 0.25f, 0.5f, 1f, 2f, 4f, 8f };
        public static int Last => Values.Length - 1;
        public static float At(int index) => Values[index];
        public static string Label(int index) => "x" + At(index).ToString(CultureInfo.GetCultureInfo("es-ES"));

        public static bool TryParse(string text, out int index)
        {
            index = Normal;
            if (!float.TryParse(text?.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var speed))
                return false;
            int found = Array.IndexOf(Values, speed);
            if (found < 0) return false;
            index = found;
            return true;
        }
    }
}
