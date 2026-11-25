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

    /// <summary>Prizes, traps and hint marks: KayKit models plus a code-built gem, tinted floor decals and small floor icons.</summary>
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


        // Art map (tested): which model/icon draws each kind.
        public static string PrizeModel(PrizeKind k) => k == PrizeKind.Crystal ? "gem" : k == PrizeKind.Potion ? "bottle_A_green" : "bottle_B_green";
        public static string PotionModel => PrizeModel(PrizeKind.Potion);
        public static string EnergyModel => PrizeModel(PrizeKind.Energy);
        public static string HintIcon(TrapKind k) => k == TrapKind.Spikes ? "crack" : k == TrapKind.Poison ? "puff" : "swirl";

        private ArenaView _v;
        private PickupPrefabs _art;
        private Mesh _gem;
        private Transform _root, _prizes, _traps;
        private readonly Dictionary<Coord, GameObject> _prizeAt = new Dictionary<Coord, GameObject>();
        private readonly Dictionary<Color, Material> _mats = new Dictionary<Color, Material>();
        private readonly List<Transform> _faces = new List<Transform>(); // trap letters, facing the camera
        private MaterialPropertyBlock _mpb;
        private Material _flatYellow;
        private Sprite _glow, _beam, _ring;
        private Texture2D[] _texs;
        private readonly List<Transform> _bobs = new List<Transform>(), _spins = new List<Transform>(), _pulses = new List<Transform>();
        private readonly List<float> _bobY = new List<float>(), _pulseBase = new List<float>();
        private readonly Dictionary<Coord, Transform> _bobAt = new Dictionary<Coord, Transform>();
        private string _trapKey = "";
        private float _t0;

        public void Init(ArenaView v) { _v = v; _art = v.GetComponent<PickupPrefabs>(); }

        private Material Mat(Color c)
        {
            if (!_mats.TryGetValue(c, out var m)) _mats[c] = m = new Material(_v.lit) { color = c };
            return m;
        }

        private void OnDestroy() { foreach (var m in _mats.Values) Destroy(m); if (_flatYellow != null) Destroy(_flatYellow); if (_gem != null) Destroy(_gem); if (_texs != null) foreach (var t in _texs) Destroy(t); if (_glow != null) Destroy(_glow); if (_beam != null) Destroy(_beam); if (_ring != null) Destroy(_ring); }

        /// <summary>New match: forgets every prize, trap and hint.</summary>
        public void Reset()
        {
            if (_root != null) { _root.gameObject.SetActive(false); Destroy(_root.gameObject); }
            _root = new GameObject("pickups").transform; _root.SetParent(transform, false);
            _prizes = new GameObject("prizes").transform; _prizes.SetParent(_root, false);
            _traps = new GameObject("traps").transform; _traps.SetParent(_root, false);
            _prizeAt.Clear(); _bobAt.Clear(); _bobs.Clear(); _bobY.Clear(); _spins.Clear(); _pulses.Clear(); _pulseBase.Clear(); _faces.Clear(); _trapKey = ""; _t0 = Time.time;
        }

        public void Snap(IReadOnlyDictionary<Coord, PrizeKind> prizes)
        {
            Reset();
            foreach (var prize in prizes) SpawnPrize(prize.Key, prize.Value);
        }

        private GameObject Prim(PrimitiveType t, Transform parent, Vector3 pos, Vector3 scale, Color c)
        {
            var go = GameObject.CreatePrimitive(t);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>(); r.sharedMaterial = Mat(c); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        /// <summary>A KayKit model instance with the atlas material (or `mat`), no colliders, no shadows, optionally tinted.</summary>
        private GameObject Model(GameObject prefab, Transform parent, Vector3 pos, float scale, Material mat = null, Color? tint = null)
        {
            var go = Instantiate(prefab, parent);
            go.transform.localPosition = pos; go.transform.localScale = Vector3.one * scale;
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterial = mat != null ? mat : _art.material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (tint.HasValue) { _mpb.SetColor("_Color", tint.Value); r.SetPropertyBlock(_mpb); }
            }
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

        // Low-poly gem: an octahedron with flat faces.
        private Mesh Gem()
        {
            if (_gem != null) return _gem;
            Vector3[] p = { Vector3.up * 1.3f, Vector3.right, Vector3.forward, Vector3.left, Vector3.back, Vector3.down * 1.3f };
            int[][] f = { new[] { 0, 2, 1 }, new[] { 0, 3, 2 }, new[] { 0, 4, 3 }, new[] { 0, 1, 4 }, new[] { 5, 1, 2 }, new[] { 5, 2, 3 }, new[] { 5, 3, 4 }, new[] { 5, 4, 1 } };
            var vs = new List<Vector3>(); var ts = new List<int>();
            foreach (var t in f) foreach (var i in t) { ts.Add(vs.Count); vs.Add(p[i]); }
            _gem = new Mesh { name = "gem", vertices = vs.ToArray(), triangles = ts.ToArray() };
            _gem.RecalculateNormals(); _gem.RecalculateBounds();
            return _gem;
        }

        // Soft sprites built once: radial glow, vertical beam fade, thin ring.
        private void MakeSprites()
        {
            if (_glow != null) return;
            Texture2D T(int w, int h, System.Func<float, float, float> a)
            {
                var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) t.SetPixel(x, y, new Color(1, 1, 1, a((x + 0.5f) / w, (y + 0.5f) / h)));
                t.Apply(); return t;
            }
            var g = T(64, 64, (u, v) => Mathf.Pow(Mathf.Clamp01(1f - 2f * Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f))), 1.5f));
            var b = T(16, 64, (u, v) => Mathf.Clamp01(1f - Mathf.Abs(u - 0.5f) * 2f) * (1f - v) * Mathf.Clamp01(v * 12f));
            var r = T(64, 64, (u, v) => { float d = 2f * Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)); return Mathf.Clamp01(1f - Mathf.Abs(d - 0.8f) * 7f) * 0.9f + (d < 0.8f ? 0.18f * (1f - d) : 0f); });
            _texs = new[] { g, b, r };
            _glow = Sprite.Create(g, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 64);
            _beam = Sprite.Create(b, new Rect(0, 0, 16, 64), new Vector2(0.5f, 0f), 64); // pivot at the foot: 1 unit tall at scale 1
            _ring = Sprite.Create(r, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 64);
        }

        private SpriteRenderer Spr(Sprite s, Transform parent, Vector3 pos, Vector3 scale, Color c, Quaternion rot, int order)
        {
            var go = new GameObject("fx"); go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = scale; go.transform.localRotation = rot;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = s; sr.sharedMaterial = _v.sprite; sr.color = c; sr.sortingOrder = order;
            return sr;
        }

        private static readonly Quaternion Flat = Quaternion.Euler(90, 0, 0);

        // Soft glow on the floor and a thin light beam (two crossed quads) so a prize reads from the overview.
        private void Glow(Transform g, Color c, float beamH)
        {
            MakeSprites();
            Spr(_glow, g, new Vector3(0, 0.02f, 0), Vector3.one * 1.25f, new Color(c.r, c.g, c.b, 0.7f), Flat, -3);
            for (int i = 0; i < 2; i++) Spr(_beam, g, new Vector3(0, 0.02f, 0), new Vector3(0.9f, beamH, 1f), new Color(c.r, c.g, c.b, 0.6f), Quaternion.Euler(0, 90f * i, 0), -2);
        }

        public void SpawnPrize(Coord at, PrizeKind kind)
        {
            if (_root == null || _prizeAt.ContainsKey(at)) return; // initial prizes arrive as events and are also in the state: idempotent
            var g = new GameObject(kind.ToString()).transform;
            g.SetParent(_prizes, false); g.localPosition = At(at, 0.05f);
            var bob = new GameObject("bob").transform; bob.SetParent(g, false);
            string model = PrizeModel(kind);
            float y;
            if (model == "gem")
            {
                Glow(g, new Color(0.3f, 0.95f, 1f), 1.7f);
                Prim(PrimitiveType.Cylinder, g, new Vector3(0, 0.07f, 0), new Vector3(0.46f, 0.07f, 0.46f), new Color(0.45f, 0.45f, 0.5f)); // stone pedestal
                Prim(PrimitiveType.Cylinder, g, new Vector3(0, 0.15f, 0), new Vector3(0.34f, 0.02f, 0.34f), new Color(0.62f, 0.62f, 0.68f));
                y = 0.67f; // bob ±0.05 keeps the tip above the pedestal cap (0.17)
                var gem = new GameObject("spin"); gem.transform.SetParent(bob, false); gem.transform.localScale = Vector3.one * 0.34f;
                gem.AddComponent<MeshFilter>().sharedMesh = Gem();
                var r = gem.AddComponent<MeshRenderer>(); r.sharedMaterial = Mat(new Color(0.2f, 0.9f, 1f)); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _spins.Add(gem.transform);
            }
            else
            {
                bool potion = kind == PrizeKind.Potion;
                Glow(g, potion ? new Color(0.35f, 1f, 0.4f) : new Color(1f, 0.9f, 0.2f), 1.5f);
                Prim(PrimitiveType.Cylinder, g, new Vector3(0, 0.03f, 0), new Vector3(0.5f, 0.03f, 0.5f), potion ? new Color(0.2f, 0.7f, 0.3f) : new Color(0.85f, 0.7f, 0.1f)); // glowing base
                y = 0.11f; // bob ±0.05 keeps the foot above the base disk (0.06)
                if (_art != null && _art.potion != null && _art.energy != null)
                {
                    if (potion) Model(_art.potion, bob, Vector3.zero, 1.15f);
                    else
                    {
                        if (_flatYellow == null) _flatYellow = new Material(_art.material) { mainTexture = null, color = new Color(1f, 0.85f, 0.1f) };
                        Model(_art.energy, bob, Vector3.zero, 0.9f, _flatYellow);
                    }
                }
                else Prim(PrimitiveType.Cylinder, bob, new Vector3(0, 0.3f, 0), new Vector3(0.4f, 0.3f, 0.4f), potion ? new Color(0.25f, 0.85f, 0.3f) : new Color(1f, 0.9f, 0.1f));
            }
            bob.localPosition = new Vector3(0, y, 0);
            _bobs.Add(bob); _bobY.Add(y); _bobAt[at] = bob;
            _prizeAt[at] = g.gameObject;
        }

        public void TakePrize(Coord at)
        {
            if (_bobAt.TryGetValue(at, out var b))
            {
                int i = _bobs.IndexOf(b); if (i >= 0) { _bobs.RemoveAt(i); _bobY.RemoveAt(i); }
                _spins.RemoveAll(x => x == null || x.parent == b); _bobAt.Remove(at);
            }
            if (_prizeAt.TryGetValue(at, out var g)) { if (g != null) Destroy(g); _prizeAt.Remove(at); }
        }

        private static readonly Color HiddenTint = new Color(0.5f, 0.5f, 0.55f), RedTint = new Color(1f, 0.35f, 0.3f), DetectedTint = new Color(0.78f, 0.5f, 1f);
        private static readonly Color Crack = new Color(0.1f, 0.08f, 0.08f), Puff = new Color(0.35f, 0.9f, 0.3f), Swirl = new Color(0.35f, 0.4f, 0.75f);
        private static string Letter(TrapKind k) => k == TrapKind.Spikes ? "P" : k == TrapKind.Poison ? "V" : "A"; // pinchos, veneno, agotamiento

        /// <summary>Small floor icons of the kind: crack (spikes), green puff (poison), grey swirl (exhaustion). `s` scales it.</summary>
        private void Icon(string name, Transform parent, Vector3 at, float s)
        {
            var g = new GameObject(name).transform; g.SetParent(parent, false); g.localPosition = at;
            if (name == "crack")
                for (int i = 0; i < 3; i++)
                    Prim(PrimitiveType.Cube, g, new Vector3((i - 1) * 0.15f * s, 0, (i % 2 == 0 ? 0.04f : -0.04f) * s), new Vector3(0.22f * s, 0.012f, 0.045f * s), Crack).transform.localRotation = Quaternion.Euler(0, i == 1 ? -50f : 25f, 0);
            else if (name == "puff")
            {
                Prim(PrimitiveType.Sphere, g, Vector3.zero, new Vector3(0.2f * s, 0.02f, 0.2f * s), Puff); // flat blotches: a mark, not an object
                Prim(PrimitiveType.Sphere, g, new Vector3(0.11f * s, 0, 0.05f * s), new Vector3(0.13f * s, 0.02f, 0.13f * s), Puff);
                Prim(PrimitiveType.Sphere, g, new Vector3(-0.09f * s, 0, -0.06f * s), new Vector3(0.11f * s, 0.02f, 0.11f * s), Puff);
            }
            else // swirl: a short spiral of flat beads
                for (int i = 0; i < 8; i++)
                {
                    float a = i * 0.8f, r = (0.04f + 0.022f * i) * s;
                    Prim(PrimitiveType.Sphere, g, new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r), new Vector3(0.09f * s, 0.02f, 0.09f * s), Swirl);
                }
        }

        /// <summary>The floor decal under a trap: a KayKit floor tile slightly smaller than the cell, tinted.</summary>
        private void Decal(Transform g, Color tint)
        {
            if (_art != null && _art.tile != null) Model(_art.tile, g, new Vector3(0, 0.035f, 0), 0.47f, null, tint);
            else Prim(PrimitiveType.Cube, g, new Vector3(0, 0.04f, 0), new Vector3(0.9f, 0.02f, 0.9f), tint * new Color(0.3f, 0.3f, 0.3f, 1f));
        }

        private void Pulse(Transform t, float baseScale) { _pulses.Add(t); _pulseBase.Add(baseScale); }

        // Poison: a green puddle (flat blobs) with a slow pulse.
        private void Puddle(Transform g)
        {
            var p = new GameObject("puddle").transform; p.SetParent(g, false); p.localPosition = new Vector3(0, 0.065f, 0);
            Prim(PrimitiveType.Sphere, p, Vector3.zero, new Vector3(0.7f, 0.02f, 0.62f), new Color(0.25f, 0.8f, 0.2f));
            Prim(PrimitiveType.Sphere, p, new Vector3(0.22f, 0.005f, 0.18f), new Vector3(0.28f, 0.02f, 0.26f), new Color(0.35f, 0.9f, 0.25f));
            Prim(PrimitiveType.Sphere, p, new Vector3(-0.2f, 0.005f, 0.2f), new Vector3(0.22f, 0.02f, 0.24f), new Color(0.35f, 0.9f, 0.25f));
            Pulse(p, 1f);
        }

        // Exhaustion: a grey-violet fog ring with a slow pulse.
        private void Fog(Transform g)
        {
            MakeSprites();
            var f = Spr(_ring, g, new Vector3(0, 0.07f, 0), Vector3.one * 0.95f, new Color(0.62f, 0.55f, 0.8f, 0.95f), Flat, -2);
            Pulse(f.transform, 0.95f);
        }

        private void SpikeMesh(Transform g, bool red)
        {
            if (_art == null || _art.spikes == null) { Icon("crack", g, new Vector3(0, 0.08f, 0), 1.5f); return; }
            var go = Model(_art.spikes, g, Vector3.zero, 0.23f, null, red ? RedTint : (Color?)null);
            go.transform.localScale = new Vector3(0.23f, 0.42f, 0.23f); // tall spikes that clearly protrude
            Bounds b = default; bool any = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (r.name != "spikes") { r.enabled = false; continue; }
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            if (any) go.transform.position += new Vector3(g.position.x - b.center.x, g.position.y + 0.075f - b.min.y, g.position.z - b.center.z);
        }

        /// <summary>Redraws traps and hints when what is visible changes. `humanPos` only matters with a human seated (hints within HintRange steps of it). Returns how many hints are visible (the HUD legend shows only then).</summary>
        public int SetTraps(IReadOnlyList<TrapSnap> traps, int humanId, Coord humanPos, ArenaMap map, int hintRange, Coord? blocked)
        {
            if (_root == null) return 0;
            int[,] dist = humanId >= 0 ? MapGenerator.Distances(map, humanPos, blocked) : null;
            var tr = VisibleTraps(traps, humanId);
            var hs = VisibleHints(traps, humanId, dist, hintRange);
            var key = string.Join(";", tr.ConvertAll(t => t.Pos.Name + t.Kind + t.Triggered + t.Known + t.Mask)) + "|" + string.Join(";", hs.ConvertAll(h => h.Pos.Name + h.Kind));
            if (key == _trapKey) return hs.Count;
            _trapKey = key;
            foreach (Transform c in _traps) Destroy(c.gameObject);
            _faces.Clear(); _pulses.Clear(); _pulseBase.Clear();
            foreach (var t in tr)
            {
                var g = new GameObject("trap").transform; g.SetParent(_traps, false); g.localPosition = At(t.Pos, 0f);
                Decal(g, t.Triggered ? RedTint : t.Known ? DetectedTint : HiddenTint);
                if (t.Known)
                {
                    if (t.Kind == TrapKind.Spikes) SpikeMesh(g, t.Triggered); else if (t.Kind == TrapKind.Poison) Puddle(g); else Fog(g);
                    Label(g, Letter(t.Kind), new Vector3(0, 0.5f, 0), 0.1f, Color.white);
                }
                for (int s = 0; s < 8; s++) // detector marks: one small cube per seat that detected it, in that seat's colour
                    if ((t.Mask >> s & 1) == 1) Prim(PrimitiveType.Cube, g, new Vector3(-0.24f + 0.16f * (s % 4), 0.068f, -0.32f + 0.14f * (s / 4)), new Vector3(0.09f, 0.02f, 0.09f), Palette.ForSeat(s));
            }
            foreach (var h in hs)
            {
                var g = new GameObject("hint").transform; g.SetParent(_traps, false); g.localPosition = At(h.Pos, 0.06f);
                Icon(HintIcon(h.Kind), g, Vector3.zero, 1.4f);
            }
            return hs.Count;
        }

        private void LateUpdate()
        {
            if (_v == null || _v.cam == null || _root == null) return;
            foreach (var f in _faces) if (f != null) f.rotation = _v.cam.transform.rotation;
            float t = Time.time - _t0, bob = Mathf.Sin(t * 2.5f) * 0.05f;
            for (int i = 0; i < _bobs.Count; i++) if (_bobs[i] != null) { var p = _bobs[i].localPosition; _bobs[i].localPosition = new Vector3(p.x, _bobY[i] + bob, p.z); }
            var rot = Quaternion.Euler(0, t * 70f, 0);
            for (int i = 0; i < _spins.Count; i++) if (_spins[i] != null) _spins[i].localRotation = rot;
            float pulse = 1f + 0.08f * Mathf.Sin(t * 1.6f);
            for (int i = 0; i < _pulses.Count; i++) if (_pulses[i] != null) _pulses[i].localScale = Vector3.one * _pulseBase[i] * pulse;
        }
    }
}
