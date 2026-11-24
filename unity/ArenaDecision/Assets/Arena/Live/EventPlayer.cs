using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ArenaDecision.Core.Brains;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Grid;
using ArenaDecision.Core.Prompt;
using ArenaDecision.Core.Running;
using UnityEngine;

namespace ArenaDecision.Live
{
    public struct FighterSnap { public int Hp, Ap, Points; public bool Alive; }

    public enum ItemKind { Init, TurnStarting, TurnStarted, TurnFailed, Decision, Event, Result, Failed, HumanChoice }

    /// <summary>One thing to show. Built on the runner thread; never references live MatchState objects.</summary>
    public sealed class LiveItem
    {
        public ItemKind Kind;
        public int FighterId;
        public float Seconds;
        public GameEvent Event;
        public List<KeyValuePair<string, double>> Top;
        public FighterSnap[] Snap;
        public ArenaMap Map;
        public string[] Names;
        public Coord[] Positions;
        public string Text;
        public HumanRequest Request;
    }

    /// <summary>
    /// Observer (runner thread) → ConcurrentQueue → sequential playback on the main thread (Update).
    /// State the HUD needs (HP, AP, points) is copied into each item while the runner is paused in the callback.
    /// </summary>
    public sealed class EventPlayer : MonoBehaviour, IMatchObserver
    {
        public ArenaView view;
        public HudView hud;
        [System.NonSerialized] public HumanBrain human; // set by ArenaBootstrap when a human is seated

        private readonly ConcurrentQueue<LiveItem> _queue = new ConcurrentQueue<LiveItem>();
        private MatchState _state;   // runner thread only
        private string[] _names;     // immutable once set
        private float _busyUntil;
        private bool _choosing; // a human request is on screen: playback waits
        private float _think;
        private bool _firstDecisionShot;
        private string _shotsDir;
        private bool _quitAtEnd;
        private readonly List<KeyValuePair<float, string>> _shots = new List<KeyValuePair<float, string>>();
        private float _quitAt = float.MaxValue;

        public void Configure(string shotsDir, bool quitAtEnd)
        {
            _quitAtEnd = quitAtEnd;
            if (string.IsNullOrEmpty(shotsDir)) return;
            _shotsDir = Path.GetFullPath(shotsDir);
            Directory.CreateDirectory(_shotsDir);
        }

        // ---- runner thread ----
        public MatchState Capture(MatchState s)
        {
            _state = s;
            _names = s.Fighters.Select(f => f.Name).ToArray();
            _queue.Enqueue(new LiveItem
            {
                Kind = ItemKind.Init, Map = s.Map, Names = _names,
                Positions = s.Fighters.Select(f => f.Pos).ToArray(), Snap = Snap(),
            });
            return s;
        }

        public void OnTurnStarting(int fighterId) =>
            _queue.Enqueue(new LiveItem { Kind = ItemKind.TurnStarting, FighterId = fighterId, Snap = Snap() });

        public void OnTurnStarted(int fighterId, TimeSpan load) =>
            _queue.Enqueue(new LiveItem { Kind = ItemKind.TurnStarted, FighterId = fighterId, Seconds = (float)load.TotalSeconds });

        public void OnTurnFailed(int fighterId, string error) =>
            _queue.Enqueue(new LiveItem { Kind = ItemKind.TurnFailed, FighterId = fighterId, Text = error });

        /// <summary>Runner thread, from HumanBrain.ChooseAsync: queued so it shows after the earlier events have played.</summary>
        public void OnHumanRequest(HumanRequest r) => _queue.Enqueue(new LiveItem { Kind = ItemKind.HumanChoice, FighterId = r.FighterId, Request = r });

        public void QuitSoon() { if (_quitAtEnd) _quitAt = Time.time + 2f; }

        public void OnDecision(int fighterId, DecisionQuestion q, BrainChoice c, TimeSpan think)
        {
            // Never throw here: an observer exception aborts the match (R14).
            var top = c.Probabilities.OrderByDescending(p => p.Value)
                .Select(p => new { Opt = q.Options.FirstOrDefault(o => o.Letter == p.Key), P = p.Value })
                .Where(x => x.Opt != null).Take(3)
                .Select(x => new KeyValuePair<string, double>(Spanish(x.Opt), x.P))
                .ToList();
            _queue.Enqueue(new LiveItem { Kind = ItemKind.Decision, FighterId = fighterId, Seconds = (float)think.TotalSeconds, Top = top, Snap = Snap() });
        }

        public void OnEvents(IReadOnlyList<GameEvent> events)
        {
            var snap = Snap(); // state after the whole batch; shown from its first event on
            foreach (var e in events) _queue.Enqueue(new LiveItem { Kind = ItemKind.Event, Event = e, Snap = snap });
        }

        public void Finish(MatchResult r)
        {
            var winners = r.Seats.Where(x => x.Rank == 1).Select(x => x.Name);
            _queue.Enqueue(new LiveItem { Kind = ItemKind.Result, Text = string.Join(" y ", winners) });
        }

        public void Fail(Exception e) => _queue.Enqueue(new LiveItem { Kind = ItemKind.Failed, Text = e.GetType().Name + ": " + e.Message });

        private FighterSnap[] Snap() => _state == null ? null
            : _state.Fighters.Select(f => new FighterSnap { Hp = f.Hp, Ap = f.Ap, Points = f.Points, Alive = f.Alive }).ToArray();

        private string Spanish(DecisionOption o)
        {
            var a = o.Action;
            string t = a != null && a.TargetId is int id && id >= 0 && id < _names.Length ? _names[id] : "";
            string d = a != null && a.Dir is Direction dir ? Dir(dir) : "";
            switch (o.Kind)
            {
                case ActionKind.Move: return a == null ? "Moverse…" : "Mover al " + d;
                case ActionKind.Strike: return a == null ? "Golpear…" : "Golpear a " + t;
                case ActionKind.HeavyStrike: return a == null ? "Golpe pesado…" : "Golpe pesado a " + t;
                case ActionKind.Arrow: return a == null ? "Flecha…" : "Flecha a " + t;
                case ActionKind.Fireball: return a == null ? "Bola de fuego…" : "Bola de fuego sobre " + t;
                case ActionKind.Shove: return a == null ? "Empujar…" : "Empujar a " + t + " al " + d;
                case ActionKind.Defend: return "Defenderse";
                case ActionKind.Heal: return "Curarse";
                case ActionKind.EndTurn: return "Terminar turno";
                default: return o.Text;
            }
        }

        private static string Dir(Direction d) =>
            d == Direction.North ? "norte" : d == Direction.East ? "este" : d == Direction.South ? "sur" : "oeste";

        // ---- main thread ----
        private void Update()
        {
            hud.Tick();
            for (int i = _shots.Count - 1; i >= 0; i--)
            {
                if (Time.time < _shots[i].Key) continue;
                var path = Path.Combine(_shotsDir, _shots[i].Value);
                ScreenCapture.CaptureScreenshot(path);
                Debug.Log("Arena: captura " + path);
                _shots.RemoveAt(i);
            }
            if (Time.time >= _quitAt) { _quitAt = float.MaxValue; Application.Quit(); }

            if (_choosing && !human.IsPending) CloseChoice(); // cancelled (abandon, turn limit, shutdown)
            if (_choosing) PollKeys();

            while (!_choosing && Time.time >= _busyUntil && _queue.TryDequeue(out var it))
                _busyUntil = Time.time + Play(it);
        }

        private void PollKeys()
        {
            foreach (char c in Input.inputString)
                if (Pick(char.ToUpperInvariant(c))) return; // letters that are not options are ignored by Submit
        }

        private bool Pick(char letter)
        {
            if (!human.Submit(letter)) return false;
            CloseChoice();
            return true;
        }

        private void CloseChoice() { _choosing = false; hud.HideChoice(); }

        private float Play(LiveItem it)
        {
            if (it.Snap != null) { hud.SetFighters(it.Snap); view.SetHp(it.Snap); }
            switch (it.Kind)
            {
                case ItemKind.Init:
                    view.Build(it.Map, it.Names, it.Positions);
                    hud.Init(it.Names);
                    hud.SetFighters(it.Snap);
                    return 0;
                case ItemKind.TurnStarting:
                    _think = 0;
                    hud.SetActive(it.FighterId);
                    hud.SetThink(0);
                    hud.ShowLoading(it.FighterId);
                    return 0;
                case ItemKind.TurnStarted:
                    hud.ShowLoaded(it.Seconds);
                    return 0;
                case ItemKind.TurnFailed:
                    hud.ShowTurnFailed(_names[it.FighterId], it.Text);
                    return 3f; // hold playback so the next turn's overlay can't replace the message at once
                case ItemKind.Decision:
                    _think += it.Seconds;
                    hud.SetThink(_think);
                    hud.ShowDecision(it.FighterId, it.Top);
                    if (!_firstDecisionShot) { _firstDecisionShot = true; Shot("01-first-decision.png", 0.25f); }
                    return 0.3f;
                case ItemKind.Event:
                    return PlayEvent(it.Event);
                case ItemKind.HumanChoice:
                    if (human == null || !human.IsPending) return 0;
                    _choosing = true;
                    hud.ShowChoice(it.Request.Question.Options.Select(o => new KeyValuePair<char, string>(o.Letter, Spanish(o))).ToList(), l => Pick(l));
                    return 0;
                case ItemKind.Result:
                    hud.ShowEnd("Fin del nivel · gana " + it.Text);
                    Shot("03-end.png", 0.5f);
                    if (_quitAtEnd) _quitAt = Time.time + 2.5f;
                    return 0;
                case ItemKind.Failed:
                    hud.ShowError("Error: " + it.Text);
                    if (_quitAtEnd) _quitAt = Time.time + 2f;
                    return 0;
            }
            return 0;
        }

        private float PlayEvent(GameEvent e)
        {
            switch (e.Kind)
            {
                case GameEventKind.RoundStarted:
                    int round = e.Amount ?? 0;
                    hud.SetRound(round);
                    if (round == 5) Shot("02-round5.png", 0.25f);
                    return 0;
                case GameEventKind.Moved:
                    view.Slide(e.ActorId, e.To.Value, 0.2f);
                    return 0.2f;
                case GameEventKind.Pushed:
                    view.Slide(e.TargetId.Value, e.To.Value, 0.15f);
                    return 0.15f;
                case GameEventKind.Damaged:
                    view.Damage(e.TargetId.Value, e.Amount ?? 0);
                    return 0.4f;
                case GameEventKind.Eliminated:
                    view.Eliminate(e.TargetId.Value);
                    return 0.6f;
                default:
                    return 0;
            }
        }

        private void Shot(string file, float delay)
        {
            if (_shotsDir != null) _shots.Add(new KeyValuePair<float, string>(Time.time + delay, file));
        }
    }
}
