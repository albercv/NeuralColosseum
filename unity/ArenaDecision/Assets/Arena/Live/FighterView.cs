using System.Collections.Generic;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Grid;
using UnityEngine;

namespace ArenaDecision.Live
{
    /// <summary>Fighter bodies (placeholder capsules), nameplates, HP bars, slides, damage numbers, elimination and billboarding.</summary>
    internal sealed class FighterView
    {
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

        private readonly ViewKit _k;
        private readonly List<Body> _bodies = new List<Body>();
        private readonly List<KeyValuePair<float, TextMesh>> _numbers = new List<KeyValuePair<float, TextMesh>>();

        public FighterView(ViewKit kit) { _k = kit; }

        public int Count => _bodies.Count;
        public Vector3 PositionOf(int id) => _bodies[id].Root.position;

        public void Clear() { _bodies.Clear(); _numbers.Clear(); _k.Faces.Clear(); }

        public void Build(string[] names, Coord[] positions)
        {
            for (int i = 0; i < names.Length; i++) _bodies.Add(NewBody(i, names[i], positions[i]));
        }

        private static Vector3 Pos(Coord c) => new Vector3(c.X, 0.05f, c.Y);

        private Body NewBody(int id, string name, Coord at)
        {
            var b = new Body { Color = Palette.ForSeat(id) };
            b.Root = new GameObject(name).transform;
            b.Root.SetParent(_k.Root);
            b.Root.position = b.From = b.To = Pos(at);

            var cap = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Object.Destroy(cap.GetComponent<Collider>());
            b.Capsule = cap.transform;
            b.Capsule.SetParent(b.Root, false);
            b.Capsule.localPosition = new Vector3(0, 0.65f, 0);
            b.Capsule.localScale = new Vector3(0.6f, 0.6f, 0.6f);
            b.Renderer = cap.GetComponent<Renderer>();
            b.Renderer.sharedMaterial = _k.Host.lit;
            _k.Tint(b.Renderer, b.Color);

            // Nameplate: emblem (initial) + name, always visible.
            _k.AddText(b.Root, "[" + name.Substring(0, 1) + "] " + name, new Vector3(0, 2.05f, 0), 0.077f, Color.white);

            var bar = new GameObject("hp").transform;
            bar.SetParent(b.Root, false);
            bar.localPosition = new Vector3(0, 1.7f, 0);
            bar.rotation = _k.Cam.transform.rotation; _k.Faces.Add(bar);
            _k.AddBar(bar, new Vector3(0, 0, 0.01f), new Vector3(1f, 0.14f, 1f), new Color(0.1f, 0.1f, 0.12f), 0);
            b.HpFillSprite = _k.AddBar(bar, Vector3.zero, new Vector3(1f, 0.14f, 1f), Color.white, 1);
            b.HpFill = b.HpFillSprite.transform;
            b.Warn = _k.AddText(bar, "!", new Vector3(0.62f, 0, 0), 0.098f, Palette.Danger); // ❗ is not in the legacy font
            b.Warn.fontStyle = FontStyle.Bold;
            b.Warn.gameObject.SetActive(false);
            return b;
        }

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
            var n = _k.AddText(_k.Root, "-" + amount, b.Root.position + new Vector3(0, 1.3f, 0), 0.112f, Palette.Danger);
            _numbers.Add(new KeyValuePair<float, TextMesh>(Time.time, n));
        }

        public void Eliminate(int id) => _bodies[id].DieT0 = Time.time;

        /// <summary>Texts and bars face the camera, whatever its yaw. Runs after the camera moved.</summary>
        public void Billboard()
        {
            var faces = _k.Faces;
            for (int i = faces.Count - 1; i >= 0; i--)
            {
                if (faces[i] == null) faces.RemoveAt(i); // a floating damage number that expired
                else faces[i].rotation = _k.Cam.transform.rotation;
            }
        }

        public void Tick()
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
                _k.Tint(b.Renderer, col);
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
