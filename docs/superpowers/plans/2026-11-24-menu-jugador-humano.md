# Menú de partida y jugador humano — Plan

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:subagent-driven-development. Steps use checkbox (`- [ ]`) syntax.

**Goal:** a launch menu (players 2–8, seat types incl. one human, model picker from Ollama, seed) and a playable human seat with option buttons/keyboard in the Unity viewer.

**Architecture:** model discovery lives in the Ollama package (.NET-tested); the human seat is an `IBrain` in the Unity Live assembly that completes a `TaskCompletionSource` from the HUD (main thread) while MatchRunner waits on its background task; the menu builds the same roster strings the CLI understands (+ `human`) and reuses the existing start path.

**Tech Stack:** Unity 6000.3.29f1 UI Toolkit (built in code), C# 9 in packages, .NET 10 tests.

**Spec:** `docs/superpowers/specs/2026-11-24-menu-jugador-humano-design.md` (and the main spec for everything else).

## Global Constraints
- All UI text in Spanish. Packages: C# 9, `#nullable enable`, no UnityEngine (ruling R1/R7 of milestone 1).
- `-arenaRoster` present → no menu, behaviour unchanged (screenshots/automation keep working).
- Human seat: roster entry `human`, display name `TÚ`, at most one per match.
- Turn limit: 1800 s if a human is seated, otherwise 300 s.
- Never block Unity's main thread on the match; HumanBrain completes from the main thread only.
- Unity: `/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity`; EditMode tests with `-runTests -testPlatform EditMode`; player via `-executeMethod ArenaDecisionEditor.ArenaEditorTools.BuildPlayer`.

## Review Focus
1. Human closes the app or presses «Abandonar» while it is his turn → the pending choice is cancelled, the match stops, no exception dialog, back to menu.
2. Ollama is down when the menu opens → menu still works with bots/human; model option shows the warning.
3. A two-step question reaches the human → both steps are shown and answered.
4. «Revancha» twice in a row → no leftover capsules/HUD state from the previous match.
5. Pressing a letter key that is not an option, or clicking twice → ignored, one choice only.

---

### Task 1: List decision models from Ollama
**Files:** Modify `packages/com.arenadecision.ollama/Runtime/OllamaClient.cs`; Test `dotnet/Tests/Ollama/OllamaClientTests.cs`, `OllamaLiveTests.cs`.
**Interfaces:** Produces `Task<IReadOnlyList<string>> OllamaClient.ListDecisionModelsAsync(CancellationToken ct)` — `GET {base}/api/tags` (`models[].name`), then `POST {base}/api/show {"model":name}` per model; keep those whose `capabilities` array contains `"decision"`; result sorted ordinal. Any HTTP/JSON failure → `DecisionFailedException` (whole call). Verify the real `/api/show` JSON field name with one `curl` first.
- [ ] Tests (fake handler): two models, one with `decision` → only it returned; tags error → DecisionFailedException; live test (LiveFact) lists ≥ 1 model including `tev1:4b-nvfp4`.
- [ ] Implement, run Ollama tests + full suite, commit `feat(ollama): list installed decision models`.

### Task 2: Human seat
**Files:** Create `unity/ArenaDecision/Assets/Arena/Live/HumanBrain.cs`; modify `ArenaBootstrap.cs` (`LiveRoster` accepts `human`, display `TÚ`, max one), `EventPlayer.cs` (new item kind for a pending human choice), `HudView.cs` (choice panel); tests `Assets/Arena/Tests/Editor/HumanBrainTests.cs`, extend `LiveRosterTests.cs`.
**Interfaces:**
- `public sealed class HumanBrain : IBrain` — `Name => "TÚ"`; `PrepareAsync` → zero; `ChooseAsync(r, ct)` creates a `TaskCompletionSource<BrainChoice>` (RunContinuationsAsynchronously), calls the injected `Action<HumanRequest> onRequest`, registers `ct` → `TrySetCanceled`; `public bool Submit(char letter)` → true only if a request is pending and the letter is one of its options (then `BrainChoice(letter, {letter:1.0}, 1.0)`), false otherwise; second call after success → false.
- `public sealed class HumanRequest { int FighterId; DecisionQuestion Question; }`.
- EventPlayer enqueues the request as an item so it is shown only after earlier events have played; HUD shows the panel («Tu turno — elige una acción», one button per option `A · <texto en español>`, keys A–Z), hides it after a valid submit.
- Turn limit 1800 s when the roster contains `human` (ArenaBootstrap).
- [ ] EditMode tests: Submit completes ChooseAsync with the letter; invalid letter → false and still pending; cancel → task canceled; double submit → second false; roster `human,random` → names `TÚ`, `RANDOM`; two `human` → ArgumentException `solo puede haber un humano`.
- [ ] Implement, Unity EditMode tests green, player build OK, commit `feat(unity): human seat with option buttons and keyboard`.

### Task 3: Launch menu and match flow
**Files:** Create `Assets/Arena/Live/MenuView.cs`, `Assets/Arena/Live/MatchConfig.cs`; modify `ArenaBootstrap.cs` (menu when no `-arenaRoster`; start/abandon/rematch/menu), `HudView.cs` (Abandonar / Revancha / Menú buttons; scoreboard two compact rows when > 4 seats), `ArenaView.cs` (rebuild cleanly per match, camera fit up to 12×12), `ArenaEditorTools.cs` if the scene needs new wiring; tests `Assets/Arena/Tests/Editor/MatchConfigTests.cs`.
**Interfaces:**
- `public sealed class MatchConfig { List<SeatChoice> Seats; ulong Seed; }`, `public enum SeatKind { Human, Model, Random, Simple }`, `public sealed class SeatChoice { SeatKind Kind; string? Model; }`; `string ToRoster()` → e.g. `human,ollama:tev1:4b-nvfp4,simple`; `MatchConfig.Default(IReadOnlyList<string> models)` per spec defaults; `void SetKind(int seat, SeatKind k)` enforcing one human (other human → Simple); `void SetPlayers(int n)` clamped 2–8 (new seats default to Simple).
- Menu loads models with `ListDecisionModelsAsync` (Task 1) off the main thread; on failure shows «Ollama no responde: …» and disables «Modelo IA».
- Start: preflight `PreloadAsync` per distinct model (show «Comprobando modelos…»); error → message in the menu. Then the existing run path with the roster from the config.
- Abandon cancels the match token (Review Focus 1) and returns to the menu; Rematch = same seats, seed + 1.
- [ ] EditMode tests: Default with/without models; SetKind one-human rule; SetPlayers clamp and new seats; ToRoster strings.
- [ ] Implement, tests green, regenerate scene if needed, player build OK, commit `feat(unity): launch menu, rematch and up to 8 players`.

### Task 4 (controller): verification of the real app
- [ ] Open the built app (no args) and drive it: menu → «Tú» + `tev1:4b-nvfp4` + «Bot sencillo» → play ≥ 3 human turns (buttons and keyboard) → Abandonar → menu → 8 bots → end → Revancha → Menú. Screenshots to `docs/notes/menu/`. Fix anything broken via an implementer, then merge.
