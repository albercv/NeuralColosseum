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
    public struct FighterSnap { public int Hp, Ap, Points, Poison, Exhausted, Bonus; public bool Alive, HasKey, Legendary; public Coord Pos; }

    public enum ItemKind { Init, TurnStarting, TurnStarted, TurnFailed, Decision, Event, Result, Failed, HumanChoice }

    /// <summary>One thing to show. Built on the runner thread; never references live MatchState objects.</summary>
    public sealed class LiveItem
    {
        public ItemKind Kind;
        public int FighterId;
        public float Seconds;
        public TurnLoad Load; // TurnStarting: a wall clock the runner stops when loading finishes
        public GameEvent Event;
        public List<KeyValuePair<string, double>> Top;
        public FighterSnap[] Snap;
        public ArenaMap Map;
        public string[] Names, Labels; // Names: display names (nicknames) when the match has them
        public Coord[] Positions;
        public CharacterSpec[] Characters; // Init: menu picks in fighter ID order
        public int[] TurnPositions; // Init: 1-based turn position indexed by fighter ID
        public string Text;
        public MatchStats Stats; // Result: immutable final statistics retained by playback
        public bool KeepWhy; // Decision: a kind-level step, the card keeps the previous sentence and tally
        public ActionKind? Action; // Decision: the concrete action, if chosen
        public string Why, Strategy; // Decision: sentence for the chosen option and the fighter's intent split so far (built on the runner thread; null when unknown)
        public DeclaredPlan? Plan; // Decision: strategy declared alongside this action question, if any
        public HumanRequest Request;
        public List<KeyValuePair<char, string>> Choices;
        public Dictionary<PadSlot, string> Details; // cross buttons: destination cell + distance hint
        public List<Direction> MoveDirs; // directions with a legal move (null: unknown)
        public TrapSnap[] Traps; // Init and every Event item: trap state after the batch, with who detected what
        public RulesConfig Rules; // Init: the match's rules (hint range, energy bonus)
        public bool More; // a fireball's hit with later hits in the same batch: playback does not wait, all victims react together
        public int Aim = -1; // Event items: fighter a fireball was aimed at (the chosen action's target), else -1
        public int Gen; // match generation; items of an abandoned match are dropped
    }

    /// <summary>Observer for ONE match (runner thread). Everything it queues is stamped with the match generation, so a match that was abandoned cannot leak into the next one.</summary>
    public sealed class MatchFeed : IMatchObserver
    {
        private readonly EventPlayer _p;
        private readonly int _gen;
        private MatchState _state;   // runner thread only
        /// <summary>Set by ArenaBootstrap before the runner starts (the match's rules).</summary>
        public RulesConfig MatchRules = RulesConfig.Default;
        private bool[] _exhaustedNow; // runner thread: the fighter's current turn started exhausted
        /// <summary>Set by ArenaBootstrap before the runner starts: which seats are Ollama models (only they show «seguridad») and which one is the human (second person).</summary>
        public bool[] IsModel; public int HumanId = -1;
        private double[] _stepProb;   // runner thread: chosen probability of a pending kind-level step (1 when none)
        private int[][] _intents;   // runner thread: per fighter, how many chosen actions of each Intent so far
        private List<DeclaredPlan>[] _plans; // runner thread: first plan and subsequent changes, per fighter
        private DeclaredPlan? _pendingPlan;
        private int[] _exhLeft;      // runner thread: ExhaustedTurnsLeft as of the last snapshot (before the turn-start decrement)
        private string[] _names;     // display names (nicknames; canonical when none given), immutable once set
        private readonly string[] _display, _labels;
        private readonly CharacterSpec[] _characters;
        private int _aim = -1; // runner thread: target of the fireball just chosen, stamped on the next batch
        private TurnLoad _load;

        internal MatchFeed(EventPlayer p, int gen, string[] display = null, string[] labels = null, CharacterSpec[] characters = null)
        {
            _p = p; _gen = gen; _display = display; _labels = labels; _characters = characters;
        }

        private void Q(LiveItem it) { it.Gen = _gen; _p.Enqueue(it); }

        public void Capture(MatchState s)
        {
            _state = s;
            _exhaustedNow = new bool[s.Fighters.Count]; _exhLeft = new int[s.Fighters.Count];
            _stepProb = s.Fighters.Select(_ => 1.0).ToArray();
            _intents = s.Fighters.Select(_ => new int[Enum.GetValues(typeof(Intent)).Length]).ToArray();
            _plans = s.Fighters.Select(_ => new List<DeclaredPlan>()).ToArray();
            _names = _display != null && _display.Length == s.Fighters.Count ? _display : s.Fighters.Select(f => f.Name).ToArray();
            var turnPositions = new int[s.Fighters.Count];
            for (int i = 0; i < s.TurnOrder.Count; i++) turnPositions[s.TurnOrder[i]] = i + 1;
            Q(new LiveItem
            {
                Kind = ItemKind.Init, TurnPositions = turnPositions, Map = s.Map, Names = _names, Labels = _labels,
                Characters = _characters,
                Positions = s.Fighters.Select(f => f.Pos).ToArray(), Snap = Snap(), Traps = TrapSnaps(s), Rules = MatchRules,
            });
        }

        public void OnTurnStarting(int fighterId)
        {
            if (_stepProb != null && fighterId >= 0 && fighterId < _stepProb.Length) _stepProb[fighterId] = 1; // a failed step 2 must not leak its step-1 probability into the next decision
            _load = new TurnLoad();
            Q(new LiveItem { Kind = ItemKind.TurnStarting, FighterId = fighterId, Snap = Snap(), Load = _load });
        }

        /// <summary>«Agotado» shows on the turn the trap triggers (counter set) and on every reduced turn that follows.</summary>
        public static bool ShowExhausted(bool turnStartedExhausted, int turnsLeft) => turnStartedExhausted || turnsLeft > 0;

        public void OnTurnStarted(int fighterId, TimeSpan load)
        {
            _load?.Finish(load);
            _load = null;
            Q(new LiveItem { Kind = ItemKind.TurnStarted, FighterId = fighterId, Seconds = (float)load.TotalSeconds });
        }

        public void OnTurnFailed(int fighterId, string error) =>
            Q(new LiveItem { Kind = ItemKind.TurnFailed, FighterId = fighterId, Text = SpanishText.Failure(error) });

        /// <summary>Runner thread, from HumanBrain.ChooseAsync (runner paused, state stable): texts are built here, shown after the earlier events have played.</summary>
        public void OnHumanRequest(HumanRequest r) => Q(HumanItem(r, _names));

        /// <summary>Builds the pad item: option texts, the legal move directions and their cross hints.</summary>
        public static LiveItem HumanItem(HumanRequest r, IReadOnlyList<string> names)
        {
            List<KeyValuePair<char, string>> choices;
            var rules = r.Rules ?? RulesConfig.Default;
            try { choices = SpanishText.Options(r.Question, r.State, rules, names); }
            catch (Exception) { choices = r.Question.Options.Select(o => new KeyValuePair<char, string>(o.Letter, SpanishText.Short(o, names))).ToList(); }
            var details = new Dictionary<PadSlot, string>();
            var dirs = new List<Direction>();
            try
            {
                // The legal moves, not the question's options: a two-step question only has a kind-level «Moverse…».
                foreach (var m in Rules.LegalActions(r.State, r.FighterId, rules).Where(x => x.Kind == ActionKind.Move && x.Dir.HasValue))
                {
                    dirs.Add(m.Dir.Value);
                    details[ActionPad.DirSlot(m.Dir.Value)] = MoveDetail(r.State, m, names, rules);
                }
            }
            catch (Exception) { dirs = null; } // a missing hint must not abort the match: the pad falls back to the question's own options
            return new LiveItem { Kind = ItemKind.HumanChoice, FighterId = r.FighterId, Request = r, Choices = choices, Details = details, MoveDirs = dirs };
        }

        /// <summary>Cross-button second line: destination cell + the hint of the long text, with display names.</summary>
        public static string MoveDetail(MatchState state, GameAction m, IReadOnlyList<string> names, RulesConfig rules = null)
        {
            string text = SpanishText.Long(new DecisionOption(' ', "", m, ActionKind.Move), state, rules ?? RulesConfig.Default, names);
            int i = text.IndexOf(" · ", StringComparison.Ordinal);
            // Short risk wording on the button; the full text stays in the question.
            string rest = i >= 0 ? text.Substring(i).Replace(" · ningún rival te alcanza", " · nadie te alcanza").Replace(" · te puede atacar 1 rival", " · 1 rival te ataca") : "";
            rest = System.Text.RegularExpressions.Regex.Replace(rest, @" · te pueden atacar (\d+) rivales", " · $1 rivales te atacan").Substring(Math.Min(3, rest.Length));
            return state.Fighters[m.ActorId].Pos.Step(m.Dir.Value).Name + (rest.Length > 0 ? "\n" + rest : "");
        }

        public void OnDecision(int fighterId, DecisionQuestion q, BrainChoice c, TimeSpan think)
        {
            if (PactQuestions.IsDiplomacy(q.Name)) return;
            if (q.Name == StrategyPlan.QuestionName)
            {
                if (StrategyPlan.FromLetter(c.Letter) is FighterStrategy declared)
                    _pendingPlan = new DeclaredPlan(declared, c.ChosenProbability, _state.Round);
                return;
            }

            // The strategy callback immediately precedes the action callback for the same request.
            var plan = _pendingPlan;
            _pendingPlan = null;
            string notice = null;
            if (plan is DeclaredPlan next)
            {
                var history = _plans[fighterId];
                FighterStrategy? previous = history.Count == 0 ? (FighterStrategy?)null : history[history.Count - 1].Strategy;
                notice = SpanishText.PlanChange(_names[fighterId], previous, next.Strategy);
                if (previous != next.Strategy) history.Add(next);
            }

            _aim = EffectsMap.AimOf(q, c.Letter);
            // Never throw here: an observer exception aborts the match (R14).
            var top = c.Probabilities.OrderByDescending(p => p.Value)
                .Select(p => new { Opt = q.Options.FirstOrDefault(o => o.Letter == p.Key), P = p.Value })
                .Where(x => x.Opt != null).Take(3)
                .Select(x => new KeyValuePair<string, double>(SpanishText.Short(x.Opt, _names), x.P))
                .ToList();
            string why = null, strategy = null; bool keep = false;
            ActionKind? kind = null;
            try // the chosen option explained from the state as it is now (runner paused here); any oddity just drops the sentence
            {
                bool model = IsModel != null && fighterId < IsModel.Length && IsModel[fighterId];
                var action = q.Options.FirstOrDefault(o => o.Letter == c.Letter)?.Action;
                kind = action?.Kind;
                if (action == null) // kind-level step of a two-step question: keep the previous sentence, remember its probability for the concrete step
                {
                    _stepProb[fighterId] = c.ChosenProbability; keep = true;
                }
                else
                {
                    double? safety = model ? c.ChosenProbability * _stepProb[fighterId] : (double?)null; // _stepProb is 1 unless a kind-level step came first
                    _stepProb[fighterId] = 1;
                    var f = IntentMap.Analyze(_state, action, MatchRules);
                    if (f != null)
                    {
                        _intents[fighterId][(int)f.Intent]++;
                        why = SpanishText.Why(f, _names, safety, fighterId == HumanId);
                    }
                    strategy = SpanishText.Strategy(_intents[fighterId]);
                }
            }
            catch (Exception) { why = null; keep = false; }
            Q(new LiveItem { Kind = ItemKind.Decision, FighterId = fighterId, Seconds = (float)think.TotalSeconds, Top = top, Snap = Snap(),
                Why = why, Strategy = strategy, KeepWhy = keep, Action = kind, Plan = plan, Text = notice });
        }

        /// <summary>A TurnStarted batch arrives after the counter was lowered: `exhLeft` still holds the previous snapshot, so a fighter whose counter was above 0 plays a reduced turn.</summary>
        public static void MarkReducedTurns(IReadOnlyList<GameEvent> events, int[] exhLeft, bool[] exhaustedNow)
        {
            if (exhLeft == null || exhaustedNow == null) return;
            foreach (var e in events)
                if (e.Kind == GameEventKind.TurnStarted && e.ActorId >= 0 && e.ActorId < exhLeft.Length) exhaustedNow[e.ActorId] = exhLeft[e.ActorId] > 0;
        }

        public void OnEvents(IReadOnlyList<GameEvent> events)
        {
            MarkReducedTurns(events, _exhLeft, _exhaustedNow);
            var snap = Snap(); // state after the whole batch; shown from its first event on
            var traps = TrapSnaps(_state);
            var more = AnimationMap.Concurrent(events);
            var snaps = DiplomacySnapshots(events, snap, MatchRules);
            for (int i = 0; i < events.Count; i++) Q(new LiveItem { Kind = ItemKind.Event, Event = events[i], Snap = snaps?[i] ?? snap, Traps = traps, More = more[i], Aim = _aim });
            _aim = -1;
        }

        // Preserve the event boundary when a batch contains several point changes from diplomacy.
        private static FighterSnap[][] DiplomacySnapshots(IReadOnlyList<GameEvent> events, FighterSnap[] final, RulesConfig rules)
        {
            if (final == null || events.Count < 2 || !events.Any(e => e.Kind == GameEventKind.PactProposed
                || e.Kind == GameEventKind.AllianceSettled)) return null;
            var snapshots = new FighterSnap[events.Count][];
            var current = final;
            for (int i = events.Count - 1; i >= 0; i--)
            {
                snapshots[i] = current;
                var e = events[i];
                int amount = e.Amount.GetValueOrDefault();
                int actorDelta = e.Kind switch
                {
                    GameEventKind.Damaged when e.ActorId != e.TargetId => amount * rules.PointsPerDamage,
                    GameEventKind.Eliminated or GameEventKind.PrizeTaken or GameEventKind.ChestOpened or GameEventKind.SurviveEnd
                        or GameEventKind.LevelEnded or GameEventKind.PactProposed or GameEventKind.AllianceSettled => amount,
                    _ => 0
                };
                int recipientDelta = Pact.SettlementRecipientDelta(e);
                if (actorDelta == 0 && recipientDelta == 0) continue;
                current = (FighterSnap[])current.Clone();
                current[e.ActorId].Points -= actorDelta;
                if (recipientDelta != 0) current[e.TargetId.Value].Points -= recipientDelta;
            }
            return snapshots;
        }

        public void Finish(MatchResult r)
        {
            var winners = r.Seats.Where(x => x.Alive && x.Rank == 1).Select(x => _names[x.Seat]);
            MatchStats stats = null;
            try { stats = MatchStats.Build(_state.Events, r.Seats, MatchRules, IsModel, HumanId, _plans); }
            catch (Exception e) { UnityEngine.Debug.LogWarning("Arena: estadísticas no disponibles: " + e.Message); } // the end banner must still arrive
            Q(new LiveItem { Kind = ItemKind.Result, Text = string.Join(" y ", winners), Stats = stats });
        }

        public void Fail(Exception e) => Q(new LiveItem { Kind = ItemKind.Failed, Text = e.GetType().Name + ": " + e.Message });

        /// <summary>Runner thread: who knows which trap, as a bitmask per trap (bit = fighter id).</summary>
        public static TrapSnap[] TrapSnaps(MatchState state) => state == null ? null : state.Traps.Select(t =>
        {
            int mask = 0;
            foreach (var f in state.Fighters) if (f.KnownTraps.Contains(t.Id)) mask |= 1 << f.Id;
            return new TrapSnap { Id = t.Id, Pos = t.Pos, Hint = t.HintPos, Kind = t.Kind, Triggered = t.Triggered, KnownMask = mask };
        }).ToArray();

        private FighterSnap[] Snap()
        {
            if (_state != null && _exhLeft != null) foreach (var f in _state.Fighters) _exhLeft[f.Id] = f.ExhaustedTurnsLeft;
            return Snap0();
        }

        private FighterSnap[] Snap0() => _state == null ? null
            : _state.Fighters.Select(f => new FighterSnap { Hp = f.Hp, Ap = f.Ap, Points = f.Points, Alive = f.Alive, Pos = f.Pos, Poison = f.PoisonRoundsLeft, Exhausted = ShowExhausted(_exhaustedNow != null && _exhaustedNow[f.Id], f.ExhaustedTurnsLeft) ? 1 : 0, Bonus = f.BonusApNextTurn, HasKey = _state.KeyCarrierId == f.Id, Legendary = f.HasLegendaryWeapon }).ToArray();
    }

    /// <summary>
    /// MatchFeed (runner thread) → ConcurrentQueue → sequential playback on the main thread (Update).
    /// State the HUD needs (HP, AP, points) is copied into each item while the runner is paused in the callback.
    /// </summary>
    public sealed class EventPlayer : MonoBehaviour
    {
        private const float DecisionWait = 0.3f;
        public ArenaView view;
        public HudView hud;
        [NonSerialized] public AudioView audioView;
        [System.NonSerialized] public HumanBrain human; // set by ArenaBootstrap when a human is seated
        [System.NonSerialized] public int humanId = -1; // that human's fighter id (camera)

        private readonly ConcurrentQueue<LiveItem> _queue = new ConcurrentQueue<LiveItem>();
        private int _gen;
        private string[] _names;
        private float _busyUntil;
        private PickupView _pickups;
        private ChestView _chest;
        private ArenaMap _map;
        private RulesConfig _rules = RulesConfig.Default;
        private PlaybackHistory _history = new PlaybackHistory();
        private PlaybackState _state = new PlaybackState();
        private int _position, _stepTo;
        private int _speed = PlaybackSpeed.Normal;
        private bool _matchActive, _paused, _rewindCheck;
        private bool AtHead => _position == _history.Head;
        private int ViewerId => human != null ? humanId : -1;
        private bool _choosing; // a human request is on screen: playback waits
        private bool CanChoose => _choosing && AtHead && _stepTo == 0;
        private bool _turnChimed;
        private HumanRequest _shown; // the request the panel belongs to
        private ActionPad _pad;
        private Dictionary<char, string> _texts = new Dictionary<char, string>(); // Spanish Long text of the shown request's options
        private List<PadTarget> _targets; // target row on screen (keys 1-7), else null
        private PadSlot? _pending; // slot that answered a kind-level option: it decides the next (target) question
        private bool _firstDecisionShot;
        private string _shotsDir;
        private bool _quitAtEnd;
        private readonly List<KeyValuePair<float, string>> _shots = new List<KeyValuePair<float, string>>();
        private float _quitAt = float.MaxValue;

        private string _framesDir;
        private int _frame;
        private float _nextFrame;

        /// <summary>-arenaFrames: one capture every 0.2 s of real time while a match is on screen (frames for a demo GIF).</summary>
        public void ConfigureFrames(string framesDir)
        {
            if (string.IsNullOrEmpty(framesDir)) return;
            _framesDir = Path.GetFullPath(framesDir);
            Directory.CreateDirectory(_framesDir);
        }

        public void Configure(string shotsDir, bool quitAtEnd)
        {
            _quitAtEnd = quitAtEnd;
            if (string.IsNullOrEmpty(shotsDir)) return;
            _shotsDir = Path.GetFullPath(shotsDir);
            Directory.CreateDirectory(_shotsDir);
        }

        public void ConfigurePlayback(string[] args, bool rosterRun)
        {
            int index = Array.IndexOf(args, "-arenaSpeed");
            if (index >= 0)
            {
                if (index + 1 < args.Length && PlaybackSpeed.TryParse(args[index + 1], out var speed))
                    _speed = speed;
                else Debug.LogWarning("Arena: -arenaSpeed no válido (0,25; 0,5; 1; 2; 4; 8), se usa 1");
            }
            _rewindCheck = rosterRun && Array.IndexOf(args, "-arenaRewindCheck") >= 0;
            ApplyPlaybackScale();
            RefreshPlayback();
        }

        internal void Enqueue(LiveItem it) => _queue.Enqueue(it);

        /// <summary>Main thread: forgets the previous match completely (queue, panel, HUD, arena) and returns the observer for the next one.</summary>
        public MatchFeed NewMatch(string[] display = null, string[] labels = null, CharacterSpec[] characters = null)
        {
            EndMatch();
            _matchActive = true;
            return new MatchFeed(this, _gen, display, labels, characters);
        }

        /// <summary>Main thread: invalidates the running match's feed and clears everything it showed.</summary>
        public void EndMatch()
        {
            _gen++;
            while (_queue.TryDequeue(out _)) { }
            _choosing = false; _shown = null; human = null; humanId = -1; _pending = null; _turnChimed = false;
            audioView?.ClearMatchSounds();
            _history = new PlaybackHistory(); _state = new PlaybackState();
            _position = _stepTo = 0; _speed = PlaybackSpeed.Normal;
            _matchActive = _paused = _rewindCheck = false;
            ApplyPlaybackScale();
            _busyUntil = 0; _firstDecisionShot = false; _names = null;
            _shots.Clear(); _quitAt = float.MaxValue;
            hud.Clear();
            RefreshPlayback();
            view.Clear();
            _map = null; _rules = RulesConfig.Default;
            if (_pickups != null) _pickups.Reset();
            if (_chest != null) _chest.Reset();
        }

        public void QuitSoon() { if (_quitAtEnd) _quitAt = Time.time + 2f; }

        internal void TogglePlayback()
        {
            _paused = !_paused;
            _stepTo = 0;
            ApplyPlaybackScale();
            RefreshPlayback();
        }

        internal void ChangeSpeed(int delta)
        {
            _speed = Mathf.Clamp(_speed + delta, 0, PlaybackSpeed.Last);
            ApplyPlaybackScale();
            RefreshPlayback();
        }

        internal void StepAction(bool forward)
        {
            _paused = true;
            if (!forward) Jump(_history.PreviousAction(_position));
            else
            {
                int target = _history.NextAction(_position);
                _stepTo = target > _position ? target : 0;
                ApplyPlaybackScale();
                RefreshPlayback();
            }
        }

        internal void StepRound(bool forward)
        {
            _paused = true;
            Jump(forward ? _history.NextRound(_position) : _history.PreviousRound(_position));
        }

        internal void GoLive() => Jump(_history.Head);

        private void ApplyPlaybackScale()
        {
            // Viewer-only pause: the match runner and models keep thinking and buffer items in the queue.
            Time.timeScale = _paused && _stepTo == 0 ? 0f : PlaybackSpeed.At(_speed);
            audioView?.SetPlaybackScale(Time.timeScale);
        }

        private void RefreshPlayback() =>
            hud.SetPlayback(_history.PositionText(_position, _state), _speed, _paused, !AtHead,
                _history.PreviousAction(_position) != _position, _history.PreviousRound(_position) != _position);

        private void Jump(int position)
        {
            _stepTo = 0;
            if (position != _position)
            {
                var terminal = _state.Terminal;
                _position = position;
                _state = _history.At(position);
                _busyUntil = Time.time;
                audioView?.ClearMatchSounds();
                view.Snap(_state);
                _pickups.Snap(_state.Prizes);
                _chest.Snap(_state.Chest);
                hud.Snap(_state);
                hud.ShowChest(SpanishText.ChestLine(_state.Chest, _names, ViewerId));
                DrawTraps();
                ShowTerminal();
                if (_state.Terminal != terminal) SyncMusic();
            }
            hud.SetChoiceVisible(CanChoose);
            ApplyPlaybackScale();
            RefreshPlayback();
        }

        // ---- main thread ----
        private void Update()
        {
            hud.Tick();
            // A menu (including its points modal) ends the viewer session before showing its UI.
            if (!_matchActive) return;
            if (_framesDir != null && Time.unscaledTime >= _nextFrame)
            {
                _nextFrame = Time.unscaledTime + 0.2f;
                ScreenCapture.CaptureScreenshot(Path.Combine(_framesDir, "f" + (_frame++).ToString("D5") + ".png"));
            }
            hud.PollPlaybackKeys();
            if (AtHead && !_paused) TickAutomation();
            if (_choosing && !_shown.IsOpen) CloseChoice(); // answered elsewhere or cancelled (abandon, turn limit, shutdown)
            if (CanChoose) PollKeys();

            int previous = _position;
            while (Time.time >= _busyUntil)
            {
                if (_stepTo > 0 && _position == _stepTo)
                {
                    _stepTo = 0;
                    ApplyPlaybackScale();
                }
                if ((_paused && _stepTo == 0) || (_choosing && AtHead)) break;
                bool first = AtHead;
                LiveItem it;
                if (first)
                {
                    if (!TryDequeueCurrent(_queue, _gen, out it)) break;
                    if (_position == 0) _history = new PlaybackHistory(ViewerId);
                    _state = _history.Append(it, Time.time);
                    _position++;
                }
                else it = _history.ApplyAt(_state, ++_position);

                _busyUntil = Time.time + Play(it, first);
                if (first && it.Event?.Kind == GameEventKind.RoundStarted && _state.Round == 5)
                    RoundFive();
            }
            hud.SetChoiceVisible(CanChoose);
            if (previous != _position) RefreshPlayback();
            // Automation (-arenaScreenshots) ignores the pointer: stray touchpad scrolls must not zoom its captures.
            view.PollBoard(hud, _state.Terminal == null && _shotsDir == null && _framesDir == null);
        }

        private void RoundFive()
        {
            if (_rewindCheck)
            {
                _rewindCheck = false;
                StepRound(false);
                int from = _state.Round;
                GoLive();
                TogglePlayback();
                Debug.Log("Arena: comprobación de reproducción R5 → R" + from + " → R" + _state.Round);
            }
            Shot("02-round5.png", 0.25f);
        }

        private void TickAutomation()
        {
            // Capture the live presentation after its scaled animation delay.
            for (int i = _shots.Count - 1; i >= 0; i--)
            {
                if (Time.time < _shots[i].Key) continue;
                var path = Path.Combine(_shotsDir, _shots[i].Value);
                ScreenCapture.CaptureScreenshot(path);
                Debug.Log("Arena: captura " + path);
                _shots.RemoveAt(i);
            }
            if (Time.time >= _quitAt) { _quitAt = float.MaxValue; Application.Quit(); }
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
            // Key-down only: a held key / OS auto-repeat cannot answer the next question.
            foreach (var k in ActionPad.Keys)
                if (Input.GetKeyDown(k.Key)) { Press(k.Value, _shown); return; }
            for (int i = 0; _targets != null && i < _targets.Count && i < 7; i++)
                if (ActionPad.TargetKeyDown(i)) { Pick(_targets[i].Letter); return; }
        }

        private bool Pick(char letter, HumanRequest req)
        {
            if (!CanChoose || req != _shown || human == null || !human.Submit(letter, req)) return false;
            CloseChoice();
            return true;
        }

        private bool Pick(char letter) => Pick(letter, _shown);

        /// <summary>A pad slot was pressed (key or click): answer when it maps to one option, else open its target row. A kind-level answer is remembered for the second question.</summary>
        private void Press(PadSlot s, HumanRequest req)
        {
            if (!CanChoose || req != _shown || !_pad.IsEnabled(s)) return;
            if (_pad.Direct(s) is char l)
            {
                bool kindLevel = req.Question.Options.First(o => o.Letter == l).Action == null;
                if (Pick(l, req) && kindLevel) _pending = s;
            }
            else OpenTargets(s);
        }

        /// <summary>Second line of a pad button: the move's cell + hint, or the parenthesis of the action's Spanish text (AP cost and consequence).</summary>
        private string PadDetail(PadSlot s, Dictionary<PadSlot, string> moves)
        {
            if (ActionPad.IsMove(s)) return _pad.IsEnabled(s) && moves != null && moves.TryGetValue(s, out var d) ? d : null;
            if (!(_pad.Direct(s) is char l) || !_texts.TryGetValue(l, out var t)) return null;
            return ActionDetail(t);
        }

        /// <summary>«Flecha a Flash (3 PA · distancia 9)» → «a Flash · 3 PA · distancia 9»: the target (and shove direction) first, then the parenthesis.</summary>
        public static string ActionDetail(string text)
        {
            if (text.StartsWith("Abrir cofre (", StringComparison.Ordinal) && text.IndexOf("): ", StringComparison.Ordinal) is int oc && oc > 0)
                return text.Substring(13, oc - 13) + " · " + text.Substring(oc + 3); // «2 PA · arma legendaria»: the contents sit after the parenthesis
            int a = text.IndexOf('('), b = text.LastIndexOf(')');
            if (a < 0 || b <= a) return null;
            string inner = text.Substring(a + 1, b - a - 1), head = text.Substring(0, a).TrimEnd();
            int i = new[] { head.IndexOf(" a ", StringComparison.Ordinal), head.IndexOf(" sobre ", StringComparison.Ordinal) }.Where(x => x >= 0).DefaultIfEmpty(-1).Min();
            // Compact for the pad button: the target list keeps the full text.
            inner = System.Text.RegularExpressions.Regex.Replace(inner, @"(\d+ de daño(?: \([^)]*\))?): [^,]*? \d+ → (\d+)", "$1 → $2");
            // The human's own damage («tú», «mueres») and any kill must survive: a single target is picked straight from this line.
            inner = System.Text.RegularExpressions.Regex.Replace(inner, @" · (?:[^·(),]+ −\d+ \([^)]*\)(?:, )?)+", m =>
            {
                var keep = System.Text.RegularExpressions.Regex.Matches(m.Value, @"[^·(),]+ −\d+ \([^)]*\)")
                    .Cast<System.Text.RegularExpressions.Match>().Select(x => x.Value.Trim()).Where(x => x.StartsWith("tú ") || x.Contains("ELIMINA")).ToList();
                return " · " + (keep.Count > 0 ? string.Join(", ", keep) + ", " : "");
            });
            return i >= 0 ? head.Substring(i + 1) + " · " + inner : inner;
        }

        private void OpenTargets(PadSlot s)
        {
            var req = _shown;
            _targets = _pad.Targets(s).OrderBy(t => t.TargetId).ThenBy(t => t.Dir).ToList();
            hud.ShowTargets(_targets, l => _texts.TryGetValue(l, out var t) ? t : "?", l => Pick(l, req));
        }

        private void CloseChoice() { _choosing = false; _shown = null; _pad = null; _targets = null; hud.HideChoice(); }

        private float Play(LiveItem it, bool first)
        {
            if (it.Kind != ItemKind.Init && it.Snap != null) { hud.SetFighters(it.Snap); view.SetHp(it.Snap); }
            switch (it.Kind)
            {
                case ItemKind.Init:
                    view.Build(it.Map, it.Names, it.Positions, human != null, humanId, it.Characters);
                    if (it.Snap != null) view.SetHp(it.Snap);
                    if (_pickups == null) { _pickups = new GameObject("Pickups").AddComponent<PickupView>(); _pickups.Init(view); } // scene root (not a child of the Bootstrap): ArenaView.Clear() wipes its children
                    if (_chest == null) { _chest = new GameObject("Chest").AddComponent<ChestView>(); _chest.Init(view); }
                    _pickups.Reset(); _chest.Reset(); _map = it.Map; _rules = it.Rules ?? RulesConfig.Default; DrawTraps();
                    _names = it.Names;
                    hud.Init(it.Names, it.TurnPositions, it.Labels, _rules.MaxRounds);
                    hud.SetFighters(it.Snap);
                    return 0;
                case ItemKind.TurnStarting:
                    if (first) _turnChimed = false;
                    hud.SetActive(it.FighterId);
                    view.SetActive(it.FighterId);
                    hud.SetThink(0);
                    hud.ShowLoading(it.Load);
                    if (human != null) { if (it.FighterId == humanId) view.SetPlayerView(humanId); else view.SetOverview(); }
                    return 0;
                case ItemKind.TurnStarted:
                    hud.ShowLoaded(it.Seconds);
                    return 0;
                case ItemKind.TurnFailed:
                    view.SetActive(-1);
                    hud.ShowTurnFailed(_names[it.FighterId], it.Text); // text already Spanish (SpanishText.Failure)
                    return 3f; // hold playback so the next turn's overlay can't replace the message at once
                case ItemKind.Decision:
                    audioView?.Play(AudioMap.ForDecision(it.Action), DecisionWait +
                        (it.Action == ActionKind.Arrow ? AnimationMap.ArrowReleaseAt : AnimationMap.FireballLaunchAt));
                    hud.SetThink(_state.Think);
                    hud.ShowDecision(it.FighterId, it.Top, it.Why, it.Strategy, it.KeepWhy);
                    if (it.Plan.HasValue) hud.ShowPlan(it.FighterId, it.Plan);
                    hud.Notice(it.Text);
                    if (first && !_firstDecisionShot) { _firstDecisionShot = true; Shot("01-first-decision.png", 0.25f); }
                    return DecisionWait;
                case ItemKind.Event:
                    if (it.Event.Kind >= GameEventKind.PactProposed ||
                        (it.Event.Kind == GameEventKind.TurnEnded && _state.Wrath[it.Event.ActorId].Count > 0))
                        hud.SetDiplomacy(_state);
                    { float w = PlayEvent(it.Event, it.More, it.Aim); if (it.Traps != null) DrawTraps(); return it.More ? 0 : w; }
                case ItemKind.HumanChoice:
                    if (!first || human == null || it.Request == null || !it.Request.IsOpen) return 0;
                    _choosing = true; _shown = it.Request; _targets = null;
                    var req = it.Request;
                    _pad = ActionPad.From(req.Question, it.MoveDirs);
                    _texts = it.Choices.ToDictionary(c => c.Key, c => c.Value);
                    var again = ActionPad.FollowUp(_pending, req.Question); _pending = null;
                    // Second question of a two-step turn: the direction already chosen answers it, an attack kind goes straight to its targets.
                    if (again.Submit is char dl && Pick(dl, req)) return 0;
                    if (!_turnChimed) { audioView?.Play(AudioMap.YourTurn); _turnChimed = true; }
                    var details = it.Details;
                    hud.ShowPad(_pad, s => PadDetail(s, details), s => Press(s, req));
                    if (again.Open is PadSlot open) OpenTargets(open);
                    return 0;
                case ItemKind.Result:
                case ItemKind.Failed:
                    view.ClearHighlights();
                    SyncMusic();
                    ShowTerminal();
                    view.SetOverview();
                    if (first)
                    {
                        if (it.Kind == ItemKind.Result) Shot("03-end.png", 0.5f);
                        if (_quitAtEnd) _quitAt = Time.time + (it.Kind == ItemKind.Result ? 2.5f : 2f);
                    }
                    return 0;
            }
            return 0;
        }

        private void ShowTerminal()
        {
            var terminal = _state.Terminal;
            if (terminal?.Kind == ItemKind.Result)
                hud.ShowEnd(SpanishText.EndBanner(terminal.Text, _state.SurvivePoints, _state.Survivors, ViewerId), terminal.Stats);
            else if (terminal?.Kind == ItemKind.Failed) hud.ShowError("Error: " + terminal.Text);
        }

        private void SyncMusic()
        {
            if (_state.Terminal == null) audioView?.Music(AudioClipId.MatchMusic);
            else audioView?.FinishMatch(_state.Terminal.Kind == ItemKind.Result);
        }

        private void DrawTraps()
        {
            if (_state.Traps == null) { hud.ShowLegend(false); return; }
            var v = PickupView.Viewer(human != null, humanId, _state.TrapViewers);
            hud.ShowLegend(_pickups.SetTraps(_state.Traps, v.Key, v.Value, _map, _rules.HintRange, _state.Chest.Chest) > 0);
        }

        private float PlayEvent(GameEvent e, bool more, int aim)
        {
            view.Effect(e, more, aim);
            if (audioView != null)
            {
                var cue = AudioMap.ForEvent(e.Kind, e.Detail);
                if (!(more && cue.Clip == AudioClipId.Explosion))
                {
                    float delay = e.Kind == GameEventKind.Damaged ? AnimationMap.ImpactAt(e.Detail) :
                        e.Kind == GameEventKind.Eliminated && more ? AnimationMap.ImpactAt(e.Detail) + 0.1f : 0f;
                    audioView.Play(cue, delay);
                    if (e.Kind == GameEventKind.Damaged && delay > 0f) audioView.Play(AudioMap.Hurt, delay);
                }
            }
            if (_names != null) hud.Notice(SpanishText.Notice(e, _names, _rules, ViewerId), e.Kind >= GameEventKind.PactProposed);
            if (_chest != null && ChestState.IsChestEvent(e.Kind))
            {
                _chest.Apply(e);
                hud.ShowChest(SpanishText.ChestLine(_chest.State, _names, ViewerId));
            }
            switch (e.Kind)
            {
                case GameEventKind.RoundStarted:
                    hud.SetRound(_state.Round);
                    return 0;
                case GameEventKind.Moved:
                    view.Slide(e.ActorId, e.To.Value, AnimationMap.MovePerCell);
                    return AnimationMap.MovePerCell;
                case GameEventKind.Pushed:
                    view.Push(e.TargetId.Value, e.To.Value, 0.15f);
                    return 0.15f;
                case GameEventKind.Damaged:
                    return view.Strike(e.ActorId, e.TargetId.Value, e.Amount ?? 0, e.Detail);
                case GameEventKind.PrizeSpawned:
                    if (_pickups != null && Enum.TryParse(e.Detail, out PrizeKind pk)) _pickups.SpawnPrize(e.To.Value, pk);
                    return 0;
                case GameEventKind.PrizeTaken:
                    if (_pickups != null) _pickups.TakePrize(e.To.Value);
                    return view.PlayPickup(e.ActorId);
                case GameEventKind.TrapTriggered:
                    return e.Detail == "Spikes" ? 0 : view.Flinch(e.TargetId.Value); // spikes: the Damaged event that follows plays the hit
                case GameEventKind.KeyTaken:
                case GameEventKind.ChestOpened:
                    return view.PlayPickup(e.ActorId);
                case GameEventKind.TurnStarted:
                    view.SetActive(e.ActorId); // a guard ends before a burn tick of this turn shows
                    return 0;
                case GameEventKind.TurnEnded:
                    view.SetActive(-1);
                    return 0;
                case GameEventKind.LevelEnded:
                    view.ClearHighlights();
                    return 0;
                case GameEventKind.Defended:
                case GameEventKind.Healed:
                    return view.Act(e.Kind, e.ActorId);
                case GameEventKind.Eliminated:
                    view.Eliminate(e.TargetId.Value);
                    if (e.TargetId == humanId) view.SetOverview();
                    return 0.4f;
                default:
                    return 0;
            }
        }

        private void Shot(string file, float delay)
        {
            if (_shotsDir != null) _shots.Add(new KeyValuePair<float, string>(Time.time + delay, file));
        }

        private void OnDestroy() { if (_matchActive) Time.timeScale = 1f; }
    }
}
