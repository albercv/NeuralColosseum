using System.Collections.Generic;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Grid;
using UnityEngine;

namespace ArenaDecision.Live
{
    /// <summary>Trap state copied on the runner thread (MatchFeed): never a live MatchState object. KnownMask: bit i = fighter i detected it.</summary>
    public struct TrapSnap { public int Id; public Coord Pos, Hint; public TrapKind Kind; public bool Triggered; public int KnownMask; }

    public struct TrapDraw { public Coord Pos; public TrapKind Kind; public bool Triggered, Known; public int Mask; } // Known: triggered, or detected by the viewer (any detector without a human)
    public struct HintDraw { public Coord Pos; public TrapKind Kind; }

    /// <summary>Placeholder shapes for prizes, traps and hints (no fighter/board code: the aesthetics work replaces this file's meshes).</summary>
    public sealed class PickupView : MonoBehaviour
    {
        private static bool KnownBy(TrapSnap t, int fighter) => fighter >= 0 && (t.KnownMask >> fighter & 1) == 1;

        /// <summary>Spec §9.2. Human seated (humanId ≥ 0): only the traps the human knows (triggered or detected by the human). No human: every trap; Mask = who detected it.</summary>
        public static List<TrapDraw> VisibleTraps(IEnumerable<TrapSnap> traps, int humanId)
        {
            var r = new List<TrapDraw>();
            foreach (var t in traps)
            {
                if (humanId >= 0 && !t.Triggered && !KnownBy(t, humanId)) continue;
                int mask = humanId >= 0 ? t.KnownMask & (1 << humanId) : t.KnownMask;
                r.Add(new TrapDraw { Pos = t.Pos, Kind = t.Kind, Triggered = t.Triggered, Known = t.Triggered || mask != 0, Mask = mask });
            }
            return r;
        }

        /// <summary>Hints of traps already known (triggered; with a human also detected by it) are left out, like the ficha. With a human: only at ≤ range path steps (`distFromHuman`, -1 = unreachable). Without: all.</summary>
        public static List<HintDraw> VisibleHints(IEnumerable<TrapSnap> traps, int humanId, int[,] distFromHuman, int range)
        {
            var r = new List<HintDraw>();
            foreach (var t in traps)
            {
                if (t.Triggered || KnownBy(t, humanId)) continue;
                if (humanId >= 0)
                {
                    int d = distFromHuman == null ? -1 : distFromHuman[t.Hint.X, t.Hint.Y];
                    if (d < 0 || d > range) continue;
                }
                r.Add(new HintDraw { Pos = t.Hint, Kind = t.Kind });
            }
            return r;
        }

        /// <summary>The board changes when the event plays: a trap becomes triggered with its TrapTriggered event, and a detector's bit appears with its TrapsDetected event. The first call (shown == null) takes the state as it is.</summary>
        public static TrapSnap[] Reveal(TrapSnap[] incoming, TrapSnap[] shown, GameEvent e)
        {
            if (incoming == null) return shown;
            if (shown == null) return incoming;
            var r = new TrapSnap[incoming.Length];
            for (int i = 0; i < incoming.Length; i++)
            {
                var t = incoming[i];
                int j = System.Array.FindIndex(shown, x => x.Id == t.Id);
                if (j >= 0)
                {
                    var old = shown[j];
                    bool trig = old.Triggered || (t.Triggered && e != null && e.Kind == GameEventKind.TrapTriggered && e.To.HasValue && e.To.Value.Equals(t.Pos));
                    int mask = old.KnownMask | (e != null && e.Kind == GameEventKind.TrapsDetected && e.ActorId >= 0 ? t.KnownMask & (1 << e.ActorId) : 0);
                    t.Triggered = trig; t.KnownMask = mask;
                }
                r[i] = t;
            }
            return r;
        }

        /// <summary>Who looks (human's fighter id, or -1 for the spectator) and where that human stands, from the item's snapshot.</summary>
        public static KeyValuePair<int, Coord> Viewer(bool humanSeated, int humanId, FighterSnap[] snap) =>
            !humanSeated || humanId < 0 ? new KeyValuePair<int, Coord>(-1, default(Coord))
            : new KeyValuePair<int, Coord>(humanId, snap != null && humanId < snap.Length ? snap[humanId].Pos : default(Coord));

        private ArenaView _v;
        private Transform _root, _prizes, _traps;
        private readonly Dictionary<Coord, GameObject> _prizeAt = new Dictionary<Coord, GameObject>();
        private readonly Dictionary<Color, Material> _mats = new Dictionary<Color, Material>();
        private readonly List<Transform> _faces = new List<Transform>(); // trap/hint texts, facing the camera
        private string _trapKey = "";
        private float _t0;

        public void Init(ArenaView v) { _v = v; }

        private Material Mat(Color c)
        {
            if (!_mats.TryGetValue(c, out var m)) _mats[c] = m = new Material(_v.lit) { color = c };
            return m;
        }

        private void OnDestroy() { foreach (var m in _mats.Values) Destroy(m); }

        /// <summary>New match: forgets every prize, trap and hint.</summary>
        public void Reset()
        {
            if (_root != null) Destroy(_root.gameObject);
            _root = new GameObject("pickups").transform; _root.SetParent(transform, false);
            _prizes = new GameObject("prizes").transform; _prizes.SetParent(_root, false);
            _traps = new GameObject("traps").transform; _traps.SetParent(_root, false);
            _prizeAt.Clear(); _faces.Clear(); _trapKey = ""; _t0 = Time.time;
        }

        private GameObject Prim(PrimitiveType t, Transform parent, Vector3 pos, Vector3 scale, Color c)
        {
            var go = GameObject.CreatePrimitive(t);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = Mat(c);
            return go;
        }

        private void Label(Transform parent, string s, Vector3 pos, float size, Color c)
        {
            var go = new GameObject("text");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.rotation = _v.cam.transform.rotation; _faces.Add(go.transform);
            var t = go.AddComponent<TextMesh>();
            t.font = _v.font; t.fontSize = 64; t.characterSize = size; t.anchor = TextAnchor.MiddleCenter; t.text = s; t.color = c;
            go.GetComponent<MeshRenderer>().sharedMaterial = _v.font.material;
        }

        private static Vector3 At(Coord c, float y) => new Vector3(c.X, y, c.Y);

        public void SpawnPrize(Coord at, PrizeKind kind)
        {
            if (_root == null || _prizeAt.ContainsKey(at)) return; // initial prizes arrive as events and are also in the state: idempotent
            var g = new GameObject(kind.ToString()).transform;
            g.SetParent(_prizes, false); g.localPosition = At(at, 0.1f);
            if (kind == PrizeKind.Crystal) Prim(PrimitiveType.Cube, g, new Vector3(0, 0.45f, 0), new Vector3(0.32f, 0.32f, 0.32f), new Color(0.2f, 0.9f, 1f)).transform.localRotation = Quaternion.Euler(45f, 45f, 0);
            else if (kind == PrizeKind.Potion) Prim(PrimitiveType.Cylinder, g, new Vector3(0, 0.22f, 0), new Vector3(0.28f, 0.2f, 0.28f), new Color(0.25f, 0.85f, 0.3f));
            else Prim(PrimitiveType.Cube, g, new Vector3(0, 0.4f, 0), new Vector3(0.16f, 0.5f, 0.16f), new Color(1f, 0.9f, 0.1f)).transform.localRotation = Quaternion.Euler(0, 0, 25f);
            _prizeAt[at] = g.gameObject;
        }

        public void TakePrize(Coord at)
        {
            if (_prizeAt.TryGetValue(at, out var g)) { if (g != null) Destroy(g); _prizeAt.Remove(at); }
        }

        private static readonly Color Faint = new Color(0.1f, 0.18f, 0.1f), Red = new Color(0.85f, 0.15f, 0.15f), Detected = new Color(0.45f, 0.12f, 0.55f);
        private static string Letter(TrapKind k) => k == TrapKind.Spikes ? "P" : k == TrapKind.Poison ? "V" : "A"; // pinchos, veneno, agotamiento

        /// <summary>Redraws traps and hints when what is visible changes. `humanPos` only matters with a human seated (hints within HintRange steps of it).</summary>
        public void SetTraps(IReadOnlyList<TrapSnap> traps, int humanId, Coord humanPos, ArenaMap map, int hintRange)
        {
            if (_root == null) return;
            int[,] dist = humanId >= 0 ? MapGenerator.Distances(map, humanPos) : null;
            var tr = VisibleTraps(traps, humanId);
            var hs = VisibleHints(traps, humanId, dist, hintRange);
            var key = string.Join(";", tr.ConvertAll(t => t.Pos.Name + t.Kind + t.Triggered + t.Known + t.Mask)) + "|" + string.Join(";", hs.ConvertAll(h => h.Pos.Name + h.Kind));
            if (key == _trapKey) return;
            _trapKey = key;
            foreach (Transform c in _traps) Destroy(c.gameObject);
            _faces.Clear();
            foreach (var t in tr)
            {
                var g = new GameObject("trap").transform; g.SetParent(_traps, false); g.localPosition = At(t.Pos, 0.07f);
                Prim(PrimitiveType.Cylinder, g, Vector3.zero, new Vector3(0.8f, 0.01f, 0.8f), t.Triggered ? Red : t.Known ? Detected : Faint);
                if (t.Known) Label(g, Letter(t.Kind), new Vector3(0, 0.3f, 0), 0.1f, Color.white);
                for (int s = 0; s < 8; s++) // detector marks: one small cube per seat that detected it, in that seat's colour
                    if ((t.Mask >> s & 1) == 1) Prim(PrimitiveType.Cube, g, new Vector3(-0.24f + 0.16f * (s % 4), 0.05f, -0.32f + 0.14f * (s / 4)), new Vector3(0.09f, 0.04f, 0.09f), Palette.ForSeat(s));
            }
            foreach (var h in hs)
            {
                var g = new GameObject("hint").transform; g.SetParent(_traps, false); g.localPosition = At(h.Pos, 0.07f);
                Prim(PrimitiveType.Sphere, g, new Vector3(0, 0.08f, 0), new Vector3(0.16f, 0.16f, 0.16f), new Color(0.95f, 0.8f, 0.3f));
                Label(g, SpanishText.Hint(h.Kind), new Vector3(0, 0.45f, 0), 0.05f, new Color(0.95f, 0.85f, 0.4f));
            }
        }

        private void LateUpdate()
        {
            if (_v == null || _v.cam == null || _root == null) return;
            foreach (var f in _faces) if (f != null) f.rotation = _v.cam.transform.rotation;
            float bob = Mathf.Sin((Time.time - _t0) * 2.5f) * 0.04f;
            foreach (Transform p in _prizes) p.localPosition = new Vector3(p.localPosition.x, 0.1f + bob, p.localPosition.z);
        }
    }
}
