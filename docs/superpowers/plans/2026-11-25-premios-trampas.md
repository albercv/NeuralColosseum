# Sobrevivir y puntuar (premios, trampas, puntos ajustables) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** survival + points scoring with configurable values (menu modal, saved in SQLite), random visible prizes, hidden traps with hints and a Detect action, and a prompt that no longer pushes every model at the nearest rival.

**Architecture:** all rules live in the pure core (state, map placement, apply, engine round end) and are .NET-tested; the prompt builders read only what each fighter knows; storage gains a `settings` table and per-match points; Unity reads settings into `RulesConfig` per match and draws prizes/traps in a separate view component.

**Tech Stack:** C# 9 core/storage packages (.NET 10 xUnit, sqlite-net), Unity 6000.3.29f1 UI Toolkit in code.

**Spec:** `docs/superpowers/specs/2026-11-25-premios-trampas-design.md` (incl. §9 rulings); main spec `2026-11-24-arena-decision-design.md` for the rest.

## Global Constraints
- Packages: C# 9 (no records, primary ctors or init), `#nullable enable`, netstandard2.1, no UnityEngine. Determinism: everything random comes from the match `SeededRng`; one EventHash pinned in both CrossRuntimeTests (.NET and Unity).
- `MatchRunner.RulesVersion` = `m2-2026-11-25`.
- `RulesConfig` point fields and defaults: `RoundAlivePoints = 10`, `CrystalPoints = 50`, `PointsPerDamage = 1`, `KillPoints = 50`, `LastStandingPoints = 50`. Other new fields: `DetectCost = 3`, `DetectRange = 2`, `HintRange = 3`, `SpikesDamage = 15`, `PoisonDamage = 5`, `PoisonRounds = 3`, `ExhaustedAp = 5`, `ExhaustedTurns = 2`, `EnergyBonusAp = 3`, `MaxPotions = 2`, `PrizeEveryRounds = 3`.
- Counts: prizes at start = players + 2, one more at the start of rounds 3, 6, 9, 12 while fewer than players + 2 are on the map; types by rng: crystal 1/2, potion 1/4, energy 1/4. Traps = size*size/25, kinds spikes/poison/exhaustion in equal thirds (round-robin from a shuffled start), never on a spawn or at Chebyshev ≤ 1 of one, never on a wall or prize; one hint per trap on a free orthogonal neighbour (texts: spikes «cracked floor», poison «smell of sulphur», exhaustion «heavy air» in the model text; Spanish in the UI «suelo agrietado», «olor a azufre», «aire pesado»).
- Model text (English, verbatim):
  - GOAL: `GOAL: have the most points when the match ends (after round {MaxRounds}, or when only one fighter is left). Points: +{RoundAlivePoints} for every round you end alive, +{CrystalPoints} per crystal you pick up, +{PointsPerDamage} per hp of damage you deal, +{KillPoints} per rival you eliminate, +{LastStandingPoints} for being the last one standing. Hidden traps hurt you; staying alive matters.`
  - Replaces the «Every AP you leave unused…» sentence: `Unused AP are lost at the end of your turn.`
  - First-question instruction: `Pick the action that earns you the most points over the whole match.`
  - Move hint gains the nearest prize by steps: `- closer to crystal at e5: 4 -> 3 steps` (same closer/away/same forms as the rival hint, both hints joined by `; `); destination is a known trap → append ` - KNOWN TRAP: spikes`; Shove: `lands on c4 - KNOWN TRAP: spikes` when the landing cell is a trap the actor knows.
- A fighter "knows" a trap if it saw it trigger (all fighters see triggered traps) or detected it. Ficha and option texts use only known traps and hints at ≤ HintRange steps; never an unknown trap.
- Shove onto a trap credits the shover with the damage, poison ticks and kill (like `BurnSourceId`); only the landing cell triggers.
- Points config text stored per match: `roundAlive=10;crystal=50;damage=1;kill=50;lastStanding=50` (actual values). Settings keys: `points.roundAlive`, `points.crystal`, `points.damage`, `points.kill`, `points.lastStanding`; integers 0–1000.
- UI text in Spanish. Modal labels: «Ronda viva», «Cristal», «Daño (por punto de vida)», «Eliminar a un rival», «Último en pie»; buttons «Restablecer», «Cancelar», «Guardar»; menu button «Puntos…». Pad button «Detectar», key V.
- .NET: `export DOTNET_ROOT=$HOME/.dotnet PATH=$HOME/.dotnet:$PATH`. Unity: `/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity`, EditMode `-runTests -testPlatform EditMode` (no -quit), player via `-executeMethod ArenaDecisionEditor.ArenaEditorTools.BuildPlayer`; one Unity per project folder.

## Review Focus
1. A fighter shoved onto a known or unknown trap by a rival → the trap triggers once, the shover gets damage/poison/kill credit, and an elimination by poison tick later still credits the shover.
2. A prize and a trap can never share a cell; a prize spawn when no free reachable cell is left → no spawn, no exception.
3. Poison + heal: healing removes poison; poison and burn ticking on the same fighter in the same round both apply, in a fixed order.
4. Settings DB missing, corrupt value or out-of-range value → defaults are used for that key and the modal shows them; the match still starts.
5. With a human seated, the board never draws a trap the human does not know (and the HUD notice of another fighter's detection doesn't reveal positions).

---

### Task A: Core rules — prizes, traps, effects, scoring
**Files:** Modify `packages/com.arenadecision.core/Runtime/Rules/{RulesConfig,Fighter,MatchState,GameEvent,ActionKind,Rules,RulesApply,MatchEngine,GameAction}.cs`, `Grid/MapGenerator.cs` (or a new `Grid/PickupPlacer.cs`), `Running/MatchRunner.cs` (RulesVersion only); tests in `dotnet/Tests/Core/` (new `PrizeTrapTests.cs`, extend `ApplyTests`, `MatchEngineTests`, `MapGeneratorTests`, `LegalActionsTests`), both CrossRuntimeTests.
**Interfaces (Produces):**
- `public enum PrizeKind { Crystal, Potion, Energy }`, `public enum TrapKind { Spikes, Poison, Exhaustion }`; `public sealed class Prize { Coord Pos; PrizeKind Kind; }`, `public sealed class Trap { int Id; Coord Pos; TrapKind Kind; Coord HintPos; bool Triggered; }`.
- `MatchState.Prizes` (`List<Prize>`), `MatchState.Traps` (`List<Trap>`), `Fighter.KnownTraps` (`HashSet<int>` of trap ids), `Fighter.PoisonRoundsLeft`, `Fighter.PoisonSourceId`, `Fighter.ExhaustedTurnsLeft`, `Fighter.BonusApNextTurn`.
- `bool Fighter.Knows(Trap t)` → `t.Triggered || KnownTraps.Contains(t.Id)`.
- `ActionKind.Detect` (legal when Ap ≥ DetectCost; reveals traps at Manhattan ≤ DetectRange into `KnownTraps`).
- New `GameEventKind`s (append at the end, keep existing order): `PrizeSpawned, PrizeTaken, TrapTriggered, TrapsDetected, PoisonTick, RoundAlive`. `TrapsDetected.Amount` = number found (positions are NOT in the event's public text).
- Rules: entering a prize cell takes it (crystal → `CrystalPoints`, potion → +1 up to `MaxPotions`, energy → `BonusApNextTurn += EnergyBonusAp`); entering a trap cell (move or shove landing) triggers it (spikes damage; poison sets `PoisonRoundsLeft = PoisonRounds`; exhaustion sets `ExhaustedTurnsLeft = ExhaustedTurns`), marks it `Triggered`; a trap stays active. Turn start: Ap = (exhausted ? ExhaustedAp : ActionPoints) + BonusApNextTurn, then bonus = 0, exhausted turns −1. Round end: poison ticks (after burn ticks), then `RoundAlive` points to each alive fighter, then the end check. Prize spawn at the start of rounds that are multiples of `PrizeEveryRounds`.
- `RulesConfig` fields per Global Constraints; `string RulesConfig.PointsText()` → the per-match points text.
- [ ] Failing tests for every rule above incl. Review Focus 1–3 and non-default point values (e.g. RoundAlivePoints 7, KillPoints 0); placement tests (counts, no overlaps, never on/next to spawns, hints on free neighbours, connectivity unchanged) for 2–8 players × 200 seeds.
- [ ] Implement; `dotnet test` all green except the hash; re-pin the hash in both CrossRuntimeTests; Unity EditMode green.
- [ ] Commit `feat(core): survival points, prizes, hidden traps, detect action (rules m2)`.

### Task B: Prompt — goal, ficha lines, hints (core) — after A
**Files:** `Prompt/FichaBuilder.cs`, `Prompt/QuestionBuilder.cs`, `Rules/GameAction.cs` (Describe), tests `FichaTests`, `QuestionBuilderTests`, `LegalActionsTests`.
**Interfaces:** Consumes Task A types. Ficha gains, after STATUS: `PRIZES: crystal e5 (4 steps), potion b2 (7 steps)` (nearest 5 by steps, or `PRIZES: none`), `KNOWN TRAPS: spikes c4 (2 steps)` (nearest 5 known, or omitted when none), `HINTS: cracked floor at d3` (hints at ≤ HintRange steps, or omitted), STATUS adds `poisoned (2 rounds)`, `exhausted (1 turn)`, `+3 AP next turn`. Describe per Global Constraints; `Detect traps (3 AP, reveals traps within 2 cells)`.
- [ ] Failing tests: exact GOAL and «Unused AP…» sentences with non-default values; instruction text (single and two-step); a fighter that doesn't know a trap never sees it in the ficha or in an option; known trap warnings on Move and Shove; prize hint closer/away; ficha still ≤ MaxChars with 8 players on 20×20, all prizes and 16 known traps.
- [ ] Implement, tests green, commit `feat(core): survival goal, prize and trap lines in the ficha, prize hints`.

### Task C: Storage and CLI — settings, per-match points, report — parallel with B
**Files:** `packages/com.arenadecision.storage/Runtime/{Rows,SqliteMatchStore}.cs`, `packages/com.arenadecision.core/Runtime/Running/{IMatchStore,InMemoryMatchStore,MatchRunner}.cs` (BeginMatch call only), `dotnet/Cli/Report.cs`, tests `dotnet/Tests/Storage/SqliteMatchStoreTests.cs`, `dotnet/Tests/Cli/ReportTests.cs`.
**Interfaces (Produces):** `IMatchStore.BeginMatch(long batchId, ulong seed, string rulesVersion, IReadOnlyList<string> seatNames, string pointsText)`; `matches.points_config` column; `public sealed class SqliteSettings : IDisposable { SqliteSettings(string dbPath); string? Get(string key); void Set(string key, string value); }` (table `settings`, key primary); `public static class PointsSettings { static RulesConfig Load(SqliteSettings s); static void Save(SqliteSettings s, RulesConfig c); }` in the storage package (invalid/missing/out-of-range → default for that key). Report: a batch whose matches have more than one `points_config` prints `aviso: el lote mezcla puntos distintos`; PASA/NO PASA only when every match's rules_version starts with `m1`, else `sin veredicto: el umbral es del hito 1`.
- [ ] Failing tests: settings round-trip across reopen; bad values → defaults (Review Focus 4); points_config stored; report mixed warning and no-verdict line.
- [ ] Implement, tests green, commit `feat(storage): settings table, per-match points, report notes for rules m2`.

### Task D1: Unity — points modal and per-match RulesConfig — parallel with B (needs C's interfaces; merge after C)
**Files:** `unity/ArenaDecision/Assets/Arena/Live/{MenuView,ArenaBootstrap}.cs`, `Hud.uss`; create `Live/PointsModal.cs`; tests `Assets/Arena/Tests/Editor/PointsModalTests.cs`.
**Interfaces:** Consumes `SqliteSettings`, `PointsSettings` (Task C) — if C is not merged yet, code against the signatures above. Each match uses `PointsSettings.Load` → `RulesConfig` passed to `MatchRunner` (replacing `RulesConfig.Default`), and the HUD/ficha read that config.
- [ ] Failing tests: validation 0–1000 (red field, Guardar disabled), Restablecer → defaults, Guardar persists to a temp DB and a new modal instance loads it, Cancelar discards.
- [ ] Implement; EditMode green; commit `feat(unity): points modal saved in SQLite`.

### Task D2: Unity — prizes, traps, Detect on the pad, notices — after A and B
**Files:** create `Live/PickupView.cs` (prizes, traps, hints; placeholder shapes; NOT in ArenaView's fighter code); modify `Live/{EventPlayer,HudView,SpanishText,ActionPad}.cs`, `Hud.uss`; tests `SpanishTextTests`, `ActionPadTests`, new `PickupViewTests` (visibility logic as a pure function).
**Interfaces:** Consumes Task A events/types. Init item carries prizes, traps (kind, pos, hint) and, if a human is seated, the human's fighter id. Visibility per spec §9.2: human seated → only traps the human knows and hints at ≤ HintRange of the human; no human → all traps faint, detected ones with a small mark in the detector's seat colour, triggered red. `PadSlot.Detect` (key V). HUD notices (Spanish, display names): «Flash recoge un cristal (+50)», «Tevo pisa pinchos (−15)», «Tevito detecta 2 trampas», «+10 por seguir vivo» at round end (one line for all); card shows effects («Veneno 2 rondas», «Agotado», «+3 PA»).
- [ ] Failing tests: visibility function for both modes (Review Focus 5); Detect slot enabled/disabled and key V; Spanish texts for the new events and options.
- [ ] Implement; EditMode green; player build OK; 8-bot batchmode run exits 0; commit `feat(unity): prizes, traps and Detect on screen`.

### Task E (controller): model-only measurement
- [ ] CLI: 6 matches, 3 models (`pplx-decider-flash:4b-nvfp4`, `tev1:4b-nvfp4`, `tev1:0.8b`), seeds rotating; metrics: prizes per model per match, share of moves «closer to» the nearest rival, traps triggered, wins with 0 kills. Pass per spec §9.4; else up to 2 wording iterations (Task B strings) and re-measure; record numbers in `docs/notes/2026-11-24-modelos.md`.
