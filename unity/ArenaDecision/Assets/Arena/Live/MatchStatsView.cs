using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ArenaDecision.Core.Game;
using UnityEngine;
using UnityEngine.UIElements;
using static ArenaDecision.Live.HudView;

namespace ArenaDecision.Live
{
    internal sealed class MatchStatsView
    {
        private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");
        private static readonly string[] Headers =
        {
            "Luchador", "Puntos", "Daño hecho", "Daño recibido", "Elim.", "Premios", "Trampas", "Cofre",
            "Estado", "Decisiones", "Fallos", "T. medio", "Seguridad"
        };
        private static readonly int[] Weights = { 16, 5, 7, 8, 4, 12, 5, 9, 14, 7, 4, 6, 7 };

        private readonly VisualElement _overlay, _body, _table, _chartSlot;
        private readonly Label _title, _bonus;
        private readonly Button _toggle, _rematch, _menu;
        private bool _expanded;

        public MatchStatsView(VisualElement root, Action rematch, Action menu)
        {
            _overlay = Add(root, "stats-overlay");
            var panel = Add(_overlay, "stats-panel");
            _body = Add(panel, "stats-body");
            _title = AddLabel(_body, "stats-title", "");
            _bonus = AddLabel(_body, "stats-bonus", "");
            _table = Add(_body, "stats-table");
            _chartSlot = Add(_body, "stats-chart-slot");

            var actions = Add(panel, "stats-actions");
            _rematch = AddButton(actions, "end-btn", "Revancha", rematch);
            _menu = AddButton(actions, "end-btn", "Menú", menu);
            _toggle = AddButton(actions, "end-btn", "Ver tablero", () => Expand(!_expanded));
            Hide();
        }

        public void SetTop(float top) => _overlay.style.top = top;

        public void Present(string banner, MatchStats stats, IReadOnlyList<string> names, IReadOnlyList<string> labels, bool canRematch)
        {
            int line = banner.IndexOf('\n');
            _title.text = line < 0 ? banner : banner.Substring(0, line);
            _bonus.text = line < 0 ? "" : banner.Substring(line + 1);
            Show(_bonus, line >= 0);
            _rematch.SetEnabled(canRematch);
            _table.Clear();
            var header = Add(_table, "stats-values");
            header.AddToClassList("stats-header");
            for (int i = 0; i < Headers.Length; i++) TextCell(header, i, Headers[i]);

            if (stats != null)
            {
                bool diplomacy = stats.Fighters.Any(f => f.Proposed != 0 || f.Betrayals != 0);
                foreach (var f in stats.Fighters) AddFighter(f, names, labels, diplomacy);
            }
            _chartSlot.Clear();
            if (stats != null && stats.Rounds > 0) AddChart(stats);
            Expand(true);
            Show(_overlay, true);
        }

        public void Hide()
        {
            Show(_overlay, false);
            _table.Clear();
            _chartSlot.Clear();
        }

        private void Expand(bool on)
        {
            _expanded = on;
            _overlay.EnableInClassList("stats-overlay--expanded", on);
            Show(_body, on);
            Show(_rematch, on && _rematch.enabledSelf);
            Show(_menu, on);
            _toggle.text = on ? "Ver tablero" : "Ver estadísticas";
        }

        private void AddFighter(MatchStats.FighterStats f, IReadOnlyList<string> names, IReadOnlyList<string> labels, bool diplomacy)
        {
            int seat = f.Result.Seat;
            var row = Add(_table, "stats-row");
            var values = Add(row, "stats-values");
            var identity = Cell(values, 0);
            identity.AddToClassList("stats-identity");
            AddLabel(identity, "stats-rank", TurnPositionText(f.Result.Rank));
            Add(identity, "stats-chip").style.backgroundColor = Palette.ForSeat(seat);
            var identityText = Add(identity, "stats-identity-text");
            AddLabel(identityText, "stats-name", names[seat]);
            if (labels != null) AddLabel(identityText, "stats-secondary", labels[seat]);

            TextCell(values, 1, Number(f.Result.Points)).AddToClassList("stats-points");
            TextCell(values, 2, Number(f.DamageDealt));
            TextCell(values, 3, Number(f.DamageTaken));
            TextCell(values, 4, Number(f.Eliminations));
            TextCell(values, 5, Parts(new[] { (f.Crystals, "crist."), (f.Potions, "poc."), (f.Energy, "energ.") }, countFirst: true));
            TextCell(values, 6, Number(f.Traps));

            var chest = Cell(values, 7);
            AddLabel(chest, "stats-value", f.TookKey ? (f.OpenedChest.HasValue ? "Llave · abierto" : "Llave") : "—");
            if (f.OpenedChest is ChestContent content) AddLabel(chest, "stats-secondary", SpanishText.ChestName(content));

            var status = Cell(values, 8);
            AddLabel(status, "stats-value", f.Result.Alive ? "Vivo" : f.Death == null ? "Eliminado" : "Eliminado en R" + f.Death.Round);
            if (f.Death != null) AddLabel(status, "stats-secondary", Cause(f.Death, names));

            TextCell(values, 9, Number(f.Result.Decisions));
            TextCell(values, 10, Number(f.Result.Failures));
            TextCell(values, 11, f.MeanThinkSeconds is double t ? t.ToString("F1", Es) + " s" : "—");
            TextCell(values, 12, f.MeanConfidence is double p ? (100 * p).ToString("F0", Es) + " %" : "—");

            var detail = Add(row, "stats-detail");
            AddLabel(detail, "stats-breakdown", Parts(new[] { (f.DamagePoints, "daño"), (f.EliminationPoints, "elim."),
                (f.CrystalPoints, "cristales"), (f.TreasurePoints, "tesoro"), (f.SurvivePoints, "vivo"),
                (f.LastStandingPoints, "último en pie"), (f.DiplomacyPoints, SpanishText.DiplomacyPoints) }));
            if (diplomacy)
                AddLabel(detail, "stats-diplomacy", SpanishText.DiplomacyStats(f.Proposed, f.Accepted, f.Betrayals));
            if (f.Plans.Count > 0)
            {
                string plans = "Estrategia: " + string.Join(" → ", f.Plans.Select((p, i) =>
                    SpanishText.PlanName(p.Strategy) + (i == 0 && p.Round == 1 ? "" : " (R" + Number(p.Round) + ")")));
                AddLabel(detail, "stats-plan", plans).tooltip = plans;
            }
        }

        private static string Cause(GameEvent death, IReadOnlyList<string> names)
        {
            string effect = death.Detail == "spikes" ? "trampa de pinchos"
                : death.Detail == "poison" ? "veneno"
                : death.Detail == "burn" ? "quemadura" : null;
            if (death.ActorId == death.TargetId) return "por " + (effect ?? "daño propio");
            return "por " + names[death.ActorId] + (effect == null ? "" : " (" + effect + ")");
        }

        private static string Number(int value) => value.ToString(Es);

        private static string Parts((int Value, string Name)[] parts, bool countFirst = false)
        {
            string text = string.Join(" · ", parts.Where(p => p.Value != 0).Select(p => countFirst ? Number(p.Value) + " " + p.Name : p.Name + " " + Number(p.Value)));
            return text.Length == 0 ? "—" : text;
        }

        private static VisualElement Cell(VisualElement row, int column)
        {
            var cell = Add(row, "stats-cell");
            cell.style.flexGrow = Weights[column];
            if (column == 0 || column == 5 || column == 7 || column == 8) cell.AddToClassList("stats-cell--left");
            return cell;
        }

        private static Label TextCell(VisualElement row, int column, string text) => AddLabel(Cell(row, column), "stats-value", text);

        private const float AxisLeft = 64f, AxisRight = 22f, AxisTop = 12f, AxisBottom = 24f;

        private void AddChart(MatchStats stats)
        {
            AddLabel(_chartSlot, "stats-chart-title", "Puntos por ronda");
            var chart = Add(_chartSlot, "stats-chart");
            int max = Math.Max(1, stats.Fighters.Max(f => Math.Max(f.Result.Points, f.PointsByRound.DefaultIfEmpty(0).Max())));
            var high = AddLabel(chart, "stats-axis-y", Number(max));
            high.style.top = AxisTop - 10;
            var low = AddLabel(chart, "stats-axis-y", "0");
            low.style.bottom = AxisBottom - 10;

            var ticks = new Label[stats.Rounds];
            for (int i = 0; i < ticks.Length; i++) ticks[i] = AddLabel(chart, "stats-axis-x", Number(i + 1));
            chart.RegisterCallback<GeometryChangedEvent>(e =>
            {
                for (int i = 0; i < ticks.Length; i++) ticks[i].style.left = RoundX(i, stats.Rounds, e.newRect.width) - 16f;
            });
            chart.generateVisualContent += context => DrawChart(context.painter2D, chart.layout.size, stats, max);
        }

        private static float RoundX(int index, int count, float width) =>
            AxisLeft + (width - AxisLeft - AxisRight) * (count == 1 ? 0.5f : index / (float)(count - 1));

        private static void DrawChart(Painter2D p, Vector2 size, MatchStats stats, int max)
        {
            float bottom = size.y - AxisBottom;
            p.strokeColor = new Color(0.32f, 0.36f, 0.42f);
            p.lineWidth = 1f;
            foreach (float y in new[] { AxisTop, bottom })
            {
                p.BeginPath();
                p.MoveTo(new Vector2(AxisLeft, y));
                p.LineTo(new Vector2(size.x - AxisRight, y));
                p.Stroke();
            }

            foreach (var f in stats.Fighters)
            {
                var color = Palette.ForSeat(f.Result.Seat);
                p.strokeColor = color;
                p.lineWidth = 2.5f;
                p.BeginPath();
                for (int i = 0; i < stats.Rounds; i++)
                {
                    float x = RoundX(i, stats.Rounds, size.x);
                    float y = bottom - (bottom - AxisTop) * f.PointsByRound[i] / max;
                    if (stats.Rounds == 1)
                    {
                        p.MoveTo(new Vector2(x - 4f, y));
                        p.LineTo(new Vector2(x + 4f, y));
                    }
                    else if (i == 0) p.MoveTo(new Vector2(x, y));
                    else p.LineTo(new Vector2(x, y));
                }
                p.Stroke();
            }
        }
    }
}
