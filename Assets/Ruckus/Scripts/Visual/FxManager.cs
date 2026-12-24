using System.Collections.Generic;
using UnityEngine;

namespace Ruckus
{
    /// <summary>All visual effects, built in code: pooled particle templates, light flashes, lightning lines and slash arcs.</summary>
    public class FxManager : MonoBehaviour
    {
        public static FxManager I;

        class Tpl
        {
            public string name;
            public ParticleSystem src;
            public float size0, size1, speed0, speed1, shapeR;
            public int burst;
            public readonly List<ParticleSystem> pool = new List<ParticleSystem>();
        }

        readonly Dictionary<string, Tpl> tpls = new Dictionary<string, Tpl>();
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        Transform poolRoot;

        // light flashes
        class Flash { public Light l; public float t, dur, intensity; }
        readonly List<Flash> flashes = new List<Flash>();

        // lightning lines
        class Bolt { public LineRenderer lr; public float t, dur; public Color c; public Vector3 a, b; public float width; public float reseed; }
        readonly List<Bolt> bolts = new List<Bolt>();

        // slash arcs
        class Arc { public MeshRenderer mr; public float t, dur; public Color c; public MaterialPropertyBlock mpb; public Quaternion rot; public float sweep; }
        readonly List<Arc> arcs = new List<Arc>();
        static Mesh arcMesh, quadMesh, cubeMesh;

        // danger marks: a red ring where something is about to land, filling up until it does
        class Mark { public GameObject edge, fill; public Material em, fm; public float t, dur, R; public Brawler follow; }
        readonly List<Mark> marks = new List<Mark>();

        void Danger(Vector3 pos, float R, float dur, Brawler follow)
        {
            var m = new Mark { R = R, dur = Mathf.Max(0.2f, dur), follow = follow };
            m.edge = GroundRing(poolRoot, Color.white, R, 1f, "fx_ring");
            m.fill = GroundRing(poolRoot, Color.white, 0.1f, 1f, "fx_soft");
            m.em = m.edge.GetComponent<Renderer>().sharedMaterial;
            m.fm = m.fill.GetComponent<Renderer>().sharedMaterial;
            m.edge.transform.position = pos + Vector3.up * 0.09f;
            m.fill.transform.position = pos + Vector3.up * 0.1f;
            marks.Add(m);
        }

        static void Drop(Mark m)
        {
            if (m.edge != null) Destroy(m.edge);
            if (m.fill != null) Destroy(m.fill);
            if (m.em != null) Destroy(m.em);
            if (m.fm != null) Destroy(m.fm);
        }

        void UpdateMarks(float dt)
        {
            for (int i = marks.Count - 1; i >= 0; i--)
            {
                var m = marks[i];
                m.t += dt;
                if (m.t >= m.dur || m.edge == null) { Drop(m); marks.RemoveAt(i); continue; }
                if (m.follow != null)
                {
                    m.edge.transform.position = m.follow.transform.position + Vector3.up * 0.09f;
                    m.fill.transform.position = m.follow.transform.position + Vector3.up * 0.1f;
                }
                float p = m.t / m.dur;
                float d = m.R * 2f * (1f + Mathf.Sin(m.t * 20f) * 0.015f), f = Mathf.Max(0.1f, m.R * 2f * p);
                m.edge.transform.localScale = new Vector3(d, 1, d);
                m.fill.transform.localScale = new Vector3(f, 1, f);
                m.em.SetColor("_TintColor", new Color(1f, 0.2f, 0.08f) * (1f + p * 1.4f));
                m.fm.SetColor("_TintColor", new Color(1f, 0.16f, 0.05f) * (0.35f + p * 0.55f));
            }
        }

        void Awake()
        {
            I = this;
            poolRoot = transform;
            BuildTemplates();
            gameObject.AddComponent<HordeMood>();
        }

        // ============================================================ MATERIALS
        public static Material Mat(string tex, bool additive, bool ztestAlways = false)
        {
            string key = tex + (additive ? "_add" : "_alpha") + (ztestAlways ? "_top" : "");
            if (mats.TryGetValue(key, out var m) && m != null) return m;
            var baseMat = Resources.Load<Material>(additive ? "FX/ParticleAdd" : "FX/ParticleAlpha");
            m = baseMat != null ? new Material(baseMat) : new Material(Shader.Find("Ruckus/Particle"));
            m.name = key;
            var t = Resources.Load<Texture2D>("FX/" + tex);
            if (t != null) m.SetTexture("_MainTex", t);
            m.SetColor("_TintColor", Color.white);
            m.SetFloat("_Intensity", additive ? 2.2f : 1f);
            m.SetFloat("_SrcBlend", additive ? 1f : 5f);
            m.SetFloat("_DstBlend", additive ? 1f : 10f);
            m.SetFloat("_ZTestMode", ztestAlways ? 8f : 4f);
            m.renderQueue = 3000 + (additive ? 10 : 0);
            mats[key] = m;
            return m;
        }

        static Mesh QuadMesh()
        {
            if (quadMesh != null) return quadMesh;
            quadMesh = new Mesh { name = "fxquad" };
            quadMesh.vertices = new[] { new Vector3(-0.5f, 0, -0.5f), new Vector3(0.5f, 0, -0.5f), new Vector3(0.5f, 0, 0.5f), new Vector3(-0.5f, 0, 0.5f) };
            quadMesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            quadMesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            quadMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            quadMesh.RecalculateBounds();
            return quadMesh;
        }

        static Mesh CubeMesh()
        {
            if (cubeMesh != null) return cubeMesh;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cubeMesh = go.GetComponent<MeshFilter>().sharedMesh;
            Destroy(go);
            return cubeMesh;
        }

        static Mesh ArcMesh()
        {
            if (arcMesh != null) return arcMesh;
            // half ring in XZ plane, from -100 to +100 degrees, inner 0.55 outer 1.0, uv.x along arc, alpha in color
            int seg = 24;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var col = new List<Color>(); var tri = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float u = i / (float)seg;
                float a = Mathf.Lerp(-100f, 100f, u) * Mathf.Deg2Rad;
                Vector3 d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                float inner = Mathf.Lerp(0.94f, 0.46f, Mathf.Pow(Mathf.Sin(Mathf.Pow(u, 0.75f) * Mathf.PI), 0.8f));
                v.Add(d * inner); v.Add(d * 1.0f);
                uv.Add(new Vector2(u, 0)); uv.Add(new Vector2(u, 1));
                float al = Mathf.Clamp01(u * 2.2f) * Mathf.Clamp01((1f - u) * 12f); // tail fades, the head is crisp
                col.Add(new Color(1, 1, 1, al)); col.Add(new Color(1, 1, 1, al));
                if (i < seg)
                {
                    int k = i * 2;
                    tri.AddRange(new[] { k, k + 1, k + 3, k, k + 3, k + 2 });
                }
            }
            arcMesh = new Mesh { name = "arc" };
            arcMesh.SetVertices(v); arcMesh.SetUVs(0, uv); arcMesh.SetColors(col); arcMesh.SetTriangles(tri, 0);
            arcMesh.RecalculateBounds();
            return arcMesh;
        }

        // ============================================================ TEMPLATES
        Tpl T(string name, string tex, bool add, Vector2 life, Vector2 speed, Vector2 size, int burst, Color color,
              ParticleSystemShapeType shape = ParticleSystemShapeType.Sphere, float shapeR = 0.1f, float gravity = 0f,
              ParticleSystemRenderMode mode = ParticleSystemRenderMode.Billboard, float stretch = 0f, float drag = 0f,
              float grow = 1f, bool fadeIn = false, float rot = 180f, float shapeArc = 360f, bool topmost = false)
        {
            var go = new GameObject("tpl_" + name);
            go.SetActive(false);
            go.transform.SetParent(poolRoot, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 0.25f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startColor = color;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.Max(8, burst * 2);
            main.startRotation = new ParticleSystem.MinMaxCurve(-rot * Mathf.Deg2Rad, rot * Mathf.Deg2Rad);
            main.scalingMode = ParticleSystemScalingMode.Local;
            var em = ps.emission;
            em.rateOverTime = 0;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)burst) });
            var sh = ps.shape;
            sh.enabled = shape != ParticleSystemShapeType.Sphere || shapeR > 0;
            sh.shapeType = shape;
            sh.radius = Mathf.Max(0.001f, shapeR);
            sh.arc = shapeArc;
            if (shape == ParticleSystemShapeType.Circle) sh.rotation = new Vector3(90, 0, 0);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      fadeIn ? new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.15f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0, 1) }
                             : new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0.85f, 0.5f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, grow >= 1 ? 1f / grow : 1f, 1, grow >= 1 ? 1f : grow));
            if (drag > 0)
            {
                var lv = ps.limitVelocityOverLifetime;
                lv.enabled = true;
                lv.limit = 0.1f;
                lv.dampen = drag;
            }
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = mode;
            if (mode == ParticleSystemRenderMode.Stretch) { r.velocityScale = stretch; r.lengthScale = 1.2f; }
            if (mode == ParticleSystemRenderMode.Mesh)
            {
                r.mesh = CubeMesh();
                r.sharedMaterial = Mat("fx_soft", false);
                main.startRotation3D = true;
                main.startRotationX = new ParticleSystem.MinMaxCurve(0, 6.28f);
                main.startRotationY = new ParticleSystem.MinMaxCurve(0, 6.28f);
                main.startRotationZ = new ParticleSystem.MinMaxCurve(0, 6.28f);
                var rol = ps.rotationOverLifetime;
                rol.enabled = true;
                rol.separateAxes = true;
                rol.x = new ParticleSystem.MinMaxCurve(-8, 8); rol.y = new ParticleSystem.MinMaxCurve(-8, 8); rol.z = new ParticleSystem.MinMaxCurve(-8, 8);
            }
            else r.sharedMaterial = Mat(tex, add, topmost);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortMode = ParticleSystemSortMode.YoungestInFront;
            r.maxParticleSize = 3f;
            var t = new Tpl { name = name, src = ps, size0 = size.x, size1 = size.y, speed0 = speed.x, speed1 = speed.y, shapeR = shapeR, burst = burst };
            tpls[name] = t;
            return t;
        }

        void BuildTemplates()
        {
            var W = Color.white;
            var H = ParticleSystemRenderMode.HorizontalBillboard;
            var S = ParticleSystemRenderMode.Stretch;
            var C = ParticleSystemShapeType.Circle;
            var Cone = ParticleSystemShapeType.Cone;
            var Sph = ParticleSystemShapeType.Sphere;
            var Hemi = ParticleSystemShapeType.Hemisphere;
            T("spark", "fx_star", true, new Vector2(0.15f, 0.35f), new Vector2(6, 15), new Vector2(0.07f, 0.16f), 14, new Color(1f, 0.85f, 0.45f), Sph, 0.1f, 1.5f, S, 0.045f, 0.25f, 0.6f);
            T("flash", "fx_glow", true, new Vector2(0.08f, 0.12f), new Vector2(0, 0), new Vector2(1.3f, 1.8f), 1, W, Sph, 0f, 0, ParticleSystemRenderMode.Billboard, 0, 0, 1.6f);
            T("star", "fx_star", true, new Vector2(0.18f, 0.25f), new Vector2(0, 0), new Vector2(1.0f, 1.4f), 1, W, Sph, 0f, 0, ParticleSystemRenderMode.Billboard, 0, 0, 1.8f, false, 45f);
            foreach (var k in new[] { "tok", "vol", "sir", "mob" })
                T("pow_" + k, "fx_pow_" + k, false, new Vector2(0.2f, 0.24f), new Vector2(0, 0), new Vector2(1.25f, 1.5f), 1, W, Sph, 0f, 0, ParticleSystemRenderMode.Billboard, 0, 0, 1.9f, false, 40f);
            T("lines", "fx_lines", false, new Vector2(0.16f, 0.2f), new Vector2(0, 0), new Vector2(2.2f, 2.6f), 1, W, Sph, 0f, 0, ParticleSystemRenderMode.Billboard, 0, 0, 1.7f, false, 180f);
            T("chip", "fx_star", false, new Vector2(0.3f, 0.5f), new Vector2(5f, 11f), new Vector2(0.16f, 0.34f), 8, W, Sph, 0.15f, 1.6f, ParticleSystemRenderMode.Billboard, 0, 0.1f, 0.4f, false, 180f);
            T("ringH", "fx_ring", true, new Vector2(0.38f, 0.38f), new Vector2(0, 0), new Vector2(2, 2), 1, W, Sph, 0f, 0, H, 0, 0, 6f, false, 180f);
            T("ringV", "fx_ring", true, new Vector2(0.22f, 0.22f), new Vector2(0, 0), new Vector2(1.6f, 1.6f), 1, W, Sph, 0f, 0, ParticleSystemRenderMode.Billboard, 0, 0, 4f);
            T("dust", "fx_smoke", false, new Vector2(0.5f, 0.9f), new Vector2(1.5f, 3.5f), new Vector2(0.6f, 1.1f), 10, new Color(0.96f, 0.90f, 0.80f, 0.7f), C, 0.4f, -0.05f, ParticleSystemRenderMode.Billboard, 0, 0.4f, 2.2f);
            T("dustRing", "fx_smoke", false, new Vector2(0.6f, 1.0f), new Vector2(4f, 7f), new Vector2(0.8f, 1.5f), 22, new Color(0.96f, 0.90f, 0.80f, 0.75f), C, 0.6f, -0.02f, ParticleSystemRenderMode.Billboard, 0, 0.55f, 2.4f);
            T("smoke", "fx_smoke", false, new Vector2(1.4f, 2.4f), new Vector2(0.4f, 1.6f), new Vector2(1.8f, 3.2f), 18, new Color(0.38f, 0.32f, 0.45f, 0.75f), Sph, 1.0f, -0.03f, ParticleSystemRenderMode.Billboard, 0, 0.3f, 1.8f, true);
            T("fire", "fx_glow", true, new Vector2(0.3f, 0.55f), new Vector2(2f, 7f), new Vector2(1.2f, 2.4f), 18, new Color(1f, 0.55f, 0.15f), Sph, 0.5f, -0.4f, ParticleSystemRenderMode.Billboard, 0, 0.4f, 0.4f);
            T("debris", "fx_soft", false, new Vector2(0.7f, 1.2f), new Vector2(5f, 10f), new Vector2(0.08f, 0.2f), 14, new Color(0.55f, 0.36f, 0.2f), Hemi, 0.3f, 2.5f, ParticleSystemRenderMode.Mesh, 0, 0.05f, 1f);
            T("streak", "fx_streak", true, new Vector2(0.15f, 0.3f), new Vector2(8f, 16f), new Vector2(0.15f, 0.3f), 10, W, Cone, 0.2f, 0, S, 0.06f, 0.2f, 0.5f);
            T("rise", "fx_star", true, new Vector2(0.7f, 1.2f), new Vector2(1.5f, 3.5f), new Vector2(0.12f, 0.28f), 16, new Color(0.4f, 1f, 0.55f), C, 0.7f, -0.25f, ParticleSystemRenderMode.Billboard, 0, 0.6f, 0.5f, true, 45f);
            T("splat", "fx_splat", false, new Vector2(4f, 4.5f), new Vector2(0, 0), new Vector2(2, 2), 1, W, Sph, 0f, 0, H, 0, 0, 1f, false, 180f);
            T("blob", "fx_soft", false, new Vector2(0.4f, 0.8f), new Vector2(3f, 8f), new Vector2(0.15f, 0.35f), 16, W, Hemi, 0.2f, 2f, ParticleSystemRenderMode.Billboard, 0, 0.1f, 0.6f);
            T("confetti", "fx_soft", false, new Vector2(1.2f, 2.0f), new Vector2(4f, 9f), new Vector2(0.06f, 0.12f), 40, W, Hemi, 0.5f, 0.6f, ParticleSystemRenderMode.Mesh, 0, 0.5f, 1f);
            T("zap", "fx_star", true, new Vector2(0.1f, 0.25f), new Vector2(4f, 12f), new Vector2(0.08f, 0.2f), 12, new Color(0.45f, 0.95f, 1f), Sph, 0.1f, 0, S, 0.05f, 0.2f, 0.5f);
            T("beam", "fx_streak", true, new Vector2(0.5f, 0.8f), new Vector2(8f, 14f), new Vector2(0.3f, 0.6f), 16, W, C, 0.6f, -0.5f, S, 0.12f, 0.2f, 0.7f);
            T("shard", "fx_soft", false, new Vector2(0.6f, 1.1f), new Vector2(4f, 9f), new Vector2(0.08f, 0.18f), 18, W, Sph, 0.3f, 1.8f, ParticleSystemRenderMode.Mesh, 0, 0.1f, 1f);
            T("inward", "fx_star", true, new Vector2(0.35f, 0.45f), new Vector2(-6f, -4f), new Vector2(0.1f, 0.2f), 16, W, Sph, 1.6f, 0, S, 0.05f, 0, 0.6f);
            T("puff", "fx_glow", true, new Vector2(0.12f, 0.2f), new Vector2(0.5f, 2f), new Vector2(0.5f, 0.9f), 4, W, Sph, 0.05f, 0, ParticleSystemRenderMode.Billboard, 0, 0, 1.5f);
        }

        ParticleSystem Get(Tpl t)
        {
            foreach (var p in t.pool)
                if (p != null && !p.gameObject.activeSelf) return p;
            foreach (var p in t.pool)
                if (p != null && !p.IsAlive(true)) { p.gameObject.SetActive(false); return p; }
            if (t.pool.Count >= 24) { var p0 = t.pool[0]; t.pool.RemoveAt(0); t.pool.Add(p0); p0.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); p0.gameObject.SetActive(false); return p0; }
            var ps = Instantiate(t.src, poolRoot);
            ps.name = t.name;
            t.pool.Add(ps);
            return ps;
        }

        void Emit(string name, Vector3 pos, Quaternion rot, Color? color = null, float scale = 1f, int count = -1, float speedMul = 1f)
        {
            if (!tpls.TryGetValue(name, out var t)) return;
            var ps = Get(t);
            ps.transform.SetPositionAndRotation(pos, rot);
            var main = ps.main;
            main.startSize = new ParticleSystem.MinMaxCurve(t.size0 * scale, t.size1 * scale);
            main.startSpeed = new ParticleSystem.MinMaxCurve(t.speed0 * speedMul, t.speed1 * speedMul);
            if (color.HasValue) main.startColor = color.Value;
            else main.startColor = t.src.main.startColor;
            var sh = ps.shape;
            sh.radius = Mathf.Max(0.001f, t.shapeR * Mathf.Max(0.2f, scale));
            var em = ps.emission;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(count >= 0 ? count : t.burst)) });
            ps.gameObject.SetActive(true);
            ps.Play(true);
        }

        // ============================================================ LIGHTS / BOLTS / ARCS
        public void LightFlash(Vector3 pos, Color c, float intensity, float range, float dur)
        {
            if (Game.Settings.quality == 0 && intensity < 6f) return;
            Flash f = null;
            foreach (var x in flashes) if (x.t >= x.dur) { f = x; break; }
            if (f == null)
            {
                if (flashes.Count >= 10) return;
                var go = new GameObject("flash");
                go.transform.SetParent(poolRoot, false);
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.shadows = LightShadows.None;
                f = new Flash { l = l };
                flashes.Add(f);
            }
            f.l.transform.position = pos;
            f.l.color = c;
            f.l.range = range;
            f.intensity = intensity;
            f.l.intensity = intensity;
            f.t = 0; f.dur = dur;
            f.l.enabled = true;
        }

        public void Lightning(Vector3 a, Vector3 b, Color c, float width, float dur)
        {
            Bolt bo = null;
            foreach (var x in bolts) if (x.t >= x.dur) { bo = x; break; }
            if (bo == null)
            {
                if (bolts.Count >= 24) return;
                var go = new GameObject("bolt");
                go.transform.SetParent(poolRoot, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.sharedMaterial = Mat("fx_bolt", true);
                lr.textureMode = LineTextureMode.Stretch;
                lr.numCapVertices = 2;
                lr.useWorldSpace = true;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                bo = new Bolt { lr = lr };
                bolts.Add(bo);
            }
            bo.a = a; bo.b = b; bo.c = c; bo.t = 0; bo.dur = dur; bo.width = width; bo.reseed = 0;
            bo.lr.enabled = true;
            Jag(bo);
        }

        static void Jag(Bolt bo)
        {
            float len = Vector3.Distance(bo.a, bo.b);
            int n = Mathf.Clamp((int)(len * 1.5f) + 3, 4, 24);
            bo.lr.positionCount = n;
            Vector3 d = (bo.b - bo.a);
            Vector3 side = Vector3.Cross(d.normalized, Vector3.up);
            if (side.sqrMagnitude < 0.01f) side = Vector3.right;
            side.Normalize();
            Vector3 up2 = Vector3.Cross(side, d.normalized);
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)(n - 1);
                Vector3 p = bo.a + d * u;
                if (i > 0 && i < n - 1)
                {
                    float amp = Mathf.Min(0.6f, len * 0.08f) * Mathf.Sin(u * Mathf.PI);
                    p += side * Random.Range(-amp, amp) + up2 * Random.Range(-amp, amp);
                }
                bo.lr.SetPosition(i, p);
            }
        }

        /// <summary>One brush stroke along the weapon's path; it sweeps round with the swing. glow: additive core instead of solid paint.</summary>
        public void Slash(Vector3 pos, Vector3 fwd, Color c, float radius, float tilt, float dur = 0.16f, bool glow = false)
        {
            Arc a = null;
            foreach (var x in arcs) if (x.t >= x.dur) { a = x; break; }
            if (a == null)
            {
                if (arcs.Count >= 40) return;
                var go = new GameObject("arc");
                go.transform.SetParent(poolRoot, false);
                go.AddComponent<MeshFilter>().sharedMesh = ArcMesh();
                var mr = go.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                a = new Arc { mr = mr, mpb = new MaterialPropertyBlock() };
                arcs.Add(a);
            }
            fwd.y = 0;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            a.mr.sharedMaterial = Mat("fx_slash", glow);
            a.rot = Quaternion.LookRotation(fwd.normalized) * Quaternion.Euler(0, 0, tilt);
            a.sweep = -78f;
            a.mr.transform.SetPositionAndRotation(pos, a.rot * Quaternion.Euler(0, a.sweep, 0));
            a.mr.transform.localScale = Vector3.one * radius;
            a.c = c; a.t = 0; a.dur = dur;
            a.mr.enabled = true;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            UpdateMarks(dt);
            foreach (var f in flashes)
            {
                if (f.t >= f.dur) { if (f.l.enabled) f.l.enabled = false; continue; }
                f.t += dt;
                float k = 1f - Mathf.Clamp01(f.t / f.dur);
                f.l.intensity = f.intensity * k * k;
            }
            foreach (var b in bolts)
            {
                if (b.t >= b.dur) { if (b.lr.enabled) b.lr.enabled = false; continue; }
                b.t += dt;
                b.reseed += dt;
                if (b.reseed > 0.05f) { b.reseed = 0; Jag(b); }
                float k = 1f - Mathf.Clamp01(b.t / b.dur);
                Color c = b.c; c.a = k;
                b.lr.startColor = c; b.lr.endColor = c;
                b.lr.widthMultiplier = b.width * (0.5f + 0.5f * k);
            }
            foreach (var a in arcs)
            {
                if (a.t >= a.dur) { if (a.mr.enabled) a.mr.enabled = false; continue; }
                a.t += dt;
                float u = Mathf.Clamp01(a.t / a.dur);
                float gone = Mathf.Clamp01((u - 0.45f) / 0.55f);
                Color c = a.c;
                c.a = a.c.a * (1f - gone * gone);
                float s0 = 1f - Mathf.Clamp01(u / 0.45f);
                a.mr.transform.rotation = a.rot * Quaternion.Euler(0, a.sweep * s0 * s0 + 14f * gone, 0);
                a.mpb.SetColor("_TintColor", c);
                a.mr.SetPropertyBlock(a.mpb);
                a.mr.transform.localScale *= 1f + dt * 0.7f;
            }
        }

        public static void ClearAll()
        {
            if (I == null) return;
            foreach (var t in I.tpls.Values)
                foreach (var p in t.pool) if (p != null) { p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); p.gameObject.SetActive(false); }
            foreach (var f in I.flashes) { f.t = f.dur; f.l.enabled = false; }
            foreach (var b in I.bolts) { b.t = b.dur; b.lr.enabled = false; }
            foreach (var a in I.arcs) { a.t = a.dur; a.mr.enabled = false; }
            foreach (var m in I.marks) Drop(m);
            I.marks.Clear();
        }

        // ============================================================ GROUND RING (persistent)
        public static GameObject GroundRing(Transform parent, Color color, float radius, float intensity, string tex = "fx_ring")
        {
            var go = new GameObject("GroundRing");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.up * 0.06f;
            go.transform.localScale = new Vector3(radius * 2f, 1f, radius * 2f);
            go.AddComponent<MeshFilter>().sharedMesh = QuadMesh();
            var mr = go.AddComponent<MeshRenderer>();
            var m = new Material(Mat(tex, true));
            m.SetColor("_TintColor", color * intensity);
            mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        // ============================================================ PLAY
        static Color HeroColor(Brawler src, Color fallback) => src != null ? src.Def.color : fallback;

        readonly Dictionary<Brawler, float> ultQuiet = new Dictionary<Brawler, float>();
        bool UltQuiet(Brawler src) => src != null && ultQuiet.TryGetValue(src, out float t) && Time.time < t;

        public static void Play(FxId id, Vector3 pos, Vector3 dir, float param, Brawler src)
        {
            if (I == null) return;
            I.PlayInternal(id, pos, dir, param, src);
        }

        void PlayInternal(FxId id, Vector3 pos, Vector3 dir, float param, Brawler src)
        {
            Quaternion up = Quaternion.Euler(-90, 0, 0);
            Quaternion along = dir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(dir) : Quaternion.identity;
            Quaternion back = dir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(-dir) : Quaternion.identity;
            var shake = CameraRig.I;
            float camDist = shake != null ? Vector3.Distance(shake.transform.position, pos) : 99f;
            float near = Mathf.Clamp01(1f - camDist / 30f);
            switch (id)
            {
                case FxId.HitSpark:
                    Emit("pow_" + PowOf(src), TowardsCam(pos), Quaternion.identity, null, 0.95f);
                    Emit("spark", pos, along, new Color(1f, 0.75f, 0.25f), 1.2f, 10);
                    Emit("chip", pos, along, ChipColor(src), 0.9f, 5);
                    Sfx.Play3DHero("hit_light", src != null ? (int)src.Hero : -1, pos, 0.85f);
                    break;
                case FxId.HitBig:
                    Emit("lines", TowardsCam(pos), Quaternion.identity, new Color(1f, 1f, 0.92f, 0.95f), 1.35f);
                    Emit("pow_" + PowOf(src), TowardsCam(pos), Quaternion.identity, null, 1.75f);
                    Emit("spark", pos, along, new Color(1f, 0.62f, 0.2f), 1.8f, 20, 1.4f);
                    Emit("chip", pos, along, ChipColor(src), 1.3f, 10, 1.3f);
                    LightFlash(pos, new Color(1f, 0.7f, 0.4f), 3f, 5f, 0.15f);
                    Sfx.Play3DHero("hit_heavy", src != null ? (int)src.Hero : -1, pos, 1f);
                    shake?.Shake(0.18f * near);
                    break;
                case FxId.Block:
                    Emit("spark", pos, along, new Color(0.5f, 0.85f, 1f), 1f, 12);
                    Emit("ringV", pos, Quaternion.identity, new Color(0.4f, 0.8f, 1f), 0.9f);
                    Sfx.Play3D("block", pos, 0.9f);
                    break;
                case FxId.GuardBreak:
                    Emit("shard", pos, Quaternion.identity, new Color(0.5f, 0.85f, 1f), 1.2f, 20);
                    Emit("star", pos, Quaternion.identity, new Color(0.6f, 0.9f, 1f), 1.6f);
                    LightFlash(pos, new Color(0.4f, 0.8f, 1f), 6f, 7f, 0.25f);
                    Sfx.Play3D("crate_break", pos, 1f);
                    Sfx.Play3D("hit_heavy", pos, 0.8f);
                    break;
                case FxId.Slam:
                    Emit("dustRing", pos + Vector3.up * 0.1f, Quaternion.identity, null, Mathf.Max(0.8f, param * 0.6f));
                    Emit("ringH", pos + Vector3.up * 0.1f, Quaternion.identity, new Color(1f, 0.75f, 0.4f), Mathf.Max(1f, param));
                    Emit("debris", pos, up, new Color(0.40f, 0.62f, 0.68f), 1f, 12);
                    // a bright burst where it lands, so a slam reads from across the arena
                    Emit("pow_" + PowOf(src), TowardsCam(pos + Vector3.up * 0.5f), Quaternion.identity, null, Mathf.Clamp(param * 0.95f, 1.2f, 3.2f));
                    LightFlash(pos + Vector3.up, new Color(1f, 0.85f, 0.6f), 3f, 6f, 0.2f);
                    if (!UltQuiet(src)) Sfx.Play3D("slam", pos, 1f);
                    shake?.Shake(0.25f * near);
                    break;
                case FxId.Shockwave:
                    Emit("ringH", pos + Vector3.up * 0.12f, Quaternion.identity, HeroColor(src, new Color(1f, 0.7f, 0.3f)) * 1.2f, param);
                    Emit("ringH", pos + Vector3.up * 0.1f, Quaternion.identity, Color.white, param * 0.7f);
                    Emit("dustRing", pos + Vector3.up * 0.1f, Quaternion.identity, null, Mathf.Max(1f, param * 0.45f), 30, 1.3f);
                    Emit("debris", pos, up, new Color(0.40f, 0.62f, 0.68f), 1.2f, 18);
                    LightFlash(pos + Vector3.up, HeroColor(src, Color.white), 8f, param * 2f, 0.3f);
                    if (!UltQuiet(src)) Sfx.Play3D("slam", pos, 1f, 0.03f);
                    shake?.Shake(0.4f * near);
                    break;
                case FxId.Dust:
                    Emit("dust", pos, Quaternion.identity, null, Mathf.Max(0.6f, param * 0.5f));
                    break;
                case FxId.Blink:
                    Emit("smoke", pos, Quaternion.identity, new Color(0.55f, 0.2f, 0.6f, 0.7f), 0.45f, 8);
                    Emit("zap", pos, Quaternion.identity, new Color(1f, 0.3f, 0.85f), 1f, 16);
                    Emit("flash", pos, Quaternion.identity, new Color(1f, 0.3f, 0.9f), 0.9f);
                    Sfx.Play3D("blink", pos, 0.9f);
                    break;
                case FxId.Smoke:
                    Emit("smoke", pos + Vector3.up * 0.8f, Quaternion.identity, new Color(0.35f, 0.28f, 0.42f, 0.85f), Mathf.Max(1f, param * 0.4f), 24);
                    Sfx.Play3D("smoke", pos, 1f);
                    break;
                case FxId.Explosion:
                    Emit("fire", pos, Quaternion.identity, null, Mathf.Max(0.7f, param * 0.4f), 22, Mathf.Max(0.7f, param * 0.3f));
                    Emit("lines", TowardsCam(pos + Vector3.up * 0.6f), Quaternion.identity, new Color(1f, 1f, 0.9f, 0.9f), Mathf.Max(1.4f, param * 0.75f));
                    Emit("pow_" + PowOf(src), TowardsCam(pos + Vector3.up * 0.6f), Quaternion.identity, null, Mathf.Max(1.6f, param * 0.85f));
                    Emit("smoke", pos + Vector3.up * 0.6f, Quaternion.identity, new Color(0.98f, 0.86f, 0.74f, 0.75f), Mathf.Max(0.6f, param * 0.35f), 12);
                    Emit("spark", pos, up, new Color(1f, 0.6f, 0.2f), 1.5f, 30, 1.6f);
                    Emit("ringH", pos + Vector3.up * 0.1f, Quaternion.identity, new Color(1f, 0.55f, 0.2f), param);
                    LightFlash(pos + Vector3.up, new Color(1f, 0.6f, 0.25f), 12f, param * 3f, 0.4f);
                    if (!UltQuiet(src)) Sfx.Play3D("explosion", pos, 1f, 0.05f);
                    shake?.Shake(0.5f * near);
                    break;
                case FxId.Lightning:
                {
                    Vector3 b = pos + dir.normalized * param;
                    Lightning(pos, b, new Color(0.5f, 0.9f, 1f), 0.25f, 0.3f);
                    Emit("zap", b, Quaternion.identity);
                    Sfx.Play3D("zap", pos, 0.8f);
                    break;
                }
                case FxId.ZapHit:
                    Emit("zap", pos, along);
                    Emit("flash", pos, Quaternion.identity, new Color(0.4f, 0.9f, 1f), 0.7f);
                    if (!UltQuiet(src)) Sfx.Play3D("zap", pos, 0.6f);
                    break;
                case FxId.Heal:
                    Emit("rise", pos + Vector3.up * 0.1f, Quaternion.identity, new Color(0.35f, 1f, 0.5f), 1f, param > 1 ? 30 : 10);
                    if (param > 1)
                    {
                        Emit("ringH", pos + Vector3.up * 0.1f, Quaternion.identity, new Color(0.3f, 1f, 0.5f), param);
                        LightFlash(pos + Vector3.up, new Color(0.3f, 1f, 0.5f), 5f, param * 1.5f, 0.5f);
                        Sfx.Play3D("heal", pos, 1f);
                    }
                    break;
                case FxId.PaintSplash:
                {
                    float r = param > 0.5f ? param : 1f;
                    Color pc = PaintColor();
                    Emit("blob", pos, up, pc, Mathf.Max(0.8f, r * 0.45f), param > 1 ? 26 : 10, Mathf.Max(0.8f, r * 0.4f));
                    if (param > 1)
                    {
                        Vector3 g = pos;
                        if (Physics.Raycast(pos + Vector3.up, Vector3.down, out var hit, 4f, Layers.EnvMask)) g = hit.point;
                        Emit("splat", g + Vector3.up * 0.04f, Quaternion.identity, pc, r * 1.1f);
                        Emit("splat", g + Vector3.up * 0.05f, Quaternion.identity, PaintColor(), r * 0.7f);
                        Emit("flash", pos, Quaternion.identity, pc, r * 0.5f);
                        Sfx.Play3D("paint", pos, 1f);
                    }
                    else Sfx.Play3D("paint", pos, 0.5f, 0.15f);
                    break;
                }
                case FxId.Death:
                {
                    Color c = src != null ? TeamColorFor(src) : Color.white;
                    Emit("shard", pos, Quaternion.identity, c, 1.3f, 26, 1.2f);
                    Emit("smoke", pos, Quaternion.identity, new Color(1f, 0.95f, 0.88f, 0.75f), 0.6f, 10);
                    Emit("chip", pos, up, Color.Lerp(c, Color.white, 0.2f), 1.6f, 14, 1.2f);
                    LightFlash(pos, c, 6f, 6f, 0.4f);
                    Sfx.Play3D("death", pos, 1f);
                    break;
                }
                case FxId.Respawn:
                {
                    Color c = src != null ? TeamColorFor(src) : Color.white;
                    Emit("beam", pos, up, c, 1f, 24);
                    Emit("ringH", pos + Vector3.up * 0.1f, Quaternion.identity, c, 2.2f);
                    LightFlash(pos + Vector3.up, c, 6f, 6f, 0.6f);
                    Sfx.Play3D("respawn", pos, 0.9f);
                    break;
                }
                case FxId.Pickup:
                {
                    Color c = param > 0.5f ? new Color(0.75f, 0.35f, 1f) : new Color(0.35f, 1f, 0.5f);
                    Emit("rise", pos - Vector3.up * 0.6f, Quaternion.identity, c, 1f, 24);
                    Emit("flash", pos, Quaternion.identity, c, 1.2f);
                    Sfx.Play3D("pickup", pos, 1f, 0.02f);
                    break;
                }
                case FxId.Grab:
                    Emit("puff", pos, Quaternion.identity, new Color(1f, 0.8f, 0.5f), 1f);
                    Sfx.Play3D("grab", pos, 1f);
                    break;
                case FxId.Throw:
                    Emit("dust", pos, back, null, 0.5f, 4);
                    Sfx.Play3D("throw", pos, 1f);
                    break;
                case FxId.CrateBreak:
                    Emit("debris", pos, up, param > 1.5f ? new Color(0.75f, 0.15f, 0.12f) : new Color(0.62f, 0.42f, 0.22f), 1.4f, 18);
                    Emit("dust", pos, Quaternion.identity, null, 0.7f, 6);
                    Sfx.Play3D("crate_break", pos, 1f);
                    break;
                case FxId.Uppercut:
                    Emit("streak", pos, up, new Color(1f, 0.8f, 0.4f), 1.2f, 14);
                    Emit("star", pos, Quaternion.identity, new Color(1f, 0.9f, 0.5f), 1.3f);
                    if (param > 0) shake?.Shake(0.2f * near);
                    break;
                case FxId.KO:
                    Emit("lines", TowardsCam(pos), Quaternion.identity, new Color(1f, 1f, 0.9f), 2.4f);
                    Emit("pow_" + PowOf(src), TowardsCam(pos), Quaternion.identity, null, 2.8f);
                    Emit("chip", pos, along, ChipColor(src), 1.8f, 16, 1.6f);
                    Emit("spark", pos, along, new Color(1f, 0.6f, 0.25f), 2f, 30, 2f);
                    Emit("ringV", pos, Quaternion.identity, new Color(1f, 0.3f, 0.3f), 3f);
                    Emit("streak", pos, along, new Color(1f, 0.85f, 0.5f), 1.5f, 20);
                    LightFlash(pos, new Color(1f, 0.6f, 0.3f), 14f, 10f, 0.5f);
                    Sfx.Play3D("hit_heavy", pos, 1f, 0f);
                    Sfx.Play3D("explosion", pos, 0.6f, 0f);
                    shake?.Shake(0.7f * near);
                    break;
                case FxId.Charge:
                    Emit("inward", pos, Quaternion.identity, HeroColor(src, Color.white), 1f, 18);
                    Sfx.Play3DHero("charge", src != null ? (int)src.Hero : Mathf.RoundToInt(param), pos, 0.7f, 0f);
                    break;
                case FxId.UltCast:
                {
                    Color c = HeroColor(src, Color.white);
                    Emit("ringH", pos - Vector3.up * 1.0f, Quaternion.identity, c * 1.4f, 5f);
                    Emit("beam", pos - Vector3.up * 1.2f, up, c, 1f, 20);
                    Emit("flash", pos, Quaternion.identity, c, 2.2f);
                    LightFlash(pos, c, 10f, 9f, 0.6f);
                    // the special has one sound of its own (cast + impact); its blasts stay quiet meanwhile
                    int uh = src != null ? (int)src.Hero : Mathf.RoundToInt(param);
                    Sfx.Play3DHero("ult_cast", uh, pos, 0.8f, 0f);
                    if (src != null) ultQuiet[src] = Time.time + (uh == (int)HeroId.Siren ? 0.4f : 0.8f);
                    break;
                }
                case FxId.Swing:
                case FxId.SwingHeavy:
                {
                    // a big, thick arc along the weapon's path (like the brawlers of old): hero colour outside,
                    // a hot white core inside, sized to the hit's reach so you can read who swings where
                    bool heavy = id == FxId.SwingHeavy;
                    int p = Mathf.RoundToInt(param);
                    int hero = p % 8, style = p / 8 % 8;
                    float reach = p / 64 / 10f; // the weapon's reach: the paint is as long as the hit
                    Color c = SwingColor(hero);
                    float tilt;
                    switch (style)
                    {
                        case 1: tilt = 180f + Random.Range(-8f, 8f); break;   // from the right (right -> left)
                        case 2: tilt = Random.Range(-8f, 8f); break;          // from the left (backhand)
                        case 3: tilt = -90f; break;                           // overhead, top -> down
                        case 4: tilt = 210f; break;                           // chop: high right -> low left
                        case 5: tilt = 90f; break;                            // upswing
                        default: tilt = Random.Range(-35f, 35f) + (Random.value < 0.5f ? 180f : 0f); break;
                    }
                    // the dead: a short, faint claw mark without a sound (a crowd of them would drown everything)
                    bool mob = HeroDB.IsMob(hero), boss = hero == (int)HeroId.Headliner;
                    if (mob && !boss)
                    {
                        Slash(pos - Vector3.up * 0.1f, dir, new Color(c.r, c.g, c.b, 0.65f), 1.9f, tilt, 0.2f);
                        break;
                    }
                    float r = reach > 0.5f ? reach + 0.25f : boss ? 4.6f : heavy ? 3.3f : 2.9f;
                    Vector3 at = pos - Vector3.up * 0.15f;
                    // paint stroke, a darker one just behind it for depth, a hot core on top
                    if (heavy) Slash(at - Vector3.up * 0.04f, dir, Color.Lerp(c, new Color(0.15f, 0.05f, 0.25f), 0.45f), r * 1.07f, tilt, 0.34f);
                    Slash(at, dir, c, r, tilt, heavy ? 0.32f : 0.27f);
                    Slash(at + Vector3.up * 0.03f, dir, new Color(1f, 0.97f, 0.86f, 0.95f), r * 0.86f, tilt, heavy ? 0.24f : 0.2f);
                    if (!UltQuiet(src)) Sfx.Play3DHero(heavy ? "swing_heavy" : "swing_light", hero, pos, 0.55f, 0.06f);
                    break;
                }
                case FxId.Jump:
                    Emit("dust", pos, Quaternion.identity, null, 0.45f, 5);
                    Sfx.Play3D("jump", pos, 0.4f);
                    break;
                case FxId.Land:
                    Emit("dust", pos, Quaternion.identity, null, 0.55f, 7);
                    Sfx.Play3D("land", pos, 0.7f);
                    break;
                case FxId.Dash:
                {
                    Color c = param > 0.5f ? new Color(0.4f, 0.9f, 1f) : HeroColor(src, Color.white);
                    Emit("streak", pos, back, c, 1f, 12);
                    Emit("dust", pos - Vector3.up * 0.9f, Quaternion.identity, null, 0.5f, 5);
                    if (param > 0.5f) LightFlash(pos, c, 5f, 5f, 0.3f);
                    // param < 0: starting to sprint, just the streak (no sound: it came all the time)
                    if (param > -0.5f) Sfx.Play3D("dash", pos, 0.4f);
                    break;
                }
                case FxId.StormStrike:
                {
                    Vector3 top = pos + Vector3.up * 14f + new Vector3(Random.Range(-1.5f, 1.5f), 0, Random.Range(-1.5f, 1.5f));
                    Lightning(top, pos, new Color(0.55f, 0.9f, 1f), param > 0.5f ? 0.7f : 0.45f, 0.22f);
                    Emit("zap", pos, up, null, 1f, 14);
                    Emit("ringH", pos + Vector3.up * 0.1f, Quaternion.identity, new Color(0.4f, 0.85f, 1f), param > 0.5f ? 4f : 1.6f);
                    LightFlash(pos + Vector3.up * 2f, new Color(0.5f, 0.85f, 1f), param > 0.5f ? 14f : 7f, 12f, 0.2f);
                    if (!UltQuiet(src)) Sfx.Play3D("zap_big", pos, param > 0.5f ? 1f : 0.55f);
                    if (param > 0.5f) shake?.Shake(0.3f * near);
                    break;
                }
                case FxId.Spin:
                {
                    Color c = HeroColor(src, new Color(1f, 0.2f, 0.85f));
                    float r = Mathf.Max(1.5f, param);
                    Slash(pos, Random.insideUnitSphere, c, r, Random.Range(-15f, 15f), 0.18f);
                    Slash(pos, -Random.insideUnitSphere, src != null ? src.Def.color2 : Color.cyan, r * 0.85f, Random.Range(-15f, 15f), 0.18f);
                    Sfx.Play3D("swing_light", pos, 0.8f);
                    break;
                }
                case FxId.MuzzleZap:
                    Emit("puff", pos, Quaternion.identity, new Color(0.4f, 0.9f, 1f), param > 1.5f ? 1.8f : param > 0.5f ? 1.3f : 0.9f);
                    Emit("zap", pos, along, null, 0.6f, 5);
                    Sfx.Play3D("zap", pos, param > 0.5f ? 0.7f : 0.4f, 0.15f);
                    break;
                case FxId.MuzzlePaint:
                    Emit("puff", pos, Quaternion.identity, PaintColor(), 0.9f);
                    Sfx.Play3D("spray", pos, 0.45f, 0.15f);
                    break;
                // the horde reuses quiet, existing sounds only
                case FxId.MobRise:
                {
                    bool big = param > 1.5f;
                    Emit("dustRing", pos + Vector3.up * 0.1f, Quaternion.identity, new Color(0.34f, 0.36f, 0.28f, 0.6f), big ? 1.8f : 0.8f, big ? 26 : 12, 0.6f);
                    Emit("debris", pos, up, new Color(0.3f, 0.26f, 0.2f), big ? 1.8f : 1f, big ? 26 : 10, big ? 1f : 0.7f);
                    Emit("ringH", pos + Vector3.up * 0.1f, Quaternion.identity, new Color(0.5f, 0.9f, 0.25f), big ? 5f : 1.6f);
                    if (big)
                    {
                        Emit("beam", pos, up, new Color(0.55f, 1f, 0.3f), 1.6f, 26);
                        LightFlash(pos + Vector3.up * 2f, new Color(0.55f, 1f, 0.3f), 12f, 14f, 1f);
                        Sfx.Play3D("slam", pos, 0.8f, 0.03f);
                        shake?.Shake(0.45f * near);
                    }
                    else Sfx.Play3D("land", pos, 0.4f);
                    break;
                }
                case FxId.MobDeath:
                {
                    Color g = new Color(0.55f, 0.85f, 0.25f);
                    if (param > 1.5f)
                    {
                        // Feedback blows: a green burst, exactly as wide as it hurts
                        float R = KitMob.BurstRadius;
                        Emit("ringH", pos - Vector3.up * 0.85f, Quaternion.identity, new Color(0.7f, 1f, 0.3f) * 1.3f, R);
                        Emit("fire", pos, Quaternion.identity, new Color(0.6f, 1f, 0.25f), 1.1f, 20, 1.1f);
                        Emit("blob", pos, up, new Color(0.42f, 0.62f, 0.16f), 1.4f, 26, 1.3f);
                        Emit("flash", pos, Quaternion.identity, new Color(0.8f, 1f, 0.5f), 2.6f);
                        Emit("smoke", pos, Quaternion.identity, new Color(0.80f, 0.95f, 0.60f, 0.75f), 0.8f, 10);
                        Emit("pow_mob", TowardsCam(pos), Quaternion.identity, null, 3f);
                        LightFlash(pos, new Color(0.7f, 1f, 0.35f), 10f, 9f, 0.35f);
                        Sfx.Play3D("explosion", pos, 0.5f, 0.05f);
                        shake?.Shake(0.3f * near);
                        break;
                    }
                    bool boss = param > 0.5f;
                    Emit("blob", pos, up, new Color(0.50f, 0.78f, 0.24f), boss ? 1.8f : 0.9f, boss ? 30 : 12);
                    Emit("shard", pos, Quaternion.identity, new Color(0.86f, 0.82f, 0.7f), boss ? 1.8f : 0.8f, boss ? 26 : 8);
                    Emit("smoke", pos, Quaternion.identity, new Color(0.80f, 0.95f, 0.62f, 0.6f), boss ? 1.3f : 0.4f, boss ? 14 : 5);
                    if (boss)
                    {
                        Emit("star", pos, Quaternion.identity, g, 4f);
                        Emit("beam", pos, up, g, 1.8f, 30);
                        LightFlash(pos, g, 14f, 14f, 0.8f);
                        Sfx.Play3D("death", pos, 0.8f, 0f);
                        shake?.Shake(0.6f * near);
                    }
                    break;
                }
                case FxId.Telegraph:
                {
                    // param packs the radius and the time until it lands (tenths of a second, times ten)
                    float tenths = Mathf.Floor(param / 10f);
                    Danger(pos, param - tenths * 10f, tenths * 0.1f, src != null && src.Hero == HeroId.Feedback ? src : null);
                    break;
                }
                case FxId.Howl:
                {
                    Color g = new Color(0.62f, 1f, 0.3f);
                    Vector3 ground = src != null ? src.transform.position : pos - Vector3.up * 2.8f;
                    for (int i = 0; i < 3; i++) Emit("ringH", ground + Vector3.up * (0.15f + i * 0.9f), Quaternion.identity, g * (1.3f - i * 0.3f), param * (1f - i * 0.18f));
                    Emit("ringV", pos, Quaternion.identity, g, 2.4f);
                    Emit("streak", pos, along, g, 1.6f, 24);
                    Emit("dustRing", ground + Vector3.up * 0.1f, Quaternion.identity, null, 2f, 30, 1.6f);
                    LightFlash(pos, g, 12f, 12f, 0.7f);
                    // no sound here: UltCast already plays the cast
                    shake?.Shake(0.5f * near);
                    break;
                }
                case FxId.Revive:
                    Emit("rise", pos - Vector3.up * 0.8f, Quaternion.identity, new Color(1f, 0.85f, 0.4f), 1.2f, 30);
                    Emit("beam", pos - Vector3.up, up, new Color(1f, 0.85f, 0.4f), 1f, 18);
                    Emit("ringH", pos - Vector3.up * 0.9f, Quaternion.identity, new Color(1f, 0.85f, 0.4f), 2.6f);
                    LightFlash(pos, new Color(1f, 0.85f, 0.45f), 7f, 7f, 0.6f);
                    Sfx.Play3D("heal", pos, 0.9f);
                    break;
                case FxId.WallSplat:
                    Emit("lines", TowardsCam(pos + dir * 0.4f), Quaternion.identity, new Color(1f, 1f, 0.92f), 1.7f);
                    Emit("pow_" + PowOf(src), TowardsCam(pos + dir * 0.4f), Quaternion.identity, null, 2.1f);
                    Emit("dustRing", pos + dir * 0.2f, along, null, 0.9f, 16);
                    Emit("debris", pos + dir * 0.3f, along, new Color(0.82f, 0.62f, 0.56f), 1.1f, 12);
                    Sfx.Play3D("slam", pos, 0.55f);
                    shake?.Shake(0.28f * near);
                    break;
                case FxId.Footstep:
                    Sfx.Play3D("step", pos, 0.35f, 0.15f);
                    break;
            }
        }

        static readonly Color[] paint = { new Color(0.66f, 0.46f, 1f), new Color(0.8f, 0.66f, 1f), new Color(0.52f, 0.32f, 0.96f), new Color(0.9f, 0.86f, 1f) };
        public static Color PaintColor() => paint[Random.Range(0, paint.Length)];

        static string PowOf(Brawler src) => src == null ? "tok" : src.IsMob ? "mob" : src.Hero == HeroId.Voltaj ? "vol" : src.Hero == HeroId.Siren ? "sir" : "tok";
        static Color ChipColor(Brawler src) => src == null ? new Color(1f, 0.85f, 0.3f) : Color.Lerp(SwingColor((int)src.Hero), Color.white, 0.35f);

        /// <summary>A little nearer to the camera, so a burst is not swallowed by the body it hits.</summary>
        static Vector3 TowardsCam(Vector3 p)
        {
            if (CameraRig.I == null) return p;
            Vector3 d = CameraRig.I.transform.position - p;
            return d.magnitude > 2f ? p + d.normalized * 0.7f : p;
        }

        static Color SwingColor(int hero)
        {
            switch ((HeroId)hero)
            {
                case HeroId.Tokmak: return new Color(1f, 0.36f, 0.12f);
                case HeroId.Voltaj: return new Color(0.14f, 0.66f, 1f);
                case HeroId.Siren: return new Color(1f, 0.34f, 0.72f);
                default: return new Color(0.62f, 0.95f, 0.25f);
            }
        }

        public static Color TeamColorFor(Brawler b)
        {
            var local = MatchManager.Local;
            var mm = MatchManager.I;
            if (b == local) return new Color(0.96f, 0.92f, 0.84f);
            if (mm != null && !ModeInfo.IsTeam(mm.Mode)) return TeamInfo.Enemy;
            if (local != null) return local.Team == b.Team ? TeamInfo.Ally : TeamInfo.Enemy;
            return TeamInfo.Of(b.Team);
        }
    }
}
