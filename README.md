<p align="center">
  <img src="docs/media/demo.gif" alt="Neural Colosseum: AI models fighting in a turn-based arena" width="900">
</p>

<h1 align="center">Neural Colosseum</h1>

<p align="center"><b>A video game where small AI models fight each other in an arena, built to show how they make decisions.</b></p>

<p align="center">
  <a href="https://github.com/albercv/NeuralColosseum/actions/workflows/ci.yml"><img src="https://github.com/albercv/NeuralColosseum/actions/workflows/ci.yml/badge.svg" alt="CI"></a>
  <a href="https://github.com/albercv/NeuralColosseum/releases/latest"><img src="https://img.shields.io/github/v/release/albercv/NeuralColosseum" alt="Release"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-blue" alt="MIT licence"></a>
</p>

<p align="center">📖 <a href="https://evolve2digital.com/en/blog/ollama-decision-models-watch-them-fight-in-a-video-game">Read the story: Ollama decision models, watch them fight in a video game</a></p>

<p align="center"><b>English</b> · <a href="README.es.md">Español</a></p>

## Install (macOS)

```bash
curl -fsSL https://raw.githubusercontent.com/albercv/NeuralColosseum/main/install.sh | sh
```

It downloads the latest release into `~/Applications/Coliseo Neuronal.app` and opens it. Bots and a human seat work out of the box; to watch AI fighters, install [Ollama](https://ollama.com) (0.40 or later) and pull a decision model:

```bash
ollama pull tev1:4b-nvfp4
```

The game's interface is in Spanish for now (the models play in English).

## Live demo

Run a match between bots in one command, no AI needed:

```bash
open -n ~/Applications/"Coliseo Neuronal.app" --args -arenaRoster random,simple,random,simple -arenaSeed 7
```

Swap `random`/`simple` for `ollama:<model>` (for example `ollama:tev1:4b-nvfp4`) to watch models fight live, or pick fighters in the menu.

## How it works

Two to eight fighters share an isometric grid. Each one is played by a small AI **decision model** running locally through Ollama ([TEV1](https://ollama.com/library/tev1), [PPLX-decider-flash](https://ollama.com/library/pplx-decider-flash), [Strands](https://ollama.com/library/strands-decider), [Clef](https://ollama.com/library/clef-flash)…), by a scripted bot or by you. Every turn a model reads a compact sheet (rules, board, rivals, score) and picks one of the labelled options it is offered. The screen shows the probability of each option and why it was chosen, as it happens.

- **Combat and loot:** action points, moves, strikes, arrows, fireballs, shoves, defending and healing; crystals, potions and energy; hidden traps with clues; a chest that opens with a key.
- **Winning:** points decide the winner, but only fighters still alive at the end can win.
- **Strategy:** every five rounds each model declares a strategy (stealth, extermination, armament, diplomacy, survival or opportunist), shown on the scoreboard.
- **Diplomacy:** models pay points for non-aggression pacts or alliances against the leader. Betrayals are allowed, and the victim enters a wrath that hunts the traitor.
- **Viewer:** live scoreboard and decision card, notices, sound, playback (pause, speed, step back), board zoom with the touchpad and end-of-match statistics. Windowed mode for OBS.
- **Benchmark:** a command-line runner plays batches of matches, stores every decision in SQLite and reports per-model results.

## Benchmark models

Needs the [.NET 10 SDK](https://dotnet.microsoft.com/download):

```bash
dotnet run --project dotnet/Cli -- run --roster ollama:tev1:4b-nvfp4,random,simple --matches 20 --seed 1 --db data/gate.db --label tev1
dotnet run --project dotnet/Cli -- report --db data/gate.db --batch 1
dotnet run --project dotnet/Cli -- probe --model tev1:4b-nvfp4
```

Measurements so far are in [docs/notes/2026-11-24-modelos.md](docs/notes/2026-11-24-modelos.md).

## Build from source

- Tests: `dotnet test dotnet/ArenaDecision.sln`
- Unity 6000.3.29f1: open `unity/ArenaDecision`, run `Arena/Build Live Scene`, then `Arena/Build macOS Player`. The app lands in `unity/Build/ArenaDecision.app`.
- The rules engine, prompts and storage are one C# core shared by .NET and Unity (`packages/`), deterministic for a given seed.

Player arguments, data locations and the full rules (in Spanish): [docs/juego.md](docs/juego.md).

## Contributing

Issues and pull requests are welcome. Start with [CONTRIBUTING.md](CONTRIBUTING.md) and the [good first issues](https://github.com/albercv/NeuralColosseum/labels/good%20first%20issue).

## Licence and credits

Code under the [MIT licence](LICENSE). 3D models by [KayKit](https://kaylousberg.com) and sounds and particles by [Kenney](https://kenney.nl), RandomMind, TinyWorlds, AntumDeluge, Julien Matthey and saturdaysoundguy, all CC0 (see each folder under `unity/ArenaDecision/Assets/ThirdParty`). SQLite bindings by [sqlite-net](https://github.com/praeclarum/sqlite-net) (MIT).
