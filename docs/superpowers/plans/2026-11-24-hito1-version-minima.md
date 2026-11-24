# Arena de Decisión — Hito 1: versión mínima jugable — Plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** construir el nivel 1 del juego (solo combate) con arte provisional y comprobar si los modelos de decisión locales juegan con sentido contra dos bots, antes de invertir en arte y en mecánicas.

**Architecture:** el núcleo de reglas, la ficha, los bots y el orquestador de partidas son C# puro (sin UnityEngine), deterministas con la semilla. Viven en paquetes UPM locales (`packages/`) que usa el proyecto Unity y que también compila una solución .NET (`dotnet/`), con la que se hacen las pruebas rápidas y un lanzador de partidas por línea de comandos. El lanzador sirve para la prueba de «sí o no» (gate), que no necesita Unity. Unity solo pone la vista: arena con cápsulas, reproducción de eventos y una pantalla mínima.

**Tech Stack:**
- Unity 6 LTS: UI Toolkit, Unity Test Framework y `com.unity.nuget.newtonsoft-json`.
- .NET SDK 10: xUnit, y Newtonsoft.Json 13.0.3.
- sqlite-net: un solo archivo, `SQLite.cs`, licencia MIT, copiado al repo.
- Ollama 0.40.16 local con `/v1/systemone`.

**Spec:** `docs/superpowers/specs/2026-11-24-arena-decision-design.md`. Este plan cubre solo el **primer hito (§9)**. Lo demás va en planes posteriores (ver «Fuera de este plan» al final).

## Global Constraints

- Los ensamblados del núcleo (`ArenaDecision.Core`, `ArenaDecision.Ollama`, `ArenaDecision.Storage`) no referencian UnityEngine: `noEngineReferences: true` en sus asmdef. Usan `netstandard2.1` y como mucho C# 9 (`<LangVersion>9.0</LangVersion>`), para que compilen igual en Unity 6.
- **Determinismo:** todo el azar sale de `SeededRng` (SplitMix64), nunca de `System.Random` ni de `Guid`. El barajado de opciones usa un flujo aparte (`Fork`) para que no altere el azar del juego.
- La ficha y las opciones que se mandan a los modelos van **en inglés**. Todo lo que ve el usuario en Unity va **en español**.
- Cada pregunta tiene como mucho **26 opciones**, con letras A–Z barajadas en cada petición. Si una lista pasa de 26, se pregunta en **dos peticiones seguidas**: primero el tipo de acción y luego el objetivo (spec §5.4).
- Se juega la opción que el modelo elige (la más probable). No se sortea.
- Valores fijos del juego, todos en `RulesConfig.Default`:

| Valor | Cantidad |
|---|---|
| Vida | 100 |
| PA por turno | 10 |
| Pociones al empezar | 1 |
| Mover | 1 PA |
| Golpe | 2 PA, 12 de daño |
| Golpe pesado | 4 PA, 22 de daño |
| Flecha | 3 PA, 9 de daño, distancia 2–5 |
| Bola de fuego | 5 PA, 14 de daño, distancia ≤3, área 3×3 |
| Quemadura | −5 al empezar cada uno de sus 2 turnos siguientes |
| Espera de la bola de fuego | lanzada en la ronda R, vuelve a estar disponible en R+3 |
| Empujón | 2 PA, 4 de daño, empuja 2 casillas |
| Defenderse | 3 PA; la mitad de daño, redondeando hacia abajo, salvo el golpe pesado |
| Curarse | 3 PA, +25 de vida con tope de 100; gasta una poción |
| Puntos | 1 por punto de vida quitado a otro; 100 por eliminar; 50 por ser el último en pie |
| Rondas por nivel | 15 como máximo |

  Distancias en Manhattan. La línea de visión se calcula con Bresenham y los muros la cortan.
- Jugadores por partida: de **2 a 8**. Lado de la arena del nivel 1: `8 + max(0, jugadores − 4)`. Número de muros: igual al lado.
- **Reloj:** la carga del modelo (precarga) no cuenta. Hay un límite de **60 s por turno, solo contra cuelgues**: si se agota, el turno acaba y se registra como «fallo».
- Ollama en `http://localhost:11434`. Decisión: `POST /v1/systemone`. Precarga: `POST /api/generate` con `{"model":…,"keep_alive":"30m"}`.
- Colores de los modelos, en este orden fijo: `#3987e5`, `#d95926`, `#199e70`, `#e8c547`; del quinto en adelante, gris `#8a94a3` más el emblema. El nombre del modelo siempre se ve. La barra de vida es blanca y pasa a roja `#e5484d` con ❗ por debajo del 30 %.
- Ficha: como mucho 4.800 caracteres (unos 1.200 tokens). Si se pasa, se recortan líneas de «LAST». LAST guarda como mucho 6 líneas.
- **Descargas** (modelos, .NET, Unity y `SQLite.cs`): siempre con la aprobación explícita del propietario en el chat, diciendo el nombre y el tamaño.

## Review Focus

1. **Ollama caído, error HTTP, JSON roto o una letra que no está entre las opciones** → ese turno acaba como «fallo» y la partida sigue. Pruebas en la Tarea 8 (cliente) y en la Tarea 9 (orquestador).
2. **Quedar el último en mitad de un turno ajeno** (p. ej. el rival muere por la quemadura al empezar su turno) → el nivel acaba al momento, sin más peticiones y con el bonus de 50. Prueba en la Tarea 5.
3. **Morir por tu propia bola de fuego o por la quemadura durante tu turno** → tu turno acaba, no se hacen más peticiones y nadie gana puntos por daño a uno mismo. Pruebas en las Tareas 4 y 9.
4. **Empujón contra un muro, el borde u otro luchador** → se para en la última casilla libre y nunca sale del mapa. Prueba en la Tarea 4.
5. **8 jugadores apiñados, con más de 26 acciones legales** → se pregunta en dos pasos y nunca aparece una letra después de la Z. Prueba en la Tarea 6.

---

## Estructura de archivos

```
arena-decision/
  .gitignore
  packages/
    com.arenadecision.core/          package.json · Runtime/ArenaDecision.Core.asmdef
      Runtime/Random/SeededRng.cs
      Runtime/Grid/Coord.cs · Direction.cs · ArenaMap.cs · MapGenerator.cs · LineOfSight.cs
      Runtime/Rules/RulesConfig.cs · Fighter.cs · MatchState.cs · GameAction.cs · ActionKind.cs
      Runtime/Rules/GameEvent.cs · Rules.cs (LegalActions/Apply) · MatchEngine.cs
      Runtime/Prompt/FichaBuilder.cs · DecisionQuestion.cs · QuestionBuilder.cs
      Runtime/Brains/IBrain.cs · DecisionRequest.cs · BrainChoice.cs · RandomBot.cs · SimpleBot.cs
      Runtime/Running/MatchRunner.cs · IMatchStore.cs · InMemoryMatchStore.cs · IMatchObserver.cs · MatchResult.cs
    com.arenadecision.ollama/        Runtime/ArenaDecision.Ollama.asmdef · OllamaClient.cs · OllamaBrain.cs · DecisionFailedException.cs
    com.arenadecision.storage/       Runtime/ArenaDecision.Storage.asmdef · SqliteMatchStore.cs · Rows.cs · ThirdParty/SQLite.cs
  dotnet/
    ArenaDecision.sln
    Core/Core.csproj · Ollama/Ollama.csproj · Storage/Storage.csproj   (compilan los .cs de packages/)
    Tests/Tests.csproj (net10.0, xUnit)
    Cli/Cli.csproj (net10.0): Program.cs · Roster.cs · Report.cs · Probe.cs
  unity/ArenaDecision/               proyecto Unity 6
    Packages/manifest.json           (file:../../../packages/…)
    Assets/Arena/Live/ArenaBootstrap.cs · ArenaView.cs · EventPlayer.cs · HudView.cs · Palette.cs
    Assets/Arena/Live/Hud.uxml · Hud.uss · Scenes/Live.unity
    Assets/Arena/Tests/Editor/ArenaDecision.EditorTests.asmdef · CrossRuntimeTests.cs · PaletteTests.cs
  docs/notes/                        resultados de las pruebas con modelos reales
```

Cada `.csproj` de `dotnet/Core|Ollama|Storage` usa `<EnableDefaultCompileItems>false</EnableDefaultCompileItems>` y `<Compile Include="../../packages/com.arenadecision.<x>/Runtime/**/*.cs" />`, con `TargetFramework netstandard2.1` y `LangVersion 9.0`. Así `bin/` y `obj/` quedan fuera de `packages/`, y Unity nunca importa archivos generados.

---

### Task 1: Repositorio, solución .NET y utilidades básicas

**Files:**
- Create: `.gitignore`, `packages/com.arenadecision.core/package.json`, `…/Runtime/ArenaDecision.Core.asmdef`, `…/Runtime/Random/SeededRng.cs`, `…/Runtime/Grid/Coord.cs`, `…/Runtime/Grid/Direction.cs`, `dotnet/ArenaDecision.sln`, `dotnet/Core/Core.csproj`, `dotnet/Tests/Tests.csproj`
- Test: `dotnet/Tests/Core/SeededRngTests.cs`, `dotnet/Tests/Core/CoordTests.cs`

**Interfaces:**
- Produces:
  - `sealed class SeededRng(ulong seed)` con `int NextInt(int maxExclusive)`, `double NextDouble()`, `SeededRng Fork(ulong salt)` y `void Shuffle<T>(IList<T> list)` (Fisher–Yates). `Fork` se deriva de la **semilla original** y de la sal, no del estado actual.
  - `readonly struct Coord(int X, int Y) : IEquatable<Coord>` con `string Name` (columna `'a'+X` y fila `Y+1`, p. ej. `(2,3)` → `"c4"`), `static Coord Parse(string)`, `int Manhattan(Coord)`, `int Chebyshev(Coord)` y `Coord Step(Direction d, int n = 1)`.
  - `enum Direction { North, East, South, West }`. North suma Y.

- [ ] **Step 1: Preparar el entorno (necesita al propietario).** Pedir aprobación para instalar el .NET SDK 10. El propietario ejecuta `brew install --cask dotnet-sdk` (le pedirá su contraseña). Después, `git init` y un `.gitignore` con `dotnet/**/bin/`, `dotnet/**/obj/`, `unity/**/Library/`, `unity/**/Temp/`, `unity/**/Logs/`, `unity/**/obj/`, `unity/**/UserSettings/`, `*.db` y `.superpowers/`.
  Run: `dotnet --version`
  Expected: `10.0.x`
- [ ] **Step 2: Write the failing tests**

```csharp
[Fact] public void SameSeed_SameSequence() {
  var a = new SeededRng(42); var b = new SeededRng(42);
  for (int i = 0; i < 100; i++) Assert.Equal(a.NextInt(1000), b.NextInt(1000)); }
[Fact] public void Fork_DoesNotDependOnParentConsumption() {
  var p1 = new SeededRng(7); var f1 = p1.Fork(3);
  var p2 = new SeededRng(7); p2.NextInt(10); var f2 = p2.Fork(3);
  Assert.Equal(f1.NextInt(1_000_000), f2.NextInt(1_000_000)); }
[Fact] public void NextInt_StaysInRange() {
  var r = new SeededRng(1); for (int i = 0; i < 10_000; i++) Assert.InRange(r.NextInt(7), 0, 6); }
[Fact] public void Coord_NameParseAndDistances() {
  Assert.Equal("c4", new Coord(2, 3).Name);
  Assert.Equal(new Coord(2, 3), Coord.Parse("c4"));
  Assert.Equal(3, new Coord(0, 0).Manhattan(new Coord(1, 2)));
  Assert.Equal(2, new Coord(0, 0).Chebyshev(new Coord(1, 2)));
  Assert.Equal(new Coord(2, 5), new Coord(2, 3).Step(Direction.North, 2)); }
```

- [ ] **Step 3: Run to verify they fail.** Run: `dotnet test dotnet/ArenaDecision.sln`. Expected: errores de compilación porque `SeededRng` y `Coord` no existen.
- [ ] **Step 4: Implement.** `SeededRng` usa SplitMix64. `NextInt` usa rechazo para que no haya sesgo. `Fork(salt)` = `new SeededRng(Mix(originalSeed ^ (salt * 0x9E3779B97F4A7C15)))`.
- [ ] **Step 5: Run to verify they pass.** Run: `dotnet test dotnet/ArenaDecision.sln`. Expected: `Passed! … 4`.
- [ ] **Step 6: Commit.** Incluye el spec y este plan: `git add -A && git commit -m "chore: repo, .NET solution, SeededRng and Coord"`.

### Task 2: Mapa del nivel 1

**Files:**
- Create: `…/Runtime/Grid/ArenaMap.cs`, `…/Grid/MapGenerator.cs`, `…/Grid/LineOfSight.cs`
- Test: `dotnet/Tests/Core/MapGeneratorTests.cs`, `dotnet/Tests/Core/LineOfSightTests.cs`

**Interfaces:**
- Consumes: `SeededRng`, `Coord`.
- Produces:
  - `sealed class ArenaMap` con `int Size`, `bool InBounds(Coord)`, `bool IsWall(Coord)`, `IReadOnlyList<Coord> Spawns` y `static ArenaMap FromAscii(params string[] rows)` para las pruebas (`#` = muro, `.` = suelo, dígito = punto de salida; la fila 0 del texto es la Y más alta).
  - `static class MapGenerator` con `ArenaMap Generate(int level, int players, SeededRng rng)`.
  - `static class LineOfSight` con `bool Clear(ArenaMap map, Coord from, Coord to)`.

- [ ] **Step 1: Write the failing tests**

```csharp
[Theory] [InlineData(2, 8)] [InlineData(4, 8)] [InlineData(6, 10)] [InlineData(8, 12)]
public void Size_GrowsWithPlayers(int players, int size) =>
  Assert.Equal(size, MapGenerator.Generate(1, players, new SeededRng(1)).Size);
[Fact] public void Level1_HasSizeWalls_AndSpacedSpawns() {
  var m = MapGenerator.Generate(1, 4, new SeededRng(5));
  Assert.Equal(m.Size, AllCells(m).Count(m.IsWall));
  Assert.Equal(4, m.Spawns.Distinct().Count());
  Assert.All(m.Spawns, s => Assert.False(m.IsWall(s)));
  foreach (var a in m.Spawns) foreach (var b in m.Spawns) if (!a.Equals(b)) Assert.True(a.Manhattan(b) >= 3); }
[Fact] public void AllFloorIsConnected() { /* BFS desde Spawns[0] alcanza todas las casillas que no son muro, semillas 1..50 */ }
[Fact] public void SameSeed_SameMap() { /* mismos muros y puntos de salida con la semilla 9, dos veces */ }
[Fact] public void Wall_BlocksSight() {
  var m = ArenaMap.FromAscii(".....", "..#..", ".....");
  Assert.False(LineOfSight.Clear(m, Coord.Parse("a2"), Coord.Parse("e2")));
  Assert.True(LineOfSight.Clear(m, Coord.Parse("a1"), Coord.Parse("e1"))); }
```

- [ ] **Step 2: Run to verify they fail.** Run: `dotnet test dotnet/ArenaDecision.sln --filter "MapGenerator|LineOfSight"`. Expected: no compila.
- [ ] **Step 3: Implement.**
  - Puntos de salida repartidos por igual por el perímetro, empezando en una posición elegida al azar.
  - Muros al azar en casillas interiores que no estén pegadas a un punto de salida. Si el suelo queda partido (comprobado con BFS), se vuelve a sortear.
  - `LineOfSight` usa Bresenham, sin contar los dos extremos.
- [ ] **Step 4: Run to verify they pass.** Expected: todos en verde.
- [ ] **Step 5: Commit.** `git commit -am "feat(core): level-1 map generator and line of sight"`

### Task 3: Acciones legales

**Files:**
- Create: `…/Rules/RulesConfig.cs`, `Fighter.cs`, `MatchState.cs`, `ActionKind.cs`, `GameAction.cs`, `Rules.cs` (solo `LegalActions`)
- Test: `dotnet/Tests/Core/LegalActionsTests.cs`

**Interfaces:**
- Consumes: `ArenaMap`, `Coord`, `Direction`, `LineOfSight`.
- Produces:
  - `sealed class RulesConfig`, con todas las cifras de Global Constraints como propiedades y `static RulesConfig Default`.
  - `sealed class Fighter`: `int Id`, `string Name`, `Coord Pos`, `int Hp`, `int Ap`, `int Potions`, `bool Defending`, `int BurnTurnsLeft`, `int BurnSourceId`, `int FireballReadyRound`, `bool Alive`, `int Points`, más los registros `Dictionary<int,int> DamageTakenFrom` y `DamageDealtTo`.
  - `sealed class MatchState`: `ArenaMap Map`, `IReadOnlyList<Fighter> Fighters`, `int Round`, `int Level`, `Fighter? At(Coord)`, `IEnumerable<Fighter> Alive` y `static MatchState ForTest(ArenaMap map, params (string name, string cell)[] fighters)`. La lista `Events` se añade en la Tarea 4.
  - `enum ActionKind { Move, Strike, HeavyStrike, Arrow, Fireball, Shove, Defend, Heal, EndTurn }`.
  - `sealed class GameAction`: `ActionKind Kind`, `Direction? Dir`, `int? TargetId`, `int Cost`, `string Describe(MatchState s)` (texto en inglés con consecuencias, p. ej. `"Shove KEV east (2 AP, lands on e2)"` o `"Fireball centered on KEV (5 AP, also hits: you)"`) y `bool SameAs(GameAction other)`.
  - `static IReadOnlyList<GameAction> Rules.LegalActions(MatchState s, int fighterId, RulesConfig c)`.

- [ ] **Step 1: Write the failing tests** (mapas con `FromAscii` y `MatchState.ForTest`; «A» es el luchador 0)

```csharp
[Fact] public void EndTurn_AlwaysLegal() { /* luchador con 0 PA → solo EndTurn */ }
[Fact] public void Rival_AtDistance2_AllowsArrowAndFireball_NotMelee() {
  var s = MatchState.ForTest(Open(5), ("A","c1"), ("B","c3"));
  var k = Rules.LegalActions(s, 0, RulesConfig.Default).Select(a => a.Kind).ToList();
  Assert.Contains(ActionKind.Arrow, k); Assert.Contains(ActionKind.Fireball, k);
  Assert.DoesNotContain(ActionKind.Strike, k); Assert.DoesNotContain(ActionKind.Shove, k); }
[Fact] public void Arrow_BlockedByWall() { /* muro en c2 entre c1 y c3 → no hay Arrow; sigue habiendo Fireball */ }
[Fact] public void LowAp_FiltersByCost() { /* Ap=2 con un rival pegado → Strike y Shove sí; HeavyStrike, Arrow, Fireball, Defend y Heal no */ }
[Fact] public void Fireball_NotReadyUntilRoundPlus3() { /* FireballReadyRound=4: no en las rondas 2 y 3; sí en la 4 */ }
[Fact] public void Heal_NeedsPotionAndMissingHp() { /* Potions=0 → no; Hp=100 → no; Hp=60 con poción → sí */ }
[Fact] public void Move_NotIntoWallOccupiedOrOutside() { /* luchador en a1, muro en b1, rival en a2 → no hay movimientos legales */ }
```

- [ ] **Step 2: Run to verify they fail.** Run: `dotnet test … --filter LegalActions`. Expected: no compila.
- [ ] **Step 3: Implement `Rules.LegalActions`.**
  - Una acción por movimiento libre.
  - Por cada rival vivo pegado (Manhattan 1): Strike, HeavyStrike y Shove.
  - Arrow si la distancia está entre 2 y 5 y hay línea de visión.
  - Fireball centrada en cada rival a distancia ≤3, si la ronda es ≥ `FireballReadyRound`.
  - Defend si no está ya defendiéndose. Heal. EndTurn.
  - Se filtra por PA.
- [ ] **Step 4: Run to verify they pass.**
- [ ] **Step 5: Commit.** `git commit -am "feat(core): legal actions for level 1"`

### Task 4: Aplicar acciones, eventos y puntos

**Files:**
- Create: `…/Rules/GameEvent.cs`. Modify: `…/Rules/Rules.cs` (añadir `Apply`) y `…/Rules/MatchState.cs` (añadir `List<GameEvent> Events`).
- Test: `dotnet/Tests/Core/ApplyTests.cs`

**Interfaces:**
- Produces:
  - `sealed class GameEvent`: `GameEventKind Kind`, `int Round`, `int ActorId`, `int? TargetId`, `Coord? From`, `Coord? To`, `int? Amount`, `string Detail`.
  - `enum GameEventKind { RoundStarted, TurnStarted, Moved, Damaged, Pushed, Defended, Healed, Burned, BurnTick, Eliminated, TurnEnded, LevelEnded }`.
  - `static IReadOnlyList<GameEvent> Rules.Apply(MatchState s, int fighterId, GameAction a, RulesConfig c)`. Modifica el estado, añade los eventos a `s.Events` y los devuelve. Lanza `InvalidOperationException` si la acción no está entre las legales.
  - `static int Rules.DealDamage(MatchState s, int sourceId, Fighter target, int raw, bool ignoresDefense, RulesConfig c)`, que reutiliza la Tarea 5.

- [ ] **Step 1: Write the failing tests**

```csharp
[Fact] public void Strike_12_AndPointsToAttacker() { /* B.Hp 100→88; A.Points 12; A.Ap 10→8; hay un evento Damaged con Amount 12 */ }
[Fact] public void Strike_VsDefending_Halved_Heavy_Ignores() { /* Strike → 6; HeavyStrike → 22 */ }
[Fact] public void Shove_Pushes2_StopsAtWallEdgeOrFighter() {
  // A b2 empuja a B (c2) hacia el este: sin obstáculos → B en e2; muro en e2 → B en d2;
  // borde del mapa en d2 → B en d2; otro luchador en d2 → B se queda en c2. Siempre 4 de daño.
}
[Fact] public void Fireball_HitsAreaIncludingSelf_NoSelfPoints_SetsBurnAndCooldown() {
  // A en c2, B en c3 (centro), C en d4 → A y B −14, C (Chebyshev 1 desde c3) −14
  // A.Points == 28; B.BurnTurnsLeft == 2; A.FireballReadyRound == Round + 3
}
[Fact] public void Kill_GivesDamageDoneOnlyPlus100() { /* B.Hp 10, Strike → B.Hp 0, Alive=false, A.Points == 10 + 100, evento Eliminated */ }
[Fact] public void SelfKill_ByFireball_NoPoints() { /* A.Hp 10 lanza la bola de fuego con B pegado → A eliminado; A.Points == 14 (solo el daño a B) */ }
[Fact] public void Heal_Plus25_CappedAt100_UsesPotion() { /* 60→85 con Potions 1→0; 90→100 */ }
[Fact] public void IllegalAction_Throws() { /* Strike sin rival pegado → InvalidOperationException */ }
```

- [ ] **Step 2: Run to verify they fail.**
- [ ] **Step 3: Implement `Apply` y `DealDamage`.** Los puntos solo cuentan si quien hace el daño y quien lo recibe son distintos. El daño se recorta a la vida que le queda al objetivo. El último golpe da los 100 puntos de eliminación. Los registros `DamageTakenFrom` y `DamageDealtTo` alimentan la ficha.
- [ ] **Step 4: Run to verify they pass.**
- [ ] **Step 5: Commit.** `git commit -am "feat(core): apply actions, damage, points and events"`

### Task 5: Motor de turnos y rondas

**Files:**
- Create: `…/Rules/MatchEngine.cs`
- Test: `dotnet/Tests/Core/MatchEngineTests.cs`

**Interfaces:**
- Produces: `sealed class MatchEngine(MatchState s, RulesConfig c, SeededRng gameRng)` con:
  - `IReadOnlyList<int> TurnOrder`: barajado con `gameRng` al empezar el nivel; en la ronda r se rota r−1 posiciones;
  - `int? BeginNextTurn()`: devuelve el Id del luchador al que le toca, o `null` si el nivel ha acabado. Al empezar el turno: PA a 10, quita `Defending` y aplica la quemadura (−5, con el crédito para `BurnSourceId`). Si esa quemadura lo mata, emite `Eliminated` y pasa al siguiente;
  - `void EndTurn()`;
  - `bool LevelOver`: queda ≤1 vivo o se ha pasado de la ronda 15. Al acabar emite `LevelEnded` y da 50 puntos si queda exactamente un vivo.
  - `static MatchState NewLevel1(IReadOnlyList<string> names, SeededRng gameRng)`: genera el mapa y coloca a los luchadores en los puntos de salida.

- [ ] **Step 1: Write the failing tests**

```csharp
[Fact] public void Order_RotatesEachRound() { /* orden [x,y,z] en la ronda 1 → en la ronda 2 empieza y */ }
[Fact] public void TurnStart_ResetsApAndDefending() { }
[Fact] public void Burn_TicksTwice_CreditsSource() { /* B quemado por A: −5 al empezar cada uno de sus 2 turnos siguientes; A.Points += 10; BurnTurnsLeft 0 */ }
[Fact] public void BurnKill_EndsLevel_WhenLastStanding_NoMoreTurns() {
  // 2 luchadores; B a 5 de vida y quemado por A → BeginNextTurn mata a B, devuelve null,
  // LevelOver es true, A recibe +100 por la eliminación y +50 por ser el último
}
[Fact] public void LevelEnds_AfterRound15() { /* 15 rondas en las que todos acaban el turno → LevelOver, sin bonus de último en pie */ }
```

- [ ] **Step 2–4:** fallan, se implementa y pasan (`--filter MatchEngine`).
- [ ] **Step 5: Commit.** `git commit -am "feat(core): turn/round engine with burn, defend and level end"`

### Task 6: Ficha y preguntas

**Files:**
- Create: `…/Prompt/FichaBuilder.cs`, `DecisionQuestion.cs`, `QuestionBuilder.cs`
- Test: `dotnet/Tests/Core/FichaTests.cs`, `dotnet/Tests/Core/QuestionBuilderTests.cs`

**Interfaces:**
- Produces:
  - `static string FichaBuilder.RulesPrefix(RulesConfig c)`: texto fijo con costes, daños y reglas de defensa, quemadura y empujón.
  - `static string FichaBuilder.Build(MatchState s, int fighterId, RulesConfig c)`: `RulesPrefix` + líneas variables en el formato de spec §5.9, sin OBJECTIVE, KNOWS ni MESSAGES en este hito.
  - `sealed class DecisionOption(char Letter, string Text, GameAction? Action, ActionKind? Kind)`.
  - `sealed class DecisionQuestion(string Name, string Instructions, IReadOnlyList<DecisionOption> Options)`.
  - `sealed class ActionQuestionPlan` con `DecisionQuestion First`, `bool IsTwoStep` y `DecisionQuestion Second(ActionKind kind, SeededRng shuffleRng)`.
  - `static ActionQuestionPlan QuestionBuilder.ForActions(MatchState s, IReadOnlyList<GameAction> legal, SeededRng shuffleRng)`: el nombre de la pregunta es `"action"` y las instrucciones `"Pick your next action."`.

- [ ] **Step 1: Write the failing tests**

```csharp
[Fact] public void Ficha_StartsWithFixedPrefix() =>
  Assert.StartsWith(FichaBuilder.RulesPrefix(RulesConfig.Default), FichaBuilder.Build(S(), 0, RulesConfig.Default));
[Fact] public void Ficha_HasHeaderAndRivalRow() {
  var f = FichaBuilder.Build(S(), 0, RulesConfig.Default);
  Assert.Contains("R1 · you are A at c1 · hp 100 · AP 10/10 · potions 1", f);
  Assert.Matches(@"B\s+c3\s+100\s+2\s+0\s+0", f); }   // name pos hp dist hit_you you_hit
[Fact] public void Ficha_ShowsDefendingAndBurning() { }
[Fact] public void Ficha_TrimsLast_ToBudget() { /* 40 eventos que afectan a A → longitud ≤ 4800 y como mucho 6 líneas en LAST */ }
[Fact] public void SingleQuestion_WhenUpTo26_LettersShuffledDeterministically() {
  // misma semilla → mismas letras para cada acción; las semillas 1..20 dan al menos dos órdenes distintos;
  // letras consecutivas desde 'A'; cada opción lleva su Action
}
[Fact] public void TwoStep_WhenOver26_ForEightCrowdedPlayers() {
  // 8 luchadores alrededor de A en un mapa abierto, con PA 10 → más de 26 legales
  // IsTwoStep; First tiene ≤ 11 opciones con Kind y Action nulo; Second(Strike) solo lleva Strikes
  // ninguna letra pasa de 'Z'
}
```

- [ ] **Step 2–4:** fallan, se implementa y pasan.
- [ ] **Step 5: Commit.** `git commit -am "feat(core): ficha builder and action questions (26-option rule)"`

### Task 7: Cerebros y bots

**Files:**
- Create: `…/Brains/IBrain.cs`, `DecisionRequest.cs`, `BrainChoice.cs`, `RandomBot.cs`, `SimpleBot.cs`
- Test: `dotnet/Tests/Core/BotTests.cs`

**Interfaces:**
- Produces:
  - `interface IBrain` con:
    - `string Name`;
    - `Task<TimeSpan> PrepareAsync(CancellationToken ct)`: precarga, que en los bots es `TimeSpan.Zero`;
    - `Task<BrainChoice> ChooseAsync(DecisionRequest r, CancellationToken ct)`.
  - `sealed class DecisionRequest(MatchState State, int FighterId, string Ficha, DecisionQuestion Question, RulesConfig Rules)`.
  - `sealed class BrainChoice(char Letter, IReadOnlyDictionary<char,double> Probabilities, double Confidence)`.
  - `RandomBot(ulong seed)`, con nombre `"RANDOM"`: letra uniforme y probabilidades uniformes.
  - `SimpleBot()`, con nombre `"SIMPLE"`: si tiene un rival pegado, HeavyStrike cuando tiene PA ≥4 y si no Strike, contra el de menos vida; si no, el movimiento que más reduce la distancia al rival vivo con menos vida; si no, EndTurn. Elige la opción cuyo `Action.SameAs` coincide o, en la primera pregunta de dos pasos, la cuyo `Kind` coincide. Devuelve probabilidad 1,0 para la elegida.

- [ ] **Step 1: Write the failing tests:** `SimpleBot_StrikesAdjacentWeakest`, `SimpleBot_HeavyWhenAp4`, `SimpleBot_MovesCloser`, `SimpleBot_PicksKindOnTwoStepFirst` y `RandomBot_SameSeedSameLetters`. Cada una comprueba la letra devuelta frente a la opción esperada.
- [ ] **Step 2–4:** fallan, se implementa y pasan.
- [ ] **Step 5: Commit.** `git commit -am "feat(core): IBrain, RandomBot and SimpleBot"`

### Task 8: Cliente de Ollama

**Files:**
- Create: `packages/com.arenadecision.ollama/…` (`package.json`, asmdef con referencia a Core y a `Newtonsoft.Json.dll`), `OllamaClient.cs`, `OllamaBrain.cs`, `DecisionFailedException.cs` y `dotnet/Ollama/Ollama.csproj`
- Test: `dotnet/Tests/Ollama/OllamaClientTests.cs`, `dotnet/Tests/Ollama/OllamaLiveTests.cs`

**Interfaces:**
- Consumes: `DecisionQuestion`, `IBrain`, `BrainChoice`.
- Produces:
  - `sealed class OllamaClient(HttpClient http, Uri baseUri)` con:
    - `Task<IReadOnlyDictionary<string, BrainChoice>> SystemOneAsync(string model, string state, IReadOnlyList<DecisionQuestion> questions, CancellationToken ct)`;
    - `Task<TimeSpan> PreloadAsync(string model, CancellationToken ct)`.
  - `sealed class OllamaBrain(OllamaClient client, string model, string displayName) : IBrain`.
  - `sealed class DecisionFailedException : Exception`.
  - Petición: `{"model":m,"state":s,"questions":{"<Name>":{"type":"choice","instructions":…,"criteria":{"A":"<Text>",…}}}}`.
  - Respuesta medida el 2026-11-24: `answers.<Name>.choice`, `answers.<Name>.probabilities` (diccionario letra → probabilidad) y `answers.<Name>.confidence`.

- [ ] **Step 1: Write the failing tests** (con un `HttpMessageHandler` falso)

```csharp
[Fact] public async Task Request_HasCriteriaLettersAndTexts() { /* captura el cuerpo: questions.action.criteria.A == texto de la opción A */ }
[Fact] public async Task Parses_MeasuredResponse() {
  // cuerpo de respuesta: {"model":"tev1:0.8b","answers":{"action":{"type":"choice","choice":"E",
  //  "probabilities":{"A":0.14,"B":0.15,"C":0.12,"D":0.15,"E":0.16,"F":0.11,"G":0.09,"H":0.08},"confidence":0.013}},
  //  "usage":{"input_tokens":742,"output_tokens":0}}
  // → Letter 'E', Probabilities['E'] == 0.16, Confidence == 0.013
}
[Theory] [InlineData(500, "{}")] [InlineData(200, "not json")] [InlineData(200, "{\"answers\":{\"action\":{\"choice\":\"Z\"}}}")]
public async Task Failures_Throw_DecisionFailed(int status, string body) { }
[Fact] public async Task Preload_PostsKeepAlive_AndReturnsElapsed() { /* cuerpo {"model":…,"keep_alive":"30m"} contra /api/generate */ }
```

- [ ] **Step 2–4:** fallan, se implementa y pasan.
- [ ] **Step 5: Prueba con Ollama de verdad** (`OllamaLiveTests`, se salta salvo con `ARENA_LIVE=1`). Usa `tev1:0.8b`, que ya está instalado, con una ficha real de la Tarea 6.
  Run: `ARENA_LIVE=1 dotnet test --filter OllamaLive`
  Expected: PASS. La letra está entre las opciones y las probabilidades suman 1 ± 0,01.
- [ ] **Step 6: Commit.** `git commit -am "feat(ollama): systemone client, preload and OllamaBrain"`

### Task 9: Orquestador de partidas

**Files:**
- Create: `…/Running/MatchRunner.cs`, `IMatchStore.cs`, `InMemoryMatchStore.cs`, `IMatchObserver.cs`, `MatchResult.cs`
- Test: `dotnet/Tests/Core/MatchRunnerTests.cs`

**Interfaces:**
- Consumes: `MatchEngine`, `Rules`, `FichaBuilder`, `QuestionBuilder`, `IBrain`.
- Produces:
  - `interface IMatchStore`:
    - `long BeginMatch(long batchId, ulong seed, string rulesVersion, IReadOnlyList<string> seatNames)`;
    - `long RecordTurn(long matchId, int round, int fighterId, TimeSpan load)`;
    - `void RecordDecision(long turnId, int step, DecisionQuestion q, BrainChoice? c, TimeSpan think, string? error)`;
    - `void FinishTurn(long turnId, TimeSpan think, bool failed)`;
    - `void RecordEvents(long matchId, IReadOnlyList<GameEvent> events)`;
    - `void EndMatch(long matchId, MatchResult r)`;
    - `long BeginBatch(string label)`.
  - `InMemoryMatchStore : IMatchStore`, que expone sus listas para las pruebas.
  - `interface IMatchObserver`: `void OnTurnStarted(int fighterId, TimeSpan load)`, `void OnDecision(int fighterId, DecisionQuestion q, BrainChoice c, TimeSpan think)` y `void OnEvents(IReadOnlyList<GameEvent> e)`.
  - `sealed class MatchRunner(RulesConfig rules, IMatchStore store, IMatchObserver? observer, TimeSpan turnLimit)` con `Task<MatchResult> RunAsync(long batchId, ulong seed, IReadOnlyList<IBrain> seats, CancellationToken ct)`. Las semillas son `gameRng = new SeededRng(seed)` y `shuffleRng = gameRng.Fork(1)`.
  - `sealed class MatchResult(IReadOnlyList<SeatResult> Seats, string EventHash)`.
  - `SeatResult(int Seat, string Name, int Points, int Rank, bool Alive, int Decisions, int Failures, double MeanThinkMs, double MeanChosenProb)`.
  - `EventHash` es un SHA-256 en hexadecimal de los eventos serializados en orden, y lo usa la Tarea 13.
  - `const string RulesVersion = "m1-2026-11-24"`.

Flujo de cada turno:
1. `PrepareAsync`, midiendo la carga.
2. Se arranca el reloj, con una CTS de `turnLimit`.
3. Bucle:
   - acciones legales; si la única es EndTurn, se acaba sin llamar al cerebro;
   - ficha y preguntas;
   - `ChooseAsync`, con la segunda petición si hace falta;
   - se valida la letra y se ejecuta `Apply`;
   - se guarda y se avisa al observador;
   - el bucle sigue hasta que elige EndTurn, muere o se acaba el nivel.

Cualquier excepción o que se agote el tiempo marcan el turno como fallido y lo terminan.

- [ ] **Step 1: Write the failing tests**

```csharp
[Fact] public async Task SameSeed_SameEventHash_WithRandomBots() { /* 3 RandomBot(semilla) con la semilla 123, dos veces → mismo EventHash */ }
[Fact] public async Task ThrowingBrain_FailsTurn_MatchCompletes() { /* el cerebro del asiento 0 lanza excepción → Failures > 0 en ese asiento y aparece LevelEnded */ }
[Fact] public async Task UnknownLetter_FailsTurn() { }
[Fact] public async Task Timeout_FailsTurn() { /* cerebro que espera 5 s con turnLimit de 100 ms → turno fallido en menos de 1 s */ }
[Fact] public async Task OnlyEndTurnLegal_BrainNotCalled() { }
[Fact] public async Task NoCalls_AfterLevelOver() { /* el contador de llamadas se para cuando queda uno solo */ }
[Fact] public async Task DyingOnOwnFireball_StopsTurn() { /* el cerebro elige la bola de fuego con 10 de vida → no se hacen más llamadas ese turno */ }
[Fact] public async Task LoadTime_NotInThinkTime() { /* PrepareAsync tarda 300 ms y el cerebro 10 ms → think < 200 ms, load ≥ 300 ms */ }
```

- [ ] **Step 2–4:** fallan, se implementa y pasan.
- [ ] **Step 5: Commit.** `git commit -am "feat(core): MatchRunner with timing, failures and observer"`

### Task 10: Base de datos SQLite

**Files:**
- Create: `packages/com.arenadecision.storage/…` (`package.json` y asmdef), `ThirdParty/SQLite.cs`, `Rows.cs`, `SqliteMatchStore.cs` y `dotnet/Storage/Storage.csproj`
- Test: `dotnet/Tests/Storage/SqliteMatchStoreTests.cs`

**Interfaces:**
- Consumes: `IMatchStore` y `MatchRunner`.
- Produces:
  - `sealed class SqliteMatchStore(string path) : IMatchStore, IDisposable`.
  - Tablas (sqlite-net, en `Rows.cs`):
    - `batches(id, label, created_at)`;
    - `matches(id, batch_id, seed, rules_version, started_at, ended_at, event_hash)`;
    - `seats(match_id, seat, name)`;
    - `turns(id, match_id, round, fighter_id, load_ms, think_ms, failed)`;
    - `decisions(id, turn_id, step, question_json, letter, option_text, probabilities_json, confidence, think_ms, error)`;
    - `events(id, match_id, seq, round, kind, json)`;
    - `results(match_id, seat, name, points, rank, alive, decisions, failures, mean_think_ms, mean_chosen_prob)`.
  - Lectura para la Tarea 11: `IReadOnlyList<ResultRow> Results(long batchId)`.

- [ ] **Step 1: Obtener `SQLite.cs` (necesita aprobación).** Pedir permiso para descargar `src/SQLite.cs` (unos 170 KB) del repositorio `praeclarum/sqlite-net`, tag `v1.9.172`, licencia MIT. Guardarlo con la cabecera de licencia en `ThirdParty/`. Usa `DllImport("sqlite3")`, que en macOS resuelve a la `libsqlite3` del sistema.
- [ ] **Step 2: Write the failing test:** `RunMatch_PersistsEverything`. Una partida con 3 RandomBot guardada en un `.db` temporal; al reabrirlo, `events` tiene tantas filas como el `InMemoryMatchStore` de la misma partida, `results` tiene 3 filas, `decisions` tiene más de 0 y `matches.event_hash` coincide con `MatchResult.EventHash`.
- [ ] **Step 3–5:** falla, se implementa y pasa.
- [ ] **Step 6: Commit.** `git commit -am "feat(storage): SQLite match store"`

### Task 11: Lanzador por línea de comandos e informe de «sí o no»

**Files:**
- Create: `dotnet/Cli/Cli.csproj`, `Program.cs`, `Roster.cs`, `Report.cs`
- Test: `dotnet/Tests/Cli/RosterTests.cs`, `dotnet/Tests/Cli/ReportTests.cs`

**Interfaces:**
- Consumes: `MatchRunner`, `SqliteMatchStore`, `OllamaBrain`, `RandomBot` y `SimpleBot`.
- Produces:
  - `arena run --roster <lista> --matches <n> --seed <s> --db <ruta> [--label <txt>]`:
    - cada entrada de la lista es `random`, `simple` u `ollama:<tag>`;
    - la partida i usa la semilla `s+i` y los asientos rotados i posiciones;
    - al acabar escribe el `batchId`.
  - `arena report --db <ruta> --batch <id>`: una tabla por cerebro con partidas, puntos medios, victorias, ms medios por decisión, seguridad media y fallos, más el veredicto.
  - `static string Roster.DisplayName(string tag)`: `"tev1:0.8b"` → `"TEV1-0.8B"`, `"pplx-decider-flash:4b-nvfp4"` → `"PPLX-DECIDER-FLASH-4B"`.
  - `static Verdict Report.GoNoGo(IReadOnlyList<ResultRow> rows, string model)`. El modelo **PASA** si se cumplen las dos condiciones:
    - (a) supera en puntos a RANDOM en al menos el 70 % de las partidas, y su media es mayor que la de RANDOM;
    - (b) su media de puntos es al menos el 90 % de la de SIMPLE.

- [ ] **Step 1: Write the failing tests:** `DisplayName_Cases` (los dos ejemplos) y `GoNoGo_Thresholds`, con filas sintéticas:
  - 14/20 por encima de RANDOM y 0,9 × SIMPLE → PASA;
  - 13/20 → NO PASA;
  - media 0,89 × SIMPLE → NO PASA.
- [ ] **Step 2–4:** fallan, se implementa y pasan.
- [ ] **Step 5: Prueba completa con bots.**
  Run: `dotnet run --project dotnet/Cli -- run --roster random,simple,random --matches 5 --seed 1 --db /tmp/arena-smoke.db`, y después `report`.
  Expected: 5 partidas, 0 fallos y una tabla con 2 cerebros.
- [ ] **Step 6: Commit.** `git commit -am "feat(cli): batch runner and go/no-go report"`

### Task 12: Modelos reales y prueba de «sí o no» (gate: decide si el proyecto sigue)

**Files:**
- Create: `dotnet/Cli/Probe.cs` (comando `arena probe --model <tag>`), `docs/notes/2026-11-xx-modelos.md`
- Test: `dotnet/Tests/Cli/ProbeTests.cs`, que comprueba con el handler falso que la sonda hace las 4 mediciones y devuelve `ProbeReport`.

**Interfaces:**
- Consumes: `OllamaClient` y `FichaBuilder`.
- Produces: `arena probe` escribe `ProbeReport`:
  - si devuelve las probabilidades de 8 opciones;
  - si dos preguntas en una petición funcionan;
  - `input_tokens` con una ficha de unos 1.200 tokens, y si da error;
  - el tiempo de precarga;
  - la mediana de 10 decisiones con fichas distintas.

- [ ] **Step 1: Implementar `probe` con su prueba**, que falla, se implementa y pasa.
- [ ] **Step 2: Pedir aprobación para descargar los 3 modelos pequeños** (unos 15 GB): `nimble-v3:9b-nvfp4` 6,9 GB, `pplx-decider-flash:4b-nvfp4` 4,6 GB y `tev1:4b-nvfp4` 3,1 GB. Con el sí, ejecutar `ollama pull <tag>` para cada uno.
- [ ] **Step 3: Sondear cada modelo.** Ejecutar `arena probe` con cada uno y apuntar los resultados en `docs/notes/…-modelos.md` (spec §10, puntos 1–5).
  - Si falla el contexto: crear una variante con un Modelfile (`FROM <tag>` y `PARAMETER num_ctx 4096`) y volver a sondear.
  - Si `/v1/systemone` no funciona con nvfp4: avisar al propietario y proponer los tags q4_K_M.
- [ ] **Step 4: Lote de «sí o no» con cada modelo pequeño.**
  Run: `arena run --roster ollama:<tag>,random,simple --matches 20 --seed 1 --db data/gate.db --label gate-<tag>`, y después `arena report`.
  Apuntar el veredicto en las notas.
- [ ] **Step 5: Pedir aprobación para descargar `pplx-decider:27b-nvfp4`** (19 GB) y repetir los pasos 3 y 4. El spec §9 no permite decir «no» sin haber probado un 27B.
- [ ] **Step 6: Gate.** Enseñar al propietario la tabla de notas.
  - **Si ningún modelo PASA:** parar y replantear con él (spec §9).
  - **Si alguno PASA:** seguir.
- [ ] **Step 7: Commit.** `git add docs/notes dotnet/Cli && git commit -m "chore: model probes and go/no-go results"`. `data/` va en `.gitignore`.

### Task 13: Proyecto Unity con los paquetes del núcleo

**Files:**
- Create: `unity/ArenaDecision/` (proyecto), `Packages/manifest.json` (añadir los 3 paquetes `file:../../../packages/com.arenadecision.*` y `com.unity.nuget.newtonsoft-json`) y `Assets/Arena/Tests/Editor/ArenaDecision.EditorTests.asmdef` + `CrossRuntimeTests.cs`
- Test: `CrossRuntimeTests.SameEventHash_AsDotnet`

**Interfaces:**
- Consumes: `MatchRunner`, `RandomBot`, `InMemoryMatchStore` y `MatchResult.EventHash`.

- [ ] **Step 1 (necesita al propietario):** instalar Unity Hub y el último **Unity 6 LTS** con soporte para Mac (15–20 GB) e iniciar sesión con su cuenta de Unity. Apuntar la versión exacta en `docs/notes/`.
- [ ] **Step 2: Crear el proyecto.**
  Run: `"/Applications/Unity/Hub/Editor/<version>/Unity.app/Contents/MacOS/Unity" -batchmode -createProject unity/ArenaDecision -quit -logFile -`
  Expected: termina con código 0.
- [ ] **Step 3: Write the failing test.** `SameEventHash_AsDotnet`: 3 `RandomBot` con las semillas 1, 2 y 3, `RunAsync` con la semilla 123, y el `EventHash` igual a la constante que da la prueba .NET. Antes, añadir en .NET una prueba `PrintsEventHash` que la muestre y copiar el valor.
- [ ] **Step 4: Run.**
  Run: `Unity -batchmode -projectPath unity/ArenaDecision -runTests -testPlatform EditMode -testResults /tmp/unity-tests.xml -logFile -`
  Expected: compila los 3 paquetes sin errores, y en el XML aparece `passed`. Si el hash no coincide, el determinismo se rompe entre .NET y Mono: arreglarlo en el núcleo, no en la prueba.
- [ ] **Step 5: Commit.** `git commit -am "feat(unity): project with core packages and cross-runtime determinism test"`

### Task 14: Vista mínima en directo en Unity

**Files:**
- Create: `Assets/Arena/Live/ArenaBootstrap.cs`, `ArenaView.cs`, `EventPlayer.cs`, `HudView.cs`, `Palette.cs`, `Hud.uxml`, `Hud.uss` y `Scenes/Live.unity`
- Test: `Assets/Arena/Tests/Editor/PaletteTests.cs`

**Interfaces:**
- Consumes: `MatchRunner`, `IMatchObserver`, `OllamaBrain`, `RandomBot`, `SimpleBot`, `SqliteMatchStore` y `GameEvent`.
- Produces:
  - `static class Palette` con `Color ForSeat(int seat)` (los 4 colores fijos y el gris a partir del 5.º), `Color HpBar(int hp, int max)` (blanca; roja `#e5484d` por debajo del 30 %) y `bool HpWarning(int hp, int max)` (❗ por debajo del 30 %).
  - `ArenaBootstrap`, MonoBehaviour con campos en el Inspector: `string roster` (mismo formato que la CLI), `ulong seed`, `string dbPath` (por defecto `Application.persistentDataPath/arena.db`).
    - Lanza `MatchRunner.RunAsync` en un `Task.Run`.
    - El observador mete los eventos en una `ConcurrentQueue`.
    - `EventPlayer` los reproduce en `Update`.

- [ ] **Step 1: Write the failing tests:** `Palette_SeatOrder` (los 4 hex en orden y el 5.º gris), `HpBar_WhiteAt30_RedAt29` y `HpWarning_Below30`.
- [ ] **Step 2–4:** fallan, se implementa y pasan (mismo comando que la Tarea 13).
- [ ] **Step 5: Vista.**
  - **Arena:** suelo de cubos planos alternando dos verdes y muros como cubos altos grises.
  - **Luchadores:** cápsulas del color de su asiento, con el nombre y una barra de vida encima, más el emblema, que es la inicial del nombre.
  - **Cámara:** ortográfica e isométrica (rotación 30°, 45°).
  - **Reproducción:**
    - `Moved`: interpolación de 0,2 s;
    - `Damaged`: destello y número flotante;
    - `Pushed`: deslizamiento rápido;
    - `Eliminated`: la cápsula cae y se desvanece.
  - **Pantalla (UI Toolkit, en español):**
    - arriba, el marcador (punto de color, nombre, barra de vida y puntos);
    - abajo, la ficha del modelo activo (nombre, vida, PA en 10 puntos, tiempo pensando) y las barras de las 3 opciones más probables de su última decisión;
    - una capa «Turno de X · cargando… N s» mientras se precarga.
- [ ] **Step 6: Verify.** Abrir `Live.unity`, poner `roster = ollama:tev1:0.8b,random,simple` y `seed = 1`, y darle a Play. Expected:
  - la partida se ve hasta «Fin del nivel»;
  - el marcador y las barras de probabilidad cambian en cada decisión;
  - en el `.db` hay filas en `turns` y `decisions`.

  Hacer una captura de pantalla para el propietario.
- [ ] **Step 7: Commit.** `git commit -am "feat(unity): minimal live viewer with HUD"`

---

## Fuera de este plan (planes siguientes, en este orden, si el gate de la Tarea 12 sale bien)

1. **Mecánicas (spec §5):** niveles 2–5, cristales, zona de control, lava, zona que se cierra, objetivos y «Avanzar hacia mi objetivo», trampas, Detectar trampas, puzzles (series, lógica y cerradura), altares, diplomacia y traiciones, y la ficha completa (OBJECTIVE, KNOWS y MESSAGES).
2. **Visual (spec §6, §8):** URP, personajes low-poly CC0 animados (antes, comprobar las animaciones, spec §10.5), efectos, cámara cinematográfica y emblemas.
3. **Pantalla completa y repetición (spec §6, §7.2):** retransmisión v2 (vistas Turno, Partida y Puzzle, estado global y controles), fotos de estado por ronda, atrás y adelante, y saltos a eventos.
4. **Lote y ranking (spec §7.2, §7.3):** lote intercalado dentro de Unity (`-batchmode`), los dos rankings (juego y eficiencia), la puntuación de habilidad tipo TrueSkill y la versión de reglas.
