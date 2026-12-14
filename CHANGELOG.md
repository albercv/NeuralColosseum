# Changelog

## v0.1.0 — 2026-12-14

First public release. / Primera versión pública.

- Turn-based arena for 2–8 fighters on isometric grid maps (16×16 to 20×20), with action points, moves, strikes, heavy strikes, arrows, fireballs, shoves, defending and healing.
- Crystals, potions and energy; hidden traps (spikes, poison, exhaustion) with clues; a chest with a key (treasure, legendary weapon or elixir).
- Fighters played by local decision models through Ollama, by bots (Azar, random; Cazador, hunter) or by a human.
- Points decide the winner; only living fighters can win. Point values editable in «Puntos…»; the models can be told them or not.
- Declared strategies every five rounds, described on screen.
- Diplomacy: paid non-aggression pacts (1–3 rounds) and alliances against the leader, with betrayal and wrath.
- Viewer: scoreboard, decision card with probabilities and reasons, notices, sound, playback (pause, speed, step back), board zoom and pan with the touchpad, end-of-match statistics, full screen switch, windowed mode for OBS.
- CLI to run batches of matches, store every decision in SQLite and report per-model results.
