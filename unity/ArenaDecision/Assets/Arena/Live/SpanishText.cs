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
            d == Direction.North ? "arriba" : d == Direction.East ? "derecha" : d == Direction.South ? "abajo" : "izquierda";

        private static string Toward(Direction d) => "hacia " + (d == Direction.East || d == Direction.West ? "la " : "") + Dir(d);

        public static string Short(DecisionOption o, IReadOnlyList<string> names)
        {
            var a = o.Action;
            string t = a != null && a.TargetId is int id && id >= 0 && id < names.Count ? names[id] : "";
            string d = a != null && a.Dir is Direction dir ? Dir(dir) : "";
            switch (o.Kind)
            {
                case ActionKind.Move: return a == null ? "Moverse…" : "Mover " + d;
                case ActionKind.Strike: return a == null ? "Golpear…" : "Golpear a " + t;
                case ActionKind.HeavyStrike: return a == null ? "Golpe pesado…" : "Golpe pesado a " + t;
                case ActionKind.Arrow: return a == null ? "Flecha…" : "Flecha a " + t;
                case ActionKind.Fireball: return a == null ? "Bola de fuego…" : "Bola de fuego sobre " + t;
                case ActionKind.Shove: return a == null ? "Empujar…" : "Empujar a " + t + (a.Dir is Direction sd ? " " + Toward(sd) : "");
                case ActionKind.Defend: return "Defenderse";
                case ActionKind.Heal: return "Curarse";
                case ActionKind.Detect: return "Detectar trampas";
                case ActionKind.OpenChest: return "Abrir cofre";
                case ActionKind.EndTurn: return "Terminar turno";
                default: return o.Text;
            }
        }

        /// <summary>`names` (display names per fighter id) replaces the canonical fighter names in the text when given.</summary>
        public static string Long(DecisionOption o, MatchState s, RulesConfig c, IReadOnlyList<string> names = null)
        {
            var a = o.Action;
            string N(Fighter f) => names != null && f.Id < names.Count ? names[f.Id] : f.Name;
            if (a == null) return Short(o, s.Fighters.Select(N).ToList());
            var actor = s.Fighters[a.ActorId];
            Fighter t = a.TargetId.HasValue ? s.Fighters[a.TargetId.Value] : null;
            string pa = a.Cost + " PA";
            switch (a.Kind)
            {
                case ActionKind.Move:
                {
                    string head = "Mover " + Dir(a.Dir.Value) + " (a " + actor.Pos.Step(a.Dir.Value).Name + ")";
                    string warn = KnownTrap(s, actor, actor.Pos.Step(a.Dir.Value));
                    var h = MoveHint.For(s, a); // same core helper as the English text
                    int danger = Outcome.Danger(s, actor, actor.Pos.Step(a.Dir.Value), c);
                    string risk = danger == 0 ? " · ningún rival te alcanza" : danger == 1 ? " · te puede atacar 1 rival" : " · te pueden atacar " + danger + " rivales";
                    if (h == null) return head + risk + warn;
                    string to = h.Before + " → " + h.After + " pasos";
                    return head + (h.After < h.Before ? " · te acercas a " + N(h.Rival) + ": " + to
                        : h.After > h.Before ? " · te alejas de " + N(h.Rival) + ": " + to
                        : " · misma distancia a " + N(h.Rival) + ": " + h.Before + " pasos") + risk + warn;
                }
                case ActionKind.Strike: return "Golpe a " + N(t) + " (" + pa + (t.Defending ? " · se defiende: mitad de daño" : "") + HitText(a, s, c, N) + ")";
                case ActionKind.HeavyStrike: return "Golpe pesado a " + N(t) + " (" + pa + " · atraviesa la defensa" + HitText(a, s, c, N) + ")";
                case ActionKind.Shove:
                {
                    var land = Rules.ShoveLanding(s, t, a.Dir.Value, c);
                    var prize = land != t.Pos ? s.Prizes.FirstOrDefault(x => x.Pos == land) : null;
                    string takes = prize == null ? "" : " · " + N(t) + (prize.Kind == PrizeKind.Crystal ? " coge el cristal" : prize.Kind == PrizeKind.Potion ? " coge el frasco" : " coge energía");
                    bool dies = Outcome.HitOn(t, c.ShoveDamage, false).Kills; // a target killed by the shove itself is not pushed
                    return "Empujar a " + N(t) + " " + Toward(a.Dir.Value) + " (" + pa + (dies ? "" : " · cae en " + land.Name + takes + (land != t.Pos ? KnownTrap(s, actor, land) : "")) + HitText(a, s, c, N) + ")";
                }
                case ActionKind.Arrow: return "Flecha a " + N(t) + " (" + pa + " · distancia " + actor.Pos.Manhattan(t.Pos) + HitText(a, s, c, N) + ")";
                case ActionKind.Fireball:
                {
                    var hit = s.Alive.Where(f => f.Id != t.Id && f.Pos.Chebyshev(t.Pos) <= 1).ToList();
                    var others = hit.Where(f => f.Id != actor.Id).Select(N).ToList();
                    bool self = hit.Any(f => f.Id == actor.Id);
                    string also = others.Count == 0 ? (self ? " · también te alcanza a ti" : "")
                        : " · también alcanza a " + string.Join(", ", others) + (self ? " y a ti" : "");
                    return "Bola de fuego sobre " + N(t) + " (" + pa + also + FireballText(a, s, c, N) + ")";
                }
                case ActionKind.Defend: return "Defenderse (" + pa + ")";
                case ActionKind.Heal: return "Curarse (" + pa + (Math.Min(c.HealAmount, c.MaxHp - actor.Hp) > 0 ? " · +" + Math.Min(c.HealAmount, c.MaxHp - actor.Hp) + " vida" : "") + (actor.PoisonRoundsLeft > 0 ? " · cura el veneno" : "") + ")";
                case ActionKind.Detect: return "Detectar trampas (" + pa + " · descubre las trampas a " + c.DetectRange + " casillas o menos)";
                case ActionKind.OpenChest:
                    return "Abrir cofre (" + pa + ")" + (s.Chest != null ? ": " + ChestOption(s.Chest.Contents, c, actor) : "");
                default: return actor.Ap > 0 ? "Terminar turno (te quedan " + actor.Ap + " PA sin usar)" : "Terminar turno";
            }
        }

        // " · 12 de daño: Flash 30 → 18, +12 puntos" / "… Flash 12 → 0, ELIMINA a Flash, +62 puntos"
        private static string HitText(GameAction a, MatchState s, RulesConfig c, Func<Fighter, string> N)
        {
            var h = Outcome.Single(a, s, c);
            return " · " + h.Dmg + " de daño" + (h.SpikesDmg > 0 ? " (" + (h.Dmg - h.SpikesDmg) + " empujón + " + h.SpikesDmg + " pinchos)" : "") + ": " + N(h.Target) + " " + h.Before + " → " + h.After
                + (h.Kills ? ", ELIMINA a " + N(h.Target) : "") + ", +" + h.Points(a.ActorId, c) + " puntos"
                + (h.Poisons ? ", luego envenenado (−" + c.PoisonDamage + " por ronda, " + c.PoisonRounds + " rondas)" : "");
        }

        // " · Flash −14 (30 → 16), tú −14 (61 → 47), +14 puntos, quema 2 rondas"
        private static string FireballText(GameAction a, MatchState s, RulesConfig c, Func<Fighter, string> N)
        {
            var hits = Outcome.Fireball(a, s, c);
            string Who(Fighter f) => f.Id == a.ActorId ? "tú" : N(f);
            var parts = hits.Select(h => Who(h.Target) + " −" + h.Dmg + " (" + h.Before + " → " + h.After + (h.Kills ? (h.Target.Id == a.ActorId ? ", mueres" : ", ELIMINA a " + N(h.Target)) : "") + ")");
            return " · " + string.Join(", ", parts) + ", +" + hits.Sum(h => h.Points(a.ActorId, c)) + " puntos"
                + (hits.Any(h => !h.Kills) ? ", quema " + c.BurnTurns + (c.BurnTurns == 1 ? " ronda" : " rondas") : "");
        }

        public static string ChestName(ChestContent k) => k == ChestContent.Treasure ? "tesoro" : k == ChestContent.LegendaryWeapon ? "arma legendaria" : "elixir";

        // Same data as ChestText.Option, in Spanish: «arma legendaria» / «tesoro, +150 puntos» / «elixir (vida 40 → 100, +2 frascos)».
        private static string ChestOption(ChestContent k, RulesConfig c, Fighter actor)
        {
            if (k == ChestContent.Treasure) return "tesoro, +" + c.ChestTreasurePoints + " puntos";
            if (k == ChestContent.LegendaryWeapon) return "arma legendaria";
            int gain = Math.Min(c.MaxPotions, actor.Potions + Rules.ElixirPotions) - actor.Potions;
            var parts = new List<string>();
            if (actor.Hp < c.MaxHp) parts.Add("vida " + actor.Hp + " → " + c.MaxHp);
            if (gain > 0) parts.Add("+" + gain + (gain == 1 ? " frasco" : " frascos"));
            return "elixir (" + (parts.Count == 0 ? "sin efecto ahora" : string.Join(", ", parts)) + ")";
        }

        public static string Hint(TrapKind k) => k == TrapKind.Spikes ? "suelo agrietado" : k == TrapKind.Poison ? "olor a azufre" : "aire pesado";

        private static string TrapName(TrapKind k) => k == TrapKind.Spikes ? "pinchos" : k == TrapKind.Poison ? "veneno" : "una trampa de agotamiento";

        /// <summary>« · TRAMPA CONOCIDA: pinchos» when the cell holds a trap the actor knows (hidden ones are never named), like the models' text.</summary>
        private static string KnownTrap(MatchState s, Fighter actor, Coord cell)
        {
            var tr = s.Traps.FirstOrDefault(x => x.Pos == cell && actor.Knows(x));
            return tr == null ? "" : " · TRAMPA CONOCIDA: " + (tr.Kind == TrapKind.Exhaustion ? "agotamiento" : TrapName(tr.Kind));
        }

        /// <summary>HUD line for an event (display names), or null when the event has none. `humanId` = the seated human's fighter id: its own events read in second person. SurviveEnd is one event per survivor: the caller shows the line once.</summary>
        public static string Notice(GameEvent e, IReadOnlyList<string> names, RulesConfig c, int humanId = -1)
        {
            bool me(int? id) => humanId >= 0 && id == humanId; // the seated human reads their own notices in second person
            string N(int? id) => id is int i && i >= 0 && i < names.Count ? names[i] : "?";
            switch (e.Kind)
            {
                case GameEventKind.PrizeTaken:
                {
                    string who = me(e.ActorId) ? "Recoges" : N(e.ActorId) + " recoge";
                    return who + (e.Detail == "Crystal" ? " un cristal (+" + (e.Amount ?? 0) + ")"
                        : e.Detail == "Potion" ? " un frasco" : " energía (+" + c.EnergyBonusAp + " PA)");
                }
                case GameEventKind.TrapTriggered:
                {
                    bool shoved = e.TargetId.HasValue && e.TargetId != e.ActorId;
                    var k = Enum.TryParse(e.Detail, out TrapKind tk) ? tk : TrapKind.Spikes;
                    string verb = me(e.TargetId) ? (shoved ? "Caes en " : "Pisas ") : N(e.TargetId) + (shoved ? " cae en " : " pisa ");
                    return verb + TrapName(k) + (k == TrapKind.Spikes ? " (−" + (e.Amount ?? 0) + ")" : "");
                }
                case GameEventKind.TrapsDetected:
                {
                    // With a human seated only their own detection shows the count: models never learn what a rival found.
                    if (humanId >= 0 && !me(e.ActorId)) return N(e.ActorId) + " usa Detectar";
                    string found = (e.Amount ?? 0) == 0 ? "trampas nuevas" : e.Amount + (e.Amount == 1 ? " trampa" : " trampas");
                    string neg = (e.Amount ?? 0) == 0 ? "no " : "";
                    return me(e.ActorId) ? (neg == "" ? "Detectas " : "No detectas ") + found : N(e.ActorId) + " " + neg + "detecta " + found;
                }
                case GameEventKind.ChestSpawned:
                    return "¡Ha aparecido un cofre! Contiene: " + ChestName(Enum.TryParse(e.Detail, out ChestContent cc) ? cc : ChestContent.Treasure)
                        + (e.From.HasValue ? " · la llave está en " + e.From.Value.Name : "");
                case GameEventKind.KeyTaken:
                    return me(e.ActorId) ? "Coges la llave" : N(e.ActorId) + " coge la llave";
                case GameEventKind.KeyDropped:
                    return me(e.ActorId) ? "Sueltas la llave" : N(e.ActorId) + " suelta la llave";
                case GameEventKind.ChestOpened:
                {
                    string what = Enum.TryParse(e.Detail, out ChestContent oc) ? ChestName(oc) + (oc == ChestContent.Treasure ? " (+" + (e.Amount ?? 0) + ")" : "") : "";
                    return (me(e.ActorId) ? "Abres el cofre: " : N(e.ActorId) + " abre el cofre: ") + what;
                }
                case GameEventKind.SurviveEnd: return SurviveEndNotice(e.Amount ?? 0);
                default: return null;
            }
        }

        public static string SurviveEndNotice(int points) => points > 0 ? "+" + points + " por seguir vivo" : null;

        /// <summary>Active effects of the card: «Veneno 2 rondas · Agotado · +3 PA» (empty when none).</summary>
        public static string Effects(int poisonRounds, int exhaustedTurns, int bonusAp, bool hasKey = false, bool legendary = false)
        {
            var l = new List<string>();
            if (hasKey) l.Add("Lleva la llave");
            if (legendary) l.Add("Arma legendaria");
            if (poisonRounds > 0) l.Add("Veneno " + poisonRounds + (poisonRounds == 1 ? " ronda" : " rondas"));
            if (exhaustedTurns > 0) l.Add("Agotado");
            if (bonusAp > 0) l.Add("+" + bonusAp + " PA");
            return string.Join(" · ", l);
        }

        /// <summary>Letter + Long text for every option of a question; falls back to the short text if anything is odd.</summary>
        public static List<KeyValuePair<char, string>> Options(DecisionQuestion q, MatchState s, RulesConfig c, IReadOnlyList<string> display = null)
        {
            var names = display ?? s.Fighters.Select(f => f.Name).ToList();
            return q.Options.Select(o =>
            {
                string text;
                try { text = Long(o, s, c, names); } catch (Exception) { text = Short(o, names); }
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
