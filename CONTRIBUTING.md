# Contributing / Contribuir

**English** · [Español](#español)

Thanks for helping. Neural Colosseum is a turn-based arena where small AI decision models fight; it is also a benchmark for those models. Small, focused pull requests are easiest to review.

## Setup

- macOS (the game is built for macOS; the .NET core and tests run anywhere .NET runs).
- [.NET 10 SDK](https://dotnet.microsoft.com/download) for the core, the CLI and the tests.
- [Unity 6000.3.29f1](https://unity.com/releases/editor/archive) for the viewer.
- Optional: [Ollama](https://ollama.com) 0.40+ and a decision model (`ollama pull tev1:4b-nvfp4`) to play AI fighters.

## Where things live

| Path | What |
|---|---|
| `packages/com.arenadecision.core` | Rules engine, match runner, the sheet and questions the models read (`Prompt/`), bots. Shared by .NET and Unity. |
| `packages/com.arenadecision.ollama` | Client for Ollama's decision endpoint. |
| `packages/com.arenadecision.storage` | SQLite store for matches, decisions and settings. |
| `dotnet/` | CLI (`run`, `report`, `probe`) and the tests. |
| `unity/ArenaDecision/Assets/Arena/Live` | The viewer: board, HUD (UI Toolkit), playback, sound. |
| `docs/juego.md` | Full rules and controls (Spanish). |

## Before a pull request

1. `dotnet test dotnet/ArenaDecision.sln` passes (CI runs it on every pull request).
2. If you touched Unity code, run the EditMode tests in Unity (Window › General › Test Runner) and build the player.
3. Rules changes keep matches deterministic for a given seed. Bots-only matches must keep the pinned hash in `CrossRuntimeTests` unless the change is meant to alter them.
4. Code comments in English; on-screen text in Spanish (add it to `SpanishText`).

Found a bug or have an idea? Open an issue with one of the templates. Ran a new decision model? The «Model report» template is the place for its numbers.

---

## Español

Gracias por ayudar. Coliseo Neuronal es una arena por turnos donde luchan modelos de decisión de IA pequeños, y también un banco de pruebas para esos modelos. Los pull requests pequeños y centrados son los más fáciles de revisar.

### Preparación

- macOS (el juego se compila para macOS; el núcleo de .NET y los tests funcionan donde funcione .NET).
- [SDK de .NET 10](https://dotnet.microsoft.com/download) para el núcleo, la CLI y los tests.
- [Unity 6000.3.29f1](https://unity.com/releases/editor/archive) para el visor.
- Opcional: [Ollama](https://ollama.com) 0.40 o posterior y un modelo de decisión (`ollama pull tev1:4b-nvfp4`) para jugar con IA.

### Dónde está cada cosa

| Ruta | Qué |
|---|---|
| `packages/com.arenadecision.core` | Motor de reglas, partida, la ficha y las preguntas que leen los modelos (`Prompt/`), bots. Compartido por .NET y Unity. |
| `packages/com.arenadecision.ollama` | Cliente del servicio de decisión de Ollama. |
| `packages/com.arenadecision.storage` | Guardado en SQLite de partidas, decisiones y ajustes. |
| `dotnet/` | CLI (`run`, `report`, `probe`) y tests. |
| `unity/ArenaDecision/Assets/Arena/Live` | El visor: tablero, interfaz (UI Toolkit), reproducción, sonido. |
| `docs/juego.md` | Reglas y controles completos. |

### Antes de un pull request

1. `dotnet test dotnet/ArenaDecision.sln` pasa (la CI lo ejecuta en cada pull request).
2. Si tocas código de Unity, pasa los tests EditMode en Unity (Window › General › Test Runner) y compila la app.
3. Los cambios de reglas mantienen las partidas deterministas para una misma semilla. Las partidas solo de bots deben conservar el hash fijado en `CrossRuntimeTests`, salvo que el cambio sea justo para alterarlas.
4. Comentarios del código en inglés; textos en pantalla en español (en `SpanishText`).

¿Un error o una idea? Abre una incidencia con una de las plantillas. ¿Has probado un modelo de decisión nuevo? Sus números van en la plantilla «Model report».
