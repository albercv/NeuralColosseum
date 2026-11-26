using System;
using System.Globalization;
using System.IO;
using ArenaDecision.Core.Game;
using ArenaDecision.Storage;
using UnityEngine;
using UnityEngine.UIElements;

namespace ArenaDecision.Live
{
    /// <summary>«Puntos…» overlay: nine integer fields (0–1000) saved in the SQLite settings table. Built in code; styles in Hud.uss.</summary>
    public sealed class PointsModal
    {
        public readonly VisualElement Root = new VisualElement();
        public readonly TextField[] Fields = new TextField[Labels.Length];
        public readonly Button Save, Reset, Cancel;
        private readonly Label _msg = new Label();
        public bool IsOpen => Root.style.display == DisplayStyle.Flex;
        public string Message => _msg.text;
        private readonly string _db;
        private readonly Action _onClose;
        private RulesConfig _loaded = RulesConfig.Default; // what Open() read: Guardar changes only the point fields, nothing else is reset
        private static readonly string[] Labels = { "Seguir vivo al final", "Cristal", "Daño (por punto de vida)", "Eliminar a un rival", "Último en pie", "Cofre: tesoro",
            SpanishText.PactPerRoundField, SpanishText.AllianceCostField, SpanishText.AllianceFailField };

        public PointsModal(string dbPath, Action onClose)
        {
            _db = dbPath; _onClose = onClose;
            Root.AddToClassList("points-modal");
            var box = new VisualElement();
            box.AddToClassList("points-box");
            Root.Add(box);
            var title = new Label("Puntos"); title.AddToClassList("menu-title");
            box.Add(title);
            for (int i = 0; i < Fields.Length; i++)
            {
                var row = new VisualElement(); row.AddToClassList("menu-row");
                var l = new Label(Labels[i]); l.AddToClassList("points-label"); row.Add(l);
                var f = new TextField(); f.AddToClassList("menu-seed");
                f.RegisterValueChangedCallback(_ => Validate());
                Fields[i] = f; row.Add(f); box.Add(row);
            }
            _msg.AddToClassList("menu-status"); _msg.AddToClassList("menu-status--error"); box.Add(_msg);
            var buttons = new VisualElement(); buttons.AddToClassList("menu-row");
            Reset = Btn("menu-btn", "Restablecer", DoReset);
            Cancel = Btn("menu-btn", "Cancelar", DoCancel);
            Save = Btn("menu-start", "Guardar", DoSave);
            buttons.Add(Reset); buttons.Add(Cancel); buttons.Add(Save); box.Add(buttons);
            Root.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode == KeyCode.Escape) { DoCancel(); e.StopPropagation(); } });
            Root.style.display = DisplayStyle.None;
        }

        /// <summary>Shows the modal with the saved values (defaults for missing/invalid ones).</summary>
        public void Open()
        {
            _msg.text = "";
            RulesConfig c;
            try { c = WithStore(PointsSettings.Load); }
            catch (Exception e) { c = RulesConfig.Default; _msg.text = "No se pudieron leer los puntos guardados: " + e.Message; }
            _loaded = c;
            Fill(c);
            Root.style.display = DisplayStyle.Flex;
            Fields[0].Focus(); // keyboard stays inside the modal
        }

        public void DoReset() => Fill(RulesConfig.Default); // not saved until «Guardar»

        public void DoCancel()
        {
            Root.panel?.focusController?.focusedElement?.Blur(); // Enter/Space must not re-trigger a menu button
            Root.style.display = DisplayStyle.None;
            _onClose?.Invoke();
        }

        public void DoSave()
        {
            if (!Validate()) return;
            var c = _loaded;
            c.SurviveEndPoints = V(0); c.CrystalPoints = V(1); c.PointsPerDamage = V(2); c.KillPoints = V(3); c.LastStandingPoints = V(4); c.ChestTreasurePoints = V(5);
            c.PactCostPerRound = V(6); c.AllianceCost = V(7); c.AllianceFailPoints = V(8);
            try { WithStore(s => { PointsSettings.Save(s, c); return c; }); }
            catch (Exception e) { _msg.text = "No se pudieron guardar: " + e.Message; return; } // stay open: nothing is lost
            DoCancel();
        }

        private void Fill(RulesConfig c)
        {
            int[] v = { c.SurviveEndPoints, c.CrystalPoints, c.PointsPerDamage, c.KillPoints, c.LastStandingPoints, c.ChestTreasurePoints,
                c.PactCostPerRound, c.AllianceCost, c.AllianceFailPoints };
            for (int i = 0; i < v.Length; i++) Fields[i].SetValueWithoutNotify(v[i].ToString(CultureInfo.InvariantCulture));
            Validate();
        }

        private static bool Ok(string t) => int.TryParse(t, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n <= 1000;
        private int V(int i) => int.Parse(Fields[i].value, NumberStyles.None, CultureInfo.InvariantCulture);

        public bool Validate() // called by the fields' change callback (tests call it directly: no panel, no events)
        {
            bool all = true;
            foreach (var f in Fields) { bool ok = Ok(f.value); f.EnableInClassList("points-bad", !ok); all &= ok; }
            Save.SetEnabled(all);
            return all;
        }

        private T WithStore<T>(Func<SqliteSettings, T> f)
        {
            var dir = Path.GetDirectoryName(_db);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            using (var s = new SqliteSettings(_db)) return f(s);
        }

        private static Button Btn(string cls, string text, Action click) { var b = new Button(click) { text = text }; b.AddToClassList(cls); return b; }
    }
}
