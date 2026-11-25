using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Grid;
using ArenaDecision.Core.Prompt;

namespace ArenaDecision.Live
{
    /// <summary>Spanish texts for options and runner failures. Short form feeds the probability bars; Long form (AP cost + key consequence, same data as GameAction.Describe) feeds the human's buttons.</summary>
    public static class SpanishText
    {
        public static string Dir(Direction d) =>
            d == Direction.North ? "norte" : d == Direction.East ? "este" : d == Direction.South ? "sur" : "oeste";

        public static string Short(DecisionOption o, IReadOnlyList<string> names)
        {
            var a = o.Action;
            string t = a != null && a.TargetId is int id && id >= 0 && id < names.Count ? names[id] : "";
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

        public static string Long(DecisionOption o, MatchState s, RulesConfig c)
        {
            var a = o.Action;
            if (a == null) return Short(o, s.Fighters.Select(f => f.Name).ToList());
            var actor = s.Fighters[a.ActorId];
            Fighter t = a.TargetId.HasValue ? s.Fighters[a.TargetId.Value] : null;
            string d = a.Dir.HasValue ? Dir(a.Dir.Value) : "";
            string pa = a.Cost + " PA";
            switch (a.Kind)
            {
                case ActionKind.Move:
                {
                    string head = "Mover al " + d + " (a " + actor.Pos.Step(a.Dir.Value).Name + ")";
                    var h = MoveHint.For(s, a); // same core helper as the English text
                    if (h == null) return head;
                    string to = h.Before + " → " + h.After + " pasos";
                    return head + (h.After < h.Before ? " · te acercas a " + h.Rival.Name + ": " + to
                        : h.After > h.Before ? " · te alejas de " + h.Rival.Name + ": " + to
                        : " · misma distancia a " + h.Rival.Name + ": " + h.Before + " pasos");
                }
                case ActionKind.Strike: return "Golpe a " + t.Name + " (" + pa + (t.Defending ? " · se defiende: mitad de daño" : "") + ")";
                case ActionKind.HeavyStrike: return "Golpe pesado a " + t.Name + " (" + pa + " · atraviesa la defensa)";
                case ActionKind.Shove: return "Empujar a " + t.Name + " al " + d + " (" + pa + " · cae en " + Rules.ShoveLanding(s, t, a.Dir.Value, c).Name + ")";
                case ActionKind.Arrow: return "Flecha a " + t.Name + " (" + pa + " · distancia " + actor.Pos.Manhattan(t.Pos) + ")";
                case ActionKind.Fireball:
                {
                    var hit = s.Alive.Where(f => f.Id != t.Id && f.Pos.Chebyshev(t.Pos) <= 1).ToList();
                    var others = hit.Where(f => f.Id != actor.Id).Select(f => f.Name).ToList();
                    bool self = hit.Any(f => f.Id == actor.Id);
                    string also = others.Count == 0 ? (self ? " · también te alcanza a ti" : "")
                        : " · también alcanza a " + string.Join(", ", others) + (self ? " y a ti" : "");
                    return "Bola de fuego sobre " + t.Name + " (" + pa + also + ")";
                }
                case ActionKind.Defend: return "Defenderse (" + pa + ")";
                case ActionKind.Heal: return "Curarse (" + pa + " · +" + c.HealAmount + " vida)";
                default: return actor.Ap > 0 ? "Terminar turno (te quedan " + actor.Ap + " PA sin usar)" : "Terminar turno";
            }
        }

        /// <summary>Letter + Long text for every option of a question; falls back to the short text if anything is odd.</summary>
        public static List<KeyValuePair<char, string>> Options(DecisionQuestion q, MatchState s, RulesConfig c)
        {
            var names = s.Fighters.Select(f => f.Name).ToList();
            return q.Options.Select(o =>
            {
                string text;
                try { text = Long(o, s, c); } catch (Exception) { text = Short(o, names); }
                return new KeyValuePair<char, string>(o.Letter, text);
            }).ToList();
        }

        /// <summary>Ollama/connection failures in Spanish, technical detail in parentheses. `model` (when known) turns an HTTP 404 into "not installed".</summary>
        public static string Error(Exception e, string url, string model = null)
        {
            bool connect = false, timeout = false;
            for (var x = e; x != null; x = x.InnerException)
            {
                if (x is UriFormatException) return "la dirección de Ollama no es válida: " + url;
                if (x is HttpRequestException || x.Message.StartsWith("HTTP request failed", StringComparison.Ordinal)) connect = true;
                if (x is OperationCanceledException || x is TimeoutException || x.Message.Contains("timed out")) timeout = true;
            }
            bool notFound = e.Message.StartsWith("HTTP 404", StringComparison.Ordinal);
            string text = Reason(connect, timeout, notFound && model != null, url, model, "error inesperado");
            return text + " (" + e.Message + ")";
        }

        /// <summary>The one Spanish wording for Ollama failures, used by Error (exceptions) and Failure (runner strings). `model` null = unknown (404 is then not reported as a missing model); "" = known to be a model problem but not which.</summary>
        private static string Reason(bool connect, bool timeout, bool notFound, string url, string model, string other) =>
            connect ? "no se puede conectar con Ollama" + (url != null ? " en " + url : "")
            : notFound ? (string.IsNullOrEmpty(model) ? "el modelo no está instalado en Ollama" : "el modelo " + model + " no está instalado en Ollama")
            : timeout ? "Ollama tardó demasiado en responder"
            : other;

        /// <summary>Known MatchRunner turn errors in Spanish (Ollama/HTTP ones share the wording of Error, also when wrapped in "preload failed: "); unknown ones keep their text.</summary>
        public static string Failure(string error)
        {
            if (error == "turn time limit") return "tiempo agotado";
            if (error == "preload time limit") return "el modelo tardó demasiado en cargar";
            const string pf = "preload failed: ";
            if (error != null && error.StartsWith(pf, StringComparison.Ordinal)) return "no se pudo cargar el modelo: " + Failure(error.Substring(pf.Length));
            if (error != null && error.StartsWith("HTTP ", StringComparison.Ordinal))
                return Reason(error.StartsWith("HTTP request failed", StringComparison.Ordinal), error.Contains("timed out"),
                    error.StartsWith("HTTP 404", StringComparison.Ordinal), null, "", "Ollama devolvió un error") + " (" + error + ")";
            return error;
        }
    }
}
