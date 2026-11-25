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
        public List<KeyValuePair<char, string>> Choices;
        public Dictionary<PadSlot, string> Details; // cross buttons: destination cell + distance hint
        public int Gen; // match generation; items of an abandoned match are dropped
    }

    /// <summary>Observer for ONE match (runner thread). Everything it queues is stamped with the match generation, so a match that was abandoned cannot leak into the next one.</summary>
    public sealed class MatchFeed : IMatchObserver
    {
        private readonly EventPlayer _p;
        private readonly int _gen;
        private MatchState _state;   // runner thread only
        private string[] _names;     // immutable once set

        internal MatchFeed(EventPlayer p, int gen) { _p = p; _gen = gen; }

        private void Q(LiveItem it) { it.Gen = _gen; _p.Enqueue(it); }

        public MatchState Capture(MatchState s)
        {
            _state = s;
            _names = s.Fighters.Select(f => f.Name).ToArray();
            Q(new LiveItem
            {
                Kind = ItemKind.Init, Map = s.Map, Names = _names,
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
            try { choices = SpanishText.Options(r.Question, r.State, RulesConfig.Default); }
            catch (Exception) { choices = r.Question.Options.Select(o => new KeyValuePair<char, string>(o.Letter, SpanishText.Short(o, _names))).ToList(); }
            var details = new Dictionary<PadSlot, string>();
            try
            {
                var at = r.State.Fighters[r.FighterId].Pos;
                foreach (var o in r.Question.Options.Where(o => o.Action != null && o.Action.Kind == ActionKind.Move && o.Action.Dir.HasValue))
                {
                    string text = choices.First(c => c.Key == o.Letter).Value; int i = text.IndexOf(" · ", StringComparison.Ordinal);
                    details[ActionPad.DirSlot(o.Action.Dir.Value)] = at.Step(o.Action.Dir.Value).Name + (i >= 0 ? "\n" + text.Substring(i + 3) : "");
                }
            }
            catch (Exception) { } // a missing hint must not abort the match
            Q(new LiveItem { Kind = ItemKind.HumanChoice, FighterId = r.FighterId, Request = r, Choices = choices, Details = details });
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
            var winners = r.Seats.Where(x => x.Rank == 1).Select(x => x.Name);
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
        [System.NonSerialized] public int humanId = -1; // that human's fighter id (camera)

        private readonly ConcurrentQueue<LiveItem> _queue = new ConcurrentQueue<LiveItem>();
        private int _gen;
        private string[] _names;
        private float _busyUntil;
        private bool _choosing; // a human request is on screen: playback waits
        private HumanRequest _shown; // the request the panel belongs to
        private ActionPad _pad;
        private List<PadTarget> _targets; // target row on screen (keys 1-7), else null
        private PadSlot? _pending; // slot that answered a kind-level option: it decides the next (target) question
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
        public MatchFeed NewMatch()
        {
            EndMatch();
            return new MatchFeed(this, _gen);
        }

        /// <summary>Main thread: invalidates the running match's feed and clears everything it showed.</summary>
        public void EndMatch()
        {
            _gen++;
            while (_queue.TryDequeue(out _)) { }
            _choosing = false; _shown = null; human = null; humanId = -1; _pending = null;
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

        private static readonly KeyValuePair<KeyCode, PadSlot>[] SlotKeys =
        {
            new KeyValuePair<KeyCode, PadSlot>(KeyCode.UpArrow, PadSlot.Up), new KeyValuePair<KeyCode, PadSlot>(KeyCode.DownArrow, PadSlot.Down),
            new KeyValuePair<KeyCode, PadSlot>(KeyCode.LeftArrow, PadSlot.Left), new KeyValuePair<KeyCode, PadSlot>(KeyCode.RightArrow, PadSlot.Right),
            new KeyValuePair<KeyCode, PadSlot>(KeyCode.G, PadSlot.Strike), new KeyValuePair<KeyCode, PadSlot>(KeyCode.P, PadSlot.HeavyStrike),
            new KeyValuePair<KeyCode, PadSlot>(KeyCode.E, PadSlot.Shove), new KeyValuePair<KeyCode, PadSlot>(KeyCode.F, PadSlot.Arrow),
            new KeyValuePair<KeyCode, PadSlot>(KeyCode.B, PadSlot.Fireball), new KeyValuePair<KeyCode, PadSlot>(KeyCode.D, PadSlot.Defend),
            new KeyValuePair<KeyCode, PadSlot>(KeyCode.C, PadSlot.Heal), new KeyValuePair<KeyCode, PadSlot>(KeyCode.T, PadSlot.EndTurn),
        };

        private void PollKeys()
        {
            // Key-down only: a held key / OS auto-repeat cannot answer the next question.
            foreach (var k in SlotKeys)
                if (Input.GetKeyDown(k.Key)) { Press(k.Value, _shown); return; }
            for (int i = 0; _targets != null && i < _targets.Count && i < 7; i++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + i)) { Pick(_targets[i].Letter); return; }
        }

        private bool Pick(char letter, HumanRequest req)
        {
            if (req != _shown || human == null || !human.Submit(letter, req)) return false;
            CloseChoice();
            return true;
        }

        private bool Pick(char letter) => Pick(letter, _shown);

        /// <summary>A pad slot was pressed (key or click): answer when it maps to one option, else open its target row. A kind-level answer is remembered for the second question.</summary>
        private void Press(PadSlot s, HumanRequest req)
        {
            if (req != _shown || !_pad.IsEnabled(s)) return;
            if (_pad.Direct(s) is char l)
            {
                bool kindLevel = req.Question.Options.First(o => o.Letter == l).Action == null;
                if (Pick(l, req) && kindLevel) _pending = s;
            }
            else OpenTargets(s);
        }

        private void OpenTargets(PadSlot s)
        {
            var req = _shown;
            _targets = _pad.Targets(s).OrderBy(t => t.TargetId).ThenBy(t => t.Dir).ToList();
            hud.ShowTargets(_targets, l => Pick(l, req));
        }

        private void CloseChoice() { _choosing = false; _shown = null; _pad = null; _targets = null; hud.HideChoice(); }

        private float Play(LiveItem it)
        {
            if (it.Snap != null) { hud.SetFighters(it.Snap); view.SetHp(it.Snap); }
            switch (it.Kind)
            {
                case ItemKind.Init:
                    view.Build(it.Map, it.Names, it.Positions, human != null);
                    _names = it.Names;
                    hud.Init(it.Names);
                    hud.SetFighters(it.Snap);
                    return 0;
                case ItemKind.TurnStarting:
                    _think = 0;
                    hud.SetActive(it.FighterId);
                    hud.SetThink(0);
                    hud.ShowLoading(it.FighterId);
                    if (human != null) { if (it.FighterId == humanId) view.SetPlayerView(humanId); else view.SetOverview(); }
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
                    _choosing = true; _shown = it.Request; _targets = null;
                    var req = it.Request;
                    _pad = ActionPad.From(req.Question);
                    var again = _pending; _pending = null;
                    // Second question of a two-step turn: the direction already chosen answers it, an attack kind goes straight to its targets.
                    if (again is PadSlot ps && req.Question.Name == "target" && ActionPad.IsMove(ps) && _pad.Direct(ps) is char dl && Pick(dl, req)) return 0;
                    var details = it.Details;
                    hud.ShowPad(_pad, s => details != null && details.TryGetValue(s, out var d) ? d : null, s => Press(s, req));
                    if (again is PadSlot ps2 && req.Question.Name == "target" && !ActionPad.IsMove(ps2) && _pad.IsEnabled(ps2)) OpenTargets(ps2);
                    return 0;
                case ItemKind.Result:
                    hud.ShowEnd("Fin del nivel · gana " + it.Text);
                    view.SetOverview();
                    Shot("03-end.png", 0.5f);
                    if (_quitAtEnd) _quitAt = Time.time + 2.5f;
                    return 0;
                case ItemKind.Failed:
                    hud.ShowError("Error: " + it.Text);
                    view.SetOverview();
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
                    if (e.TargetId == humanId) view.SetOverview();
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
