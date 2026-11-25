using System.Collections.Generic;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Grid;
using UnityEngine;

namespace ArenaDecision.Live
{
    /// <summary>Placeholder 3D arena: green floor tiles, grey walls, coloured capsules with nameplate, emblem and HP bar.</summary>
    public sealed class ArenaView : MonoBehaviour
    {
        // Assigned by ArenaEditorTools.BuildLiveScene so the shaders and font ship in the player.
        public Camera cam;
        public Material lit;
        public Material sprite;
        public Font font;

        private static readonly Color FloorA = Palette.Hex("#3f7d3a"), FloorB = Palette.Hex("#4c9145"), Wall = Palette.Hex("#6b7280");
        private const float FlashTime = 0.4f, DieTime = 0.6f;

        private sealed class Body
        {
            public Transform Root, Capsule, HpFill;
            public Renderer Renderer;
            public SpriteRenderer HpFillSprite;
            public TextMesh Warn;
            public Color Color;
            public Vector3 From, To;
            public float MoveT0, MoveDur, FlashT0 = -99, DieT0 = float.PositiveInfinity;
        }

        private readonly List<Body> _bodies = new List<Body>();
        private readonly List<KeyValuePair<float, TextMesh>> _numbers = new List<KeyValuePair<float, TextMesh>>();
        private Sprite _white;
        private readonly Dictionary<Color, Material> _mats = new Dictionary<Color, Material>(); // shared per color: no material per tile or per match
        private MaterialPropertyBlock _mpb; // created lazily: not allowed in a field initializer

        private Material Mat(Color c)
        {
            if (!_mats.TryGetValue(c, out var m)) _mats[c] = m = new Material(lit) { color = c };
            return m;
        }

        private void Tint(Renderer r, Color c) { if (_mpb == null) _mpb = new MaterialPropertyBlock(); _mpb.SetColor("_Color", c); r.SetPropertyBlock(_mpb); }

        private void OnDestroy() { foreach (var m in _mats.Values) Destroy(m); }

        /// <summary>Column letter / row number of a board edge label: the same convention as Coord.Name.</summary>
        public static string ColumnLabel(int x) => new Coord(x, 0).Name.Substring(0, 1);
        public static string RowLabel(int y) => new Coord(0, y).Name.Substring(1);

        /// <summary>`dockRight`: a side panel covers the right part of the screen (human choice), so the board is shifted left of it.</summary>
        public void Build(ArenaMap map, string[] names, Coord[] positions, bool dockRight = false)
        {
            Clear();
            if (!_rotKnown) { _overviewRot = cam.transform.rotation; _rotKnown = true; } // the scene's isometric rotation, before any player view
            cam.transform.rotation = _overviewRot; // labels below are created facing it
            if (_white == null) _white = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4);
            for (int x = 0; x < map.Size; x++)
            for (int y = 0; y < map.Height; y++)
            {
                bool wall = map.IsWall(new Coord(x, y));
                var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
                c.transform.SetParent(transform);
                c.transform.localScale = wall ? new Vector3(1f, 1.2f, 1f) : new Vector3(1f, 0.1f, 1f);
                c.transform.position = new Vector3(x, wall ? 0.6f : 0f, y);
                var r = c.GetComponent<Renderer>();
                r.sharedMaterial = Mat(wall ? Wall : (x + y) % 2 == 0 ? FloorA : FloorB);
            }
            for (int i = 0; i < names.Length; i++) _bodies.Add(NewBody(i, names[i], positions[i]));
            AddBoardLabels(map);

            _t0 = -99;
            _map = map; _twoRows = names.Length > 4; _dock = dockRight;
            _maxName = 0;
            foreach (var n in names) _maxName = Mathf.Max(_maxName, n.Length + 4); // "[P] " prefix
            FitCamera();
        }

        // HUD sizes in UI reference px (1920x1080 reference): estimates until HudView reports the measured layout through Refit.
        private const float TopRef = 110f, TopRef2Rows = 170f, CardRef = 225f, PanelRef = 608f; // PanelRef: choice panel 600 + 8 margin
        private ArenaMap _map;
        private bool _twoRows, _dock;
        private int _maxName; // longest nameplate in characters
        private float _topF = -1, _bottomF = -1, _panelF = -1; // measured HUD fractions of the screen; -1 = not measured yet

        /// <summary>HudView layout changed: fractions of the screen taken by the scoreboard (top), the model card (bottom) and the choice panel (right, only used while a human is seated).</summary>
        public void Refit(float top, float bottom, float panel)
        {
            if (top > 0) _topF = top;
            if (bottom > 0) _bottomF = bottom;
            if (panel > 0) _panelF = panel;
            if (_map != null) FitCamera();
        }

        private struct Pose { public Vector3 Pos; public Quaternion Rot; public float Size; }

        private const float CamTime = 0.6f, PlayerPitch = 50f, PlayerCells = 7.5f; // 7 cells around the fighter + half of its own
        private Quaternion _overviewRot = Quaternion.identity;
        private bool _rotKnown;
        private Pose _over, _from;
        private int _follow = -1; // fighter the camera follows (player view), -1 = overview
        private float _t0 = -99;
        private readonly List<Transform> _faces = new List<Transform>(); // texts and bars that always face the camera, whatever its yaw

        /// <summary>Player view: north up, steeper pitch, centred on the fighter and following its moves, kept left of the choice panel. Animated.</summary>
        public void SetPlayerView(int fighterId) => MoveCamera(fighterId);

        /// <summary>The whole board in the isometric view. Animated.</summary>
        public void SetOverview() => MoveCamera(-1);

        private void MoveCamera(int follow)
        {
            if (_map == null || _follow == follow) return;
            _from = new Pose { Pos = cam.transform.position, Rot = cam.transform.rotation, Size = cam.orthographicSize };
            _follow = follow; _t0 = Time.time;
        }

        /// <summary>Camera for a point of the ground: the screen area the HUD leaves free is centred on it (plus `above` for what stands over the ground).</summary>
        private Pose Frame(Vector3 centre, Quaternion rot, float size, float above, float top, float bottom, float panel)
        {
            float lift = 0.5f - (top + 1f - bottom) / 2f; // the free band's centre is above (+) or below the screen centre
            var fwd = rot * Vector3.forward;
            return new Pose
            {
                Rot = rot, Size = size,
                Pos = centre - fwd * 40f + rot * Vector3.up * (above / 2f - lift * 2f * size) + rot * Vector3.right * (panel * size * cam.aspect),
            };
        }

        private void HudFractions(out float top, out float bottom, out float panel)
        {
            float w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
            float scale = Mathf.Sqrt(w * h / (1920f * 1080f)); // UI scale of PanelSettings: reference 1920x1080, match 0.5
            top = _topF >= 0 ? _topF : (_twoRows ? TopRef2Rows : TopRef) * scale / h;
            bottom = _bottomF >= 0 ? _bottomF : CardRef * scale / h;
            panel = !_dock ? 0f : _panelF >= 0 ? _panelF : PanelRef * scale / w; // fraction of the screen width under the choice panel
        }

        /// <summary>Overview: orthographic camera (rotation set by the scene, 30°/45°) framing the board in the screen area the HUD leaves free: below the scoreboard, above the card and left of the choice panel.</summary>
        private void FitCamera()
        {
            var map = _map;
            HudFractions(out float top, out float bottom, out float panel);
            float side = Mathf.Max(map.Size, map.Height) + 2f;    // + coordinate labels and the north marker
            const float above = 2.2f;                              // nameplates stand above the ground: extra height on top only
            float needV = 0.7071f * side + above;
            float orthoV = needV / (2f * (1f - top - bottom));
            float halfPlate = 0.135f * _maxName;                   // half the widest nameplate: ~0.27 world units per character
            float orthoH = (0.7071f * side + halfPlate) / (cam.aspect * (1f - panel));
            float size = Mathf.Max(orthoV, orthoH) * 1.03f;
            _over = Frame(new Vector3((map.Size - 1) / 2f, 0.5f, (map.Height - 1) / 2f), _overviewRot, size, above, top, bottom, panel);
            ApplyCamera();
        }

        private Pose PlayerPose()
        {
            HudFractions(out float top, out float bottom, out float panel);
            float sin = Mathf.Sin(PlayerPitch * Mathf.Deg2Rad);
            const float plate = 2.05f; // the northern row's nameplates stand this high: room in the size, the ground stays centred
            float size = Mathf.Max((PlayerCells * sin * 1.03f + plate * Mathf.Cos(PlayerPitch * Mathf.Deg2Rad)) / (1f - top - bottom), PlayerCells / (cam.aspect * (1f - panel)) * 1.03f); // ≥ 7 cells each way in the free area
            var at = _bodies[_follow].Root.position;
            return Frame(new Vector3(at.x, 0f, at.z), Quaternion.Euler(PlayerPitch, 0f, 0f), size, 0f, top, bottom, panel);
        }

        /// <summary>Eases the camera towards its goal (overview, or the followed fighter, which keeps moving).</summary>
        private void ApplyCamera()
        {
            if (_map == null) return;
            var goal = _follow >= 0 && _follow < _bodies.Count ? PlayerPose() : _over;
            float m = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.time - _t0) / CamTime));
            var t = cam.transform;
            if (m >= 1f) { t.SetPositionAndRotation(goal.Pos, goal.Rot); cam.orthographicSize = goal.Size; return; }
            t.SetPositionAndRotation(Vector3.Lerp(_from.Pos, goal.Pos, m), Quaternion.Slerp(_from.Rot, goal.Rot, m));
            cam.orthographicSize = Mathf.Lerp(_from.Size, goal.Size, m);
        }

        // Column letters on the south edge, row numbers on the west edge (both face the camera), and an «N» with an arrow on the north edge.
        private void AddBoardLabels(ArenaMap map)
        {
            var grey = new Color(0.92f, 0.94f, 0.97f);
            for (int x = 0; x < map.Size; x++) AddText(transform, ColumnLabel(x), new Vector3(x, 0.3f, -0.95f), 0.084f, grey);
            for (int y = 0; y < map.Height; y++) AddText(transform, RowLabel(y), new Vector3(-0.95f, 0.3f, y), 0.084f, grey);

            var gold = new Color(1f, 0.85f, 0.3f);
            float cx = (map.Size - 1) / 2f, edge = map.Height - 0.5f; // z of the north edge
            AddBar3D(new Vector3(cx, 0.06f, edge + 0.3f), new Vector3(0.1f, 0.04f, 0.6f), 0f, gold);                        // shaft, pointing +Z (north)
            AddBar3D(new Vector3(cx - 0.11f, 0.06f, edge + 0.49f), new Vector3(0.1f, 0.04f, 0.34f), 45f, gold);            // arrow head
            AddBar3D(new Vector3(cx + 0.11f, 0.06f, edge + 0.49f), new Vector3(0.1f, 0.04f, 0.34f), -45f, gold);
            AddText(transform, "↑", new Vector3(cx, 0.35f, edge + 1.05f), 0.126f, gold).fontStyle = FontStyle.Bold;
        }

        private void AddBar3D(Vector3 pos, Vector3 scale, float yaw, Color c)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform);
            go.transform.position = pos; go.transform.localScale = scale; go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            go.GetComponent<Renderer>().sharedMaterial = Mat(c);
        }

        /// <summary>Removes tiles, capsules and floating numbers of the previous match.</summary>
        public void Clear()
        {
            foreach (Transform t in transform) Object.Destroy(t.gameObject);
            _bodies.Clear(); _numbers.Clear(); _faces.Clear(); _follow = -1; _map = null;
        }

        private Body NewBody(int id, string name, Coord at)
        {
            var b = new Body { Color = Palette.ForSeat(id) };
            b.Root = new GameObject(name).transform;
            b.Root.SetParent(transform);
            b.Root.position = b.From = b.To = Pos(at);

            var cap = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Object.Destroy(cap.GetComponent<Collider>());
            b.Capsule = cap.transform;
            b.Capsule.SetParent(b.Root, false);
            b.Capsule.localPosition = new Vector3(0, 0.65f, 0);
            b.Capsule.localScale = new Vector3(0.6f, 0.6f, 0.6f);
            b.Renderer = cap.GetComponent<Renderer>();
            b.Renderer.sharedMaterial = lit;
            Tint(b.Renderer, b.Color);

            // Nameplate: emblem (initial) + name, always visible.
            AddText(b.Root, "[" + name.Substring(0, 1) + "] " + name, new Vector3(0, 2.05f, 0), 0.077f, Color.white);

            var bar = new GameObject("hp").transform;
            bar.SetParent(b.Root, false);
            bar.localPosition = new Vector3(0, 1.7f, 0);
            bar.rotation = cam.transform.rotation; _faces.Add(bar);
            AddBar(bar, new Vector3(0, 0, 0.01f), new Vector3(1f, 0.14f, 1f), new Color(0.1f, 0.1f, 0.12f), 0);
            b.HpFillSprite = AddBar(bar, Vector3.zero, new Vector3(1f, 0.14f, 1f), Color.white, 1);
            b.HpFill = b.HpFillSprite.transform;
            b.Warn = AddText(bar, "!", new Vector3(0.62f, 0, 0), 0.098f, Palette.Danger); // ❗ is not in the legacy font
            b.Warn.fontStyle = FontStyle.Bold;
            b.Warn.gameObject.SetActive(false);
            return b;
        }

        private SpriteRenderer AddBar(Transform parent, Vector3 local, Vector3 scale, Color c, int order)
        {
            var go = new GameObject("bar");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localScale = scale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _white; sr.sharedMaterial = sprite; sr.color = c; sr.sortingOrder = order;
            return sr;
        }

        private TextMesh AddText(Transform parent, string s, Vector3 local, float size, Color c)
        {
            var go = new GameObject("text");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.rotation = cam.transform.rotation; _faces.Add(go.transform);
            var t = go.AddComponent<TextMesh>();
            t.font = font; t.fontSize = 64; t.characterSize = size; t.anchor = TextAnchor.MiddleCenter;
            t.text = s; t.color = c;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            return t;
        }

        private static Vector3 Pos(Coord c) => new Vector3(c.X, 0.05f, c.Y);

        public void SetHp(FighterSnap[] snap)
        {
            for (int i = 0; i < snap.Length && i < _bodies.Count; i++)
            {
                var b = _bodies[i];
                int max = RulesConfig.Default.MaxHp;
                float f = Mathf.Clamp01(snap[i].Hp / (float)max);
                b.HpFill.localScale = new Vector3(f, 0.14f, 1f);
                b.HpFill.localPosition = new Vector3((f - 1f) / 2f, 0, 0);
                b.HpFillSprite.color = Palette.HpBar(snap[i].Hp, max);
                b.Warn.gameObject.SetActive(snap[i].Alive && Palette.HpWarning(snap[i].Hp, max));
            }
        }

        public void Slide(int id, Coord to, float dur)
        {
            var b = _bodies[id];
            b.From = b.Root.position; b.To = Pos(to); b.MoveT0 = Time.time; b.MoveDur = dur;
        }

        public void Damage(int id, int amount)
        {
            var b = _bodies[id];
            b.FlashT0 = Time.time;
            var n = AddText(transform, "-" + amount, b.Root.position + new Vector3(0, 1.3f, 0), 0.112f, Palette.Danger);
            _numbers.Add(new KeyValuePair<float, TextMesh>(Time.time, n));
        }

        public void Eliminate(int id) => _bodies[id].DieT0 = Time.time;

        // After the bodies' slide: the camera follows the fighter's position of this very frame.
        private void LateUpdate()
        {
            ApplyCamera();
            for (int i = _faces.Count - 1; i >= 0; i--)
            {
                if (_faces[i] == null) _faces.RemoveAt(i); // a floating damage number that expired
                else _faces[i].rotation = cam.transform.rotation;
            }
        }

        private void Update()
        {
            float now = Time.time;
            foreach (var b in _bodies)
            {
                if (!b.Root.gameObject.activeSelf) continue;
                float m = b.MoveDur > 0 ? Mathf.Clamp01((now - b.MoveT0) / b.MoveDur) : 1f;
                b.Root.position = Vector3.Lerp(b.From, b.To, Mathf.SmoothStep(0, 1, m));

                float fl = (now - b.FlashT0) / FlashTime;
                var col = fl >= 0 && fl < 1 ? Color.Lerp(Color.white, b.Color, fl) : b.Color;

                float d = (now - b.DieT0) / DieTime;
                if (d >= 0)
                {
                    if (d >= 1) { b.Root.gameObject.SetActive(false); continue; }
                    b.Capsule.localRotation = Quaternion.Euler(0, 0, 90f * d);         // falls
                    b.Capsule.localPosition = new Vector3(0, 0.65f - 0.9f * d, 0);    // sinks out of sight
                    col = Color.Lerp(col, new Color(0.15f, 0.15f, 0.15f), d);         // fades to dark
                }
                Tint(b.Renderer, col);
            }
            for (int i = _numbers.Count - 1; i >= 0; i--)
            {
                float t = (now - _numbers[i].Key) / FlashTime;
                var tm = _numbers[i].Value;
                if (t >= 1) { Object.Destroy(tm.gameObject); _numbers.RemoveAt(i); continue; }
                tm.transform.position += Vector3.up * Time.deltaTime * 1.5f;
                var c = tm.color; c.a = 1f - t; tm.color = c;
            }
        }
    }
}
