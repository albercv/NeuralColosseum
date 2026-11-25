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
        public string[] Names, Labels; // Names: display names (nicknames) when the match has them
        public Coord[] Positions;
        public string Text;
        public HumanRequest Request;
        public List<KeyValuePair<char, string>> Choices;
        public int Gen; // match generation; items of an abandoned match are dropped
    }

    /// <summary>Observer for ONE match (runner thread). Everything it queues is stamped with the match generation, so a match that was abandoned cannot leak into the next one.</summary>
    public sealed class MatchFeed : IMatchObserver
    {
        private readonly EventPlayer _p;
        private readonly int _gen;
        private MatchState _state;   // runner thread only
        private string[] _names;     // display names (nicknames; canonical when none given), immutable once set
        private readonly string[] _display, _labels;
        private Dictionary<string, string> _byCanonical;

        internal MatchFeed(EventPlayer p, int gen, string[] display = null, string[] labels = null) { _p = p; _gen = gen; _display = display; _labels = labels; }

        private void Q(LiveItem it) { it.Gen = _gen; _p.Enqueue(it); }

        public MatchState Capture(MatchState s)
        {
            _state = s;
            _names = _display != null && _display.Length == s.Fighters.Count ? _display : s.Fighters.Select(f => f.Name).ToArray();
            _byCanonical = new Dictionary<string, string>();
            for (int i = 0; i < _names.Length; i++) _byCanonical[s.Fighters[i].Name] = _names[i];
            Q(new LiveItem
            {
                Kind = ItemKind.Init, Map = s.Map, Names = _names, Labels = _labels,
                Positions = s.Fighters.Select(f => f.Pos).ToArray(), Snap = Snap(),
            });
            return s;
        }

        public void OnTurnStarting(int fighterId) => Q(new LiveItem { Kind = ItemKind.TurnStarting, FighterId = fighterId, Snap = Snap() });

        public void OnTurnStarted(int fighterId, TimeSpan load) =>
            Q(new LiveItem { Kind = ItemKind.TurnStarted, FighterId = fighterId, Seconds = (float)load.TotalSeconds });

        public void OnTurnFailed(int fighterId, string error) =>
            Q(new LiveItem { Kind = ItemKind.TurnFailed, FighterId = fighterId, Text = SpanishText.Failure(error) });

        /// <summary>Runner thread, from HumanBrain.ChooseAsync (runner paused, state stable): texts are built here, shown after the earlier events have played.</summary>
        public void OnHumanRequest(HumanRequest r)
        {
            List<KeyValuePair<char, string>> choices;
            try { choices = SpanishText.Options(r.Question, r.State, RulesConfig.Default, _names); }
            catch (Exception) { choices = r.Question.Options.Select(o => new KeyValuePair<char, string>(o.Letter, SpanishText.Short(o, _names))).ToList(); }
            Q(new LiveItem { Kind = ItemKind.HumanChoice, FighterId = r.FighterId, Request = r, Choices = choices });
        }

        public void OnDecision(int fighterId, DecisionQuestion q, BrainChoice c, TimeSpan think)
        {
            // Never throw here: an observer exception aborts the match (R14).
            var top = c.Probabilities.OrderByDescending(p => p.Value)
                .Select(p => new { Opt = q.Options.FirstOrDefault(o => o.Letter == p.Key), P = p.Value })
                .Where(x => x.Opt != null).Take(3)
                .Select(x => new KeyValuePair<string, double>(SpanishText.Short(x.Opt, _names), x.P))
                .ToList();
            Q(new LiveItem { Kind = ItemKind.Decision, FighterId = fighterId, Seconds = (float)think.TotalSeconds, Top = top, Snap = Snap() });
        }

        public void OnEvents(IReadOnlyList<GameEvent> events)
        {
            var snap = Snap(); // state after the whole batch; shown from its first event on
            foreach (var e in events) Q(new LiveItem { Kind = ItemKind.Event, Event = e, Snap = snap });
        }

        public void Finish(MatchResult r)
        {
            var winners = r.Seats.Where(x => x.Rank == 1).Select(x => _byCanonical != null && _byCanonical.TryGetValue(x.Name, out var n) ? n : x.Name);
            Q(new LiveItem { Kind = ItemKind.Result, Text = string.Join(" y ", winners) });
        }

        public void Fail(Exception e) => Q(new LiveItem { Kind = ItemKind.Failed, Text = e.GetType().Name + ": " + e.Message });

        private FighterSnap[] Snap() => _state == null ? null
            : _state.Fighters.Select(f => new FighterSnap { Hp = f.Hp, Ap = f.Ap, Points = f.Points, Alive = f.Alive }).ToArray();
    }

    /// <summary>
    /// MatchFeed (runner thread) → ConcurrentQueue → sequential playback on the main thread (Update).
    /// State the HUD needs (HP, AP, points) is copied into each item while the runner is paused in the callback.
    /// </summary>
    public sealed class EventPlayer : MonoBehaviour
    {
        public ArenaView view;
        public HudView hud;
        [System.NonSerialized] public HumanBrain human; // set by ArenaBootstrap when a human is seated

        private readonly ConcurrentQueue<LiveItem> _queue = new ConcurrentQueue<LiveItem>();
        private int _gen;
        private string[] _names;
        private float _busyUntil;
        private bool _choosing; // a human request is on screen: playback waits
        private HumanRequest _shown; // the request the panel belongs to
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

        internal void Enqueue(LiveItem it) => _queue.Enqueue(it);

        /// <summary>Main thread: forgets the previous match completely (queue, panel, HUD, arena) and returns the observer for the next one.</summary>
        public MatchFeed NewMatch(string[] display = null, string[] labels = null)
        {
            EndMatch();
            return new MatchFeed(this, _gen, display, labels);
        }

        /// <summary>Main thread: invalidates the running match's feed and clears everything it showed.</summary>
        public void EndMatch()
        {
            _gen++;
            while (_queue.TryDequeue(out _)) { }
            _choosing = false; _shown = null; human = null;
            _busyUntil = 0; _think = 0; _firstDecisionShot = false; _names = null;
            _shots.Clear(); _quitAt = float.MaxValue;
            hud.Clear();
            view.Clear();
        }

        public void QuitSoon() { if (_quitAtEnd) _quitAt = Time.time + 2f; }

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

            if (_choosing && !_shown.IsOpen) CloseChoice(); // answered elsewhere or cancelled (abandon, turn limit, shutdown)
            if (_choosing) PollKeys();

            while (!_choosing && Time.time >= _busyUntil && TryDequeueCurrent(_queue, _gen, out var it))
                _busyUntil = Time.time + Play(it);
        }

        /// <summary>Next item of match generation `gen`; items of abandoned matches are discarded on the way.</summary>
        public static bool TryDequeueCurrent(ConcurrentQueue<LiveItem> q, int gen, out LiveItem item)
        {
            while (q.TryDequeue(out item))
                if (item.Gen == gen) return true;
            item = null;
            return false;
        }

        private void PollKeys()
        {
            // Key-down only: a held key / OS auto-repeat cannot answer the next question. Letters that are not options are ignored by Submit.
            for (KeyCode k = KeyCode.A; k <= KeyCode.Z; k++)
                if (Input.GetKeyDown(k) && Pick((char)('A' + (k - KeyCode.A)))) return;
        }

        private bool Pick(char letter, HumanRequest req)
        {
            if (req != _shown || human == null || !human.Submit(letter, req)) return false;
            CloseChoice();
            return true;
        }

        private bool Pick(char letter) => Pick(letter, _shown);

        private void CloseChoice() { _choosing = false; _shown = null; hud.HideChoice(); }

        private float Play(LiveItem it)
        {
            if (it.Snap != null) { hud.SetFighters(it.Snap); view.SetHp(it.Snap); }
            switch (it.Kind)
            {
                case ItemKind.Init:
                    view.Build(it.Map, it.Names, it.Positions, human != null);
                    _names = it.Names;
                    hud.Init(it.Names, it.Labels);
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
                    hud.ShowTurnFailed(_names[it.FighterId], it.Text); // text already Spanish (SpanishText.Failure)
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
                    if (human == null || it.Request == null || !it.Request.IsOpen) return 0; // already answered or cancelled
                    _choosing = true; _shown = it.Request;
                    var req = it.Request;
                    hud.ShowChoice(it.Choices, l => Pick(l, req));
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
