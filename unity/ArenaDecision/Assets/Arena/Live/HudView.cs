using System;
using System.Collections.Generic;
using System.Globalization;
using ArenaDecision.Core.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace ArenaDecision.Live
{
    /// <summary>Spanish HUD (UI Toolkit, tree built here, styles in Hud.uss): scoreboard, active model card, top-3 options, overlays.</summary>
    [RequireComponent(typeof(UIDocument)), DefaultExecutionOrder(-10)]
    public sealed class HudView : MonoBehaviour
    {
        public StyleSheet style;

        private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");
        private static readonly int MaxHp = RulesConfig.Default.MaxHp, MaxAp = RulesConfig.Default.ActionPoints;
        public const string Warning = "❗";

        private sealed class Seat { public VisualElement Box, Fill, Plan; public Label Warn, Pts, PlanName, Diplomacy, Betrayal; }

        public Action onAbandon, onRematch, onMenu; // set by ArenaBootstrap
        public Action<float, float, float> onLayout; // (scoreboard, card, choice panel) as fractions of the screen; for the camera fit
        public Func<bool> canRematch; // false when there is nothing to replay (the match never started)

        private VisualElement _middle, _card, _top, _seatBox, _pips, _choice, _padTargets, _abandon, _endButtons, _rematch;
        private VisualElement _notes, _endDiplomacyNotes;
        private Label _legend, _chestLine, _zoomHint;
        private readonly List<KeyValuePair<float, Label>> _noteList = new List<KeyValuePair<float, Label>>();
        private Label _why, _strategy, _plan, _planDescription, _cardDiplomacy, _fx, _cardDot, _round, _overlay, _error, _cardName, _cardModel, _hp, _ap, _think, _optTitle;
        private PlaybackState _diplomacy;
        private readonly List<Seat> _seats = new List<Seat>();
        private readonly List<VisualElement> _optFill = new List<VisualElement>();
        private readonly List<Label> _optLabel = new List<Label>();
        private int _maxRounds = RulesConfig.Default.MaxRounds; // the match's limit, set by Init
        private string[] _names, _labels; // display names (nicknames) and the model line shown under the card name
        private FighterSnap[] _snap;
        private List<KeyValuePair<string, double>>[] _lastTop;
        private string[] _lastWhy, _lastStrategy;
        private DeclaredPlan?[] _lastPlan;
        private int _active = -1;
        private float _loadingSince = -1, _overlayHideAt = float.MaxValue;
        private TurnLoad _loading;
        private PlaybackBar _playback;
        private MatchStatsView _stats;

        internal void BindPlayback(EventPlayer player) => _playback.Player = player;
        internal void PollPlaybackKeys() => _playback.PollKeys();
        internal void SetPlayback(string position, int speed, bool paused, bool behind, bool canBackAction, bool canBackRound) =>
            _playback.Set(position, speed, paused, behind, canBackAction, canBackRound);

        public void BindAudio(AudioView audio)
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            root.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button == 0) PlayButton(e.target);
            }, TrickleDown.TrickleDown);
            root.RegisterCallback<NavigationSubmitEvent>(e => PlayButton(e.target), TrickleDown.TrickleDown);

            void PlayButton(IEventHandler target)
            {
                for (var element = target as VisualElement; element != null; element = element.parent)
                    if (element is Button button && button.enabledInHierarchy) { audio.Play(AudioMap.UiClick); return; }
            }
        }

        private void Start()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            root.styleSheets.Add(style);
            Build(root);
        }

        internal void Build(VisualElement root)
        {
            root.AddToClassList("hud");

            _top = Add(root, "top");
            var head0 = Add(_top, "top-head");
            _seatBox = Add(_top, "seats");
            _round = AddLabel(head0, "round", "Ronda 1");
            _playback = new PlaybackBar(head0, _top);
            _abandon = AddButton(head0, "top-btn", "Abandonar", () => onAbandon?.Invoke());
            var brand = Add(_top, "brand"); // absolute, top-left: the stream shows the app's name without moving the centred controls
            brand.pickingMode = PickingMode.Ignore;
            Add(brand, "brand-logo").style.backgroundImage = Resources.Load<Texture2D>("Arena/Logo");
            AddLabel(brand, "brand-name", "Coliseo Neuronal");
            root.RegisterCallback<NavigationMoveEvent>(SwallowWhilePad, TrickleDown.TrickleDown); // arrows/Enter/Space belong to the pad, never to UI focus
            root.RegisterCallback<NavigationSubmitEvent>(SwallowWhilePad, TrickleDown.TrickleDown);

            var middle = _middle = Add(root, "middle");
            _overlay = AddLabel(middle, "overlay", "");
            _error = AddLabel(middle, "error", "");
            _overlay.pickingMode = _error.pickingMode = PickingMode.Position;
            _endButtons = Add(middle, "end-buttons");
            _rematch = AddButton(_endButtons, "end-btn", "Revancha", () => onRematch?.Invoke());
            AddButton(_endButtons, "end-btn", "Menú", () => onMenu?.Invoke());
            Show(_endButtons, false);
            _notes = Add(middle, "notes"); // absolute: never moves the buttons above
            var legends = Add(middle, "legends");
            _legend = AddLabel(legends, "legend", SpanishText.HintLegend); Show(_legend, false);
            _chestLine = AddLabel(legends, "legend", ""); Show(_chestLine, false);
            _zoomHint = AddLabel(legends, "legend", SpanishText.BoardHint); Show(_zoomHint, false);
            _legend.pickingMode = _chestLine.pickingMode = _zoomHint.pickingMode = PickingMode.Position;
            _choice = Add(middle, "choice");
            _choice.pickingMode = PickingMode.Position;
            Show(_overlay, false); Show(_error, false); Show(_choice, false);

            var card = _card = Add(root, "card");
            var left = Add(card, "card-left");
            var head = Add(left, "card-head");
            _cardDot = AddLabel(head, "dot", "");
            _cardName = AddLabel(head, "card-name", "");
            _cardModel = AddLabel(left, "card-model", "");
            _hp = AddLabel(left, "stat", "");
            var apRow = Add(left, "ap-row");
            _ap = AddLabel(apRow, "stat", "");
            _pips = Add(apRow, "pips");
            for (int i = 0; i < MaxAp; i++) Add(_pips, "pip");
            _think = AddLabel(left, "stat", "");
            _plan = AddLabel(left, "card-plan", "");
            _planDescription = AddLabel(left, "card-plan-description", "");
            Keep(_planDescription, false);
            _fx = AddLabel(left, "stat", ""); _fx.AddToClassList("fx");
            var diplomacy = new ScrollView(ScrollViewMode.Vertical);
            diplomacy.AddToClassList("card-diplomacy");
            diplomacy.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            left.Add(diplomacy);
            _cardDiplomacy = AddLabel(diplomacy, "card-diplomacy-text", "");

            var right = Add(card, "card-right");
            _optTitle = AddLabel(right, "opt-title", "Opciones más probables de su última decisión");
            for (int i = 0; i < 3; i++)
            {
                var row = Add(right, "opt");
                _optFill.Add(Add(row, "opt-fill"));
                _optLabel.Add(AddLabel(row, "opt-label", ""));
            }
            _why = AddLabel(right, "why", "");
            _strategy = AddLabel(right, "strategy", "");
            ShowOptions(null);
            ShowWhy(null, null);
            _stats = new MatchStatsView(root, () => onRematch?.Invoke(), () => onMenu?.Invoke());
            _endDiplomacyNotes = Add(root, "notes");
            foreach (var e in new[] { root, _top, card }) e.RegisterCallback<GeometryChangedEvent>(_ => ReportLayout());
        }

        private const float ChoiceRefWidth = 608f; // .choice width 600 + right margin 8 (Hud.uss)

        internal bool IsBoardArea(Vector2 screenPoint)
        {
            var panel = _middle.panel;
            if (panel == null || _middle.style.display == DisplayStyle.None) return false;
            // Legacy input starts at the bottom left, while the panel starts at the top left.
            var at = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screenPoint.x, Screen.height - screenPoint.y));
            return IsBoardArea(at, _middle.worldBound, panel.Pick(at), _middle);
        }

        internal static bool IsBoardArea(Vector2 at, Rect middle, VisualElement picked, VisualElement boardArea)
        {
            if (!middle.Contains(at)) return false; // The scoreboard and card span the full width.
            if (picked == null) return true;
            for (var area = boardArea; area != null; area = area.parent)
                if (picked == area) return true; // Only the board area and its structural ancestors are clear.
            return false;
        }

        internal void ShowBoardHint(bool on)
        {
            if ((_zoomHint.style.display == DisplayStyle.Flex) != on) Show(_zoomHint, on);
        }

        private void ReportLayout()
        {
            var tree = _top.panel?.visualTree;
            if (tree == null) return;
            float w = tree.layout.width, h = tree.layout.height;
            if (!(w > 0) || !(h > 0)) return;
            float top = _top.layout.height / h, bottom = _card.layout.height / h;
            if (!float.IsNaN(top))
            {
                _stats.SetTop(_top.layout.height);
                _endDiplomacyNotes.style.top = _top.layout.height + 12f;
            }
            onLayout?.Invoke(float.IsNaN(top) ? 0 : top, float.IsNaN(bottom) ? 0 : bottom, ChoiceRefWidth / w);
        }

        public void Init(string[] names, int[] turnPositions, string[] labels = null, int maxRounds = MatchConfig.DefaultRounds)
        {
            _maxRounds = maxRounds; _names = names; _labels = labels;
            _lastTop = new List<KeyValuePair<string, double>>[names.Length];
            _lastWhy = new string[names.Length]; _lastStrategy = new string[names.Length];
            _lastPlan = new DeclaredPlan?[names.Length];
            _seatBox.EnableInClassList("seats--compact", names.Length > 4); // two compact rows of up to 4 for 5–8 seats
            for (int i = 0; i < names.Length; i++)
            {
                var s = new Seat { Box = Add(_seatBox, "seat") };
                AddLabel(s.Box, "turn-position", TurnPositionText(turnPositions[i]));
                var dot = AddLabel(s.Box, "dot", names[i].Substring(0, 1));
                dot.style.backgroundColor = Palette.ForSeat(i);
                // The strategy goes under the name: beside it, four seats no longer fit one row.
                var id = Add(s.Box, "seat-id");
                var nameRow = Add(id, "seat-name-row");
                s.Betrayal = AddLabel(s.Box, "seat-betrayal", SpanishText.BetrayalMark);
                s.Betrayal.tooltip = SpanishText.BetrayalTooltip;
                s.Betrayal.pickingMode = PickingMode.Position;
                Keep(s.Betrayal, false);
                AddLabel(nameRow, "name", names[i]);
                s.Plan = Add(id, "seat-plan");
                Add(s.Plan, "plan-dot");
                s.PlanName = AddLabel(s.Plan, "plan-name", "");
                s.Plan.pickingMode = PickingMode.Position;
                _playback.RegisterTooltip(s.Plan);
                Keep(s.Plan, false); // hidden but keeps its line: the scoreboard height never jumps
                s.Diplomacy = AddLabel(s.Box, "seat-diplomacy", "");
                s.Diplomacy.pickingMode = PickingMode.Position;
                Keep(s.Diplomacy, false);
                var hp = Add(s.Box, "hp");
                s.Fill = Add(hp, "hp-fill");
                s.Warn = AddLabel(s.Box, "warn", "");
                s.Pts = AddLabel(s.Box, "pts", "");
                _seats.Add(s);
            }
        }

        public static string TurnPositionText(int position) => position.ToString(Es) + "º";

        public void SetRound(int round) => _round.text = "Ronda " + round + "/" + _maxRounds;

        public void SetFighters(FighterSnap[] snap)
        {
            if (snap == null || _names == null) return;
            _snap = snap;
            for (int i = 0; i < _seats.Count; i++)
            {
                var s = _seats[i]; var f = snap[i];
                s.Fill.style.width = Length.Percent(100f * f.Hp / MaxHp);
                s.Fill.style.backgroundColor = Palette.HpBar(f.Hp, MaxHp);
                s.Warn.text = f.Alive && Palette.HpWarning(f.Hp, MaxHp) ? Warning : "";
                s.Pts.text = f.Points + " pts";
                s.Box.EnableInClassList("seat--active", i == _active);
                s.Box.EnableInClassList("seat--dead", !f.Alive);
            }
            RefreshCard();
        }

        internal void SetDiplomacy(PlaybackState state)
        {
            _diplomacy = state;
            for (int i = 0; i < _seats.Count; i++)
            {
                var seat = _seats[i];
                seat.Diplomacy.text = SpanishText.Diplomacy(state, i, _names, compact: true);
                seat.Diplomacy.tooltip = SpanishText.Diplomacy(state, i, _names, compact: false);
                Keep(seat.Diplomacy, seat.Diplomacy.text.Length > 0);
                Keep(seat.Betrayal, state.Betrayed[i]);
            }
            RefreshDiplomacyCard();
        }

        private void RefreshDiplomacyCard()
        {
            if (_active < 0 || _diplomacy == null) return;
            _cardDiplomacy.text = SpanishText.Diplomacy(_diplomacy, _active, _names, compact: false);
        }

        public void SetActive(int id)
        {
            _active = id;
            SetFighters(_snap);
            ShowOptions(_lastTop[id]);
            ShowWhy(_lastWhy[id], _lastStrategy[id]);
            RefreshPlanCard(_lastPlan[id]);
        }

        public void SetThink(float seconds) => _think.text = "Pensando " + seconds.ToString("F1", Es) + " s";

        internal void ShowPlan(int id, DeclaredPlan? plan)
        {
            var seat = _seats[id];
            int nextRound = plan.HasValue ? plan.Value.Round + 5 - (plan.Value.Round - 1) % 5 : 0;
            seat.PlanName.text = plan.HasValue ? SpanishText.PlanName(plan.Value.Strategy) + " · hasta R" + nextRound : "";            
            seat.Plan.tooltip = plan.HasValue ? SpanishText.PlanDescription(plan.Value.Strategy) : "";
            Keep(seat.Plan, plan.HasValue);
            _playback.RefreshTooltip(seat.Plan);
            _lastPlan[id] = plan;
            if (id == _active) RefreshPlanCard(plan);
        }

        private void RefreshPlanCard(DeclaredPlan? plan)
        {
            _plan.text = plan.HasValue ? SpanishText.PlanCard(plan.Value) : "";
            _planDescription.text = plan.HasValue ? SpanishText.PlanDescription(plan.Value.Strategy) : "";
            Keep(_planDescription, plan.HasValue);
        }

        public void ShowDecision(int id, List<KeyValuePair<string, double>> top, string why = null, string strategy = null, bool keepWhy = false)
        {
            _lastTop[id] = top;
            if (!keepWhy) { _lastWhy[id] = why; _lastStrategy[id] = strategy; }
            if (id != _active) return;
            ShowOptions(top);
            if (!keepWhy) ShowWhy(why, strategy);
        }

        private void ShowWhy(string why, string strategy)
        {
            _why.text = string.IsNullOrEmpty(why) ? "" : "Por qué: " + why;
            _strategy.text = string.IsNullOrEmpty(strategy) ? "" : "Juego: " + strategy; // «Estrategia» is reserved for the plan the model declares
            // Fixed-height lines (Hud.uss): hiding must not change the card height, or the camera refits and the board jumps.
            _why.style.visibility = _why.text.Length > 0 ? Visibility.Visible : Visibility.Hidden;
            _strategy.style.visibility = _strategy.text.Length > 0 ? Visibility.Visible : Visibility.Hidden;
        }

        public void ShowLoading(TurnLoad load)
        {
            _loading = load;
            _loadingSince = Time.unscaledTime;
            _overlayHideAt = float.MaxValue;
            Tick();
            Show(_overlay, true);
        }

        public void ShowLoaded(float seconds)
        {
            _loading = null;
            _loadingSince = -1;
            if (seconds < 0.05f) { Show(_overlay, false); return; } // bots: nothing to load
            _overlay.text = "Turno de " + _names[_active] + " · carga " + seconds.ToString("F1", Es) + " s";
            _overlayHideAt = Time.time + 1.2f;
        }

        public void ShowTurnFailed(string name, string error)
        {
            _loading = null;
            _loadingSince = -1;
            _overlay.text = "Turno fallido de " + name + ": " + error;
            Show(_overlay, true);
            _overlayHideAt = Time.time + 3f;
        }

        private bool _padShown;

        private void SwallowWhilePad(EventBase e)
        {
            if (!_padShown) return;
            e.StopPropagation();
            _top.panel?.focusController?.IgnoreEvent(e);
        }

        private static readonly string[] SlotName = { "↑", "↓", "←", "→", "Golpe", "Golpe pesado", "Empujón", "Flecha", "Bola de fuego", "Defenderse", "Curarse", "Detectar", "Abrir cofre", "Terminar turno" };

        /// <summary>Human turn: «Tu turno», a cross for the moves (`detail(slot)`: destination cell + hint) and a fixed row of actions with their keys; disabled when the question has no such option.</summary>
        public void ShowPad(ActionPad pad, Func<PadSlot, string> detail, Action<PadSlot> onSlot)
        {
            _choice.Clear();
            AddLabel(_choice, "choice-title", "Tu turno");
            var cross = Add(_choice, "pad-cross");
            var top = Add(cross, "pad-row"); var mid = Add(cross, "pad-row");
            PadButton(top, pad, PadSlot.Up, detail, onSlot);
            foreach (var s in new[] { PadSlot.Left, PadSlot.Down, PadSlot.Right }) PadButton(mid, pad, s, detail, onSlot);
            var actions = Add(_choice, "pad-actions");
            for (var s = PadSlot.Strike; s <= PadSlot.EndTurn; s++) PadButton(actions, pad, s, detail, onSlot);
            _padTargets = Add(_choice, "pad-targets");
            Show(_choice, true);
            _padShown = true;
        }

        public static Button PadButton(VisualElement parent, ActionPad pad, PadSlot s, Func<PadSlot, string> detail, Action<PadSlot> onSlot)
        {
            bool move = ActionPad.IsMove(s);
            string extra = detail(s); // moves: cell + distance hint; actions: AP cost and consequence (second line)
            var b = new Button(() => onSlot(s)) { text = move ? SlotName[(int)s] + (extra != null ? " " + extra : "") : ActionPad.KeyLabel(s) + " · " + SlotName[(int)s] + (extra != null ? "\n" + extra : "") };
            b.AddToClassList(move ? "pad-move" : "pad-act");
            b.SetEnabled(pad.IsEnabled(s));
            b.focusable = false;
            parent.Add(b);
            return b;
        }

        /// <summary>Under the pad: one button per target (key 1–7 for the first seven) of the slot just pressed, with the option's Spanish text.</summary>
        public void ShowTargets(IReadOnlyList<PadTarget> targets, Func<char, string> label, Action<char> onPick)
        {
            if (_padTargets == null) return;
            _padTargets.Clear();
            AddLabel(_padTargets, "pad-hint", "Elige objetivo");
            var row = new ScrollView(ScrollViewMode.Vertical); // up to ~15 long lines: scrolls inside the panel
            row.AddToClassList("pad-target-list");
            _padTargets.Add(row);
            for (int i = 0; i < targets.Count; i++)
            {
                var t = targets[i]; char letter = t.Letter;
                row.Add(TargetButton(i, label(letter), () => onPick(letter)));
            }
        }

        public static Button TargetButton(int index, string text, Action onClick)
        {
            var b = new Button(onClick) { text = (index < 7 ? (index + 1) + " · " : "") + text, focusable = false };
            b.AddToClassList("pad-target");
            return b;
        }

        public void HideChoice() { _padShown = false; Show(_choice, false); _choice.Clear(); _padTargets = null; }

        internal void SetChoiceVisible(bool on)
        {
            if (_padShown == on) return;
            _padShown = on;
            Show(_choice, on);
        }

        internal void ShowEnd(string text, MatchStats stats)
        {
            for (int i = 0; i < _noteList.Count;)
            {
                var note = _noteList[i].Value;
                note.RemoveFromHierarchy();
                if (note.ClassListContains("note-diplomacy")) { _endDiplomacyNotes.Add(note); i++; }
                else _noteList.RemoveAt(i);
            }
            HideOverlay();
            Keep(_abandon, false);
            _stats.Present(text, stats, _names, _labels, canRematch?.Invoke() ?? true);
        }

        public void ShowError(string text) { _stats.Hide(); ClearNotices(); _error.text = text; Show(_error, true); HideOverlay(); ShowEndButtons(); }

        private void HideOverlay()
        {
            _loading = null; _loadingSince = -1; _overlayHideAt = float.MaxValue; Show(_overlay, false);
        }

        private void ShowEndButtons() { Show(_rematch, canRematch?.Invoke() ?? true); Show(_endButtons, true); Keep(_abandon, false); }

        // The menu shares this UIDocument root, so only the HUD's own parts are toggled.
        public void SetVisible(bool on) { Show(_top, on); Show(_middle, on); Show(_card, on); }

        /// <summary>Back to the state before Init: no seats, no overlays, no stale choice panel (abandon, rematch, menu).</summary>
        public void Clear()
        {
            foreach (var s in _seats) s.Box.RemoveFromHierarchy();
            _seats.Clear();
            _names = null; _labels = null; _snap = null; _diplomacy = null; _lastTop = null; _lastWhy = _lastStrategy = null; _lastPlan = null; _active = -1;
            HideOverlay();
            ClearNotices(); Show(_legend, false); ShowChest(null); ShowBoardHint(false);
            _playback.ClearTooltip();
            _round.text = "Ronda 1";
            _stats.Hide();
            foreach (var e in new[] { _overlay, _error }) { e.text = ""; Show(e, false); }
            HideChoice();
            _top.panel?.focusController?.focusedElement?.Blur(); // a focused «Revancha»/«Abandonar» must not react to Enter/Space once hidden
            Show(_endButtons, false); Keep(_abandon, true);
            ClearCard();
        }

        private void ClearCard()
        {
            _cardName.text = _cardModel.text = _cardDot.text = _hp.text = _ap.text = _think.text = _fx.text = _cardDiplomacy.text = "";
            RefreshPlanCard(null);
            _cardDot.style.backgroundColor = StyleKeyword.Null;
            for (int i = 0; i < MaxAp; i++) _pips[i].EnableInClassList("pip--on", false);
            ShowOptions(null);
            ShowWhy(null, null);
        }

        internal void Snap(PlaybackState state)
        {
            ClearNotices();
            HideOverlay();
            _stats.Hide();
            Show(_error, false); Show(_endButtons, false); Keep(_abandon, true);
            _round.text = "Ronda 1";
            if (state.Round > 0) SetRound(state.Round);
            _active = -1;
            SetFighters(state.Fighters);
            SetDiplomacy(state);
            for (int i = 0; i < state.Cards.Length; i++)
            {
                var card = state.Cards[i];
                ShowDecision(i, card.Top, card.Why, card.Strategy);
                ShowPlan(i, card.Plan);
            }
            if (state.Active < 0) { ClearCard(); return; }
            SetActive(state.Active);
            SetThink(state.Think);
            var overlay = state.Overlay;
            if (overlay == null) return;
            switch (overlay.Kind)
            {
                case ItemKind.TurnStarting: ShowLoading(overlay.Load); break;
                case ItemKind.TurnStarted:
                    Show(_overlay, true); ShowLoaded(overlay.Seconds);
                    _overlayHideAt = Time.time + state.OverlayRemaining;
                    break;
                case ItemKind.TurnFailed:
                    ShowTurnFailed(_names[overlay.FighterId], overlay.Text);
                    _overlayHideAt = Time.time + state.OverlayRemaining;
                    break;
            }
        }

        public void ShowLegend(bool on) { if (_legend != null) Show(_legend, on); }
        public void ShowChest(string text) { _chestLine.text = text ?? ""; Show(_chestLine, text != null); }

        /// <summary>One line in the notice stack under the overlay; fades out after a few seconds, at most five at a time.</summary>
        public void Notice(string text, bool diplomacy = false)
        {
            if (string.IsNullOrEmpty(text) || _notes == null) return;
            var label = AddLabel(_notes, "note", text);
            label.pickingMode = PickingMode.Position;
            label.EnableInClassList("note-diplomacy", diplomacy);
            _noteList.Add(new KeyValuePair<float, Label>(Time.time + 4f, label));
            while (_noteList.Count > 5) { _noteList[0].Value.RemoveFromHierarchy(); _noteList.RemoveAt(0); }
        }

        private void ClearNotices() { foreach (var n in _noteList) n.Value.RemoveFromHierarchy(); _noteList.Clear(); }

        public void Tick()
        {
            for (int i = _noteList.Count - 1; i >= 0; i--)
                if (Time.time >= _noteList[i].Key) { _noteList[i].Value.RemoveFromHierarchy(); _noteList.RemoveAt(i); }
            if (_loadingSince >= 0)
                _overlay.text = "Turno de " + _names[_active] + " · cargando… " + (_loading?.Seconds ?? (Time.unscaledTime - _loadingSince)).ToString("F0", Es) + " s";
            if (Time.time >= _overlayHideAt) { _overlayHideAt = float.MaxValue; Show(_overlay, false); }
        }

        private void RefreshCard()
        {
            if (_active < 0 || _snap == null) return;
            var f = _snap[_active];
            _cardDot.text = _names[_active].Substring(0, 1);
            _cardDot.style.backgroundColor = Palette.ForSeat(_active);
            _cardName.text = _names[_active];
            RefreshDiplomacyCard();
            _cardModel.text = _labels != null && _active < _labels.Length ? _labels[_active] : "";
            _hp.text = "Vida " + f.Hp + (Palette.HpWarning(f.Hp, MaxHp) ? " " + Warning : "");
            _hp.style.color = Palette.HpBar(f.Hp, MaxHp);
            _fx.text = SpanishText.Effects(f.Poison, f.Exhausted, f.Bonus, f.HasKey, f.Legendary);
            _ap.text = "Acciones " + f.Ap + "/" + MaxAp;
            for (int i = 0; i < MaxAp; i++) _pips[i].EnableInClassList("pip--on", i < f.Ap);
        }

        private void ShowOptions(List<KeyValuePair<string, double>> top)
        {
            for (int i = 0; i < 3; i++)
            {
                bool has = top != null && i < top.Count;
                int pct = has ? Mathf.RoundToInt((float)top[i].Value * 100f) : 0;
                _optFill[i].style.width = Length.Percent(pct);
                var c = Palette.ForSeat(_active); c.a = 0.65f; // keeps the white label readable on yellow
                _optFill[i].style.backgroundColor = c;
                _optLabel[i].text = has ? top[i].Key + "  " + pct + "%" : (i == 0 ? "Sin decisiones aún" : "");
            }
        }

        internal static VisualElement Add(VisualElement parent, string cls)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.AddToClassList(cls);
            parent.Add(e);
            return e;
        }

        public static Button AddButton(VisualElement parent, string cls, string text, Action onClick)
        {
            var b = new Button(onClick) { text = text, focusable = false };
            b.AddToClassList(cls);
            parent.Add(b);
            return b;
        }

        internal static Label AddLabel(VisualElement parent, string cls, string text)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            l.AddToClassList(cls);
            parent.Add(l);
            return l;
        }

        internal static void Show(VisualElement e, bool on) => e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        private static void Keep(VisualElement e, bool on) => e.style.visibility = on ? Visibility.Visible : Visibility.Hidden; // hidden but keeps its space: the top row never shifts
    }
}
