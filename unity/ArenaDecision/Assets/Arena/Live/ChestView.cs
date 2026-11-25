using System.Collections.Generic;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Grid;
using UnityEngine;

namespace ArenaDecision.Live
{
    /// <summary>What the board shows of the chest and its key, driven only by the match's events (no MatchState): pure logic, tested in EditMode.</summary>
    public sealed class ChestState
    {
        public Coord? Chest;     // null before it spawns and after it is opened
        public ChestContent Contents;
        public Coord? KeyCell;   // the key on the floor; null while carried or gone
        public int Carrier = -1; // fighter id carrying the key, else -1

        public static bool IsChestEvent(GameEventKind k) =>
            k == GameEventKind.ChestSpawned || k == GameEventKind.KeyTaken || k == GameEventKind.KeyDropped || k == GameEventKind.ChestOpened;

        /// <summary>Returns true when the event changed what is shown.</summary>
        public bool Apply(GameEvent e)
        {
            switch (e.Kind)
            {
                case GameEventKind.ChestSpawned:
                    Chest = e.To; KeyCell = e.From; Carrier = -1;
                    Contents = System.Enum.TryParse(e.Detail, out ChestContent c) ? c : ChestContent.Treasure;
                    return true;
                case GameEventKind.KeyTaken: Carrier = e.ActorId; KeyCell = null; return true;
                case GameEventKind.KeyDropped: Carrier = -1; KeyCell = e.To; return true;
                case GameEventKind.ChestOpened: Chest = null; KeyCell = null; Carrier = -1; return true;
                default: return false;
            }
        }

        public void Clear() { Chest = null; KeyCell = null; Carrier = -1; }
    }

    /// <summary>KayKit chest_gold on its cell and the key on its cell or floating over the carrier's head, both with a gentle glow. The chest pops and vanishes when opened.</summary>
    public sealed class ChestView : MonoBehaviour
    {
        public const float KeyHover = 2.35f; // above the nameplate (FighterView.PlateHeight)

        private ArenaView _v;
        private readonly ChestState _s = new ChestState();
        private Transform _root, _chest, _key;
        private Light _chestLight, _keyLight;
        private readonly List<KeyValuePair<Transform, float>> _vanishing = new List<KeyValuePair<Transform, float>>();
        private readonly Dictionary<Color, Material> _mats = new Dictionary<Color, Material>();
        private float _t0;

        public ChestState State => _s;
        public bool HasChest => _chest != null;
        public bool KeyOnFloor => _key != null && _s.Carrier < 0;

        public void Init(ArenaView v) { _v = v; }

        /// <summary>New match: nothing on the board.</summary>
        public void Reset()
        {
            if (_root != null) Destroy(_root.gameObject);
            _root = new GameObject("chest").transform; _root.SetParent(transform, false);
            _chest = _key = null; _chestLight = _keyLight = null; _vanishing.Clear(); _s.Clear(); _t0 = Time.time;
        }

        private Material Mat(Color c)
        {
            if (!_mats.TryGetValue(c, out var m)) _mats[c] = m = new Material(_v.lit) { color = c };
            return m;
        }

        private void OnDestroy() { foreach (var m in _mats.Values) Destroy(m); }

        private static Vector3 At(Coord c, float y) => new Vector3(c.X, y, c.Y);

        /// <summary>Plays a chest event on the board; other events are ignored.</summary>
        public void Apply(GameEvent e)
        {
            if (_root == null || !ChestState.IsChestEvent(e.Kind)) return;
            _s.Apply(e);
            if (e.Kind == GameEventKind.ChestSpawned)
            {
                Drop(ref _chest); Drop(ref _key);
                _chest = Build(true, out _chestLight, new Color(1f, 0.82f, 0.3f)); _chest.position = At(_s.Chest.Value, 0.05f);
                _key = Build(false, out _keyLight, new Color(0.7f, 0.95f, 1f));
            }
            else if (e.Kind == GameEventKind.ChestOpened)
            {
                if (_chest != null) _vanishing.Add(new KeyValuePair<Transform, float>(_chest, Time.time));
                _chest = null; _chestLight = null;
                Drop(ref _key);
            }
            Place();
        }

        private void Drop(ref Transform t) { if (t != null) Destroy(t.gameObject); t = null; }

        // Model (or a primitive stand-in) scaled to a footprint / size and sitting on y = 0 of its holder.
        private Transform Build(bool chest, out Light light, Color glow)
        {
            var holder = new GameObject(chest ? "chest" : "key").transform; holder.SetParent(_root, false);
            var art = _v != null ? _v.GetComponent<BoardPrefabs>() : null;
            var prefab = art == null ? null : chest ? art.chest : art.key;
            GameObject model;
            if (prefab != null)
            {
                model = Instantiate(prefab, holder);
                foreach (var c in model.GetComponentsInChildren<Collider>()) Destroy(c);
                foreach (var r in model.GetComponentsInChildren<Renderer>()) { if (art.material != null) r.sharedMaterial = art.material; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            }
            else
            {
                model = GameObject.CreatePrimitive(chest ? PrimitiveType.Cube : PrimitiveType.Cylinder);
                Destroy(model.GetComponent<Collider>());
                model.transform.SetParent(holder, false);
                model.transform.localScale = chest ? new Vector3(0.8f, 0.5f, 0.55f) : new Vector3(0.12f, 0.2f, 0.12f);
                model.transform.localPosition = new Vector3(0, chest ? 0.25f : 0.2f, 0);
                model.GetComponent<Renderer>().sharedMaterial = Mat(glow);
            }
            Fit(holder, model.transform, chest ? 0.85f : 0.5f);
            var lg = new GameObject("glow").AddComponent<Light>();
            lg.transform.SetParent(holder, false); lg.transform.localPosition = new Vector3(0, chest ? 0.9f : 0.3f, 0);
            lg.type = LightType.Point; lg.color = glow; lg.range = chest ? 2.6f : 1.6f; lg.intensity = 0.8f; lg.shadows = LightShadows.None;
            light = lg;
            return holder;
        }

        // Largest horizontal/vertical size = `size`, centred on the holder, bottom at its origin.
        private static void Fit(Transform holder, Transform model, float size)
        {
            var rs = model.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            float big = Mathf.Max(b.size.x, b.size.y, b.size.z);
            if (big > 0.0001f) model.localScale *= size / big;
            b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            model.position += holder.position - new Vector3(b.center.x, b.min.y, b.center.z);
        }

        // Where things stand right now (the carrier moves: LateUpdate follows).
        private void Place()
        {
            if (_key == null) return;
            if (_s.KeyCell.HasValue) _key.position = At(_s.KeyCell.Value, 0.25f);
            else if (_s.Carrier >= 0 && _v != null) _key.position = _v.FighterPosition(_s.Carrier) + new Vector3(0, KeyHover, 0);
        }

        private void LateUpdate()
        {
            if (_root == null) return;
            float t = Time.time - _t0, pulse = 0.8f + 0.25f * Mathf.Sin(t * 2.2f);
            if (_chestLight != null) _chestLight.intensity = pulse;
            if (_keyLight != null) _keyLight.intensity = pulse;
            if (_key != null)
            {
                Place();
                float bob = Mathf.Sin(t * 2.8f) * 0.06f;
                _key.position += new Vector3(0, bob, 0);
                _key.rotation = Quaternion.Euler(0, t * 90f, 0);
            }
            for (int i = _vanishing.Count - 1; i >= 0; i--)
            {
                var v = _vanishing[i];
                float k = (Time.time - v.Value) / 0.35f;
                if (v.Key == null || k >= 1f) { if (v.Key != null) Destroy(v.Key.gameObject); _vanishing.RemoveAt(i); continue; }
                v.Key.localScale = Vector3.one * (k < 0.3f ? 1f + k : 1.3f * (1f - (k - 0.3f) / 0.7f)); // a pop, then gone
            }
        }
    }
}
