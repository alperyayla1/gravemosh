using System.Collections.Generic;
using UnityEngine;

namespace Ruckus
{
    /// <summary>Client-side look of a Brawler: model, procedural animation, flashes, team ring, status effects.</summary>
    public class HeroVisual : MonoBehaviour
    {
        Brawler b;
        GameObject model;
        HeroAnimator anim;
        HeroAnimator.State st;
        readonly List<Renderer> rends = new List<Renderer>();
        MaterialPropertyBlock mpb;
        GameObject ring;
        Material ringMat;
        // a charging special shows where it will land, so everyone can see it coming and roll out
        GameObject teleEdge, teleFill;
        Material teleEdgeMat, teleFillMat;
        Transform sockWeapon, sockWeaponL, sockHead, sockMuzzle;
        TrailRenderer trailR, trailL;
        GameObject carried;
        byte carriedKind;
        GameObject stunStars, headBox;
        Light chargeLight;

        Vector3 lastPos;
        Vector3 vel;
        byte lastSeq = 255;
        float actStartLocal;
        float flash, zapUntil;
        Color flashColor = Color.white;
        float fade = 1f;
        float deadTime;
        HeroId builtFor = (HeroId)255;
        ushort builtLooks;
        Vector3 modelScale = Vector3.one;

        static readonly int idFlash = Shader.PropertyToID("_FlashAmount");
        static readonly int idFlashColor = Shader.PropertyToID("_FlashColor");
        static readonly int idFade = Shader.PropertyToID("_Fade");
        static readonly int idTeamRim = Shader.PropertyToID("_TeamRim");
        static readonly int idAmbient = Shader.PropertyToID("_AmbientStrength");

        public static HeroVisual Create(Brawler b)
        {
            var go = new GameObject("Visual_" + b.NetworkObjectId);
            go.transform.SetParent(b.transform, false);
            var v = go.AddComponent<HeroVisual>();
            v.b = b;
            v.mpb = new MaterialPropertyBlock();
            v.Rebuild();
            return v;
        }

        public Transform Muzzle => sockMuzzle != null ? sockMuzzle : sockWeapon;
        public Transform HeadSocket => sockHead;

        public void Rebuild(bool force = false)
        {
            if (b == null) return;
            ushort looks = b.looksNv.Value;
            if (!force && builtFor == b.Hero && builtLooks == looks && model != null) return;
            builtFor = b.Hero;
            builtLooks = looks;
            if (model != null) Destroy(model);
            rends.Clear();
            model = SpawnModel(b.Hero, transform);
            // no two of the dead are quite the same size
            model.transform.localScale *= BodyScale * (b.IsMob && !b.IsBoss ? 0.94f + 0.14f * Mathf.Repeat(b.NetworkObjectId * 0.618f, 1f) : 1f);
            modelScale = model.transform.localScale;
            Cosmetics.Apply(model, b.Hero, looks);
            anim = new HeroAnimator(model.transform, b.Hero);
            foreach (var r in model.GetComponentsInChildren<Renderer>()) rends.Add(r);
            sockWeapon = Find(model.transform, "Socket.Weapon");
            sockWeaponL = Find(model.transform, "Socket.WeaponL");
            sockHead = Find(model.transform, "Socket.Head");
            sockMuzzle = Find(model.transform, "Socket.Muzzle");

            if (ring == null)
            {
                ring = FxManager.GroundRing(transform, Color.white, b.Def.radius * 1.9f, 1f, "fx_ring");
                ringMat = ring.GetComponent<Renderer>().sharedMaterial;
            }
            else ring.transform.localScale = new Vector3(b.Def.radius * 3.8f, 1, b.Def.radius * 3.8f);

            if (trailR != null) Destroy(trailR.gameObject);
            if (trailL != null) Destroy(trailL.gameObject);
            if (!b.Def.ranged && (!b.IsMob || b.IsBoss))
            {
                trailR = MakeTrail(sockWeapon);
                trailL = MakeTrail(sockWeaponL);
            }
            lastPos = transform.position;
        }

        public const float WeaponScale = 1.3f, BodyScale = 1.08f;

        public static GameObject SpawnModel(HeroId h, Transform parent)
        {
            var prefab = Resources.Load<GameObject>("Heroes/Hero_" + h);
            GameObject m;
            if (prefab != null) m = Instantiate(prefab, parent);
            else
            {
                m = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                m.transform.SetParent(parent, false);
                m.transform.localPosition = Vector3.up;
                Destroy(m.GetComponent<Collider>());
            }
            m.transform.localPosition = Vector3.zero;
            m.transform.localRotation = Quaternion.identity;
            foreach (var c in m.GetComponentsInChildren<Collider>()) Destroy(c);
            // big, readable weapons: the hands (and what they hold) are scaled up
            foreach (var hn in new[] { "Hand.R", "Hand.L" })
            {
                var hb = Find(m.transform, hn);
                if (hb != null) hb.localScale = Vector3.one * WeaponScale;
            }
            return m;
        }

        static Transform Find(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        TrailRenderer MakeTrail(Transform sock)
        {
            if (sock == null) return null;
            var go = new GameObject("trail");
            go.transform.SetParent(sock, false);
            go.transform.localPosition = Vector3.zero;
            var tr = go.AddComponent<TrailRenderer>();
            tr.time = 0.12f;
            tr.minVertexDistance = 0.05f;
            tr.widthCurve = new AnimationCurve(new Keyframe(0, 1), new Keyframe(1, 0));
            tr.widthMultiplier = b.Hero == HeroId.Tokmak ? 0.5f : 0.35f;
            tr.sharedMaterial = FxManager.Mat("fx_streak", true);
            Color c = b.Def.color;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(c * 1.5f, 0), new GradientColorKey(b.Def.color2, 1) },
                      new[] { new GradientAlphaKey(0.9f, 0), new GradientAlphaKey(0, 1) });
            tr.colorGradient = g;
            tr.emitting = false;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return tr;
        }

        public void Flash(Color c, float amount)
        {
            flashColor = c;
            if (b.IsBoss) amount *= 0.35f; // hit by everyone at once, he would be white all the time
            flash = Mathf.Max(flash, amount);
        }

        /// <summary>Struck by lightning: the whole body blinks as a yellow and white silhouette for a moment.</summary>
        public void Zap(float time) => zapUntil = Mathf.Max(zapUntil, Time.time + (b.IsBoss ? time * 0.4f : time));

        void LateUpdate()
        {
            if (b == null) { Destroy(gameObject); return; }
            if (builtFor != b.Hero || builtLooks != b.looksNv.Value) Rebuild();
            float dt = Time.deltaTime;
            float now = MatchManager.Now;

            // velocity estimate from interpolated transform
            Vector3 p = b.transform.position;
            Vector3 v = (p - lastPos) / Mathf.Max(dt, 0.0001f);
            lastPos = p;
            v.y = 0;
            if (v.magnitude > 25f) v = Vector3.zero; // teleport
            vel = Vector3.Lerp(vel, v, 1f - Mathf.Exp(-dt * 12f));

            var act = b.actNv.Value;
            if (act.seq != lastSeq)
            {
                lastSeq = act.seq;
                actStartLocal = Time.time - Mathf.Clamp(now - act.start, 0, 0.3f);
                if (act.Id == ActId.None && st.act == ActId.Knockdown) { }
            }
            float elapsed = Time.time - actStartLocal;
            st.act = act.Id;
            st.variant = act.variant;
            st.elapsed = elapsed;
            st.t = act.duration > 0.001f ? Mathf.Clamp01(elapsed / act.duration) : 1f;
            if (act.duration > 0.001f && elapsed > act.duration + 0.05f && act.Id != ActId.Victory && act.Id != ActId.Death) st.act = ActId.None;
            st.speed = vel.magnitude;
            st.localVel = b.transform.InverseTransformDirection(vel) / Mathf.Max(1f, b.Def.speed);
            st.grounded = b.Has(BFlags.Grounded);
            st.blocking = false;
            st.stunned = b.Has(BFlags.Stunned);
            st.carrying = b.carryNv.Value != 0;
            st.charging = b.Has(BFlags.Charging);
            st.dead = b.IsDead;
            st.grabbed = b.Has(BFlags.Grabbed);
            st.frozen = b.Has(BFlags.Frozen);
            st.heroSpeed = b.Def.speed;
            st.time = Time.time + b.NetworkObjectId * 1.37f;
            if (st.dead && st.act != ActId.Death) { st.act = ActId.Death; st.t = 1f; }

            if (anim != null)
            {
                anim.Step(ref st, dt, model.transform);
                if (anim.footstep)
                {
                    anim.footstep = false;
                    if (CameraRig.I != null && (CameraRig.I.transform.position - p).sqrMagnitude < 18f * 18f) Sfx.Play3D("step", p, 0.3f, 0.15f);
                }
            }

            if (b.IsMob) UpdateMobBody();
            UpdateLook(dt);
            UpdateTrails();
            UpdateCarry();
            UpdateStatus(dt);
            UpdateTelegraph();
        }

        /// <summary>The dead climb out of the floor, sink back into it, and Feedback swells before he goes off.</summary>
        void UpdateMobBody()
        {
            float y = 0f;
            if (st.act == ActId.Spawn) y = -(1f - Mathf.SmoothStep(0f, 1f, st.t * 1.1f)) * b.Def.height * 1.1f;
            else if (b.IsDead) y = -Mathf.Max(0f, deadTime - (b.IsBoss ? 2.8f : 1.5f)) * 0.7f;
            model.transform.localPosition = new Vector3(0, y, 0);
            bool fuse = b.Hero == HeroId.Feedback && !b.IsDead && st.act == ActId.CastE;
            model.transform.localScale = modelScale * (fuse ? 1f + 0.16f * st.t + Mathf.Sin(st.elapsed * (18f + 30f * st.t)) * 0.035f : 1f);
            if (fuse) Flash(new Color(1f, 0.85f, 0.3f), 0.25f + 0.5f * Mathf.Abs(Mathf.Sin(st.elapsed * (10f + 14f * st.t))));
        }

        void UpdateTelegraph()
        {
            bool on = b.Has(BFlags.Charging) && !b.IsDead;
            if (!on && teleEdge == null) return;
            if (teleEdge == null)
            {
                teleEdge = FxManager.GroundRing(transform, Color.white, 1f, 1f, "fx_ring");
                teleEdgeMat = teleEdge.GetComponent<Renderer>().sharedMaterial;
                teleFill = FxManager.GroundRing(transform, Color.white, 1f, 1f, "fx_ring");
                teleFillMat = teleFill.GetComponent<Renderer>().sharedMaterial;
            }
            if (teleEdge.activeSelf != on) { teleEdge.SetActive(on); teleFill.SetActive(on); }
            if (!on) return;
            var def = b.Def;
            float p = Mathf.Clamp01((MatchManager.Now - b.actNv.Value.start) / Mathf.Max(0.3f, def.ult.charge));
            // drummer: lunges ~4.5 m and slams; guitarist: blast around him; slugger: the ball flies, so just a glow
            float R = b.IsMob ? def.ult.range : b.Hero == HeroId.Tokmak ? 3.8f : b.Hero == HeroId.Voltaj ? 5.2f : 1.4f;
            Vector3 at = new Vector3(0, 0.08f, b.Hero == HeroId.Tokmak ? 4.6f : 0f);
            teleEdge.transform.localPosition = at;
            teleFill.transform.localPosition = at + Vector3.up * 0.01f;
            float pulse = 1f + Mathf.Sin(Time.time * (10f + p * 14f)) * 0.03f;
            teleEdge.transform.localScale = new Vector3(R * 2f * pulse, 1, R * 2f * pulse);
            float fr = Mathf.Max(0.05f, R * 2f * p);
            teleFill.transform.localScale = new Vector3(fr, 1, fr);
            Color c = def.color;
            teleEdgeMat.SetColor("_TintColor", c * (0.8f + p * 1.6f));
            teleFillMat.SetColor("_TintColor", (p >= 1f ? Color.white : c) * (0.5f + p * 0.9f));
        }

        void UpdateLook(float dt)
        {
            var local = MatchManager.Local;
            bool isLocal = b == local;
            bool enemyOfLocal = local != null ? Combat.IsEnemy(local, b) : false;

            // fade: invisibility, death
            float targetFade = 1f;
            if (b.Has(BFlags.Invisible))
            {
                float d = local != null ? Vector3.Distance(local.transform.position, b.transform.position) : 99f;
                targetFade = (isLocal || !enemyOfLocal) ? 0.45f : (d < 3.5f ? 0.3f : 0f);
            }
            if (b.IsDead)
            {
                deadTime += dt;
                if (deadTime > (b.IsBoss ? 3.3f : 1.8f)) targetFade = 0f;
            }
            else deadTime = 0;
            if (b.Has(BFlags.Invuln) && !b.IsDead && !b.IsMob && Mathf.Repeat(Time.time * 8f, 1f) < 0.3f && b.actNv.Value.Id == ActId.Spawn) targetFade = 0.6f;
            // back against a wall the camera sits right behind the hero: let the player see through him
            if (isLocal && !b.IsDead && CameraRig.Tight) targetFade = Mathf.Min(targetFade, 0.4f);
            fade = Mathf.MoveTowards(fade, targetFade, dt * 3f);
            bool show = fade > 0.01f;
            if (model.activeSelf != show) model.SetActive(show);

            flash = Mathf.MoveTowards(flash, 0, dt * 5f);
            float charge = b.Has(BFlags.Charging) ? 0.18f + Mathf.Sin(Time.time * 18f) * 0.1f : 0f;
            Color fc = flash > charge ? flashColor : b.Def.color;
            float fa = Mathf.Max(flash, charge);
            // like in the original: a hit burns orange for a moment, then the body stays yellow for as long as the stun holds
            if (!b.IsDead)
            {
                Color hold = Color.clear;
                float amt = 0f;
                if (b.Has(BFlags.Stunned)) { hold = new Color(1f, 0.86f, 0.16f); amt = 0.5f + Mathf.Sin(Time.time * 20f) * 0.06f; }
                else if (b.Is(Buff.Stuck)) { hold = new Color(1f, 0.4f, 0.72f); amt = 0.45f; }
                else if (b.Is(Buff.Poisoned)) { hold = new Color(0.35f, 1f, 0.35f); amt = 0.22f + Mathf.Sin(Time.time * 5f) * 0.12f; }
                else if (b.Is(Buff.Super)) { hold = new Color(1f, 0.55f, 0.15f); amt = 0.3f + Mathf.Sin(Time.time * 12f) * 0.12f; }
                if (amt > fa) { fa = amt; fc = hold; }
            }
            if (Time.time < zapUntil && !b.IsDead)
            {
                bool on = Mathf.Repeat(Time.time * 14f, 1f) < 0.6f;
                fc = on ? new Color(1f, 0.85f, 0.12f) : new Color(0.2f, 0.16f, 0.5f);
                fa = on ? 0.92f : 0.75f;
            }
            if (b.Has(BFlags.Frozen) && MatchManager.I != null && MatchManager.I.Phase == MatchPhase.Countdown) fa = Mathf.Max(fa, 0.05f);

            Color team = FxManager.TeamColorFor(b);
            Color rim = team;
            rim.a = isLocal ? 0.25f : 0.55f;
            if (b.IsMob)
            {
                rim = TeamInfo.Horde;
                rim.a = b.IsBoss ? 0.4f : 0.3f;
                if (b.IsBoss && b.Hp < b.MaxHp * 0.45f || MatchManager.I != null && MatchManager.I.rageNv.Value) rim = Color.Lerp(rim, new Color(1f, 0.15f, 0.1f, 0.95f), 0.6f + 0.4f * Mathf.Sin(Time.time * 6f));
            }
            else if (b.Has(BFlags.SuperArmor)) { rim = new Color(1f, 0.6f, 0.15f, 1f); }
            if (b.Is(Buff.Guard)) rim = new Color(0.4f, 0.75f, 1f, 1f);
            if (b.Has(BFlags.Hasted)) { rim = Color.Lerp(rim, new Color(1f, 0.9f, 0.3f, 0.9f), 0.5f); }
            if (b.Has(BFlags.UltActive))
            {
                Color hc = b.Def.color;
                rim = new Color(hc.r, hc.g, hc.b, 0.75f + Mathf.Sin(Time.time * 9f) * 0.25f);
            }
            if (b.Has(BFlags.CcImmune)) rim = Color.Lerp(rim, new Color(0.95f, 0.92f, 0.8f, 1f), 0.35f + Mathf.Sin(Time.time * 14f) * 0.15f);

            mpb.SetFloat(idFlash, fa);
            mpb.SetColor(idFlashColor, fc);
            mpb.SetFloat(idFade, fade);
            mpb.SetColor(idTeamRim, rim);
            // dead skin has to read as skin in the darkest corner, not just as an outline
            if (b.IsMob) mpb.SetFloat(idAmbient, b.IsBoss ? 2.6f : 2.2f);
            foreach (var r in rends) if (r != null) r.SetPropertyBlock(mpb);

            if (ringMat != null)
            {
                bool ringOn = !b.IsDead && (!b.IsMob || b.IsBoss) && fade > 0.5f && MatchManager.I != null && MatchManager.I.Phase != MatchPhase.Lobby;
                if (ring.activeSelf != ringOn) ring.SetActive(ringOn);
                ringMat.SetColor("_TintColor", team * (isLocal ? 1.1f : 0.8f));
                ring.transform.localPosition = new Vector3(0, 0.06f, 0);
            }
        }

        void UpdateTrails()
        {
            var a = st.act;
            bool swinging = !b.IsDead && st.t > 0.12f && st.t < 0.62f &&
                            (a == ActId.Light1 || a == ActId.Light2 || a == ActId.Light3 || a == ActId.HeavyRelease || a == ActId.JumpAttack ||
                             a == ActId.CastE || a == ActId.CastQ || (a == ActId.CastR && b.Hero != HeroId.Voltaj) || (a == ActId.ShootHeavy && b.Hero == HeroId.Siren));
            if (trailR != null) trailR.emitting = swinging;
            if (trailL != null) trailL.emitting = swinging && b.Hero == HeroId.Tokmak;
        }

        void UpdateCarry()
        {
            byte k = b.carryNv.Value;
            if (k == carriedKind) return;
            carriedKind = k;
            if (carried != null) Destroy(carried);
            if (k == 0) return;
            var prefab = Resources.Load<GameObject>(k == 2 ? "Props/Barrel" : "Props/Crate");
            if (prefab == null) return;
            carried = Instantiate(prefab, transform);
            foreach (var c in carried.GetComponentsInChildren<Collider>()) Destroy(c);
            carried.transform.localPosition = Vector3.up * (b.Def.height + 0.15f);
            carried.transform.localRotation = Quaternion.Euler(0, 15, 0);
            carried.transform.localScale = Vector3.one * 0.85f;
        }

        void UpdateStatus(float dt)
        {
            bool stun = b.Has(BFlags.Stunned) && !b.IsDead;
            if (stun && stunStars == null)
            {
                stunStars = new GameObject("stun");
                stunStars.transform.SetParent(transform, false);
                for (int i = 0; i < 3; i++)
                {
                    var s = new GameObject("star");
                    s.transform.SetParent(stunStars.transform, false);
                    float a = i * 120f * Mathf.Deg2Rad;
                    s.transform.localPosition = new Vector3(Mathf.Sin(a) * 0.35f, 0, Mathf.Cos(a) * 0.35f);
                    var ps = s.AddComponent<MeshFilter>();
                    ps.sharedMesh = QuadMesh();
                    var mr = s.AddComponent<MeshRenderer>();
                    var m = new Material(FxManager.Mat("fx_star", true));
                    m.SetColor("_TintColor", new Color(1f, 0.9f, 0.3f) * 1.5f);
                    mr.sharedMaterial = m;
                    s.transform.localScale = Vector3.one * 0.3f;
                }
            }
            if (stunStars != null)
            {
                stunStars.SetActive(stun);
                if (stun)
                {
                    stunStars.transform.localPosition = Vector3.up * (b.Def.height + 0.25f);
                    stunStars.transform.localRotation = Quaternion.Euler(0, Time.time * 300f, 0);
                    var cam = CameraRig.I != null ? CameraRig.I.transform : null;
                    if (cam != null) foreach (Transform s in stunStars.transform) s.rotation = Quaternion.LookRotation(cam.forward) * Quaternion.Euler(90, 0, 0);
                }
            }
            bool boxed = b.Is(Buff.Boxed) && !b.IsDead;
            if (boxed && headBox == null)
            {
                var prefab = Resources.Load<GameObject>("Props/Crate");
                headBox = prefab != null ? Instantiate(prefab, transform) : new GameObject("box");
                foreach (var c in headBox.GetComponentsInChildren<Collider>()) Destroy(c);
                headBox.transform.localScale = Vector3.one * (0.42f * b.Def.height);
            }
            if (headBox != null)
            {
                headBox.SetActive(boxed);
                headBox.transform.localPosition = Vector3.up * (b.Def.height * 0.56f + Mathf.Abs(Mathf.Sin(Time.time * 9f)) * 0.05f);
                headBox.transform.localRotation = Quaternion.Euler(0, Mathf.Sin(Time.time * 7f) * 12f, Mathf.Sin(Time.time * 9f) * 4f);
            }
            bool charging = b.Has(BFlags.Charging) && !b.IsDead && Game.Settings.quality > 0;
            if (charging && chargeLight == null)
            {
                chargeLight = new GameObject("chargeLight").AddComponent<Light>();
                chargeLight.transform.SetParent(transform, false);
                chargeLight.type = LightType.Point;
                chargeLight.shadows = LightShadows.None;
                chargeLight.range = 3.5f;
            }
            if (chargeLight != null)
            {
                chargeLight.enabled = charging;
                if (charging)
                {
                    chargeLight.color = b.Def.color;
                    chargeLight.intensity = 2f + Mathf.Sin(Time.time * 20f) * 0.8f;
                    chargeLight.transform.localPosition = Vector3.up * b.Def.height * 0.6f + Vector3.forward * 0.5f;
                }
            }
        }

        static Mesh quad;
        static Mesh QuadMesh()
        {
            if (quad != null) return quad;
            quad = new Mesh();
            quad.vertices = new[] { new Vector3(-0.5f, 0, -0.5f), new Vector3(0.5f, 0, -0.5f), new Vector3(0.5f, 0, 0.5f), new Vector3(-0.5f, 0, 0.5f) };
            quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            quad.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            quad.triangles = new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 };
            quad.RecalculateBounds();
            return quad;
        }
    }

    /// <summary>Lobby hero preview: a posed, animated model on the plaza with a key light.</summary>
    public class HeroShowcase : MonoBehaviour
    {
        public static HeroShowcase I;
        GameObject model;
        HeroAnimator anim;
        HeroAnimator.State st;
        HeroId shown = (HeroId)255;
        Light key, rim;
        Vector3 spot;
        float shownAt;
        public bool Active { get; private set; }

        void Awake() { I = this; }

        void Start()
        {
            spot = Arena.KothCenter;
            transform.position = spot;
            key = new GameObject("key").AddComponent<Light>();
            key.transform.SetParent(transform, false);
            key.type = LightType.Spot;
            key.spotAngle = 50f;
            key.range = 12f;
            key.intensity = 7.5f;
            key.color = new Color(1f, 0.92f, 0.85f);
            key.shadows = LightShadows.Soft;
            rim = new GameObject("rim").AddComponent<Light>();
            rim.transform.SetParent(transform, false);
            rim.type = LightType.Point;
            rim.range = 6f;
            rim.intensity = 4.5f;
            rim.shadows = LightShadows.None;
            SetActive(false);
        }

        bool placed;

        /// <summary>Stand on the arena's centre stage, facing the direction with the clearest view for the camera.</summary>
        void PlaceOnStage()
        {
            spot = Arena.KothCenter;
            if (Physics.Raycast(spot + Vector3.up * 6f, Vector3.down, out var hit, 20f, Layers.EnvMask)) spot = hit.point;
            float bestYaw = 0, bestScore = -1;
            Vector3 eye = spot + Vector3.up * 1.6f;
            for (int i = 0; i < 24; i++)
            {
                float yaw = i * 15f;
                Vector3 d = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
                // the camera sits ~8 m in front and a little to the side: both need a clear line
                float clear = Physics.SphereCast(eye, 0.7f, d, out var h1, 11f, Layers.EnvMask, QueryTriggerInteraction.Ignore) ? h1.distance : 11f;
                Vector3 side = Quaternion.Euler(0, yaw - 8f, 0) * Vector3.forward;
                float clear2 = Physics.SphereCast(eye, 0.7f, side, out var h2, 11f, Layers.EnvMask, QueryTriggerInteraction.Ignore) ? h2.distance : 11f;
                // background behind the hero: a lit wall 12-40 m away reads best
                float bg = Physics.Raycast(eye, -d, out var h3, 60f, Layers.EnvMask, QueryTriggerInteraction.Ignore) ? h3.distance : 60f;
                float score = Mathf.Min(clear, clear2) + (bg > 12f && bg < 40f ? 1.5f : 0f);
                if (score > bestScore + 0.01f) { bestScore = score; bestYaw = yaw; }
            }
            transform.position = spot;
            transform.rotation = Quaternion.Euler(0, bestYaw, 0);
            placed = true;
        }

        public void SetActive(bool on)
        {
            if (on && !placed) PlaceOnStage();
            Active = on;
            if (model != null) model.SetActive(on);
            if (key != null) key.enabled = on;
            if (rim != null) rim.enabled = on;
            CameraRig.ShowcaseActive = on;
        }

        ushort shownLooks;
        public static float DebugYaw; // autotest: turn the model to check back accessories
        /// <summary>Turned by dragging the mouse (or A/D, arrows) in the locker and lobby.</summary>
        public static float UserYaw;
        float shownYaw, swayW = 1f;
        bool dragging;

        public void Show(HeroId h, ushort looks = 0)
        {
            if (h == shown && looks == shownLooks && model != null) return;
            bool sameHero = h == shown && model != null;
            shown = h;
            shownLooks = looks;
            if (model != null) Destroy(model);
            model = HeroVisual.SpawnModel(h, transform);
            Cosmetics.Apply(model, h, looks);
            anim = new HeroAnimator(model.transform, h);
            model.SetActive(Active);
            var def = HeroDB.Get((byte)h);
            rim.color = def.color;
            if (!sameHero)
            {
                shownAt = Time.time;
                FxManager.Play(FxId.Respawn, spot, Vector3.up, 0, null);
            }
        }

        void LateUpdate()
        {
            if (!Active || model == null) return;
            var def = HeroDB.Get((byte)shown);
            float h = def.height;
            // camera framing: hero on the left third of the screen
            Vector3 fwd = transform.forward;
            Vector3 right = transform.right;
            // camera right == -transform.right (camera faces the hero); shift the camera to its right so the hero sits left of centre
            Vector3 side = -right * (0.42f + h * 0.05f);
            Vector3 camPos = spot + fwd * (h * 2.7f + 1.7f) + Vector3.up * (h * 0.6f) + side;
            CameraRig.ShowcasePos = camPos;
            CameraRig.ShowcaseLook = spot + Vector3.up * (h * 0.52f) + side;
            key.transform.position = spot + fwd * 3.5f + Vector3.up * 4.5f - right * 1.5f;
            key.transform.LookAt(spot + Vector3.up * h * 0.5f);
            rim.transform.position = spot - fwd * 1.5f + Vector3.up * (h + 0.5f) + right * 1.2f;

            float e = Time.time - shownAt;
            st.time = Time.time;
            st.grounded = true;
            st.heroSpeed = def.speed;
            st.speed = 0;
            if (e < 1.6f) { st.act = ActId.Victory; st.elapsed = e; st.t = Mathf.Clamp01(e / 1.6f); }
            else { st.act = ActId.None; }
            anim?.Step(ref st, Time.deltaTime, model.transform);
            // drag on empty space (or A/D, arrow keys) to turn the hero all the way around
            float dt = Time.unscaledDeltaTime;
            var es = UnityEngine.EventSystems.EventSystem.current;
            if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1)) dragging = es == null || !es.IsPointerOverGameObject();
            if (!Input.GetMouseButton(0) && !Input.GetMouseButton(1)) dragging = false;
            if (dragging) UserYaw -= Input.GetAxisRaw("Mouse X") * 7f;
            bool typing = es != null && es.currentSelectedGameObject != null && es.currentSelectedGameObject.GetComponent<UnityEngine.UI.InputField>() != null;
            if (!typing)
            {
                float k = (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1f : 0f);
                UserYaw += k * 180f * dt;
                if (k != 0f) swayW = 0f;
            }
            if (dragging) swayW = 0f;
            shownYaw = Mathf.LerpAngle(shownYaw, UserYaw, 1f - Mathf.Exp(-dt * 14f));
            float sway = Mathf.Sin(Time.time * 0.6f) * 12f * swayW;
            model.transform.localRotation = Quaternion.Euler(0, DebugYaw + shownYaw + sway, 0);
        }
    }
}
