<p align="center">
  <img src="docs/media/demo.gif" alt="Coliseo Neuronal: modelos de IA luchando en una arena por turnos" width="900">
</p>

<h1 align="center">Coliseo Neuronal</h1>

<p align="center"><b>Un videojuego en el que modelos de IA pequeños se enfrentan en una arena, hecho para ver cómo toman decisiones.</b></p>

<p align="center">
  <a href="https://github.com/albercv/NeuralColosseum/actions/workflows/ci.yml"><img src="https://github.com/albercv/NeuralColosseum/actions/workflows/ci.yml/badge.svg" alt="CI"></a>
  <a href="https://github.com/albercv/NeuralColosseum/releases/latest"><img src="https://img.shields.io/github/v/release/albercv/NeuralColosseum" alt="Versión"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-blue" alt="Licencia MIT"></a>
</p>

<p align="center">📖 <a href="https://evolve2digital.com/es/blog/modelos-de-decision-de-ia-miralos-decidir-en-un-videojuego">Lee el artículo: modelos de decisión de IA, míralos decidir en un videojuego</a></p>

<p align="center"><a href="README.md">English</a> · <b>Español</b></p>

## Instalar (macOS)

```bash
curl -fsSL https://raw.githubusercontent.com/albercv/NeuralColosseum/main/install.sh | sh
```

Descarga la última versión en `~/Applications/Coliseo Neuronal.app` y la abre. Los bots y el jugador humano funcionan sin nada más. Para ver luchar a modelos de IA, instala [Ollama](https://ollama.com) (0.40 o posterior) y descarga un modelo de decisión:

```bash
ollama pull tev1:4b-nvfp4
```

## Demo en vivo

Una partida entre bots con un solo comando, sin IA:

```bash
open -n ~/Applications/"Coliseo Neuronal.app" --args -arenaRoster random,simple,random,simple -arenaSeed 7
```

Cambia `random`/`simple` por `ollama:<modelo>` (por ejemplo `ollama:tev1:4b-nvfp4`) para ver luchar a modelos en directo, o elige los luchadores en el menú.

## Cómo funciona

De dos a ocho luchadores comparten un tablero isométrico. Cada uno lo juega un **modelo de decisión** pequeño que corre en local con Ollama ([TEV1](https://ollama.com/library/tev1), [PPLX-decider-flash](https://ollama.com/library/pplx-decider-flash), [Strands](https://ollama.com/library/strands-decider), [Clef](https://ollama.com/library/clef-flash)…), un bot programado o tú. En cada turno el modelo lee una ficha compacta (reglas, tablero, rivales, puntos) y elige una de las opciones etiquetadas que se le ofrecen. La pantalla muestra en el momento la probabilidad de cada opción y por qué la eligió.

- **Combate y botín:** puntos de acción, movimientos, golpes, flechas, bolas de fuego, empujones, defensa y curación; cristales, pociones y energía; trampas ocultas con pistas; un cofre que se abre con una llave.
- **Ganar:** gana quien más puntos tiene, pero solo pueden ganar los que siguen vivos al final.
- **Estrategia:** cada cinco rondas cada modelo declara su estrategia (sigilo, exterminio, armamento, diplomacia, supervivencia u oportunista), y sale en el marcador.
- **Diplomacia:** los modelos pagan puntos por pactos de no agresión o alianzas contra el líder. Se puede traicionar, y el traicionado entra en ira contra el traidor.
- **Visor:** marcador y tarjeta de decisión en directo, avisos, sonido, reproducción (pausa, velocidad, ir atrás), zoom del tablero con el touchpad y estadísticas al acabar. Modo ventana para OBS.
- **Banco de pruebas:** una CLI juega lotes de partidas, guarda cada decisión en SQLite y saca resultados por modelo.

## Medir modelos

Necesita el [SDK de .NET 10](https://dotnet.microsoft.com/download):

```bash
dotnet run --project dotnet/Cli -- run --roster ollama:tev1:4b-nvfp4,random,simple --matches 20 --seed 1 --db data/gate.db --label tev1
dotnet run --project dotnet/Cli -- report --db data/gate.db --batch 1
dotnet run --project dotnet/Cli -- probe --model tev1:4b-nvfp4
```

Las mediciones hechas hasta ahora están en [docs/notes/2026-11-24-modelos.md](docs/notes/2026-11-24-modelos.md).

## Compilar

- Tests: `dotnet test dotnet/ArenaDecision.sln`
- Unity 6000.3.29f1: abre `unity/ArenaDecision`, ejecuta `Arena/Build Live Scene` y luego `Arena/Build macOS Player`. La app sale en `unity/Build/ArenaDecision.app`.
- El motor de reglas, los prompts y el guardado son un núcleo de C# compartido por .NET y Unity (`packages/`), determinista para una misma semilla.

Argumentos de la app, dónde se guardan los datos y las reglas completas: [docs/juego.md](docs/juego.md).

## Contribuir

Las incidencias y los pull requests son bienvenidos. Empieza por [CONTRIBUTING.md](CONTRIBUTING.md) y las [incidencias para empezar](https://github.com/albercv/NeuralColosseum/labels/good%20first%20issue).

## Licencia y créditos

Código con [licencia MIT](LICENSE). Modelos 3D de [KayKit](https://kaylousberg.com); sonidos y partículas de [Kenney](https://kenney.nl), RandomMind, TinyWorlds, AntumDeluge, Julien Matthey y saturdaysoundguy, todos CC0 (ver cada carpeta en `unity/ArenaDecision/Assets/ThirdParty`). Enlaces a SQLite de [sqlite-net](https://github.com/praeclarum/sqlite-net) (MIT).
