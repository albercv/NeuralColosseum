using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ArenaDecision.Live
{
    public enum HighlightKind { None, ActiveHalo, GoldHalo, Crown }

    /// <summary>Board highlights for a seat-indexed snapshot and the current turn.</summary>
    public static class FighterHighlight
    {
        /// <summary>The leading score, or zero when nobody has positive points.</summary>
        public static int TopScore(FighterSnap[] snap)
        {
            int top = 0;
            // MatchResult ranks all seats by points alone, so eliminated leaders keep their crowns.
            foreach (var f in snap) top = Math.Max(top, f.Points);
            return top;
        }

        public static HighlightKind ForSeat(int id, int activeId, FighterSnap fighter, int top)
        {
            bool leader = top > 0 && fighter.Points == top;
            if (id == activeId && fighter.Alive) return leader ? HighlightKind.GoldHalo : HighlightKind.ActiveHalo;
            return leader ? HighlightKind.Crown : HighlightKind.None;
        }
    }

    /// <summary>One aura follows the current fighter, with a billboard crown on each waiting leader.</summary>
    internal sealed class HaloView
    {
        private const int CyanSparks = 4, GoldSparks = 6;
        private const float RingY = 0.065f, CrownSize = 0.44f, CrownRight = 0.52f, CrownUp = 0.28f;
        private static readonly Color Cyan = Palette.Hex("#30bdff"), Ice = Palette.Hex("#d9faff");
        private static readonly Color Amber = Palette.Hex("#ff951f"), Gold = Palette.Hex("#ffe38c");
        private static readonly Color CrownEdge = Palette.Hex("#3d2219"), CrownFill = Palette.Hex("#ffbc45");

        private readonly ViewKit _k;
        private readonly SpriteRenderer[] _sparks = new SpriteRenderer[GoldSparks];
        private FighterSnap[] _snap = Array.Empty<FighterSnap>();
        private SpriteRenderer[] _crowns = Array.Empty<SpriteRenderer>();
        private int _active = -1;
        private HighlightKind _kind;
        private Transform _aura;
        private SpriteRenderer _ring;
        private Sprite _cyan, _gold, _spark, _crown;
        private Material _additive;

        public HaloView(ViewKit kit) { _k = kit; }

        public void Build(FighterView fighters)
        {
            if (fighters.Count == 0) return;
            MakeArt();
            _snap = new FighterSnap[fighters.Count];
            _crowns = new SpriteRenderer[fighters.Count];
            for (int i = 0; i < _crowns.Length; i++)
            {
                var crown = AddSprite(fighters.RootOf(i), "leader crown", _crown, _k.Host.sprite);
                crown.transform.localScale = Vector3.one * CrownSize;
                crown.enabled = false;
                _crowns[i] = crown;
            }

            _aura = new GameObject("turn halo").transform;
            _aura.SetParent(fighters.RootOf(0), false);
            _aura.gameObject.SetActive(false);
            var glow = _additive != null ? _additive : _k.Host.sprite;
            _ring = AddSprite(_aura, "halo ring", _cyan, glow);
            _ring.transform.localPosition = Vector3.up * RingY;
            _ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            for (int i = 0; i < _sparks.Length; i++) _sparks[i] = AddSprite(_aura, "halo sparkle", _spark, glow);
        }

        public void SetActive(int id) { _active = id; Refresh(); }

        public void SetFighters(FighterSnap[] snap)
        {
            for (int i = 0; i < _snap.Length; i++) _snap[i] = i < snap.Length ? snap[i] : default;
            Refresh();
        }

        public void Eliminate(int id)
        {
            _snap[id].Alive = false;
            Refresh();
        }

        public void ResetState()
        {
            Array.Clear(_snap, 0, _snap.Length);
            SetActive(-1);
        }

        public void Clear()
        {
            ResetState(); // hide immediately; ArenaView destroys the fighter roots at the end of the frame
            _snap = Array.Empty<FighterSnap>();
            _crowns = Array.Empty<SpriteRenderer>();
            _aura = null; _ring = null;
            Array.Clear(_sparks, 0, _sparks.Length);
        }

        private void Refresh()
        {
            if (_aura == null) return;
            int top = FighterHighlight.TopScore(_snap);
            var next = HighlightKind.None;
            for (int i = 0; i < _snap.Length; i++)
            {
                var kind = FighterHighlight.ForSeat(i, _active, _snap[i], top);
                _crowns[i].enabled = kind == HighlightKind.Crown;
                if (kind == HighlightKind.ActiveHalo || kind == HighlightKind.GoldHalo) next = kind;
            }

            bool show = next != HighlightKind.None;
            if (show)
            {
                var parent = _crowns[_active].transform.parent;
                if (_aura.parent != parent) _aura.SetParent(parent, false);
                bool gold = next == HighlightKind.GoldHalo;
                _ring.sprite = gold ? _gold : _cyan;
                for (int i = CyanSparks; i < _sparks.Length; i++) _sparks[i].enabled = gold;
            }
            _kind = next;
            if (_aura.gameObject.activeSelf != show) _aura.gameObject.SetActive(show);
        }

        // Runs after the camera has moved. Visibility comes entirely from setters; scaled time only animates the art.
        public void Tick(float now)
        {
            if (_crowns.Length == 0) return;
            var cam = _k.Cam.transform;
            // Offset in the billboard plane so the crown stays above the name and to the side of the carried key.
            var offset = Vector3.up * FighterView.NameY + cam.right * CrownRight + cam.up * CrownUp;
            var rotation = cam.rotation;
            foreach (var crown in _crowns)
                if (crown.enabled) crown.transform.SetPositionAndRotation(crown.transform.parent.position + offset, rotation);

            if (_kind == HighlightKind.None) return;
            float pulse = 0.5f + 0.5f * Mathf.Sin(now * 5.5f);
            _ring.transform.localScale = Vector3.one * (1.48f + 0.12f * pulse);
            _ring.color = new Color(1f, 1f, 1f, 0.76f + 0.24f * pulse);

            bool gold = _kind == HighlightKind.GoldHalo;
            int count = gold ? GoldSparks : CyanSparks;
            for (int i = 0; i < count; i++)
            {
                float phase = Mathf.Repeat(now * 0.85f + i / (float)count, 1f);
                float fade = Mathf.Sin(Mathf.PI * phase);
                float angle = now * 1.25f + i * (2f * Mathf.PI / count);
                float radius = 0.48f + 0.17f * phase;
                var spark = _sparks[i];
                spark.transform.localPosition = new Vector3(radius * Mathf.Cos(angle), 0.18f + 0.92f * phase, radius * Mathf.Sin(angle));
                spark.transform.rotation = rotation;
                spark.transform.localScale = Vector3.one * ((gold ? 0.24f : 0.19f) * (0.55f + 0.45f * fade));
                var c = gold ? Gold : Ice; c.a = fade;
                spark.color = c;
            }
        }

        private void MakeArt()
        {
            if (_cyan != null) return;
            var shader = Resources.Load<Shader>("Arena/HaloAdditive");
            if (shader != null) _additive = new Material(shader);
            else Debug.LogWarning("Arena: missing HaloAdditive shader.");
            _cyan = Paint("cyan halo", 128, p => RingPixel(p, false));
            _gold = Paint("gold halo", 128, p => RingPixel(p, true));
            _spark = Paint("halo sparkle", 32, SparkPixel);
            _crown = Paint("leader crown", 64, CrownPixel);
        }

        private static SpriteRenderer AddSprite(Transform parent, string name, Sprite sprite, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite; renderer.sharedMaterial = mat;
            return renderer;
        }

        private static Sprite Paint(string name, int size, Func<Vector2, Color> pixel)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp,
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    pixels[y * size + x] = pixel(new Vector2((2f * x + 1f) / size - 1f, (2f * y + 1f) / size - 1f));
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size, 0, SpriteMeshType.FullRect);
        }

        private static float Band(float distance, float width) => Mathf.Clamp01(1f - Mathf.Abs(distance) / width);

        private static Color RingPixel(Vector2 p, bool gold)
        {
            float r = p.magnitude;
            float glow = Band(r - 0.73f, 0.22f);
            float line = Band(r - 0.73f, 0.065f);
            if (gold)
            {
                float x = Mathf.Abs(p.x), y = Mathf.Abs(p.y);
                // A second line and four diamond points give gold a different silhouette.
                float diamond = 1f - Mathf.Abs(Mathf.Max(x, y) - 0.81f) / 0.17f - Mathf.Min(x, y) / 0.13f;
                line = Mathf.Max(line, Mathf.Max(0.58f * Band(r - 0.55f, 0.045f), Mathf.Clamp01(diamond * 5f)));
            }
            var c = Color.Lerp(gold ? Amber : Cyan, gold ? Gold : Ice, line);
            c.a = Mathf.Clamp01(0.30f * glow + 0.86f * line);
            return c;
        }

        private static Color SparkPixel(Vector2 p)
        {
            float point = 1f - Mathf.Sqrt(Mathf.Abs(p.x)) - Mathf.Sqrt(Mathf.Abs(p.y));
            float alpha = Mathf.Max(Mathf.Clamp01(point * 4f), 0.44f * Band(p.magnitude, 0.68f));
            return new Color(1f, 1f, 1f, alpha);
        }

        private static Color CrownPixel(Vector2 p)
        {
            float x = Mathf.Abs(p.x);
            float peaks = Mathf.Max(0.82f - 2.35f * x, 0.64f - 2.15f * Mathf.Abs(x - 0.67f));
            float edge = Mathf.Min(peaks - p.y, Mathf.Min(p.y + 0.63f, 0.86f + 0.07f * p.y - x));
            var c = Color.Lerp(CrownEdge, p.y < -0.30f ? Gold : CrownFill, Mathf.Clamp01((edge - 0.10f) * 24f));
            c.a = Mathf.Clamp01((edge + 0.02f) * 32f);
            return c;
        }

        public void Dispose()
        {
            if (_additive != null) Object.Destroy(_additive);
            DestroySprite(_cyan); DestroySprite(_gold); DestroySprite(_spark); DestroySprite(_crown);
        }

        private static void DestroySprite(Sprite sprite)
        {
            if (sprite == null) return;
            Object.Destroy(sprite.texture);
            Object.Destroy(sprite);
        }
    }
}
