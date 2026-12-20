using System.Collections.Generic;
using UnityEngine;

namespace Ruckus
{
    /// <summary>Client-side projectile: simulated deterministically from spawn data, removed on server end event.</summary>
    public class ProjectileVisual : MonoBehaviour
    {
        static readonly List<ProjectileVisual> live = new List<ProjectileVisual>();
        static Mesh sphere;

        ProjType type;
        Vector3 vel;
        float gravity;
        float life;
        Transform model;
        TrailRenderer trail;
        Light glow;
        Color color;
        Vector3 spin;
        bool ended;
        Brawler homing;
        float turnRate;

        public void SetHoming(Brawler target, float rate) { homing = target; turnRate = rate; }

        public static ProjectileVisual Create(int id, ProjType type, Vector3 pos, Vector3 vel, float gravity, int team)
        {
            var go = new GameObject("proj_" + type + "_" + id);
            go.transform.position = pos;
            var v = go.AddComponent<ProjectileVisual>();
            v.Init(type, vel, gravity);
            live.Add(v);
            return v;
        }

        public static void ClearAll()
        {
            foreach (var v in live) if (v) Destroy(v.gameObject);
            live.Clear();
        }

        static Mesh SphereMesh()
        {
            if (sphere != null) return sphere;
            var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere = g.GetComponent<MeshFilter>().sharedMesh;
            Destroy(g);
            return sphere;
        }

        void Init(ProjType t, Vector3 v, float g)
        {
            type = t; vel = v; gravity = g;
            float size = 0.3f, trailW = 0.25f, trailT = 0.18f, light = 0;
            switch (t)
            {
                case ProjType.VoltBolt: color = new Color(0.4f, 0.9f, 1f); size = 0.32f; trailW = 0.22f; trailT = 0.12f; light = 2f; break;
                case ProjType.VoltBoltBig: color = new Color(0.55f, 0.95f, 1f); size = 0.5f; trailW = 0.35f; trailT = 0.16f; light = 3.5f; break;
                case ProjType.VoltBeam: color = new Color(0.65f, 0.95f, 1f); size = 0.7f; trailW = 0.6f; trailT = 0.25f; light = 5f; break;
                case ProjType.VoltOrb: color = new Color(0.4f, 0.75f, 1f); size = 1.0f; trailW = 0.5f; trailT = 0.3f; light = 6f; break;
                case ProjType.NovaBlob: color = FxManager.PaintColor(); size = 0.36f; trailW = 0.25f; trailT = 0.15f; light = 0f; break;
                case ProjType.NovaBomb: color = FxManager.PaintColor(); size = 0.6f; trailW = 0.3f; trailT = 0.3f; light = 2.5f; break;
                case ProjType.NovaGrenade: color = new Color(0.9f, 0.3f, 0.8f); size = 0.5f; trailW = 0.25f; trailT = 0.3f; light = 2f; break;
                case ProjType.Crate:
                case ProjType.Barrel: color = Color.white; trailW = 0.4f; trailT = 0.2f; break;
                case ProjType.Baseball: color = new Color(0.66f, 0.48f, 1f); size = 0.3f; trailW = 0.18f; trailT = 0.22f; light = 1.2f; break;
                case ProjType.BigBall: color = new Color(0.66f, 0.48f, 1f); size = 1.5f; trailW = 0.9f; trailT = 0.35f; light = 5f; break;
            }

            if (t == ProjType.Crate || t == ProjType.Barrel)
            {
                var prefab = Resources.Load<GameObject>(t == ProjType.Crate ? "Props/Crate" : "Props/Barrel");
                if (prefab != null)
                {
                    model = Instantiate(prefab, transform).transform;
                    model.localPosition = Vector3.zero;
                    foreach (var c in model.GetComponentsInChildren<Collider>()) Destroy(c);
                }
                spin = new Vector3(Random.Range(-400, 400), Random.Range(-200, 200), Random.Range(-400, 400));
            }
            else if (t == ProjType.Baseball || t == ProjType.BigBall)
            {
                // a stitched bone-white ball with a violet glow
                var ball = new GameObject("ball");
                ball.transform.SetParent(transform, false);
                ball.transform.localScale = Vector3.one * size;
                ball.AddComponent<MeshFilter>().sharedMesh = SphereMesh();
                var br = ball.AddComponent<MeshRenderer>();
                var solid = Resources.Load<Material>("Materials/Toon_Prop");
                if (solid != null)
                {
                    var sm = new Material(solid);
                    sm.SetColor("_BaseColor", new Color(0.93f, 0.9f, 0.84f));
                    sm.SetFloat("_UseVertexColor", 0);
                    sm.SetFloat("_EmissionStrength", 0.15f);
                    br.sharedMaterial = sm;
                }
                br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                for (int k = 0; k < 2; k++)
                {
                    // two seams
                    var seam = new GameObject("seam" + k);
                    seam.transform.SetParent(ball.transform, false);
                    seam.transform.localScale = new Vector3(1.03f, 0.08f, 1.03f);
                    seam.transform.localRotation = Quaternion.Euler(k == 0 ? 25f : -25f, k * 90f, 70f);
                    seam.AddComponent<MeshFilter>().sharedMesh = SphereMesh();
                    var srd = seam.AddComponent<MeshRenderer>();
                    var stm = new Material(FxManager.Mat("fx_soft", true));
                    stm.SetColor("_TintColor", new Color(0.9f, 0.1f, 0.2f) * 1.4f);
                    srd.sharedMaterial = stm;
                    srd.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                var halo = new GameObject("halo");
                halo.transform.SetParent(transform, false);
                halo.transform.localScale = Vector3.one * size * 2.2f;
                halo.AddComponent<MeshFilter>().sharedMesh = SphereMesh();
                var hr = halo.AddComponent<MeshRenderer>();
                var hm = new Material(FxManager.Mat("fx_glow", true));
                hm.SetColor("_TintColor", color * 0.7f);
                hr.sharedMaterial = hm;
                hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                model = ball.transform;
                spin = new Vector3(900f, 0f, 0f);
            }
            else
            {
                bool paint = t == ProjType.NovaBlob || t == ProjType.NovaBomb || t == ProjType.NovaGrenade;
                // glowing core
                var core = new GameObject("core");
                core.transform.SetParent(transform, false);
                core.transform.localScale = Vector3.one * size;
                core.AddComponent<MeshFilter>().sharedMesh = SphereMesh();
                var mr = core.AddComponent<MeshRenderer>();
                var m = new Material(FxManager.Mat("fx_soft", true));
                m.SetColor("_TintColor", paint ? color * 1.3f : color * 2.2f);
                mr.sharedMaterial = m;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                // glow halo billboard via particle-less quad: use a second larger sphere, additive and dim
                var halo = new GameObject("halo");
                halo.transform.SetParent(transform, false);
                halo.transform.localScale = Vector3.one * size * (paint ? 1.5f : 2.6f);
                halo.AddComponent<MeshFilter>().sharedMesh = SphereMesh();
                var hr = halo.AddComponent<MeshRenderer>();
                var hm = new Material(FxManager.Mat("fx_glow", true));
                hm.SetColor("_TintColor", color * (paint ? 0.5f : 0.8f));
                hr.sharedMaterial = hm;
                hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                model = core.transform;
                if (paint)
                {
                    var solid = Resources.Load<Material>("Materials/Toon_Prop");
                    if (solid != null)
                    {
                        var sm = new Material(solid);
                        sm.SetColor("_BaseColor", color);
                        sm.SetFloat("_UseVertexColor", 0);
                        sm.SetFloat("_EmissionStrength", 0.6f);
                        mr.sharedMaterial = sm;
                    }
                }
            }

            trail = gameObject.AddComponent<TrailRenderer>();
            trail.time = trailT;
            trail.minVertexDistance = 0.1f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0, 1), new Keyframe(1, 0));
            trail.widthMultiplier = trailW;
            trail.sharedMaterial = FxManager.Mat(t == ProjType.Crate || t == ProjType.Barrel ? "fx_smoke" : "fx_streak", t != ProjType.Crate && t != ProjType.Barrel);
            var grad = new Gradient();
            Color tc = t == ProjType.Crate || t == ProjType.Barrel ? new Color(0.8f, 0.8f, 0.8f, 0.35f) : color;
            grad.SetKeys(new[] { new GradientColorKey(tc, 0), new GradientColorKey(tc, 1) }, new[] { new GradientAlphaKey(tc.a, 0), new GradientAlphaKey(0, 1) });
            trail.colorGradient = grad;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.numCapVertices = 2;

            if (light > 0 && Game.Settings.quality > 0)
            {
                glow = gameObject.AddComponent<Light>();
                glow.type = LightType.Point;
                glow.color = color;
                glow.range = 3f + light;
                glow.intensity = light;
                glow.shadows = LightShadows.None;
            }
            if (vel.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(vel);
        }

        public void Advance(float t)
        {
            float step = 1f / 60f;
            while (t > 0)
            {
                float dt = Mathf.Min(step, t);
                Step(dt);
                t -= dt;
            }
        }

        void Step(float dt)
        {
            MatchManager.SteerHoming(ref vel, transform.position, homing, turnRate, dt);
            transform.position += vel * dt;
            vel += Vector3.down * gravity * dt;
        }

        void Update()
        {
            if (ended) return;
            float dt = Time.deltaTime;
            Step(dt);
            life += dt;
            if (model != null)
            {
                if (spin != Vector3.zero) model.Rotate(spin * dt, Space.Self);
                else
                {
                    float pulse = 1f + Mathf.Sin(life * 40f) * 0.12f;
                    model.localScale = Vector3.one * (BaseSize() * pulse);
                }
            }
            if (vel.sqrMagnitude > 0.01f && (spin == Vector3.zero || type == ProjType.Baseball || type == ProjType.BigBall)) transform.rotation = Quaternion.LookRotation(vel);
            if (life > 6f) Destroy(gameObject);
        }

        float BaseSize()
        {
            switch (type)
            {
                case ProjType.VoltBolt: return 0.32f;
                case ProjType.VoltBoltBig: return 0.5f;
                case ProjType.VoltBeam: return 0.7f;
                case ProjType.VoltOrb: return 1.0f;
                case ProjType.NovaBlob: return 0.36f;
                case ProjType.NovaBomb: return 0.6f;
                case ProjType.NovaGrenade: return 0.5f;
                default: return 1f;
            }
        }

        public void End(Vector3 pos, bool impact)
        {
            if (ended) return;
            ended = true;
            transform.position = pos;
            if (impact)
            {
                switch (type)
                {
                    case ProjType.VoltBolt:
                    case ProjType.VoltBoltBig:
                    case ProjType.VoltBeam:
                        FxManager.Play(FxId.ZapHit, pos, -vel, 0, null);
                        break;
                    case ProjType.NovaBlob:
                        FxManager.Play(FxId.PaintSplash, pos, Vector3.up, 0.4f, null);
                        break;
                    case ProjType.Crate:
                        FxManager.Play(FxId.CrateBreak, pos, Vector3.up, 1, null);
                        break;
                    case ProjType.Baseball:
                        FxManager.Play(FxId.HitSpark, pos, -vel, 0, null);
                        break;
                }
            }
            if (model != null) Destroy(model.gameObject);
            if (glow != null) glow.enabled = false;
            foreach (Transform c in transform) Destroy(c.gameObject);
            live.Remove(this);
            Destroy(gameObject, trail != null ? trail.time + 0.05f : 0f);
        }

        void OnDestroy() { live.Remove(this); }
    }

    /// <summary>Client-side area effects (smoke, storm, goo, festival).</summary>
    public class ZoneVisual : MonoBehaviour
    {
        static readonly List<ZoneVisual> live = new List<ZoneVisual>();
        ZoneType type;
        float radius, duration, t, nextBolt;
        GameObject ring;
        Material ringMat;
        Color color;
        readonly List<ParticleSystem> systems = new List<ParticleSystem>();
        Light lightC;

        public static ZoneVisual Create(ZoneType type, Vector3 pos, float radius, float duration, int team, Brawler owner)
        {
            var go = new GameObject("zone_" + type);
            go.transform.position = pos;
            var z = go.AddComponent<ZoneVisual>();
            z.Init(type, radius, duration, owner);
            live.Add(z);
            return z;
        }

        public static void ClearAll()
        {
            foreach (var z in live) if (z) Destroy(z.gameObject);
            live.Clear();
        }

        void OnDestroy() { live.Remove(this); }

        void Init(ZoneType tp, float r, float dur, Brawler owner)
        {
            type = tp; radius = r; duration = dur;
            Color teamC = owner != null ? FxManager.TeamColorFor(owner) : Color.white;
            switch (tp)
            {
                case ZoneType.VexSmoke:
                    color = new Color(0.45f, 0.3f, 0.6f);
                    systems.Add(Loop("fx_smoke", false, new Color(0.3f, 0.24f, 0.38f, 0.8f), 40, new Vector2(1.5f, 2.5f), new Vector2(1.8f, 3.4f), r * 0.8f, 0.3f, 0.9f));
                    break;
                case ZoneType.VoltStorm:
                    color = new Color(0.4f, 0.85f, 1f);
                    var cloud = Loop("fx_smoke", false, new Color(0.12f, 0.14f, 0.22f, 0.85f), 30, new Vector2(1.5f, 2.2f), new Vector2(3f, 5f), r, 0.1f, 0f);
                    cloud.transform.position += Vector3.up * 8f;
                    systems.Add(cloud);
                    systems.Add(Loop("fx_star", true, new Color(0.5f, 0.9f, 1f), 30, new Vector2(0.3f, 0.6f), new Vector2(0.1f, 0.25f), r, 1.5f, 0.2f));
                    if (Game.Settings.quality > 0)
                    {
                        lightC = new GameObject("l").AddComponent<Light>();
                        lightC.transform.SetParent(transform, false);
                        lightC.transform.localPosition = Vector3.up * 4f;
                        lightC.type = LightType.Point; lightC.color = color; lightC.range = r * 2.5f; lightC.intensity = 3f; lightC.shadows = LightShadows.None;
                    }
                    break;
                case ZoneType.NovaGoo:
                    color = new Color(1f, 0.35f, 0.7f);
                    FxManager.Play(FxId.PaintSplash, transform.position, Vector3.up, r, null);
                    systems.Add(Loop("fx_soft", false, new Color(1f, 0.45f, 0.75f, 0.9f), 20, new Vector2(0.5f, 0.9f), new Vector2(0.15f, 0.35f), r * 0.9f, 1.2f, 0f));
                    break;
                case ZoneType.NovaFestival:
                    color = new Color(1f, 0.85f, 0.3f);
                    systems.Add(Loop("fx_star", true, Color.white, 50, new Vector2(1.2f, 2f), new Vector2(0.15f, 0.35f), r, 3f, -0.3f, true));
                    systems.Add(Loop("fx_soft", false, Color.white, 30, new Vector2(1.5f, 2.5f), new Vector2(0.1f, 0.18f), r * 0.8f, 5f, 0.5f, true));
                    if (Game.Settings.quality > 0)
                    {
                        lightC = new GameObject("l").AddComponent<Light>();
                        lightC.transform.SetParent(transform, false);
                        lightC.transform.localPosition = Vector3.up * 3f;
                        lightC.type = LightType.Point; lightC.color = color; lightC.range = r * 2.2f; lightC.intensity = 4f; lightC.shadows = LightShadows.None;
                    }
                    break;
                case ZoneType.Fire:
                    color = new Color(1f, 0.45f, 0.12f);
                    systems.Add(Loop("fx_soft", true, new Color(1f, 0.5f, 0.15f, 1f), 60, new Vector2(0.4f, 0.8f), new Vector2(0.4f, 0.9f), r * 0.85f, 1.8f, -0.4f));
                    systems.Add(Loop("fx_smoke", false, new Color(0.1f, 0.07f, 0.07f, 0.7f), 14, new Vector2(1.2f, 2f), new Vector2(1f, 1.8f), r * 0.7f, 1.2f, -0.2f));
                    if (Game.Settings.quality > 0)
                    {
                        lightC = new GameObject("l").AddComponent<Light>();
                        lightC.transform.SetParent(transform, false);
                        lightC.transform.localPosition = Vector3.up * 1.5f;
                        lightC.type = LightType.Point; lightC.color = color; lightC.range = r * 2.6f; lightC.intensity = 4f; lightC.shadows = LightShadows.None;
                    }
                    break;
                default:
                    color = new Color(1f, 0.6f, 0.2f);
                    break;
            }
            // readable team-colored edge
            ring = FxManager.GroundRing(transform, Color.Lerp(color, teamC, 0.45f), r, 1.4f, tp == ZoneType.VexSmoke ? "fx_ring" : "fx_zone");
            ringMat = ring.GetComponent<Renderer>().sharedMaterial;
            ring.transform.localPosition = Vector3.up * 0.08f;
            if (Physics.Raycast(transform.position + Vector3.up * 2f, Vector3.down, out var hit, 6f, Layers.EnvMask))
                transform.position = hit.point;
        }

        ParticleSystem Loop(string tex, bool add, Color c, float rate, Vector2 life, Vector2 size, float shapeR, float speed, float gravity, bool rainbow = false)
        {
            var go = new GameObject("ps");
            go.SetActive(false);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.up * 0.6f;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.duration = 1f;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.3f, speed);
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f);
            main.maxParticles = 200;
            if (rainbow)
            {
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.3f, 0.6f), 0), new GradientColorKey(new Color(1f, 0.85f, 0.25f), 0.33f),
                                  new GradientColorKey(new Color(0.2f, 0.9f, 0.75f), 0.66f), new GradientColorKey(new Color(0.55f, 0.4f, 1f), 1f) },
                          new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) });
                main.startColor = new ParticleSystem.MinMaxGradient(g) { mode = ParticleSystemGradientMode.RandomColor };
            }
            else main.startColor = c;
            var em = ps.emission;
            em.rateOverTime = rate;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Circle;
            sh.radius = shapeR;
            sh.rotation = new Vector3(-90, 0, 0);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var gr = new Gradient();
            gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                       new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.2f), new GradientAlphaKey(0.8f, 0.7f), new GradientAlphaKey(0, 1) });
            col.color = gr;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = FxManager.Mat(tex, add);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.maxParticleSize = 4f;
            go.SetActive(true);
            ps.Play();
            return ps;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            t += dt;
            float fadeOut = Mathf.Clamp01((duration - t) / 0.5f);
            float fadeIn = Mathf.Clamp01(t / 0.25f);
            if (ringMat != null)
            {
                Color c = color * (1.2f + Mathf.Sin(t * 6f) * 0.2f) * fadeIn * fadeOut;
                ringMat.SetColor("_TintColor", c);
                ring.transform.localRotation = Quaternion.Euler(0, t * 25f, 0);
            }
            if (lightC != null) lightC.intensity = (type == ZoneType.VoltStorm || type == ZoneType.Fire ? 3f + Mathf.PerlinNoise(t * 8f, 0) * 3f : 4f) * fadeOut;
            if (type == ZoneType.VoltStorm && t > nextBolt && t < duration - 0.2f)
            {
                nextBolt = t + Random.Range(0.12f, 0.3f);
                Vector2 rr = Random.insideUnitCircle * radius;
                Vector3 p = transform.position + new Vector3(rr.x, 0, rr.y);
                FxManager.I?.Lightning(p + Vector3.up * 8f, p, new Color(0.55f, 0.9f, 1f), 0.25f, 0.12f);
            }
            if (t >= duration)
            {
                foreach (var ps in systems) if (ps != null) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                if (ring != null) ring.SetActive(false);
                if (t >= duration + 2.5f) Destroy(gameObject);
            }
        }
    }
}
