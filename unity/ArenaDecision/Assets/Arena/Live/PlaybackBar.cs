using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace ArenaDecision.Live
{
    internal sealed class PlaybackBar
    {
        private readonly Button _toggle, _slower, _faster, _live, _prevAction, _prevRound, _nextAction, _nextRound;
        private readonly Label _speed, _position, _tip;
        private readonly VisualElement _top;
        private VisualElement _hovered;
        private bool _paused;

        public EventPlayer Player { private get; set; }

        public PlaybackBar(VisualElement parent, VisualElement top)
        {
            _top = top;
            _tip = Label(top, "playback-tip"); // above the seat boxes, outside the measured row
            _tip.pickingMode = PickingMode.Position;
            _tip.style.display = DisplayStyle.None;
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList("playback");
            parent.Add(row);

            _prevRound = Button(row, "", "Ronda anterior (Mayús+J)", () => Player?.StepRound(false));
            _prevRound.generateVisualContent += c => Draw(c, _prevRound, left: true, edge: true);
            _prevAction = Button(row, "", "Acción anterior (J)", () => Player?.StepAction(false));
            _prevAction.generateVisualContent += c => Draw(c, _prevAction, left: true);
            _toggle = Button(row, "", "Pausar (K)", () => Player?.TogglePlayback());
            _toggle.generateVisualContent += c => Draw(c, _toggle, pause: !_paused);
            _nextAction = Button(row, "", "Siguiente acción (L)", () => Player?.StepAction(true));
            _nextAction.generateVisualContent += c => Draw(c, _nextAction);
            _nextRound = Button(row, "", "Siguiente ronda (Mayús+L)", () => Player?.StepRound(true));
            _nextRound.generateVisualContent += c => Draw(c, _nextRound, edge: true);
            _slower = Button(row, "−", "Reducir velocidad (−)", () => Player?.ChangeSpeed(-1));
            _speed = Label(row, "playback-speed");
            _faster = Button(row, "+", "Aumentar velocidad (+)", () => Player?.ChangeSpeed(1));
            _live = Button(row, "Directo", "Volver al punto en directo", () => Player?.GoLive());
            _position = Label(row, "playback-position");
            Set("EN DIRECTO", PlaybackSpeed.Normal, false, false, false, false);
        }

        /// <summary>Every control keeps its place (fixed widths, nothing hidden); one that cannot be used now is dimmed and disabled.</summary>
        public void Set(string position, int speed, bool paused, bool behind, bool canBackAction, bool canBackRound)
        {
            if (_paused != paused)
            {
                _paused = paused;
                _toggle.tooltip = paused ? "Seguir (K)" : "Pausar (K)";
                _toggle.MarkDirtyRepaint();
            }
            _position.text = position;
            _speed.text = PlaybackSpeed.Label(speed);
            _slower.SetEnabled(speed > 0);
            _faster.SetEnabled(speed < PlaybackSpeed.Last);
            _prevAction.SetEnabled(canBackAction);
            _prevRound.SetEnabled(canBackRound);
            _nextAction.SetEnabled(behind);
            _nextRound.SetEnabled(behind);
            _live.SetEnabled(behind);
            foreach (var b in new[] { _prevRound, _prevAction, _nextAction, _nextRound }) b.MarkDirtyRepaint(); // the drawn arrows grey out with the button
            if (_hovered != null) UpdateTooltip();
        }

        public void PollKeys()
        {
            if (Player == null) return;
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (Input.GetKeyDown(KeyCode.K)) Player.TogglePlayback();
            if (Input.GetKeyDown(KeyCode.J)) { if (shift) Player.StepRound(false); else Player.StepAction(false); }
            if (Input.GetKeyDown(KeyCode.L)) { if (shift) Player.StepRound(true); else Player.StepAction(true); }
            if (Input.GetKeyDown(KeyCode.Minus) || Input.GetKeyDown(KeyCode.KeypadMinus)) Player.ChangeSpeed(-1);
            if (Input.GetKeyDown(KeyCode.Equals) || Input.GetKeyDown(KeyCode.KeypadPlus)) Player.ChangeSpeed(1);
        }

        private Button Button(VisualElement parent, string text, string tip, Action click)
        {
            var b = HudView.AddButton(parent, "playback-btn", text, click);
            b.tooltip = tip;
            RegisterTooltip(b);
            return b;
        }

        // UI Toolkit's built-in tooltip is Editor-only.
        public void RegisterTooltip(VisualElement source)
        {
            source.RegisterCallback<PointerEnterEvent>(e =>
            {
                if (e.pointerType != UnityEngine.UIElements.PointerType.mouse) return;
                _hovered = source;
                UpdateTooltip();
            });
            source.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                if (_hovered == source) ClearTooltip();
            });
        }

        public void RefreshTooltip(VisualElement source)
        {
            if (_hovered == source) UpdateTooltip();
        }

        public void ClearTooltip()
        {
            _hovered = null;
            _tip.style.display = DisplayStyle.None;
        }

        private void UpdateTooltip()
        {
            string text = _hovered.tooltip;
            bool visible = _hovered.style.display != DisplayStyle.None && !string.IsNullOrEmpty(text);
            _tip.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible) return;
            _tip.BringToFront();
            var bounds = _hovered.worldBound;
            var at = _top.WorldToLocal(new Vector2(bounds.xMin, bounds.yMax));
            float width = _tip.MeasureTextSize(text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x + 14f;
            _tip.style.maxWidth = _top.layout.width;
            _tip.style.left = Mathf.Clamp(at.x, 0f, Mathf.Max(0f, _top.layout.width - width));
            _tip.style.top = at.y + 4f;
            _tip.text = text;
        }

        private static Label Label(VisualElement parent, string cls)
        {
            var label = new Label { pickingMode = PickingMode.Ignore };
            label.AddToClassList(cls);
            parent.Add(label);
            return label;
        }

        // Draw the media symbols so the title font's glyph coverage cannot change the controls.
        private static void Draw(MeshGenerationContext context, Button button, bool left = false, bool edge = false, bool pause = false)
        {
            var p = context.painter2D;
            p.fillColor = button.enabledInHierarchy ? Color.white : new Color(0.6f, 0.6f, 0.6f);
            float x = button.layout.width / 2f, y = button.layout.height / 2f;
            if (pause)
            {
                Bar(p, x - 4, y);
                Bar(p, x + 1, y);
                return;
            }
            float dir = left ? -1f : 1f;
            if (edge) Bar(p, x + (left ? -7f : 5f), y);
            p.BeginPath();
            p.MoveTo(new Vector2(x - dir * 4f, y - 5f));
            p.LineTo(new Vector2(x - dir * 4f, y + 5f));
            p.LineTo(new Vector2(x + dir * (edge ? 3f : 5f), y));
            p.ClosePath();
            p.Fill();
        }

        private static void Bar(Painter2D p, float x, float y)
        {
            p.BeginPath();
            p.MoveTo(new Vector2(x, y - 5f));
            p.LineTo(new Vector2(x + 2f, y - 5f));
            p.LineTo(new Vector2(x + 2f, y + 5f));
            p.LineTo(new Vector2(x, y + 5f));
            p.ClosePath();
            p.Fill();
        }
    }
}
