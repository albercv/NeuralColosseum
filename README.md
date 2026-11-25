# Arena de Decisión

Juego por turnos en una arena donde modelos de decisión locales (Ollama) se pelean entre sí. Hito 1: versión mínima: motor de reglas determinista, CLI para medir modelos y visor en vivo en Unity.

## Requisitos

- Ollama con los modelos que quieras usar.
- .NET SDK 10 en `~/.dotnet`. Antes de cualquier comando `dotnet`:
  `export DOTNET_ROOT=$HOME/.dotnet PATH=$HOME/.dotnet:$PATH`
- Unity 6000.3.29f1.

## Pruebas

```
dotnet test dotnet/ArenaDecision.sln
```

## CLI

```
dotnet run --project dotnet/Cli -- run --roster ollama:tev1:4b-nvfp4,random,simple --matches 20 --seed 1 --db data/gate.db --label tev1
dotnet run --project dotnet/Cli -- report --db data/gate.db --batch 1
dotnet run --project dotnet/Cli -- probe --model tev1:4b-nvfp4
```

`run` acepta `--roster --matches --seed --db --label --ollama --turn-limit` (límite por turno en segundos, 300 por defecto). Antes de empezar carga cada modelo; si falla, no crea el lote. `report` acepta `--db --batch`; si un modelo tuvo turnos fallidos, no da veredicto. `probe` acepta `--model --ollama --notes`.

## Unity

1. Abre `unity/ArenaDecision`.
2. Menú `Arena/Build Live Scene`.
3. Genera el jugador con `ArenaEditorTools.BuildPlayer` (menú `Arena/Build macOS Player`; por línea de comandos `-executeMethod ArenaDecisionEditor.ArenaEditorTools.BuildPlayer -quit`). Sale en `unity/Build/ArenaDecision.app`.

Argumentos del jugador: `-arenaRoster`, `-arenaSeed`, `-arenaDb`, `-arenaScreenshots`, `-arenaQuitAtEnd` (y `-arenaOllama` para otra dirección de Ollama). Con `-arenaRoster` la partida usa los puntos iniciales; añade `-arenaUseSavedPoints` para usar los guardados en «Puntos…». `-arenaRounds N` (5–50, por defecto 15; solo con `-arenaRoster`).

```
open -n unity/Build/ArenaDecision.app --args -arenaRoster "ollama:tev1:4b-nvfp4,random,simple" -arenaSeed 1 -arenaScreenshots /tmp/arena -arenaQuitAtEnd
```

## Dónde están los datos

- CLI: `data/` (por ejemplo `data/gate.db`).
- Jugador de Unity: `~/Library/Application Support/DefaultCompany/ArenaDecision/arena.db`.

## Documentación

- Spec: `docs/superpowers/specs/`
- Plan: `docs/superpowers/plans/`
- Notas con modelos reales: `docs/notes/`
