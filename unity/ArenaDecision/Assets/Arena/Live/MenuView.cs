using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

namespace ArenaDecision.Live
{
    /// <summary>Launch menu (UI Toolkit, built in code, styles in Hud.uss): players 2–8, one row per seat, Ollama model picker, seed, start.</summary>
    [RequireComponent(typeof(UIDocument)), DefaultExecutionOrder(-9)]
    public sealed class MenuView : MonoBehaviour
    {
        public Action<MatchConfig> onStart; // set by ArenaBootstrap

        private static readonly string[] KindNames = { "Tú (humano)", "Modelo IA", "Bot aleatorio", "Bot sencillo" };

        private VisualElement _menu, _seatsBox;
        private Label _count, _status;
        private TextField _seedField;
        private Button _start;
        private MatchConfig _cfg;
        private bool _dirty; // the user edited the config: a late model list must not replace it
        private bool _busy;
        private IReadOnlyList<string> _models = new string[0];
        private string _modelsError;
        private Task<IReadOnlyList<string>> _listTask;

        private void Start()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            _menu = new VisualElement();
            _menu.AddToClassList("menu");
            root.Add(_menu);
            var panel = new VisualElement();
            panel.AddToClassList("menu-panel");
            _menu.Add(panel);

            panel.Add(Lbl("menu-title", "Arena de Decisión"));
            var players = Row(panel);
            players.Add(Lbl("menu-label", "Jugadores"));
            players.Add(Btn("menu-small", "−", () => SetPlayers(_cfg.Seats.Count - 1)));
            _count = Lbl("menu-count", "");
            players.Add(_count);
            players.Add(Btn("menu-small", "+", () => SetPlayers(_cfg.Seats.Count + 1)));

            _seatsBox = new VisualElement();
            _seatsBox.AddToClassList("menu-seats");
            panel.Add(_seatsBox);

            var seed = Row(panel);
            seed.Add(Lbl("menu-label", "Semilla"));
            _seedField = new TextField { value = "1" };
            _seedField.AddToClassList("menu-seed");
            _seedField.RegisterValueChangedCallback(_ => _dirty = true);
            seed.Add(_seedField);
            seed.Add(Btn("menu-btn", "🎲 Al azar", () =>
            {
                _seedField.value = UnityEngine.Random.Range(1, int.MaxValue).ToString(CultureInfo.InvariantCulture); // not the game RNG
                _dirty = true;
            }));

            _status = Lbl("menu-status", "");
            panel.Add(_status);
            _start = Btn("menu-start", "Empezar partida", OnStartClicked);
            panel.Add(_start);
            _menu.style.display = DisplayStyle.None;
            if (_cfg != null) Render(); // Open() ran before Start
        }

        /// <summary>Shows the menu. `config` (null = defaults) is kept as the user left it; models arrive asynchronously.</summary>
        public void Open(MatchConfig config, Task<IReadOnlyList<string>> models)
        {
            _cfg = config; _dirty = config != null; _busy = false;
            _listTask = models; _models = new string[0]; _modelsError = null;
            if (_cfg == null) _cfg = MatchConfig.Default(_models);
            if (_menu == null) return; // Start() will render
            _menu.style.display = DisplayStyle.Flex;
            Render();
        }

        public void Hide() { if (_menu != null) _menu.style.display = DisplayStyle.None; }

        public void SetBusy(string text) { _busy = true; _status.text = text; _status.EnableInClassList("menu-status--error", false); Refresh(); }

        public void ShowError(string text) { _busy = false; _status.text = text; _status.EnableInClassList("menu-status--error", true); Refresh(); }

        private void Update()
        {
            if (_listTask == null || !_listTask.IsCompleted) return;
            var t = _listTask; _listTask = null;
            if (t.IsFaulted || t.IsCanceled)
            {
                // Any failure (not only DecisionFailedException): the menu keeps working with bots and the human.
                var e = t.Exception?.GetBaseException();
                _modelsError = "Ollama no responde: " + (e?.Message ?? "tiempo agotado");
                _models = new string[0];
                foreach (var s in _cfg.Seats.Where(x => x.Kind == SeatKind.Model)) s.Kind = SeatKind.Simple;
            }
            else
            {
                _models = t.Result;
                if (!_dirty) { var seed = _cfg.Seed; _cfg = MatchConfig.Default(_models); _cfg.Seed = seed; }
                else foreach (var s in _cfg.Seats.Where(x => x.Kind == SeatKind.Model && (x.Model == null || !_models.Contains(x.Model)))) s.Kind = SeatKind.Simple;
            }
            Render();
        }

        private void SetPlayers(int n) { if (_busy) return; _dirty = true; _cfg.SetPlayers(n); Render(); }

        private void OnStartClicked()
        {
            if (_busy) return;
            if (!ulong.TryParse(_seedField.value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var seed)) { ShowError("La semilla debe ser un número entero positivo."); return; }
            if (_listTask != null) { ShowError("Espera: todavía se están buscando los modelos."); return; }
            _cfg.Seed = seed;
            onStart?.Invoke(_cfg);
        }

        private void Render()
        {
            _count.text = _cfg.Seats.Count.ToString();
            _seedField.SetValueWithoutNotify(_cfg.Seed.ToString(CultureInfo.InvariantCulture));
            _seatsBox.Clear();
            for (int i = 0; i < _cfg.Seats.Count; i++)
            {
                int seat = i; var choice = _cfg.Seats[i];
                var row = Row(_seatsBox);
                var dot = Lbl("dot", (i + 1).ToString());
                dot.style.backgroundColor = Palette.ForSeat(i);
                row.Add(dot);
                for (int k = 0; k < 4; k++)
                {
                    var kind = (SeatKind)k;
                    var b = Btn("menu-kind", KindNames[k], () =>
                    {
                        if (_busy) return;
                        _dirty = true; _cfg.SetKind(seat, kind, _models); Render();
                    });
                    b.EnableInClassList("menu-kind--on", choice.Kind == kind);
                    if (kind == SeatKind.Model && _models.Count == 0) b.SetEnabled(false);
                    row.Add(b);
                }
                if (choice.Kind == SeatKind.Model && choice.Model != null)
                    row.Add(Btn("menu-model", choice.Model + "  ▸", () => // click = next installed model
                    {
                        if (_busy) return;
                        _dirty = true;
                        int at = _models.ToList().IndexOf(choice.Model);
                        choice.Model = _models[(at + 1) % _models.Count];
                        Render();
                    }));
            }
            if (!_busy) // keep a start-time error visible; everything else reflects the model list
            {
                bool err = _modelsError != null;
                _status.text = _listTask != null ? "Buscando modelos en Ollama…" : err ? _modelsError + " — «Modelo IA» desactivado." : _models.Count == 0 ? "No hay modelos de decisión instalados en Ollama." : "";
                _status.EnableInClassList("menu-status--error", err);
            }
            Refresh();
        }

        private void Refresh() => _start?.SetEnabled(!_busy);

        private static VisualElement Row(VisualElement parent)
        {
            var r = new VisualElement();
            r.AddToClassList("menu-row");
            parent.Add(r);
            return r;
        }

        private static Label Lbl(string cls, string text) { var l = new Label(text); l.AddToClassList(cls); return l; }

        private static Button Btn(string cls, string text, Action click) { var b = new Button(click) { text = text }; b.AddToClassList(cls); return b; }
    }
}
