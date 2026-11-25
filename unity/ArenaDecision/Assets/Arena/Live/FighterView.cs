using System.Collections.Generic;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Grid;
using UnityEngine;

namespace ArenaDecision.Live
{
    /// <summary>Fighters: KayKit models with animations and hand props, seat rings, nameplates, HP bars, slides, damage numbers, death and billboarding.</summary>
    internal sealed class FighterView
    {
        private const float FlashTime = 0.4f, DieTime = 0.6f, Fade = 0.08f, ModelScale = 0.5f;
        private const string Res = "Arena/";
        private static readonly Color Flash = new Color(1f, 0.45f, 0.45f), Dead = new Color(0.3f, 0.3f, 0.3f);

        private sealed class Body
        {
            public Transform Root, Model, HpFill, RightSlot, LeftSlot;
            public Animator Anim;
            public Renderer[] Rends = new Renderer[0];
            public SpriteRenderer HpFillSprite, Ring;
            public TextMesh Warn;
            public CharacterSpec Spec;
            public Color Color;
            public GameObject RightGo, LeftGo;
            public string RightName, LeftName, Cur;
            public Vector3 From, To;
            public float MoveT0, MoveDur, FlashT0 = -99, ReactEnd, StepEnd, Yaw;
            public Step[] Seq; public int StepIdx; public bool Hold;
            public float HitAt = -1, DeathAt = float.PositiveInfinity, DieT0 = float.PositiveInfinity;
            public int HitAmount; public string HitClip;
            public bool Eliminated; public Color Tinted = Color.clear;
        }

        private sealed class Shot { public GameObject Go; public Vector3 From, To; public float T0, Dur; }

        private readonly ViewKit _k;
        private readonly List<Body> _bodies = new List<Body>();
        private readonly List<KeyValuePair<float, TextMesh>> _numbers = new List<KeyValuePair<float, TextMesh>>();
        private readonly List<Shot> _shots = new List<Shot>();
        private readonly Dictionary<string, float> _len = new Dictionary<string, float>();
        private readonly Dictionary<string, GameObject> _props = new Dictionary<string, GameObject>();
        private readonly HashSet<string> _missing = new HashSet<string>();
        private RuntimeAnimatorController _ctrl;
        private Sprite _ring;
        private int _active = -1;

        public FighterView(ViewKit kit) { _k = kit; }

        public int Count => _bodies.Count;
        public Vector3 PositionOf(int id) => _bodies[id].Root.position;

        public void Clear()
        {
            _bodies.Clear(); _numbers.Clear(); _k.Faces.Clear(); _active = -1;
            foreach (var s in _shots) if (s.Go != null) Object.Destroy(s.Go);
            _shots.Clear();
        }

        public void Build(string[] names, Coord[] positions, int humanId = -1)
        {
            if (_ctrl == null)
            {
                _ctrl = Resources.Load<RuntimeAnimatorController>(Res + "Fighter");
                if (_ctrl == null) Debug.LogWarning("Arena: falta el AnimatorController (Arena/ArtBuilder).");
                else foreach (var c in _ctrl.animationClips) _len[c.name] = c.length;
            }
            var specs = CharacterRoster.Assign(names.Length, humanId);
            for (int i = 0; i < names.Length; i++) _bodies.Add(NewBody(i, names[i], positions[i], specs[i]));
        }

        private static Vector3 Pos(Coord c) => new Vector3(c.X, 0.05f, c.Y);

        private GameObject Prop(string n)
        {
            if (!_props.TryGetValue(n, out var go)) _props[n] = go = Resources.Load<GameObject>(Res + "Props/" + n);
            return go;
        }

        private static Transform Find(Transform t, string n)
        {
            if (t.name == n) return t;
            foreach (Transform c in t) { var r = Find(c, n); if (r != null) return r; }
            return null;
        }

        private Body NewBody(int id, string name, Coord at, CharacterSpec spec)
        {
            var b = new Body { Color = Palette.ForSeat(id), Spec = spec };
            b.Root = new GameObject(name).transform;
            b.Root.SetParent(_k.Root);
            b.Root.position = b.From = b.To = Pos(at);

            var prefab = Resources.Load<GameObject>(Res + "Characters/" + spec.Name);
            var model = prefab != null ? Object.Instantiate(prefab) : new GameObject(spec.Name);
            if (prefab == null) Debug.LogWarning("Arena: falta el personaje " + spec.Name + " (Arena/ArtBuilder).");
            b.Model = model.transform;
            b.Model.SetParent(b.Root, false);
            b.Model.localScale = Vector3.one * ModelScale;
            b.Yaw = 180f; // facing the camera's side until the first move
            b.Model.rotation = Quaternion.Euler(0, b.Yaw, 0);
            b.Anim = model.GetComponent<Animator>();
            if (b.Anim != null)
            {
                b.Anim.runtimeAnimatorController = _ctrl; b.Anim.applyRootMotion = false;
                if (_ctrl != null) Idle(b, Random.value);
            }
            b.RightSlot = Find(b.Model, "handslot.r"); b.LeftSlot = Find(b.Model, "handslot.l");
            SetProps(b, spec.Right, spec.Left);

            // Seat-colour ring under the feet: brighter and pulsing on the active fighter.
            if (_ring == null) _ring = MakeRing();
            var rg = new GameObject("ring").transform;
            rg.SetParent(b.Root, false);
            rg.localPosition = new Vector3(0, 0.02f, 0);
            rg.localRotation = Quaternion.Euler(90, 0, 0);
            b.Ring = rg.gameObject.AddComponent<SpriteRenderer>();
            b.Ring.sprite = _ring; b.Ring.sharedMaterial = _k.Host.sprite; b.Ring.color = b.Color; b.Ring.sortingOrder = -1;

            // Nameplate: emblem (initial) + name, always visible.
            _k.AddText(b.Root, "[" + name.Substring(0, 1) + "] " + name, new Vector3(0, 1.8f, 0), 0.077f, Color.white);

            var bar = new GameObject("hp").transform;
            bar.SetParent(b.Root, false);
            bar.localPosition = new Vector3(0, 1.5f, 0);
            bar.rotation = _k.Cam.transform.rotation; _k.Faces.Add(bar);
            _k.AddBar(bar, new Vector3(0, 0, 0.01f), new Vector3(1f, 0.14f, 1f), new Color(0.1f, 0.1f, 0.12f), 0);
            b.HpFillSprite = _k.AddBar(bar, Vector3.zero, new Vector3(1f, 0.14f, 1f), Color.white, 1);
            b.HpFill = b.HpFillSprite.transform;
            b.Warn = _k.AddText(bar, "!", new Vector3(0.62f, 0, 0), 0.098f, Palette.Danger); // ❗ is not in the legacy font
            b.Warn.fontStyle = FontStyle.Bold;
            b.Warn.gameObject.SetActive(false);
            return b;
        }

        private static Sprite MakeRing()
        {
            const int n = 64;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float r = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                    float edge = Mathf.Clamp01((1f - r) * 16f) * Mathf.Clamp01((r - 0.72f) * 16f);
                    float fill = r < 0.72f ? 0.18f : 0f;
                    t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Max(edge, fill)));
                }
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        }

        // ---- props ----
        private void SetProps(Body b, string right, string left)
        {
            if (b.RightName != right) { Swap(ref b.RightGo, b.RightSlot, right); b.RightName = right; }
            if (b.LeftName != left) { Swap(ref b.LeftGo, b.LeftSlot, left); b.LeftName = left; }
            b.Rends = b.Model.GetComponentsInChildren<Renderer>();
            Tint(b, b.Eliminated ? Dead : Color.white, true);
        }

        private void Swap(ref GameObject cur, Transform slot, string name)
        {
            if (cur != null) Object.Destroy(cur);
            cur = null;
            if (string.IsNullOrEmpty(name) || slot == null) return;
            var p = Prop(name);
            if (p == null) return;
            cur = Object.Instantiate(p, slot);
            cur.transform.localPosition = Vector3.zero; cur.transform.localRotation = Quaternion.identity;
        }

        private void Tint(Body b, Color c, bool force = false)
        {
            if (!force && b.Tinted == c) return; // property blocks only when the colour changes
            b.Tinted = c;
            foreach (var r in b.Rends) if (r != null) _k.Tint(r, c);
        }

        // ---- animation ----
        private void Clip(Body b, string clip, float seconds, bool loop)
        {
            if (b.Anim == null || _ctrl == null) return;
            if (!b.Anim.HasState(0, Animator.StringToHash(clip)))
            {
                if (_missing.Add(clip)) Debug.LogWarning("Arena: falta el clip '" + clip + "', se usa reposo.");
                clip = AnimationMap.Idle(b.Spec.Skeleton); loop = true;
            }
            b.Anim.speed = loop || !_len.TryGetValue(clip, out var l) || seconds <= 0 ? 1f : l / seconds;
            b.Anim.CrossFadeInFixedTime(clip, Fade);
            b.Cur = clip;
        }

        private void Idle(Body b, float phase = -1)
        {
            string c = AnimationMap.Idle(b.Spec.Skeleton);
            if (phase >= 0 && b.Anim.HasState(0, Animator.StringToHash(c))) { b.Anim.Play(c, 0, phase); b.Cur = c; }
            else Clip(b, c, 0, true);
        }

        private void Face(Body b, Vector3 to)
        {
            var d = to - b.Root.position; d.y = 0;
            if (d.sqrMagnitude > 0.01f) b.Yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }

        private void StartPlan(Body b, Plan p, int targetId)
        {
            if (b.Eliminated) return;
            b.Hold = p.Hold; b.Seq = p.Steps; b.StepIdx = -1;
            SetProps(b, p.Right ?? b.Spec.Right, p.Left ?? b.Spec.Left);
            if (targetId >= 0 && targetId < _bodies.Count) Face(b, _bodies[targetId].Root.position);
            if (p.Projectile && targetId >= 0 && targetId < _bodies.Count) Fire(b, targetId, p);
            NextStep(b);
        }

        private void NextStep(Body b)
        {
            if (b.Seq == null) return;
            if (++b.StepIdx >= b.Seq.Length)
            {
                b.Seq = null;
                if (!b.Hold) SetProps(b, b.Spec.Right, b.Spec.Left);
                return;
            }
            var s = b.Seq[b.StepIdx];
            bool last = b.StepIdx == b.Seq.Length - 1;
            bool loop = b.Hold && last;
            Clip(b, s.Clip, s.Seconds, loop);
            b.StepEnd = loop ? float.PositiveInfinity : Time.time + s.Seconds;
        }

        private void Fire(Body b, int targetId, Plan p)
        {
            var prefab = Prop(AnimationMap.ProjectileProp(b.Spec.Skeleton));
            if (prefab == null) return;
            var go = Object.Instantiate(prefab, _k.Root);
            go.SetActive(false);
            var up = Vector3.up * 0.6f;
            float draw = p.Steps[0].Seconds;
            _shots.Add(new Shot { Go = go, From = b.Root.position + up, To = _bodies[targetId].Root.position + up, T0 = Time.time + draw, Dur = Mathf.Max(0.05f, p.HitAt - draw) });
        }

        /// <summary>The target (or any victim) reacts after `delay`; a defending fighter keeps its guard.</summary>
        private void ScheduleHit(Body b, int amount, float delay, string clip)
        {
            b.HitAt = Time.time + delay; b.HitAmount = amount; b.HitClip = clip;
        }

        /// <summary>An attack's Damaged event: the attacker plays its clip (once per attack) and the victim reacts at the hit moment. Returns how long the playback waits.</summary>
        public float Strike(int actor, int target, int amount, string detail)
        {
            var plan = AnimationMap.ForDetail(detail, _bodies[actor].Spec.Skeleton);
            var a = _bodies[actor];
            // A fireball hits several fighters in one batch: the caster starts once, every victim reacts at the same moment.
            if (plan != null && actor != target && Time.time >= a.ReactEnd && a.Seq == null) { StartPlan(a, plan, target); a.ReactEnd = Time.time + plan.Total; }
            ScheduleHit(_bodies[target], amount, plan != null ? plan.HitAt : 0f, AnimationMap.Hit);
            return plan != null ? plan.Total : AnimationMap.HitTime;
        }

        /// <summary>Defended / Healed. Returns the wait.</summary>
        public float Act(GameEventKind kind, int actor)
        {
            var b = _bodies[actor];
            var plan = AnimationMap.ForEvent(kind, b.Spec.Skeleton);
            if (plan == null) return 0;
            StartPlan(b, plan, -1);
            b.ReactEnd = Time.time + plan.Steps[0].Seconds;
            return plan.Hold ? plan.Steps[0].Seconds : plan.Total;
        }

        public void PlayPickup(int id)
        {
            var b = _bodies[id];
            if (b.Eliminated || b.Hold) return;
            b.Seq = null; b.ReactEnd = Time.time + 0.8f;
            Clip(b, AnimationMap.Pickup, 0.8f, false);
        }

        /// <summary>It is `id`'s turn: its pulsing ring marks it and a guard from its last Defend ends.</summary>
        public void SetActive(int id)
        {
            _active = id;
            if (id < 0 || id >= _bodies.Count) return;
            var b = _bodies[id];
            if (b.Hold) { b.Hold = false; b.Seq = null; b.ReactEnd = 0; SetProps(b, b.Spec.Right, b.Spec.Left); }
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
            Face(b, b.To);
        }

        public void Push(int id, Coord to, float dur)
        {
            Slide(id, to, dur);
            React(_bodies[id], AnimationMap.Pushed, 0.4f);
        }

        public void Eliminate(int id)
        {
            var b = _bodies[id];
            if (b.Eliminated) return;
            b.Eliminated = true;
            b.DeathAt = Mathf.Max(Time.time, b.HitAt >= 0 ? b.HitAt + 0.1f : 0f); // a pending hit shows first
        }

        private void React(Body b, string clip, float seconds)
        {
            if (b.Eliminated || b.Hold) return;
            if (b.Seq != null) { b.Seq = null; SetProps(b, b.Spec.Right, b.Spec.Left); }
            Clip(b, clip, seconds, false);
            b.ReactEnd = Time.time + seconds;
        }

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
            for (int i = 0; i < _bodies.Count; i++)
            {
                var b = _bodies[i];
                bool moving = b.MoveDur > 0 && now - b.MoveT0 < b.MoveDur;
                float m = b.MoveDur > 0 ? Mathf.Clamp01((now - b.MoveT0) / b.MoveDur) : 1f;
                b.Root.position = Vector3.Lerp(b.From, b.To, Mathf.SmoothStep(0, 1, m));
                b.Model.rotation = Quaternion.RotateTowards(b.Model.rotation, Quaternion.Euler(0, b.Yaw, 0), 900f * Time.deltaTime);

                if (b.HitAt >= 0 && now >= b.HitAt)
                {
                    b.HitAt = -1; b.FlashT0 = now;
                    var n = _k.AddText(_k.Root, "-" + b.HitAmount, b.Root.position + new Vector3(0, 1.2f, 0), 0.112f, Palette.Danger);
                    _numbers.Add(new KeyValuePair<float, TextMesh>(now, n));
                    if (!b.Eliminated) React(b, b.HitClip, AnimationMap.HitTime);
                }
                if (b.Eliminated && now >= b.DeathAt && float.IsPositiveInfinity(b.DieT0))
                {
                    b.DieT0 = now; b.Seq = null; b.Hold = false;
                    SetProps(b, b.Spec.Right, b.Spec.Left);
                    Clip(b, AnimationMap.Death(b.Spec.Skeleton), 0.8f, false);
                }

                if (!b.Eliminated)
                {
                    if (b.Seq != null && now >= b.StepEnd) NextStep(b);
                    // Nothing scripted: walk while sliding, else idle. Never leaves a fighter frozen in a finished clip.
                    if (b.Seq == null && !b.Hold && now >= b.ReactEnd)
                    {
                        string want = AnimationMap.Idle(b.Spec.Skeleton);
                        if (moving) want = AnimationMap.Walk(b.Spec.Skeleton);
                        if (b.Cur != want) Clip(b, want, 0, true);
                    }
                }

                float fl = (now - b.FlashT0) / FlashTime;
                var col = fl >= 0 && fl < 1 ? Color.Lerp(Flash, Color.white, fl) : Color.white;
                float d = Mathf.Clamp01((now - b.DieT0) / DieTime);
                if (b.Eliminated) col = Color.Lerp(col, Dead, d);
                Tint(b, col);

                // Ring: dim for waiting fighters, bright and pulsing for the active one, dark for the eliminated.
                float pulse = i == _active && !b.Eliminated ? 0.5f + 0.5f * Mathf.Sin(now * 6f) : 0f;
                var rc = b.Color; rc.a = b.Eliminated ? 0.25f : i == _active ? 0.8f + 0.2f * pulse : 0.6f;
                b.Ring.color = rc;
                b.Ring.transform.localScale = Vector3.one * (0.95f + 0.1f * pulse);
            }
            for (int i = _shots.Count - 1; i >= 0; i--)
            {
                var s = _shots[i];
                if (s.Go == null) { _shots.RemoveAt(i); continue; }
                float t = (now - s.T0) / s.Dur;
                if (t < 0) continue;
                if (t >= 1) { Object.Destroy(s.Go); _shots.RemoveAt(i); continue; }
                s.Go.SetActive(true);
                s.Go.transform.position = Vector3.Lerp(s.From, s.To, t);
                s.Go.transform.rotation = Quaternion.LookRotation(s.To - s.From) * Quaternion.Euler(0, 0, 0);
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
