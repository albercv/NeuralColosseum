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

        public void Clear() { Chest = null; KeyCell = null; Carrier = -1; Contents = default; }
        public ChestState Copy() => (ChestState)MemberwiseClone();

        public void CopyFrom(ChestState state)
        {
            Chest = state.Chest; Contents = state.Contents; KeyCell = state.KeyCell; Carrier = state.Carrier;
        }
    }

    /// <summary>KayKit chest_gold on its cell and the key on its cell or floating over the carrier's head, both with a gentle glow. The chest pops and vanishes when opened.</summary>
    public sealed class ChestView : MonoBehaviour
    {
        private const float KeySize = 0.7f, KeyBob = 0.06f, CarriedScale = 0.6f;
        public const float KeyHover = FighterView.PlateHeight + 0.05f; // just above the carrier's nameplate, never over its HP bar or name
        public const float KeyTop = KeyHover + KeySize * CarriedScale + KeyBob; // CameraRig keeps this much headroom

        private ArenaView _v;
        private readonly ChestState _s = new ChestState();
        private Transform _root, _chest, _key;
        private Light _chestLight;
        private readonly List<KeyValuePair<Transform, float>> _vanishing = new List<KeyValuePair<Transform, float>>();
        private Material _chestFallback, _keyMaterial;
        private float _t0;

        public ChestState State => _s;
        public bool HasChest => _chest != null;
        public bool KeyOnFloor => _key != null && _s.Carrier < 0;

        public void Init(ArenaView v) { _v = v; }

        /// <summary>New match: nothing on the board.</summary>
        public void Reset()
        {
            if (_root != null) { _root.gameObject.SetActive(false); Destroy(_root.gameObject); }
            _root = new GameObject("chest").transform; _root.SetParent(transform, false);
            _chest = _key = null; _chestLight = null; _vanishing.Clear(); _s.Clear(); _t0 = Time.time;
        }

        private void OnDestroy()
        {
            if (_chestFallback != null) Destroy(_chestFallback);
            if (_keyMaterial != null) Destroy(_keyMaterial);
        }

        private static Vector3 At(Coord c, float y) => new Vector3(c.X, y, c.Y);

        /// <summary>Plays a chest event on the board; other events are ignored.</summary>
        public void Apply(GameEvent e)
        {
            if (_root == null || !ChestState.IsChestEvent(e.Kind)) return;
            _s.Apply(e);
            if (e.Kind == GameEventKind.ChestSpawned)
            {
                Drop(ref _chest); Drop(ref _key);
                BuildChest(_s.Chest.Value);
                _key = BuildKey();
            }
            else if (e.Kind == GameEventKind.ChestOpened)
            {
                if (_chest != null) _vanishing.Add(new KeyValuePair<Transform, float>(_chest, Time.time));
                _chest = null; _chestLight = null;
                Drop(ref _key);
            }
            Place();
        }

        public void Snap(ChestState state)
        {
            Reset();
            _s.CopyFrom(state);
            if (_s.Chest.HasValue) BuildChest(_s.Chest.Value);
            if (_s.KeyCell.HasValue || _s.Carrier >= 0) _key = BuildKey();
            Place();
        }

        private void BuildChest(Coord cell)
        {
            bool body = _v.HasEliminatedBody(cell);
            _chest = Build(true, body ? 0.65f : 0.85f, new Color(1f, 0.82f, 0.3f));
            _chest.position = At(cell, 0.05f) + (body ? new Vector3(0.17f, 0.15f, 0.17f) : Vector3.zero);
        }

        private Transform BuildKey() => Build(false, KeySize, new Color(0.7f, 0.95f, 1f));

        private void Drop(ref Transform t) { if (t != null) Destroy(t.gameObject); t = null; }

        // Model (or a primitive stand-in) scaled to a footprint / size and sitting on y = 0 of its holder.
        private Transform Build(bool chest, float size, Color glow)
        {
            var holder = new GameObject(chest ? "chest" : "key").transform; holder.SetParent(_root, false);
            var art = _v != null ? _v.GetComponent<BoardPrefabs>() : null;
            var prefab = art == null ? null : chest ? art.chest : art.key;
            GameObject model;
            if (prefab != null)
            {
                model = Instantiate(prefab, holder);
                foreach (var c in model.GetComponentsInChildren<Collider>()) Destroy(c);
            }
            else
            {
                model = GameObject.CreatePrimitive(chest ? PrimitiveType.Cube : PrimitiveType.Cylinder);
                Destroy(model.GetComponent<Collider>());
                model.transform.SetParent(holder, false);
                model.transform.localScale = chest ? new Vector3(0.8f, 0.5f, 0.55f) : new Vector3(0.12f, 0.2f, 0.12f);
                model.transform.localPosition = new Vector3(0, chest ? 0.25f : 0.2f, 0);
            }
            if (!chest && _keyMaterial == null)
            {
                _keyMaterial = new Material(art != null && art.material != null ? art.material : _v.lit);
                if (prefab == null) { _keyMaterial.mainTexture = null; _keyMaterial.color = glow; }
                _keyMaterial.EnableKeyword("_EMISSION");
                _keyMaterial.SetColor("_EmissionColor", glow * 0.55f);
            }
            if (chest && prefab == null && _chestFallback == null) _chestFallback = new Material(_v.lit) { color = glow };
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                if (!chest) r.sharedMaterial = _keyMaterial;
                else if (prefab == null) r.sharedMaterial = _chestFallback;
                else if (art.material != null) r.sharedMaterial = art.material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            Fit(holder, model.transform, size);
            if (!chest) return holder;

            var lg = new GameObject("glow").AddComponent<Light>();
            lg.transform.SetParent(holder, false); lg.transform.localPosition = new Vector3(0, 0.9f, 0);
            lg.type = LightType.Point; lg.color = glow; lg.range = 2.6f; lg.intensity = 0.8f; lg.shadows = LightShadows.None;
            _chestLight = lg;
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
            if (_s.KeyCell is Coord cell) { _key.localScale = Vector3.one; _key.position = At(cell, _v.HasEliminatedBody(cell) ? 0.6f : 0.25f); }
            else if (_s.Carrier >= 0 && _v != null) { _key.localScale = Vector3.one * CarriedScale; _key.position = _v.FighterPosition(_s.Carrier) + new Vector3(0, KeyHover, 0); }
        }

        private void LateUpdate()
        {
            if (_root == null) return;
            float t = Time.time - _t0, pulse = 0.8f + 0.25f * Mathf.Sin(t * 2.2f);
            if (_chestLight != null) _chestLight.intensity = pulse;
            if (_key != null)
            {
                Place();
                float bob = Mathf.Sin(t * 2.8f) * KeyBob;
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
