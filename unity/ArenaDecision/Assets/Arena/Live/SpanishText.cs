using System;
using System.Collections.Generic;
using System.Globalization;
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
                    string rival = h == null ? "" : DistanceHint("a " + N(h.Rival), "de " + N(h.Rival), h.Before, h.After);
                    string chest = ChestHint.For(s, a) is ChestHint ch
                        ? DistanceHint(ch.Carrying ? "al cofre" : "a la llave", ch.Carrying ? "del cofre" : "de la llave", ch.Before, ch.After) : "";
                    return head + rival + chest + risk + warn;
                }
                case ActionKind.Strike: return "Golpe a " + N(t) + " (" + pa + (t.Defending ? " · se defiende: mitad de daño" : "") + HitText(a, s, c, N) + ")";
                case ActionKind.HeavyStrike: return "Golpe pesado a " + N(t) + " (" + pa + " · atraviesa la defensa" + HitText(a, s, c, N) + ")";
                case ActionKind.Shove:
                {
                    var land = Rules.ShoveLanding(s, t, a.Dir.Value, c);
                    var prize = land != t.Pos ? s.Prizes.FirstOrDefault(x => x.Pos == land) : null;
                    string takes = prize == null ? "" : " · " + N(t) + (prize.Kind == PrizeKind.Crystal ? " coge el cristal" : prize.Kind == PrizeKind.Potion ? " coge el frasco" : " coge energía");
                    bool dies = Outcome.HitOn(t, Rules.Weapon(actor, c.ShoveDamage), false).Kills; // a target killed by the shove itself is not pushed
                    return "Empujar a " + N(t) + " " + Toward(a.Dir.Value) + " (" + pa + (dies ? "" : " · cae en " + land.Name + takes + (land != t.Pos && s.KeyPos == land ? " · " + N(t) + " coge la llave" : "") + (land != t.Pos ? KnownTrap(s, actor, land) : "")) + HitText(a, s, c, N) + ")";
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

        private static string DistanceHint(string to, string from, int before, int after) =>
            after < before ? " · te acercas " + to + ": " + before + " → " + after + " pasos"
            : after > before ? " · te alejas " + from + ": " + before + " → " + after + " pasos"
            : " · misma distancia " + to + ": " + before + " pasos";

        // " · 12 de daño: Flash 30 → 18, +12 puntos" / "… Flash 12 → 0, ELIMINA a Flash, +62 puntos"
        private static string HitText(GameAction a, MatchState s, RulesConfig c, Func<Fighter, string> N)
        {
            var h = Outcome.Single(a, s, c);
            return " · " + h.Dmg + " de daño" + (h.SpikesDmg > 0 ? " (" + (h.Dmg - h.SpikesDmg) + " empujón + " + h.SpikesDmg + " pinchos)" : "") + ": " + N(h.Target) + " " + h.Before + " → " + h.After
                + (h.Kills ? ", ELIMINA a " + N(h.Target) : "") + PointsSuffix(h.Points(a.ActorId, c))
                + (h.Poisons ? ", luego envenenado (−" + c.PoisonDamage + " por ronda, " + c.PoisonRounds + " rondas)" : "");
        }

        // " · Flash −14 (30 → 16), tú −14 (61 → 47), +14 puntos, quema 2 rondas"
        private static string FireballText(GameAction a, MatchState s, RulesConfig c, Func<Fighter, string> N)
        {
            var hits = Outcome.Fireball(a, s, c);
            string Who(Fighter f) => f.Id == a.ActorId ? "tú" : N(f);
            var parts = hits.Select(h => Who(h.Target) + " −" + h.Dmg + " (" + h.Before + " → " + h.After + (h.Kills ? (h.Target.Id == a.ActorId ? ", mueres" : ", ELIMINA a " + N(h.Target)) : "") + ")");
            return " · " + string.Join(", ", parts) + PointsSuffix(hits.Sum(h => h.Points(a.ActorId, c)))
                + (hits.Any(h => !h.Kills) ? ", quema " + c.BurnTurns + (c.BurnTurns == 1 ? " ronda" : " rondas") : "");
        }

        private static string PointsSuffix(int points) => points == 0 ? "" : ", " + points.ToString("+0;-0") + " puntos";

        private static string AwardNotice(int? points) => points.GetValueOrDefault() == 0 ? "" : " (" + points.Value.ToString("+0;-0") + ")";

        public static string ChestName(ChestContent k) => k == ChestContent.Treasure ? "tesoro" : k == ChestContent.LegendaryWeapon ? "arma legendaria" : "elixir";

        public static string ChestLine(ChestState state, IReadOnlyList<string> names, int humanId = -1)
        {
            if (!state.Chest.HasValue) return null;
            string text = "Cofre: " + ChestName(state.Contents);
            if (state.KeyCell is Coord cell) return text + " · llave en " + cell.Name;
            if (state.Carrier < 0) return text;
            return text + (state.Carrier == humanId ? " · la llevas tú" : " · la lleva " + names[state.Carrier]);
        }

        public static string EndBanner(string winner, int? points, IReadOnlyCollection<int> survivors, int humanId = -1)
        {
            if (string.IsNullOrEmpty(winner)) return "Fin del nivel · nadie gana: no queda nadie vivo";
            string text = "Fin del nivel · gana " + winner;
            if (!points.HasValue || points.Value == 0) return text;
            return text + "\n+" + points.Value + (humanId >= 0 && survivors.Contains(humanId) ? " por seguir vivo" : " a los supervivientes");
        }

        // Same data as ChestText.Option, in Spanish: «arma legendaria» / «tesoro, +150 puntos» / «elixir (vida 40 → 100, +2 frascos)».
        private static string ChestOption(ChestContent k, RulesConfig c, Fighter actor)
        {
            if (k == ChestContent.Treasure) return c.ChestTreasurePoints == 0 ? "tesoro, sin puntos" : "tesoro" + PointsSuffix(c.ChestTreasurePoints);
            if (k == ChestContent.LegendaryWeapon) return "arma legendaria";
            int gain = Math.Min(c.MaxPotions, actor.Potions + Rules.ElixirPotions) - actor.Potions;
            var parts = new List<string>();
            if (actor.Hp < c.MaxHp) parts.Add("vida " + actor.Hp + " → " + c.MaxHp);
            if (gain > 0) parts.Add("+" + gain + (gain == 1 ? " frasco" : " frascos"));
            return "elixir (" + (parts.Count == 0 ? "sin efecto ahora" : string.Join(", ", parts)) + ")";
        }

        // ---- «Por qué» and play tally (facts come from IntentMap) ----

        private static string PrizeTo(PrizeKind k) => k == PrizeKind.Crystal ? "al cristal" : k == PrizeKind.Potion ? "al frasco" : "a la energía";

        public static string IntentName(Intent i) =>
            i == Intent.Atacar ? "ataque" : i == Intent.Premio ? "premios" : i == Intent.Huir ? "huida" : i == Intent.Curarse ? "curación"
            : i == Intent.Detectar ? "detección" : i == Intent.Defenderse ? "defensa" : i == Intent.Acercarse ? "acercamiento" : i == Intent.Cofre ? "cofre" : "espera";

        /// <summary>«premios 55 % · ataque 30 % · huida 15 %» (empty when no decision yet).</summary>
        public static string Strategy(int[] counts) =>
            string.Join(" · ", IntentMap.Distribution(counts).Select(p => IntentName(p.Key) + " " + p.Value + " %"));

        public static string PlanName(FighterStrategy strategy) => strategy switch
        {
            FighterStrategy.Stealth => "Sigilo",
            FighterStrategy.Extermination => "Exterminio",
            FighterStrategy.Armament => "Armamento",
            FighterStrategy.Diplomacy => "Diplomacia",
            FighterStrategy.Survival => "Supervivencia",
            FighterStrategy.Opportunist => "Oportunista",
            _ => "",
        };

        // Keep in step with the model-facing descriptions in StrategyPlan.
        public static string PlanDescription(FighterStrategy strategy) => strategy switch
        {
            FighterStrategy.Stealth => "Alejarse de los rivales y sumar con premios y el cofre.",
            FighterStrategy.Extermination => "Sumar con daño y eliminaciones cazando a todos los rivales.",
            FighterStrategy.Armament => "Conseguir el cofre y las mejores armas, y sumar con ellas.",
            FighterStrategy.Diplomacy => "Hacer pactos de no agresión y sumar con premios mientras los rivales se pelean.",
            FighterStrategy.Survival => "Evitar peleas para proteger la vida y la ventaja; por sí sola apenas suma.",
            FighterStrategy.Opportunist => "Sumar atacando al rival más débil cuando compensa.",
            _ => "",
        };

        public static string PlanCard(DeclaredPlan plan) =>
            "Estrategia: " + PlanName(plan.Strategy) + " (" + (100 * plan.Probability).ToString("F0", CultureInfo.GetCultureInfo("es-ES")) + " %)";

        public static string PlanChange(string name, FighterStrategy? previous, FighterStrategy next) =>
            previous.HasValue && previous != next ? name + " cambia a " + PlanName(next) : null;

        /// <summary>One sentence for the chosen action from precomputed facts. `you`: second person (the human's own card). `safety`: the model's chosen probability, null for bots and humans (no suffix).</summary>
        public static string Why(WhyFacts f, IReadOnlyList<string> names, double? safety, bool you = false)
        {
            if (f == null) return null;
            string N(int id) => id >= 0 && id < names.Count ? names[id] : "otro luchador";
            string V(string third, string second) => you ? second : third; // verb forms
            string s;
            switch (f.Kind)
            {
                case ActionKind.Move:
                {
                    bool fewer = f.Intent == Intent.Huir && f.RivalAfter <= f.RivalBefore; // flight by danger only
                    string why = f.Intent == Intent.Premio ? V("se acerca ", "te acercas ") + PrizeTo(f.Prize.Value) + " (" + f.PrizeBefore + " → " + f.PrizeAfter + ")"
                        : f.Intent == Intent.Cofre ? V("va a por ", "vas a por ") + (f.CarryingKey ? "el cofre" : "la llave") + " (" + f.ChestBefore + " → " + f.ChestAfter + ")"
                        : f.Intent == Intent.Acercarse ? V("se acerca a ", "te acercas a ") + N(f.RivalId) + " (" + f.RivalBefore + " → " + f.RivalAfter + ")"
                        : f.Intent == Intent.Huir && !fewer ? V("se aleja de ", "te alejas de ") + N(f.RivalId) + " (" + f.RivalBefore + " → " + f.RivalAfter + ")"
                        : fewer ? "le pueden atacar menos rivales (" + f.DangerBefore + " → " + f.DangerAfter + ")"
                        : V("no se acerca a nada", "no te acercas a nada");
                    if (fewer && you) why = "te pueden atacar menos rivales (" + f.DangerBefore + " → " + f.DangerAfter + ")";
                    string risk = f.DangerAfter == 0 ? V(" y ningún rival le alcanza allí", " y ningún rival te alcanza allí")
                        : f.DangerAfter == 1 ? V(", pero 1 rival puede atacarle allí", ", pero 1 rival puede atacarte allí")
                        : ", pero " + f.DangerAfter + V(" rivales pueden atacarle allí", " rivales pueden atacarte allí");
                    s = V("Se mueve a ", "Te mueves a ") + f.Dest + ": " + why + (fewer && f.DangerAfter > 0 ? "" : risk);
                    break;
                }
                case ActionKind.Heal:
                {
                    string cure = f.CuresPoison ? V(" y quita el veneno", " y quitas el veneno") : "";
                    s = f.Heal > 0 ? V("Se cura: +", "Te curas: +") + f.Heal + " de vida (" + V("estaba", "estabas") + " en " + f.Hp + ")" + cure
                        : f.CuresPoison ? V("Se cura el veneno", "Te curas el veneno") : V("Se cura sin ganar vida", "Te curas sin ganar vida");
                    break;
                }
                case ActionKind.OpenChest: s = V("Abre", "Abres") + " el cofre" + (f.Opens.HasValue ? ": " + ChestName(f.Opens.Value) : ""); break;
                case ActionKind.Defend: s = V("Se defiende: recibe", "Te defiendes: recibes") + " la mitad de daño hasta " + V("su", "tu") + " próximo turno"; break;
                case ActionKind.Detect: s = V("Detecta", "Detectas") + " trampas cerca"; break;
                case ActionKind.EndTurn: s = V("Termina", "Terminas") + " el turno" + (f.Ap > 0 ? " con " + f.Ap + " PA sin usar" : ""); break;
                case ActionKind.Strike: case ActionKind.HeavyStrike: case ActionKind.Arrow: case ActionKind.Shove: case ActionKind.Fireball:
                {
                    string verb = f.Kind == ActionKind.Strike ? V("Golpea a ", "Golpeas a ") : f.Kind == ActionKind.HeavyStrike ? "Golpe pesado a " : f.Kind == ActionKind.Arrow ? V("Dispara a ", "Disparas a ")
                        : f.Kind == ActionKind.Shove ? V("Empuja a ", "Empujas a ") : "Bola de fuego sobre ";
                    string tail = f.Kills ? V("lo elimina", "lo eliminas") : f.Dmg + " de daño (" + N(f.TargetId) + " " + f.HpBefore + " → " + f.HpAfter + ")";
                    s = verb + N(f.TargetId) + ": " + tail + PointsSuffix(f.Points);
                    if (f.Others > 0) s += ", alcanza a " + f.Others + (f.Others == 1 ? " rival más" : " rivales más");
                    if (f.SelfKills) s += V(" y se elimina a sí mismo", " y te eliminas a ti mismo");
                    else if (f.SelfDmg > 0) s += V(" y se quema a sí mismo (−", " y te quemas (−") + f.SelfDmg + ")";
                    break;
                }
                default: s = V("Usa ", "Usas ") + f.Kind.ToString(); break; // an action kind added later: safe generic sentence
            }
            return safety.HasValue ? s + " · seguridad " + (int)Math.Round(safety.Value * 100, MidpointRounding.AwayFromZero) + " %" : s;
        }

        public const string HintLegend = "Indicios: grieta = pinchos · humo verde = veneno · remolino = agotamiento";
        public const string BoardHint = "Zoom: dos dedos · Arrastrar para mover · Doble clic: encuadre";


        private static string TrapName(TrapKind k) => k == TrapKind.Spikes ? "pinchos" : k == TrapKind.Poison ? "veneno" : "una trampa de agotamiento";

        /// <summary>« · TRAMPA CONOCIDA: pinchos» when the cell holds a trap the actor knows (hidden ones are never named), like the models' text.</summary>
        private static string KnownTrap(MatchState s, Fighter actor, Coord cell)
        {
            var tr = s.Traps.FirstOrDefault(x => x.Pos == cell && actor.Knows(x));
            return tr == null ? "" : " · TRAMPA CONOCIDA: " + (tr.Kind == TrapKind.Exhaustion ? "agotamiento" : TrapName(tr.Kind));
        }

        /// <summary>HUD line for an event (display names), or null when the event has none. `humanId` = the seated human's fighter id: its own events read in second person.</summary>
        public const string BetrayalMark = "◆";
        public const string PactPerRoundField = "Pacto (por ronda)";
        public const string AllianceCostField = "Alianza contra el líder";
        public const string AllianceFailField = "Incumplir la alianza";
        public const string DiplomacyPoints = "diplomacia";
        public const string BetrayalTooltip = "Ha traicionado un pacto o una alianza";

        public static string DiplomacyStats(int proposed, int accepted, int betrayals) =>
            $"Propuestas {proposed} · Aceptadas {accepted} · ◆ {betrayals}";

        public static string Diplomacy(PlaybackState state, int seat, IReadOnlyList<string> names, bool compact)
        {
            var parts = new List<string>();
            foreach (var pair in state.Wrath[seat])
                parts.Add(compact ? $"Ira → {names[pair.Key]} ({pair.Value})"
                    : $"Ira contra {names[pair.Key]} · {pair.Value} {(pair.Value == 1 ? "turno" : "turnos")}");
            foreach (var pact in state.Agreements)
            {
                if (!pact.Includes(seat)) continue;
                string partner = names[pact.PartnerOf(seat)];
                string until = compact ? $"hasta R{pact.UntilRound}" : $"hasta el final de la ronda {pact.UntilRound}";
                parts.Add(pact.LeaderId is int leader
                    ? (compact ? $"{partner} vs {names[leader]} · {until}" : $"Alianza con {partner} contra {names[leader]} · {until}")
                    : $"Pacto con {partner} · {until}");
            }
            foreach (var pact in state.Proposals)
            {
                if (!pact.Includes(seat)) continue;
                bool sent = pact.ProposerId == seat;
                string partner = names[pact.PartnerOf(seat)];
                string terms = pact.LeaderId is int leader ? $"alianza contra {names[leader]}" : $"pacto de {Rounds(pact.Rounds)}";
                parts.Add(compact ? $"Pend. {(sent ? "→" : "←")} {partner}"
                    : $"Pendiente {(sent ? "a" : "de")} {partner}: {terms}");
            }
            return string.Join(compact ? " | " : "\n", parts);
        }

        private static string Rounds(int rounds) => rounds + (rounds == 1 ? " ronda" : " rondas");

        private static string PactNotice(GameEvent e, Pact pact, IReadOnlyList<string> names)
        {
            string from = names[pact.ProposerId], to = names[pact.RecipientId];
            string leader = pact.LeaderId is int id ? names[id] : null;
            switch (e.Kind)
            {
                case GameEventKind.PactProposed:
                    string cost = e.Amount.GetValueOrDefault().ToString("+0;−0;0");
                    return $"{from} propone a {to} " + (leader == null
                        ? $"un pacto de no agresión de {Rounds(pact.Rounds)}" : $"aliarse contra {leader}") + $" ({cost})";
                case GameEventKind.PactAccepted:
                    return $"{to} acepta: " + (leader == null ? $"pacto con {from}" : $"alianza con {from} contra {leader}")
                        + $" hasta el final de la ronda {pact.UntilRound}";
                case GameEventKind.PactRejected: return $"{to} rechaza la propuesta de {from}";
                case GameEventKind.PactLapsed: return $"La propuesta de {from} a {to} caduca";
                case GameEventKind.PactEnded: return leader == null ? $"Termina el pacto entre {from} y {to}"
                    : $"Termina la alianza entre {from} y {to} contra {leader}";
                case GameEventKind.AllianceSettled:
                    int first = e.Amount.GetValueOrDefault(), second = Pact.SettlementRecipientDelta(e);
                    if (pact.ProposerHitLeader && pact.RecipientHitLeader)
                        return $"Alianza cumplida: {from} y {to} atacaron a {leader}";
                    if (!pact.ProposerHitLeader && !pact.RecipientHitLeader)
                        return $"Ni {from} ni {to} cumplen la alianza: " + (first == second
                            ? $"pierden {-first} puntos cada uno" : $"{from} pierde {-first} puntos y {to} pierde {-second}");
                    return pact.ProposerHitLeader ? $"{to} no cumple la alianza: da {-second} puntos a {from}"
                        : $"{from} no cumple la alianza: da {-first} puntos a {to}";
                default: return null;
            }
        }

        public static string Notice(GameEvent e, IReadOnlyList<string> names, RulesConfig c, int humanId = -1)
        {
            if (Pact.FromEvent(e) is Pact pact) return PactNotice(e, pact, names);
            if (e.Kind == GameEventKind.Betrayal)
            {
                string victim = names[e.TargetId.Value];
                int turns = e.Amount.GetValueOrDefault();
                return $"{BetrayalMark} {names[e.ActorId]} traiciona a {victim}" + (turns > 0
                    ? $": {victim} entra en ira {turns} {(turns == 1 ? "turno" : "turnos")}" : "");
            }
            if (e.Kind == GameEventKind.WrathEnded) return $"{names[e.ActorId]} sale de la ira";
            bool me(int? id) => humanId >= 0 && id == humanId; // the seated human reads their own notices in second person
            string N(int? id) => id is int i && i >= 0 && i < names.Count ? names[i] : "?";
            switch (e.Kind)
            {
                case GameEventKind.PrizeTaken:
                {
                    string who = me(e.ActorId) ? "Recoges" : N(e.ActorId) + " recoge";
                    return who + (e.Detail == "Crystal" ? " un cristal" + AwardNotice(e.Amount)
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
                    string what = Enum.TryParse(e.Detail, out ChestContent oc) ? ChestName(oc) + (oc == ChestContent.Treasure ? AwardNotice(e.Amount) : "") : "";
                    return (me(e.ActorId) ? "Abres el cofre: " : N(e.ActorId) + " abre el cofre: ") + what;
                }
                default: return null;
            }
        }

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
