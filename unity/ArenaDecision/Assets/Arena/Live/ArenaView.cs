using ArenaDecision.Core.Game;
using ArenaDecision.Core.Grid;
using UnityEngine;

namespace ArenaDecision.Live
{
    /// <summary>Façade of the 3D arena: delegates to BoardView (tiles, labels), FighterView (bodies, HP, damage) and CameraRig (overview / player view).</summary>
    public sealed class ArenaView : MonoBehaviour
    {
        // Assigned by ArenaEditorTools.BuildLiveScene so the shaders and font ship in the player.
        public Camera cam;
        public Material lit;
        public Material sprite;
        public Font font;

        private ViewKit _kit;
        private BoardView _board;
        private FighterView _fighters;
        private CameraRig _rig;
        private EffectsView _effects;
        private HaloView _halo;

        // Lazy: the scene assigns cam/lit/sprite/font after construction.
        private void Init()
        {
            if (_kit != null) return;
            _kit = new ViewKit(this);
            _board = new BoardView(_kit);
            _fighters = new FighterView(_kit);
            _rig = new CameraRig(_kit, _fighters);
            _effects = new EffectsView(_kit, _fighters, _rig);
            _halo = new HaloView(_kit);
        }

        private void OnDestroy() { _effects?.Dispose(); _halo?.Dispose(); _kit?.DestroyMaterials(); }

        /// <summary>Column letter / row number of a board edge label: the same convention as Coord.Name.</summary>
        public static string ColumnLabel(int x) => new Coord(x, 0).Name.Substring(0, 1);
        public static string RowLabel(int y) => new Coord(0, y).Name.Substring(1);

        /// <summary>`dockRight`: a side panel covers the right part of the screen (human choice), so the board is shifted left of it.</summary>
        public void Build(ArenaMap map, string[] names, Coord[] positions, bool dockRight = false, int humanId = -1, CharacterSpec[] characters = null)
        {
            Clear();
            _rig.ResetRotation();
            _board.BuildTiles(map);
            _fighters.Build(names, positions, humanId, characters);
            _halo.Build(_fighters);
            _board.AddLabels(map);
            _rig.Setup(map, names, dockRight);
        }

        /// <summary>HudView layout changed: fractions of the screen taken by the scoreboard (top), the model card (bottom) and the choice panel (right, only used while a human is seated).</summary>
        public void Refit(float top, float bottom, float panel) { Init(); _rig.Refit(top, bottom, panel); }

        internal void PollBoard(HudView hud, bool matchOnScreen) => _rig.PollBoard(hud, matchOnScreen);

        /// <summary>Player view: north up, steeper pitch, centred on the fighter and following its moves, kept left of the choice panel. Animated.</summary>
        public void SetPlayerView(int fighterId) { Init(); _rig.MoveCamera(fighterId); }

        /// <summary>The whole board in the isometric view. Animated.</summary>
        public void SetOverview() { Init(); _rig.MoveCamera(-1); }

        /// <summary>Removes tiles, capsules and floating numbers of the previous match.</summary>
        public void Clear()
        {
            Init();
            _halo.Clear();
            foreach (Transform t in transform) Object.Destroy(t.gameObject);
            _fighters.Clear(); _rig.Clear(); _effects.Clear(); _kit.Faces.Clear();
        }

        public void SetHp(FighterSnap[] snap) { Init(); _fighters.SetHp(snap); _halo.SetFighters(snap); }
        public void Snap(PlaybackState state)
        {
            Init();
            _effects.Clear();
            _fighters.Snap(state.Board, state.BoardActive);
            SetHp(state.Fighters);
            _halo.SetActive(state.BoardActive);
            if (state.Terminal != null) _halo.ResetState(); // the match is over: no halo, no crown
            _effects.SnapLoops(state.Board, Time.time);
            _rig.Snap(state.Following);
            _kit.Billboard();
        }
        public void Slide(int id, Coord to, float dur) { Init(); _fighters.Slide(id, to, dur); }
        public void Push(int id, Coord to, float dur) { Init(); _fighters.Push(id, to, dur); }
        /// <summary>An attack hit: the attacker plays its clip, the victim reacts. Returns the playback wait.</summary>
        public float Strike(int actor, int target, int amount, string detail) { Init(); return _fighters.Strike(actor, target, amount, detail); }
        public float Act(GameEventKind kind, int actor) { Init(); return _fighters.Act(kind, actor); }
        public void SetActive(int id) { Init(); _fighters.SetActive(id); _effects.EndGuard(id, Time.time); _halo.SetActive(id); }
        public void ClearHighlights() { Init(); _halo.ResetState(); }
        /// <summary>Particles for an event (fire-and-forget, no wait). `more`: a fireball hit with later hits in its batch.</summary>
        public void Effect(GameEvent e, bool more, int aim = -1) { Init(); _effects.OnEvent(e, more, aim, Time.time); }
        /// <summary>One-shot particle effect at a world point, optionally tinted (pickup and trap art reuse the pool).</summary>
        public void PlayEffect(Fx fx, Vector3 at, Color? tint = null) { Init(); _effects.Play(fx, at, tint, Time.time); }
        public float PlayPickup(int id) { Init(); return _fighters.PlayPickup(id); }
        public float Flinch(int id) { Init(); return _fighters.Flinch(id); }
        public void Eliminate(int id) { Init(); _fighters.Eliminate(id); _halo.Eliminate(id); }
        /// <summary>World position of a fighter's feet (the key floats over its carrier).</summary>
        public Vector3 FighterPosition(int id) { Init(); return id >= 0 && id < _fighters.Count ? _fighters.PositionOf(id) : Vector3.zero; }
        public bool HasEliminatedBody(Coord cell) { Init(); return _fighters.HasEliminatedBody(cell); }

        // After the bodies' slide: the camera follows the fighter's position of this very frame.
        private void LateUpdate()
        {
            if (_kit == null) return;
            _rig.Apply();
            _kit.Billboard();
            _halo.Tick(Time.time);
        }

        private void Update() { if (_kit != null) { _fighters.Tick(); _effects.Tick(Time.time); } }
    }
}
