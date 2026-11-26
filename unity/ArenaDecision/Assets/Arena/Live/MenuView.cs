using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

namespace ArenaDecision.Live
{
    /// <summary>Launch menu (UI Toolkit, styles in Hud.uss): seat cards, character selection and match settings.</summary>
    [RequireComponent(typeof(UIDocument)), DefaultExecutionOrder(-9)]
    public sealed class MenuView : MonoBehaviour
    {
        public Action<MatchConfig> onStart; // set by ArenaBootstrap
        public Func<Task<IReadOnlyList<string>>> reload; // «Reintentar»: starts a fresh model-list request (off the main thread)
        [NonSerialized] public string ollamaUrl; // for the Spanish connection errors
        [NonSerialized] public string dbPath; // where «Puntos…» keeps its settings (set by ArenaBootstrap after Start)
        [NonSerialized] public AudioView audioView;

        private static readonly string[] KindNames = { "Tú (humano)", "Modelo IA", "Bot aleatorio", "Bot cazador" };

        private sealed class Portrait
        {
            public VisualElement Frame;
            public Label Initial, Name;
        }

        private readonly Dictionary<string, Texture2D> _textures = new Dictionary<string, Texture2D>();
        private readonly List<Portrait> _portraits = new List<Portrait>();
        private VisualElement _menu, _seatsBox, _controls;
        private Label _count, _status;
        private TextField _seedField, _roundsField;
        private SliderInt _music, _sfx;
        private Toggle _mute;
        private Button _start, _retry, _exit, _fewer, _more, _modelsKnowPoints, _fullScreen;
        private PointsModal _points;
        private bool _canRetry;
        private MatchConfig _cfg;
        private bool _dirty; // the user edited the roster: a late model list must not change seat 2's kind
        private bool _busy;
        private IReadOnlyList<string> _models = new string[0];
        private string _modelsError;
        private bool _badUrl;
        private bool _listFailed; // the last model listing failed: installed models are unknown
        private Task<IReadOnlyList<string>> _listTask;

        private void Start()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            _menu = Add(root, "menu");
            var panel = Add(_menu, "menu-panel");
            var header = Add(panel, "menu-header");
            Add(header, "menu-logo").style.backgroundImage = Resources.Load<Texture2D>("Arena/Logo");
            var titles = Add(header, "menu-titles");
            titles.Add(Lbl("menu-title", "Coliseo Neuronal"));
            titles.Add(Lbl("menu-subtitle", "Elige a tus combatientes y pon sus decisiones a prueba."));

            _controls = Add(panel, "menu-controls"); // disabled as a whole while models preload or «Puntos…» is open
            _seatsBox = Add(_controls, "menu-seats");
            var settings = Add(_controls, "menu-settings");
            settings.Add(Lbl("menu-settings-title", "Ajustes de partida"));
            var options = Row(settings);
            var players = Add(options, "menu-setting");
            players.Add(Lbl("menu-label", "Jugadores"));
            _fewer = Btn("menu-small", "−", () => SetPlayers(_cfg.Seats.Count - 1));
            _fewer.tooltip = "Quitar jugador";
            players.Add(_fewer);
            _count = Lbl("menu-count", "");
            players.Add(_count);
            _more = Btn("menu-small", "+", () => SetPlayers(_cfg.Seats.Count + 1));
            _more.tooltip = "Añadir jugador";
            players.Add(_more);

            var rounds = Add(options, "menu-setting");
            rounds.Add(Lbl("menu-label", "Rondas"));
            _roundsField = new TextField { value = MatchConfig.DefaultRounds.ToString(CultureInfo.InvariantCulture) };
            _roundsField.AddToClassList("menu-seed");
            _roundsField.AddToClassList("menu-rounds");
            _roundsField.RegisterValueChangedCallback(e => { if (_cfg != null) { _cfg.TrySetRounds(e.newValue); MarkRounds(); } });
            rounds.Add(_roundsField);
            rounds.Add(Lbl("menu-hint", "de 5 a 50"));

            var seed = Add(options, "menu-setting");
            seed.Add(Lbl("menu-label", "Semilla"));
            _seedField = new TextField { value = "1" };
            _seedField.AddToClassList("menu-seed");
            _seedField.RegisterValueChangedCallback(e => { if (_cfg != null) _cfg.TrySetSeed(e.newValue); }); // seed edits live in the config; they don't count as "dirty"
            seed.Add(_seedField);
            seed.Add(Btn("menu-btn", "Al azar", () =>
            {
                _cfg.Seed = (ulong)UnityEngine.Random.Range(1, int.MaxValue); // not the game RNG
                _seedField.SetValueWithoutNotify(_cfg.Seed.ToString(CultureInfo.InvariantCulture));
            }));

            var points = Add(options, "menu-setting");
            points.Add(Btn("menu-btn", "Puntos…", OnPointsClicked));
            _modelsKnowPoints = Btn("menu-btn", "", () =>
            {
                if (_busy || PointsOpen) return;
                _cfg.ModelsKnowPoints = !_cfg.ModelsKnowPoints;
                Refresh();
            });
            points.Add(_modelsKnowPoints);
            _fullScreen = Btn("menu-btn", "", () => { ArenaBootstrap.SetScreenMode(!ArenaBootstrap.FullScreen, save: true); Refresh(); });
            points.Add(_fullScreen);

            var sound = Row(settings);
            sound.AddToClassList("menu-sound");
            sound.Add(Lbl("menu-label", "Sonido"));
            _music = VolumeSlider(sound, "Música");
            _sfx = VolumeSlider(sound, "Efectos");
            _mute = new Toggle("Silenciar");
            _mute.AddToClassList("menu-mute");
            _mute.RegisterValueChangedCallback(_ => SaveSound());
            sound.Add(_mute);

            var footer = Add(panel, "menu-footer");
            var statusRow = Add(footer, "menu-status-row");
            _status = Lbl("menu-status", "");
            statusRow.Add(_status);
            _retry = Btn("menu-retry", "Reintentar", OnRetryClicked);
            statusRow.Add(_retry);
            _exit = Btn("menu-btn", "Salir", () => Application.Quit());
            _exit.AddToClassList("menu-exit");
            footer.Add(_exit);
            _start = Btn("menu-start", "Empezar", OnStartClicked);
            footer.Add(_start);
            _menu.style.display = DisplayStyle.None; // Open() comes from ArenaBootstrap.Start, after this one (execution order -9)
        }

        /// <summary>Shows the menu. `config` (null = defaults) is kept as the user left it; models arrive asynchronously.</summary>
        public void Open(MatchConfig config, Task<IReadOnlyList<string>> models)
        {
            _cfg = config; _dirty = config != null; _busy = false;
            _listTask = models; _models = new string[0]; _modelsError = null; _listFailed = false; _badUrl = false;
            if (_cfg == null)
            {
                _cfg = MatchConfig.Default(_models);
                if (!string.IsNullOrEmpty(dbPath))
                {
                    _cfg.Rounds = MatchConfig.LoadRounds(dbPath);
                    _cfg.ModelsKnowPoints = MatchConfig.LoadModelsKnowPoints(dbPath);
                }
            }
            else _cfg.FillCharacters();
            var sound = audioView != null ? audioView.Preferences : AudioPreferences.Defaults;
            _music.SetValueWithoutNotify(sound.Music);
            _sfx.SetValueWithoutNotify(sound.Effects);
            _mute.SetValueWithoutNotify(sound.Muted);
            _menu.style.display = DisplayStyle.Flex;
            Render();
        }

        public void Hide()
        {
            _points?.DoCancel();
            _menu.panel?.focusController?.focusedElement?.Blur(); // a focused «Empezar» must not fire again on Enter/Space mid-match
            _menu.style.display = DisplayStyle.None;
        }

        public void SetBusy(string text) { _busy = true; _canRetry = false; _status.text = text; _status.EnableInClassList("menu-status--error", false); Refresh(); }

        /// <summary>`retry`: show «Reintentar» (start-time Ollama errors: the model check can simply be tried again).</summary>
        public void ShowError(string text, bool retry = false) { _busy = false; _canRetry = retry; _status.text = text; _status.EnableInClassList("menu-status--error", true); Refresh(); }

        private void Update()
        {
            if (_listTask == null || !_listTask.IsCompleted) return;
            var t = _listTask; _listTask = null;
            if (t.IsFaulted || t.IsCanceled)
            {
                // Any failure (not only DecisionFailedException): the menu keeps working with bots and the human.
                var e = t.Exception?.GetBaseException() ?? new OperationCanceledException();
                _badUrl = e is UriFormatException; // not an Ollama outage: nothing to retry, the address came from the command line
                _modelsError = _badUrl ? SpanishText.Error(e, ollamaUrl) : "Ollama no responde: " + SpanishText.Error(e, ollamaUrl);
                _models = new string[0];
                _listFailed = true;
            }
            else
            {
                _models = t.Result; _listFailed = false; _badUrl = false;
                if (!_dirty && _models.Count > 0) _cfg.SetKind(1, SeatKind.Model, _models);
            }
            _cfg.Normalize(_models, _listFailed); // the dropdown must show what the roster will use
            Render();
        }

        private void SetPlayers(int n) { if (_busy || PointsOpen) return; _dirty = true; _cfg.SetPlayers(n); Render(); }

        private void OnPointsClicked()
        {
            if (_busy || PointsOpen || string.IsNullOrEmpty(dbPath)) return;
            if (_points == null) { _points = new PointsModal(dbPath, Refresh); _menu.Add(_points.Root); } // overlay above the panel
            _points.Open();
            Refresh(); // disabled elements cannot take focus: Tab stays inside the modal
        }

        private void OnRetryClicked()
        {
            if (_busy || PointsOpen || _listTask != null || reload == null) return;
            _modelsError = null;
            _listTask = reload();
            Render();
        }

        private bool PointsOpen => _points != null && _points.IsOpen;

        private SliderInt VolumeSlider(VisualElement row, string label)
        {
            var slider = new SliderInt(label, 0, 100) { showInputField = true };
            slider.AddToClassList("menu-volume");
            slider.RegisterValueChangedCallback(_ => SaveSound());
            row.Add(slider);
            return slider;
        }

        private void SaveSound() => audioView?.SetPreferences(new AudioPreferences(_music.value, _sfx.value, _mute.value));

        private void OnStartClicked()
        {
            if (_busy || PointsOpen) return;
            if (!_cfg.TrySetSeed(_seedField.value)) { ShowError("La semilla debe ser un número entero positivo."); return; }
            if (!_cfg.TrySetRounds(_roundsField.value)) { MarkRounds(); ShowError("Las rondas deben ser un número entero de " + MatchConfig.MinRounds + " a " + MatchConfig.MaxRoundsLimit + "."); return; }
            if (_listTask != null) { ShowError("Espera: todavía se están buscando los modelos."); return; }
            onStart?.Invoke(_cfg);
        }

        // The field turns red while its text is not 5-50.
        private void MarkRounds() => _roundsField.EnableInClassList("points-bad", !MatchConfig.ParseRounds(_roundsField.value, out _));

        private void Render(int focusKind = -1)
        {
            int count = _cfg.Seats.Count;
            _count.text = count.ToString();
            _fewer.SetEnabled(count > MatchConfig.MinPlayers);
            _more.SetEnabled(count < MatchConfig.MaxPlayers);
            bool Focused(TextField field) => field.panel?.focusController?.focusedElement is VisualElement focus && (focus == field || field.Contains(focus));
            if (MatchConfig.ShouldSyncRoundsField(_roundsField.value, _cfg.Rounds, Focused(_roundsField)))
                _roundsField.SetValueWithoutNotify(_cfg.Rounds.ToString(CultureInfo.InvariantCulture));
            MarkRounds();
            if (MatchConfig.ShouldSyncSeedField(_seedField.value, _cfg.Seed, Focused(_seedField)))
                _seedField.SetValueWithoutNotify(_cfg.Seed.ToString(CultureInfo.InvariantCulture));
            _seatsBox.Clear();
            _portraits.Clear();
            for (int i = 0; i < count; i++) BuildSeat(i, i == focusKind);
            RefreshPortraits();
            if (!_busy) // keep a start-time error visible; everything else reflects the model list
            {
                bool err = _modelsError != null;
                _status.text = _listTask != null ? "Buscando modelos en Ollama…" : err ? _modelsError + (_badUrl ? "" : " — no se puede cambiar de modelo hasta reintentar.") : _models.Count == 0 ? "No hay modelos de decisión instalados en Ollama." : "";
                _status.EnableInClassList("menu-status--error", err);
                _canRetry = err && !_badUrl && _listTask == null;
            }
            Refresh();
        }

        private void BuildSeat(int seat, bool focusKind)
        {
            var choice = _cfg.Seats[seat];
            var color = Palette.ForSeat(seat);
            var card = Add(_seatsBox, "menu-seat");
            card.style.borderLeftColor = color;
            var fields = Add(card, "menu-seat-fields");
            var head = Add(fields, "menu-seat-head");
            var dot = Lbl("dot", (seat + 1).ToString());
            dot.style.backgroundColor = color;
            head.Add(dot);
            head.Add(Lbl("menu-seat-title", "Jugador"));

            var kinds = KindNames.ToList();
            if (_models.Count == 0 && choice.Kind != SeatKind.Model) kinds.Remove(KindNames[(int)SeatKind.Model]);
            var kind = new DropdownField(kinds, kinds.IndexOf(KindNames[(int)choice.Kind]));
            kind.AddToClassList("menu-select");
            kind.RegisterValueChangedCallback(e =>
            {
                if (_busy || PointsOpen) return;
                _dirty = true;
                _cfg.SetKind(seat, (SeatKind)Array.IndexOf(KindNames, e.newValue), _models);
                Render(seat);
            });
            fields.Add(kind);
            if (focusKind) kind.schedule.Execute(() => kind.Focus());

            if (choice.Kind == SeatKind.Model && _models.Count > 0)
            {
                var list = _models.ToList();
                var model = new DropdownField(list, list.IndexOf(choice.Model)); // Normalize guarantees it is in the list
                model.AddToClassList("menu-select");
                model.AddToClassList("menu-model");
                model.RegisterValueChangedCallback(e => { if (!_busy && !PointsOpen) { _dirty = true; choice.Model = e.newValue; } });
                fields.Add(model);
            }
            else if (choice.Kind == SeatKind.Model && !string.IsNullOrEmpty(choice.Model))
                fields.Add(Lbl("menu-modelname", choice.Model)); // show the retained model while the list is unavailable
            else if (choice.Kind == SeatKind.Random || choice.Kind == SeatKind.Simple)
                fields.Add(Lbl("menu-hint", choice.Kind == SeatKind.Random ? "Elige una opción legal al azar."
                    : "Si tiene un rival al lado le pega; si no, se acerca al de menos vida."));

            var picker = Add(card, "menu-picker");
            var arrows = Add(picker, "menu-picker-row");
            var previous = Btn("menu-arrow", "◀", () => CycleCharacter(seat, -1));
            previous.tooltip = "Personaje anterior · Jugador " + (seat + 1);
            arrows.Add(previous);
            var frame = Add(arrows, "menu-portrait");
            var initial = Lbl("menu-portrait-initial", "");
            initial.style.color = Color.Lerp(color, Color.white, 0.2f);
            frame.Add(initial);
            var next = Btn("menu-arrow", "▶", () => CycleCharacter(seat, 1));
            next.tooltip = "Personaje siguiente · Jugador " + (seat + 1);
            arrows.Add(next);
            var name = Lbl("menu-character", "");
            picker.Add(name);
            _portraits.Add(new Portrait { Frame = frame, Initial = initial, Name = name });
        }

        private void CycleCharacter(int seat, int step)
        {
            if (_busy || PointsOpen) return;
            var roster = CharacterRoster.Order;
            int current = Array.FindIndex(roster, c => c.Name == _cfg.Seats[seat].Character);
            _cfg.SetCharacter(seat, roster[(current + step + roster.Length) % roster.Length].Name);
            RefreshPortraits(); // also refresh the other seat if the pick swapped two characters
        }

        private void RefreshPortraits()
        {
            for (int i = 0; i < _portraits.Count; i++)
            {
                var portrait = _portraits[i];
                string name = _cfg.Seats[i].Character;
                if (!_textures.TryGetValue(name, out var texture))
                    _textures[name] = texture = Resources.Load<Texture2D>("Arena/Portraits/" + name);
                portrait.Frame.style.backgroundImage = texture != null ? new StyleBackground(texture) : new StyleBackground(StyleKeyword.None);
                portrait.Name.text = CharacterLabel(name);
                portrait.Initial.text = portrait.Name.text.Substring(0, 1);
                portrait.Initial.style.display = texture != null ? DisplayStyle.None : DisplayStyle.Flex;
            }
        }

        private static string CharacterLabel(string name)
        {
            switch (name)
            {
                case "Knight": return "Caballero";
                case "Barbarian": return "Bárbaro";
                case "Mage": return "Mago";
                case "Rogue": return "Pícaro";
                case "Rogue_Hooded": return "Pícaro encapuchado";
                case "Skeleton_Warrior": return "Guerrero esqueleto";
                case "Skeleton_Mage": return "Mago esqueleto";
                case "Skeleton_Rogue": return "Pícaro esqueleto";
                default: return name;
            }
        }

        private void Refresh()
        {
            bool on = !_busy && !PointsOpen;
            _modelsKnowPoints.text = "Los modelos conocen los puntos · " + (_cfg.ModelsKnowPoints ? "Sí" : "No");
            _fullScreen.text = "Pantalla completa · " + (ArenaBootstrap.FullScreen ? "Sí" : "No");
            _start.SetEnabled(on);
            _controls.SetEnabled(on);
            _exit.SetEnabled(!PointsOpen);
            _retry.SetEnabled(on);
            _retry.style.display = _canRetry ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private static VisualElement Row(VisualElement parent) => Add(parent, "menu-row");

        private static VisualElement Add(VisualElement parent, string cls)
        {
            var r = new VisualElement();
            r.AddToClassList(cls);
            parent.Add(r);
            return r;
        }

        private static Label Lbl(string cls, string text) { var l = new Label(text); l.AddToClassList(cls); return l; }

        private static Button Btn(string cls, string text, Action click) { var b = new Button(click) { text = text }; b.AddToClassList(cls); return b; }
    }
}
