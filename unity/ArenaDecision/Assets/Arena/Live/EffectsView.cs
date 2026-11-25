using System;
using System.Collections.Generic;
using ArenaDecision.Core.Game;
using UnityEngine;

namespace ArenaDecision.Live
{
    public enum Fx { Spark, SparkBig, Fireball, Burst, ArrowTrail, Embers, Heal, Guard, Dust, Sparkle, Puff }

    /// <summary>Pure: game event → effect ids (spec §4). Loops (Embers, Guard) end with their own events, see EffectsView.</summary>
    public static class EffectsMap
    {
        /// <summary>Kenney particle sprites copied under Resources/Arena/Fx by EffectsArt.</summary>
        public static readonly string[] Textures = { "spark_01", "star_04", "flame_01", "smoke_01", "circle_01", "magic_01" };

        private static readonly Fx[] None = new Fx[0], Hit = { Fx.Spark }, Heavy = { Fx.SparkBig }, Arrow = { Fx.ArrowTrail, Fx.Spark }, Ball = { Fx.Fireball, Fx.Burst },
            Move = { Fx.Dust }, Heal = { Fx.Heal }, Guard = { Fx.Guard }, Burn = { Fx.Embers }, Prize = { Fx.Sparkle }, Trap = { Fx.Puff };

        public static Fx[] For(GameEvent e)
        {
            switch (e.Kind)
            {
                case GameEventKind.Damaged:
                    switch (e.Detail)
                    {
                        case "heavy": return Heavy;
                        case "arrow": return Arrow;
                        case "fireball": return Ball;
                        case "strike": case "shove": case "spikes": return Hit;
                        default: return None; // burn / poison: the embers already show it
                    }
                case GameEventKind.Moved: return Move;
                case GameEventKind.Healed: return Heal;
                case GameEventKind.Defended: return Guard;
                case GameEventKind.Burned: return Burn;
                case GameEventKind.PrizeTaken: return Prize;
                case GameEventKind.TrapTriggered: return Trap;
                default: return None;
            }
        }
    }

    /// <summary>Reuses particle systems: one free stack per effect, a live list that gives them back when their time is up.</summary>
    public sealed class EffectPool
    {
        private struct Live { public ParticleSystem Ps; public Fx Fx; public float End; }

        private readonly Func<Fx, ParticleSystem> _make;
        private readonly Dictionary<Fx, Stack<ParticleSystem>> _free = new Dictionary<Fx, Stack<ParticleSystem>>();
        private readonly List<Live> _live = new List<Live>();

        public EffectPool(Func<Fx, ParticleSystem> make) { _make = make; }

        public int Created { get; private set; }
        public int InUse => _live.Count;

        /// <summary>`life` seconds until it goes back to the pool; infinity = until Release.</summary>
        public ParticleSystem Play(Fx fx, Vector3 at, float now, float life)
        {
            ParticleSystem ps = null;
            if (_free.TryGetValue(fx, out var st)) while (st.Count > 0 && ps == null) ps = st.Pop();
            if (ps == null) { ps = _make(fx); Created++; }
            ps.gameObject.SetActive(true);
            ps.transform.position = at;
            ps.Clear(); ps.Play();
            _live.Add(new Live { Ps = ps, Fx = fx, End = now + life });
            return ps;
        }

        public void Release(ParticleSystem ps)
        {
            for (int i = 0; i < _live.Count; i++) if (_live[i].Ps == ps) { Back(i); return; }
        }

        public void Tick(float now)
        {
            for (int i = _live.Count - 1; i >= 0; i--) if (now >= _live[i].End || _live[i].Ps == null) Back(i);
        }

        private void Back(int i)
        {
            var l = _live[i];
            _live[i] = _live[_live.Count - 1]; _live.RemoveAt(_live.Count - 1);
            if (l.Ps == null) return;
            l.Ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            l.Ps.gameObject.SetActive(false);
            if (!_free.TryGetValue(l.Fx, out var st)) _free[l.Fx] = st = new Stack<ParticleSystem>();
            st.Push(l.Ps);
        }

        public void Clear()
        {
            foreach (var l in _live) Kill(l.Ps);
            foreach (var st in _free.Values) foreach (var p in st) Kill(p);
            _live.Clear(); _free.Clear(); Created = 0;
        }

        private static void Kill(ParticleSystem p)
        {
            if (p == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(p.gameObject); else UnityEngine.Object.DestroyImmediate(p.gameObject);
        }
    }

    /// <summary>
    /// Particle effects, fire-and-forget beside the event playback (they never add waits). Systems are built in code from the Kenney
    /// sprites and pooled; ArenaView.Clear resets everything. Looping effects (embers, guard) follow their fighter until their event ends them.
    /// </summary>
    internal sealed class EffectsView
    {
        private struct Job { public float At; public Fx Fx; public int Actor, Target; public Vector3 Pos; public bool HasPos; public float Dur; }
        private struct Flight { public ParticleSystem Ps; public int Actor, Target; public float T0, Dur; }
        private struct Loop { public ParticleSystem Ps; public int Id; public Fx Fx; }

        private sealed class Def
        {
            public string Tex; public float Dur = 0.5f, Life = 0.5f, SpeedMin = 0.5f, SpeedMax = 1f, SizeMin = 0.2f, SizeMax = 0.3f, Grav, Rate, Radius = 0.1f, Y = 0.7f;
            public int Burst, Max = 40; public bool Loop, Local, Flat, Box; public Color Col = Color.white;
        }

        private static readonly Dictionary<Fx, Def> Defs = new Dictionary<Fx, Def>
        {
            { Fx.Spark, new Def { Tex = "spark_01", Dur = 0.1f, Life = 0.35f, SpeedMin = 1.5f, SpeedMax = 3f, SizeMin = 0.18f, SizeMax = 0.3f, Grav = 0.4f, Burst = 8, Col = new Color(1f, 0.9f, 0.5f) } },
            { Fx.SparkBig, new Def { Tex = "spark_01", Dur = 0.1f, Life = 0.5f, SpeedMin = 2f, SpeedMax = 4.5f, SizeMin = 0.3f, SizeMax = 0.55f, Grav = 0.4f, Burst = 18, Radius = 0.15f, Col = new Color(1f, 0.8f, 0.4f) } },
            { Fx.Fireball, new Def { Tex = "flame_01", Dur = 1f, Life = 0.25f, SpeedMin = 0f, SpeedMax = 0.2f, SizeMin = 0.4f, SizeMax = 0.55f, Rate = 50, Loop = true, Col = new Color(1f, 0.55f, 0.15f) } },
            { Fx.Burst, new Def { Tex = "flame_01", Dur = 0.2f, Life = 0.7f, SpeedMin = 0.3f, SpeedMax = 1.2f, SizeMin = 0.6f, SizeMax = 0.9f, Grav = -0.1f, Burst = 36, Box = true, Y = 0.2f, Radius = 1.5f, Col = new Color(1f, 0.5f, 0.15f), Max = 60 } },
            { Fx.ArrowTrail, new Def { Tex = "smoke_01", Dur = 1f, Life = 0.25f, SpeedMin = 0f, SpeedMax = 0.1f, SizeMin = 0.1f, SizeMax = 0.16f, Rate = 50, Loop = true, Col = new Color(1f, 1f, 1f, 0.6f) } },
            { Fx.Embers, new Def { Tex = "flame_01", Dur = 1f, Life = 0.8f, SpeedMin = 0f, SpeedMax = 0.2f, SizeMin = 0.15f, SizeMax = 0.28f, Grav = -0.15f, Rate = 12, Loop = true, Radius = 0.25f, Y = 0.3f, Flat = true, Col = new Color(1f, 0.5f, 0.15f) } },
            { Fx.Heal, new Def { Tex = "star_04", Dur = 0.7f, Life = 0.8f, SpeedMin = 0f, SpeedMax = 0.2f, SizeMin = 0.2f, SizeMax = 0.32f, Grav = -0.2f, Rate = 18, Radius = 0.35f, Y = 0.1f, Flat = true, Col = new Color(0.5f, 1f, 0.6f) } },
            { Fx.Guard, new Def { Tex = "circle_01", Dur = 1f, Life = 1.2f, SpeedMin = 0f, SpeedMax = 0f, SizeMin = 1.1f, SizeMax = 1.3f, Rate = 2.5f, Loop = true, Local = true, Y = 0.65f, Col = new Color(0.3f, 0.6f, 1f, 0.5f), Max = 4 } },
            { Fx.Dust, new Def { Tex = "smoke_01", Dur = 0.1f, Life = 0.45f, SpeedMin = 0.3f, SpeedMax = 0.8f, SizeMin = 0.25f, SizeMax = 0.4f, Burst = 4, Radius = 0.15f, Y = 0.08f, Flat = true, Col = new Color(0.85f, 0.8f, 0.7f, 0.45f), Max = 8 } },
            { Fx.Sparkle, new Def { Tex = "star_04", Dur = 0.1f, Life = 0.7f, SpeedMin = 1f, SpeedMax = 2.2f, SizeMin = 0.2f, SizeMax = 0.35f, Grav = 0.25f, Burst = 10, Col = new Color(1f, 0.9f, 0.4f) } },
            { Fx.Puff, new Def { Tex = "smoke_01", Dur = 0.1f, Life = 0.7f, SpeedMin = 0.8f, SpeedMax = 1.6f, SizeMin = 0.4f, SizeMax = 0.7f, Burst = 12, Radius = 0.3f, Y = 0.15f, Flat = true, Col = new Color(0.75f, 0.8f, 0.7f, 0.55f), Max = 16 } },
        };

        private const float SizeScale = 2.2f, Up = 0.7f, ShakeAmp = 0.12f, ShakeTime = 0.25f;

        private readonly ViewKit _k;
        private readonly FighterView _fighters;
        private readonly CameraRig _rig;
        private readonly EffectPool _pool;
        private readonly Dictionary<string, Material> _mats = new Dictionary<string, Material>();
        private readonly List<Job> _jobs = new List<Job>();
        private readonly List<Flight> _flights = new List<Flight>();
        private readonly List<Loop> _loops = new List<Loop>();
        private readonly List<int> _victims = new List<int>(); // targets of the fireball being played (one batch)
        private readonly HashSet<string> _warned = new HashSet<string>();

        public EffectsView(ViewKit kit, FighterView fighters, CameraRig rig)
        {
            _k = kit; _fighters = fighters; _rig = rig;
            _pool = new EffectPool(Make);
        }

        public int InUse => _pool.InUse;

        private Vector3 P(int id) => id >= 0 && id < _fighters.Count ? _fighters.PositionOf(id) : Vector3.zero;

        /// <summary>Main thread, when the event starts playing. `more`: a fireball hit with later hits in its batch.</summary>
        public void OnEvent(GameEvent e, bool more, float now)
        {
            if (e.Kind == GameEventKind.BurnTick) { if ((e.Amount ?? 1) <= 0 && e.TargetId.HasValue) EndLoop(e.TargetId.Value, Fx.Embers); return; }
            if (e.Kind == GameEventKind.Eliminated) { if (e.TargetId.HasValue) { EndLoop(e.TargetId.Value, Fx.Embers); EndLoop(e.TargetId.Value, Fx.Guard); } return; }
            int actor = e.ActorId, target = e.TargetId ?? e.ActorId;
            var plan = e.Kind == GameEventKind.Damaged ? AnimationMap.ForDetail(e.Detail, false) : null;
            float hit = plan != null ? plan.HitAt : 0f;
            foreach (var fx in EffectsMap.For(e))
            {
                switch (fx)
                {
                    case Fx.Embers: StartLoop(target, fx, now); break;
                    case Fx.Guard: StartLoop(actor, fx, now); break;
                    case Fx.Fireball: if (actor != target) _jobs.Add(new Job { At = now + 0.1f, Fx = fx, Actor = actor, Target = target, Dur = Mathf.Max(0.05f, hit - 0.1f) }); break;
                    case Fx.ArrowTrail: { float draw = plan.Steps[0].Seconds; _jobs.Add(new Job { At = now + draw, Fx = fx, Actor = actor, Target = target, Dur = Mathf.Max(0.05f, hit - draw) }); break; }
                    case Fx.Burst:
                        _victims.Add(target);
                        if (!more) { _jobs.Add(new Job { At = now + hit, Fx = fx, Pos = Center(_victims), HasPos = true }); _victims.Clear(); }
                        break;
                    case Fx.Dust: _jobs.Add(new Job { At = now + AnimationMap.MovePerCell, Fx = fx, Actor = actor, Target = actor }); break;
                    case Fx.Heal: case Fx.Sparkle: _jobs.Add(new Job { At = now + (fx == Fx.Heal ? 0.4f : 0.35f), Fx = fx, Actor = actor, Target = actor }); break;
                    case Fx.Puff: _jobs.Add(new Job { At = now, Fx = fx, Actor = target, Target = target }); break;
                    default: _jobs.Add(new Job { At = now + hit, Fx = fx, Actor = actor, Target = target }); break;
                }
            }
        }

        /// <summary>The middle of the cells the fireball reached (its 3×3 area is centred on the aimed cell).</summary>
        private Vector3 Center(List<int> ids)
        {
            Vector3 lo = P(ids[0]), hi = lo;
            foreach (var id in ids) { var p = P(id); lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); }
            var c = (lo + hi) / 2f;
            return new Vector3(Mathf.Round(c.x), 0.05f, Mathf.Round(c.z));
        }

        /// <summary>The fighter's turn began: its guard glow ends.</summary>
        public void EndGuard(int id) => EndLoop(id, Fx.Guard);

        private void StartLoop(int id, Fx fx, float now)
        {
            foreach (var l in _loops) if (l.Id == id && l.Fx == fx) return;
            _loops.Add(new Loop { Ps = _pool.Play(fx, P(id) + Vector3.up * Defs[fx].Y, now, float.PositiveInfinity), Id = id, Fx = fx });
        }

        private void EndLoop(int id, Fx fx)
        {
            for (int i = 0; i < _loops.Count; i++)
                if (_loops[i].Id == id && _loops[i].Fx == fx) { _pool.Release(_loops[i].Ps); _loops.RemoveAt(i); return; }
        }

        public void Tick(float now)
        {
            for (int i = _jobs.Count - 1; i >= 0; i--)
            {
                var j = _jobs[i];
                if (now < j.At) continue;
                _jobs[i] = _jobs[_jobs.Count - 1]; _jobs.RemoveAt(_jobs.Count - 1);
                Fire(j, now);
            }
            for (int i = _flights.Count - 1; i >= 0; i--)
            {
                var f = _flights[i];
                float t = (now - f.T0) / f.Dur;
                if (f.Ps == null || t >= 1f) { _pool.Release(f.Ps); _flights[i] = _flights[_flights.Count - 1]; _flights.RemoveAt(_flights.Count - 1); continue; }
                var up = Vector3.up * Up;
                f.Ps.transform.position = Vector3.Lerp(P(f.Actor) + up, P(f.Target) + up, t);
            }
            foreach (var l in _loops) if (l.Ps != null) l.Ps.transform.position = P(l.Id) + Vector3.up * Defs[l.Fx].Y;
            _pool.Tick(now);
        }

        private void Fire(Job j, float now)
        {
            var d = Defs[j.Fx];
            if (j.Fx == Fx.Fireball || j.Fx == Fx.ArrowTrail)
            {
                _flights.Add(new Flight { Ps = _pool.Play(j.Fx, P(j.Actor) + Vector3.up * Up, now, float.PositiveInfinity), Actor = j.Actor, Target = j.Target, T0 = now, Dur = j.Dur });
                return;
            }
            var at = (j.HasPos ? j.Pos : P(j.Target)) + Vector3.up * d.Y;
            _pool.Play(j.Fx, at, now, d.Dur + d.Life);
            if (j.Fx == Fx.SparkBig) _rig.Shake(ShakeAmp, ShakeTime, now);
        }

        public void Clear()
        {
            _jobs.Clear(); _flights.Clear(); _loops.Clear(); _victims.Clear();
            _pool.Clear();
        }

        public void Dispose() { Clear(); foreach (var m in _mats.Values) UnityEngine.Object.Destroy(m); _mats.Clear(); }

        // ---- particle system construction ----
        private Material MatFor(string tex)
        {
            if (_mats.TryGetValue(tex, out var m)) return m;
            var t = Resources.Load<Texture2D>("Arena/Fx/" + tex);
            if (t == null && _warned.Add(tex)) Debug.LogWarning("Arena: falta la textura de efecto " + tex + " (Arena/Art/Build Effects).");
            m = new Material(_k.Host.sprite) { mainTexture = t };
            return _mats[tex] = m;
        }

        private ParticleSystem Make(Fx fx)
        {
            var d = Defs[fx];
            var go = new GameObject("fx-" + fx);
            go.transform.SetParent(_k.Root, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main;
            m.playOnAwake = false; m.loop = d.Loop; m.duration = d.Dur; m.maxParticles = d.Max;
            m.startLifetime = new ParticleSystem.MinMaxCurve(d.Life * 0.7f, d.Life);
            m.startSpeed = new ParticleSystem.MinMaxCurve(d.SpeedMin, d.SpeedMax);
            m.startSize = new ParticleSystem.MinMaxCurve(d.SizeMin * SizeScale, d.SizeMax * SizeScale); // cells are ~25 px in the overview: particles must be bold
            m.startColor = d.Col;
            m.gravityModifier = d.Grav;
            m.simulationSpace = d.Local ? ParticleSystemSimulationSpace.Local : ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = d.Rate;
            if (d.Burst > 0) em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)d.Burst) });
            var sh = ps.shape;
            sh.enabled = true;
            if (d.Box) { sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(d.Radius * 2f, d.Radius * 2f, 0.05f); sh.rotation = new Vector3(-90f, 0f, 0f); } // box emits along +Z: tilted to shoot up over the 3×3 area
            else if (d.Flat) { sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = d.Radius; sh.rotation = new Vector3(90f, 0f, 0f); }
            else { sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = d.Radius; }
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.6f, 0.4f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = MatFor(d.Tex);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            go.SetActive(false);
            return ps;
        }
    }
}
