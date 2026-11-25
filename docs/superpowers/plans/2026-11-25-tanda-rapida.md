# Tanda rápida (mapa, salidas, apodos, panel fijo, cámara de jugador) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** bigger maps with random spawns, nicknames on screen, Spanish relative directions, a fixed-layout action pad for the human and a north-up player camera during the human's turn.

**Architecture:** map rules live in the pure core (`MapGenerator`, .NET-tested, re-pinned EventHash); nicknames and the pad are display-only Unity Live code with pure, EditMode-tested helpers (`Nicknames`, `ActionPad`); the model prompt, the database and the `arena` CLI keep today's names and shuffled options.

**Tech Stack:** C# 9 core packages (.NET 10 xUnit), Unity 6000.3.29f1 UI Toolkit built in code, legacy `Input` for keys.

**Spec:** `docs/superpowers/specs/2026-11-25-tanda-rapida-design.md` (and `2026-11-24-arena-decision-design.md` for everything else).

## Global Constraints
- UI text in Spanish; model-facing text (ficha, options) stays English and unchanged.
- Packages: C# 9 (no records, primary ctors or init), `#nullable enable`, netstandard2.1, no UnityEngine.
- Determinism: same seed → same event log in .NET and Unity; one EventHash value pinned in both `CrossRuntimeTests`.
- Map: side `16 + max(0, players − 4)`; walls `size*size/8`; spawns random over the whole map, Manhattan ≥ 6 between any two, no walls at Chebyshev ≤ 1 of a spawn; floor connected.
- Display only: nicknames never reach `MatchState`, the ficha, SQLite or the CLI; canonical names (`TEV1-4B`, `RANDOM`, `SIMPLE`, `TÚ`) stay as today.
- Nickname table (by model family, i.e. the tag before `:`, plus size where stated): `pplx-decider-flash`→`Flash`, `pplx-decider`→`Pplex`, `tev1:4b…`→`Tevo`, `tev1:0.8b…`→`Tevito`, `nimble-v3`→`Nimble`; unknown → first `-`/`:`/`.`-separated word of the tag, first letter upper-case; `random`→`Azar`, `simple`→`Cazador`, `human`→`TÚ`; repeated nickname → `Flash`, `Flash 2`, `Flash 3` in seat order.
- Menu seat-type labels: «Tú (humano)», «Modelo IA», «Bot aleatorio», «Bot cazador» (roster entry stays `simple`).
- Spanish directions everywhere in the UI: North→«arriba», South→«abajo», West→«izquierda», East→«derecha» (e.g. «Mover arriba (a c4) · te acercas a Flash: 10 → 9 pasos»).
- Human panel keys: arrows = move; G golpe, P golpe pesado, E empujón, F flecha, B bola de fuego, D defenderse, C curarse, T terminar turno; 1–7 = target. Key-down only. HumanBrain completes from the main thread only.
- Unity binary `/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity`; EditMode `-runTests -testPlatform EditMode`; player `-executeMethod ArenaDecisionEditor.ArenaEditorTools.BuildPlayer`. Don't build the player while an ArenaDecision app is running. .NET needs `export DOTNET_ROOT=$HOME/.dotnet PATH=$HOME/.dotnet:$PATH`.

## Review Focus
1. A two-step question reaches the human (kind first, then target or direction) → the pad still works: pressing ↑ answers the kind step and then the matching move automatically; pressing Flecha answers the kind step and then shows the targets.
2. A disabled button, or the key of an action that is not legal now, does nothing (no submit, no exception), and a second press after a valid one does nothing.
3. The human is eliminated, or presses «Abandonar», during their turn → the camera returns to the diamond view and the pad is cleared.
4. 8 players on 20×20 and 2 players on 16×16 → the generator never throws over 500 seeds.
5. Two seats with the same model → «Flash» and «Flash 2» everywhere on screen, and the card shows the exact tag of each.

---

### Task 1: Bigger maps and random spawns (core)

**Files:**
- Modify: `packages/com.arenadecision.core/Runtime/Grid/MapGenerator.cs`
- Test: `dotnet/Tests/Core/MapGeneratorTests.cs`, `dotnet/Tests/Core/CrossRuntimeTests.cs`, `unity/ArenaDecision/Assets/Arena/Tests/Editor/CrossRuntimeTests.cs`
- Docs: `docs/superpowers/specs/2026-11-24-arena-decision-design.md` (§5.1 growth rule, §5.3 level-1 row: 16×16 up to 20×20; spawns random), `docs/notes/2026-11-24-modelos.md` (one line: maps from this change on are not comparable with the gate table either)

**Interfaces:**
- Produces: `MapGenerator.Generate(int level, int players, SeededRng rng)` unchanged signature; `ArenaMap.Spawns` now random cells.

- [ ] **Step 1: Failing tests** in `MapGeneratorTests`: `Size_GrowsWithPlayers` cases `(2,16) (4,16) (5,17) (8,20)`; `Spawns_AreRandom_Spaced_AndClear` — for players 2..8 × seeds 0..499: every pair Manhattan ≥ 6, no wall at Chebyshev ≤ 1 of a spawn, floor connected, wall count `size*size/8`; `Spawns_NotAlwaysOnEdge` — over 50 seeds with 4 players at least one spawn has `1 ≤ x ≤ size−2` and `1 ≤ y ≤ size−2`; `SameSeed_SameMap` kept.
- [ ] **Step 2: Run** `dotnet test dotnet/ArenaDecision.sln --filter MapGenerator` → the new cases fail.
- [ ] **Step 3: Implement** in `MapGenerator.Generate`: size and wall rule above; spawns = draw a random cell from the whole grid, accept it if Manhattan ≥ 6 to every accepted spawn, until `players` are accepted (restart the draw after 200 rejections in a row; throw `InvalidOperationException("Could not place spawns")` after 1000 restarts); wall candidates and the connectivity loop as today.
- [ ] **Step 4: Run** the map tests → PASS; then the full suite: only the CrossRuntime hash test fails. Put the new hash (from the failure message) in BOTH CrossRuntimeTests files; full .NET suite PASS; Unity EditMode PASS.
- [ ] **Step 5: Commit** `feat(core): 16-20 cell maps with random spaced spawns`.

### Task 2: Nicknames, «Bot cazador» and Spanish relative directions (Unity Live)

**Files:**
- Create: `unity/ArenaDecision/Assets/Arena/Live/Nicknames.cs`
- Modify: `Live/ArenaBootstrap.cs` (pass nicknames and model labels for the seats of the match), `Live/EventPlayer.cs` / `Live/HudView.cs` / `Live/ArenaView.cs` (show nicknames on scoreboard, nameplates, card, overlays, end text, failure text, probability-bar texts that name rivals), `Live/MenuView.cs` (labels, «Bot cazador» hint unchanged text), `Live/SpanishText.cs` (directions; texts that name fighters take the display names), card shows the model label under the nickname.
- Test: create `Assets/Arena/Tests/Editor/NicknamesTests.cs`; extend `SpanishTextTests.cs`, `MatchConfigTests.cs` if labels are asserted there.

**Interfaces:**
- Produces: `public static class Nicknames { public static string[] For(IReadOnlyList<string> rosterEntries); public static string ModelLabel(string rosterEntry); }` — `ModelLabel`: `ollama:<tag>` → `<tag>`, `random` → «Bot aleatorio», `simple` → «Bot cazador», `human` → «Humano».
- Produces for Task 3: `SpanishText.Dir(Direction)` returns «arriba/abajo/izquierda/derecha»; the HUD and EventPlayer hold `string[] DisplayNames` per seat (index = fighter id).

- [ ] **Step 1: Failing tests** `NicknamesTests`: table cases (`ollama:pplx-decider-flash:4b-nvfp4`→`Flash`, `ollama:pplx-decider:27b-nvfp4`→`Pplex`, `ollama:tev1:4b-nvfp4`→`Tevo`, `ollama:tev1:0.8b`→`Tevito`, `ollama:nimble-v3:9b-nvfp4`→`Nimble`, `ollama:qwen3.5:4b-q4_K_M`→`Qwen3`), bots and human, duplicates `["ollama:pplx-decider-flash:4b-nvfp4","ollama:pplx-decider-flash:4b-nvfp4","random","random"]` → `["Flash","Flash 2","Azar","Azar 2"]`, `ModelLabel` cases. `SpanishTextTests`: «Mover arriba (a c4)…» for North and the three others.
- [ ] **Step 2: Run** EditMode tests → the new ones fail.
- [ ] **Step 3: Implement** `Nicknames` (pure, no UnityEngine needed) and wire display names through bootstrap → EventPlayer → HUD/ArenaView; the `MatchFeed` keeps canonical names for nothing but SpanishText lookups, which now receive the display names.
- [ ] **Step 4: Run** EditMode tests PASS; player build OK; batchmode 8-bot run exits 0.
- [ ] **Step 5: Commit** `feat(unity): nicknames on screen, Bot cazador, arriba/abajo/izquierda/derecha`.

### Task 3: Fixed action pad and player camera (Unity Live)

**Files:**
- Create: `unity/ArenaDecision/Assets/Arena/Live/ActionPad.cs`
- Modify: `Live/HudView.cs` + `Live/Hud.uss` (pad replaces the letter list for the human), `Live/EventPlayer.cs` (keys, pending direction for two-step, camera switching), `Live/ArenaView.cs` (player view), `Live/ArenaBootstrap.cs` (tell EventPlayer the human's fighter id)
- Test: create `Assets/Arena/Tests/Editor/ActionPadTests.cs`; extend `HumanMatchTests.cs` with a two-step case through the pad.

**Interfaces:**
- Consumes: `SpanishText.Dir`, display names (Task 2), `DecisionQuestion`/`DecisionOption` (`Letter`, `Action`, `Kind`), `HumanBrain.Submit(char, HumanRequest)`.
- Produces: `public enum PadSlot { Up, Down, Left, Right, Strike, HeavyStrike, Shove, Arrow, Fireball, Defend, Heal, EndTurn }`; `public sealed class ActionPad { public static ActionPad From(DecisionQuestion q); public bool IsEnabled(PadSlot s); public char? Direct(PadSlot s); public IReadOnlyList<PadTarget> Targets(PadSlot s); }`; `public sealed class PadTarget { public char Letter; public int TargetId; }`. `Direct` = the letter to submit when the slot maps to exactly one option (a move, Defend, Heal, EndTurn, a single-target attack, or a kind-level option of a two-step first question); `Targets` = the options when there are several. Up/Down/Left/Right = North/South/West/East moves. `ArenaView.SetPlayerView(int fighterId)` and `ArenaView.SetOverview()`, both animated over 0.6 s.

- [ ] **Step 1: Failing tests** `ActionPadTests` (build questions with `QuestionBuilder` on `MatchState.ForTest` states, as `HumanMatchTests` does): moves map to the right slots whatever the shuffled letters; an illegal move's slot is disabled; Arrow with two targets → `Direct` null and `Targets` has both letters with their ids; Strike with one target → `Direct` is its letter; two-step first question (12-fighter crowded state from the core tests) → `IsEnabled(Up)` true and `Direct(Up)` is the Move kind-level letter; EndTurn always enabled.
- [ ] **Step 2: Run** EditMode → fail.
- [ ] **Step 3: Implement** `ActionPad`; HUD pad: «Tu turno» title, a cross ↑ ↓ ← → (each button shows its destination cell and the Spanish distance hint when it has one), a fixed row Golpe · Golpe pesado · Empujón · Flecha · Bola de fuego · Defenderse · Curarse · Terminar turno with the key letter shown on each, disabled when `!IsEnabled`; a target row (nickname + key number 1–7) appears under the row when a slot with several targets is pressed. EventPlayer: keys per Global Constraints; when a direction slot answered a kind-level option, remember it and, when the next request's options are all moves, submit the one in that direction without showing the pad; when an attack slot answered a kind-level option, show the target row directly. Camera: on `TurnStarting` of the human's fighter → `SetPlayerView` (north up, pitch ≈ 50°, centred on the fighter and following its moves, at least 7 cells visible around it, kept left of the pad); on `TurnStarting` of any other fighter, `Result`, `Failed`, elimination of the human or `EndMatch` → `SetOverview()`.
- [ ] **Step 4: Run** EditMode PASS (incl. the two-step `HumanMatchTests` case through the pad); player build OK.
- [ ] **Step 5: Commit** `feat(unity): fixed action pad and player camera for the human turn`.
