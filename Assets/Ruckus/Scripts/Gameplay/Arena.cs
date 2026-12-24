using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace Ruckus
{
    /// <summary>Reads gameplay markers (empties exported from Blender) from the arena in the scene.</summary>
    public static class Arena
    {
        public class PickupSpot { public Vector3 pos; public bool rage; public Transform visual; }
        public class ThrowSpot { public Vector3 pos; public bool barrel; public Transform visual; }
        /// <summary>E-key arena items: 0 = amp stack (sonic blast), 1 = brazier (kick over, fire on the floor).</summary>
        public class InteractSpot { public Vector3 pos; public int kind; public Transform visual; public Light light; public Material ringMat; }

        public static readonly List<Transform> SpawnA = new List<Transform>();
        public static readonly List<Transform> SpawnB = new List<Transform>();
        public static readonly List<Transform> SpawnF = new List<Transform>();
        public static readonly List<PickupSpot> Pickups = new List<PickupSpot>();
        public static readonly List<ThrowSpot> Throwables = new List<ThrowSpot>();
        public static readonly List<InteractSpot> Interactables = new List<InteractSpot>();
        /// <summary>Where the booster booth can open (one at a time, taking turns).</summary>
        public static readonly List<Vector3> Kiosks = new List<Vector3>();
        public const string KioskBody = "KioskBody";
        public static Vector3 KothCenter;
        public static Transform Root;
        public static bool Ready;

        public static void Init()
        {
            SpawnA.Clear(); SpawnB.Clear(); SpawnF.Clear(); Pickups.Clear(); Throwables.Clear(); Interactables.Clear();
            var rootGo = GameObject.Find("Arena");
            Root = rootGo != null ? rootGo.transform : null;
            if (Root == null)
            {
                Debug.LogWarning("[Ruckus] Arena root not found");
                Ready = true;
                return;
            }
            var all = Root.GetComponentsInChildren<Transform>(true);
            int Idx(string n) { var parts = n.Split('_'); int.TryParse(parts[parts.Length - 1], out int i); return i; }
            foreach (var t in all.OrderBy(t => t.name))
            {
                string n = t.name;
                if (n.StartsWith("SPAWN_A_")) SpawnA.Add(t);
                else if (n.StartsWith("SPAWN_B_")) SpawnB.Add(t);
                else if (n.StartsWith("SPAWN_F_")) SpawnF.Add(t);
                else if (n == "KOTH") KothCenter = t.position;
            }
            foreach (var t in all.Where(t => t.name.StartsWith("HEALTH_") || t.name.StartsWith("RAGE_"))
                                 .OrderBy(t => t.name.StartsWith("RAGE_") ? 100 + Idx(t.name) : Idx(t.name)))
                Pickups.Add(new PickupSpot { pos = t.position, rage = t.name.StartsWith("RAGE_") });
            foreach (var t in all.Where(t => t.name.StartsWith("THROW_")).OrderBy(t => Idx(t.name)))
                Throwables.Add(new ThrowSpot { pos = t.position, barrel = t.name.Contains("barrel") });
            foreach (var t in all.Where(t => t.name.StartsWith("AMP_")).OrderBy(t => Idx(t.name)))
                Interactables.Add(new InteractSpot { pos = t.position, kind = 0 });
            foreach (var t in all.Where(t => t.name.StartsWith("BRAZIER_")).OrderBy(t => Idx(t.name)))
                Interactables.Add(new InteractSpot { pos = t.position, kind = 1 });
            SpawnA.Sort((a, b) => Idx(a.name).CompareTo(Idx(b.name)));
            SpawnB.Sort((a, b) => Idx(a.name).CompareTo(Idx(b.name)));
            SpawnF.Sort((a, b) => Idx(a.name).CompareTo(Idx(b.name)));
            Kiosks.Clear();
            foreach (var t in all.Where(t => t.name.StartsWith("KIOSK_")).OrderBy(t => Idx(t.name))) Kiosks.Add(t.position);
            if (Kiosks.Count == 0) { PlaceKiosk(new Vector3(3.7f, 0, -7.2f)); PlaceKiosk(new Vector3(-3.7f, 0, 7.2f)); }
            foreach (var p in Kiosks) BuildKioskBody(p);
            Ready = true;
            Debug.Log($"[Ruckus] Arena: spawnsA={SpawnA.Count} spawnsB={SpawnB.Count} ffa={SpawnF.Count} pickups={Pickups.Count} throw={Throwables.Count} items={Interactables.Count} koth={KothCenter}");
        }

        static void PlaceKiosk(Vector3 off)
        {
            Vector3 p = KothCenter + off;
            if (Physics.Raycast(new Vector3(p.x, 12f, p.z), Vector3.down, out var h, 30f, Layers.EnvMask, QueryTriggerInteraction.Ignore)) p.y = h.point.y;
            Kiosks.Add(p);
        }

        /// <summary>The booth is solid, and the dead and the bots walk around it.</summary>
        static void BuildKioskBody(Vector3 p)
        {
            var go = new GameObject(KioskBody);
            go.layer = Layers.Env;
            go.transform.position = p;
            var c = go.AddComponent<BoxCollider>();
            c.center = new Vector3(0, 1.15f, 0);
            c.size = new Vector3(1.75f, 2.3f, 1.75f);
            var o = go.AddComponent<NavMeshObstacle>();
            o.shape = NavMeshObstacleShape.Box;
            o.center = c.center;
            o.size = c.size + new Vector3(0.1f, 0, 0.1f);
            o.carving = true;
        }

        static Quaternion FaceCenter(Vector3 pos)
        {
            Vector3 d = KothCenter - pos;
            d.y = 0;
            return d.sqrMagnitude > 0.1f ? Quaternion.LookRotation(d) : Quaternion.identity;
        }

        public static void TeamSpawn(int team, int idx, out Vector3 pos, out Quaternion rot)
        {
            var list = team == 0 ? SpawnA : SpawnB;
            if (list.Count == 0) { pos = new Vector3(team == 0 ? -10 : 10, 1, 0); rot = FaceCenter(pos); return; }
            var t = list[Mathf.Abs(idx) % list.Count];
            pos = t.position + new Vector3(Random.Range(-0.6f, 0.6f), 0.1f, Random.Range(-0.6f, 0.6f));
            rot = FaceCenter(pos);
        }

        public static void FfaSpawn(int idx, out Vector3 pos, out Quaternion rot)
        {
            if (SpawnF.Count == 0) { TeamSpawn(idx % 2, idx, out pos, out rot); return; }
            pos = SpawnF[idx % SpawnF.Count].position + Vector3.up * 0.1f;
            rot = FaceCenter(pos);
        }

        public static void FfaSpawnFarthest(Brawler self, out Vector3 pos, out Quaternion rot)
        {
            var list = SpawnF.Count > 0 ? SpawnF : SpawnA.Concat(SpawnB).ToList();
            float best = -1; Vector3 bp = Vector3.zero;
            foreach (var s in list)
            {
                float minD = 999f;
                foreach (var b in Brawler.All)
                {
                    if (b == self || b.IsDead) continue;
                    minD = Mathf.Min(minD, Vector3.Distance(b.transform.position, s.position));
                }
                minD += Random.Range(0f, 4f);
                if (minD > best) { best = minD; bp = s.position; }
            }
            pos = bp + Vector3.up * 0.1f;
            rot = FaceCenter(pos);
        }
    }

    /// <summary>Client-side visuals for pickups, throwables and the King of the Hill zone.</summary>
    public class ArenaVisuals : MonoBehaviour
    {
        public static ArenaVisuals I;
        GameObject kothRing;
        Material kothMat;
        readonly List<Light> pickupLights = new List<Light>();
        class Booth { public Transform root, model; public Material sign; public Light light; public GameObject ring; public Material ringMat; public int shown = -1; }
        readonly List<Booth> booths = new List<Booth>();
        /// <summary>1 when the booth was just hit; it shakes and settles.</summary>
        [System.NonSerialized] public float KioskPunch;

        void Start()
        {
            I = this;
            var health = Resources.Load<GameObject>("Props/HealthKit");
            var rage = Resources.Load<GameObject>("Props/RageCrystal");
            var crate = Resources.Load<GameObject>("Props/Crate");
            var barrel = Resources.Load<GameObject>("Props/Barrel");
            foreach (var p in Arena.Pickups)
            {
                var root = new GameObject(p.rage ? "RagePickup" : "HealthPickup").transform;
                root.position = p.pos;
                var model = Instantiate(p.rage ? rage : health, root);
                model.transform.localPosition = Vector3.up * 0.9f;
                model.transform.localScale = Vector3.one * (p.rage ? 1.0f : 1.1f);
                var ring = FxManager.GroundRing(root, p.rage ? new Color(0.7f, 0.3f, 1f) : new Color(0.25f, 1f, 0.5f), 1.3f, 1.4f);
                var l = new GameObject("Light").AddComponent<Light>();
                l.transform.SetParent(root, false);
                l.transform.localPosition = Vector3.up * 1.2f;
                l.type = LightType.Point;
                l.color = p.rage ? new Color(0.7f, 0.3f, 1f) : new Color(0.3f, 1f, 0.5f);
                l.range = 5f;
                l.intensity = 2.5f;
                l.shadows = LightShadows.None;
                p.visual = root;
            }
            foreach (var t in Arena.Throwables)
            {
                var root = new GameObject(t.barrel ? "ThrowBarrel" : "ThrowCrate").transform;
                root.position = t.pos;
                var m = Instantiate(t.barrel ? barrel : crate, root);
                m.transform.localPosition = Vector3.zero;
                m.transform.localRotation = Quaternion.Euler(0, Random.Range(0, 360f), 0);
                t.visual = root;
            }
            foreach (var it in Arena.Interactables)
            {
                var root = new GameObject(it.kind == 0 ? "AmpSpot" : "BrazierSpot").transform;
                root.position = it.pos;
                Color c = it.kind == 0 ? new Color(0.86f, 0.12f, 0.2f) : new Color(1f, 0.5f, 0.15f);
                var ring = FxManager.GroundRing(root, c, 1.25f, 1.2f, "fx_ring");
                it.ringMat = ring.GetComponent<Renderer>().material;
                var l = new GameObject("Light").AddComponent<Light>();
                l.transform.SetParent(root, false);
                l.transform.localPosition = Vector3.up * 1.4f;
                l.type = LightType.Point; l.color = c; l.range = 4f; l.intensity = 2f; l.shadows = LightShadows.None;
                it.light = l;
                it.visual = root;
            }
            foreach (var p in Arena.Kiosks) booths.Add(BuildBooth(p));
            kothRing = new GameObject("KothZone");
            kothRing.transform.position = Arena.KothCenter + Vector3.up * 0.05f;
            var r = FxManager.GroundRing(kothRing.transform, Color.white, GameConst.KothRadius, 1.3f, "fx_zone");
            kothMat = r.GetComponent<Renderer>().material;
        }

        void Update()
        {
            var mm = MatchManager.I;
            bool inMatch = mm != null && mm.Phase != MatchPhase.Lobby;
            uint pmask = inMatch ? mm.pickupMaskNv.Value : 0xFFFFFFFF;
            uint tmask = inMatch ? mm.throwMaskNv.Value : 0xFFFFFFFF;
            float t = Time.time;
            for (int i = 0; i < Arena.Pickups.Count; i++)
            {
                var p = Arena.Pickups[i];
                if (p.visual == null) continue;
                bool on = (pmask & (1u << i)) != 0;
                // keep the showcase stage clean: no pickup glowing through the hero
                if (on && HeroShowcase.I != null && HeroShowcase.I.Active && (p.pos - HeroShowcase.I.transform.position).sqrMagnitude < 9f) on = false;
                if (p.visual.gameObject.activeSelf != on) p.visual.gameObject.SetActive(on);
                if (on && p.visual.childCount > 0)
                {
                    var m = p.visual.GetChild(0);
                    m.localPosition = Vector3.up * (0.9f + Mathf.Sin(t * 2.2f + i) * 0.15f);
                    m.localRotation = Quaternion.Euler(0, t * 70f + i * 40, 0);
                }
            }
            for (int i = 0; i < Arena.Throwables.Count; i++)
            {
                var th = Arena.Throwables[i];
                if (th.visual == null) continue;
                bool on = (tmask & (1u << i)) != 0;
                if (th.visual.gameObject.activeSelf != on) th.visual.gameObject.SetActive(on);
            }
            UpdateBooths(mm, inMatch, t);
            uint imask = inMatch ? mm.interactMaskNv.Value : 0xFFFFFFFF;
            for (int i = 0; i < Arena.Interactables.Count; i++)
            {
                var it = Arena.Interactables[i];
                if (it.visual == null) continue;
                bool ready = (imask & (1u << i)) != 0;
                float pulse = ready ? 1.1f + Mathf.Sin(t * 3f + i) * 0.35f : 0.12f;
                Color c = it.kind == 0 ? new Color(0.86f, 0.12f, 0.2f) : new Color(1f, 0.5f, 0.15f);
                if (it.ringMat != null) it.ringMat.SetColor("_TintColor", c * pulse);
                if (it.light != null) it.light.intensity = ready ? 1.6f + Mathf.Sin(t * 3f + i) * 0.6f : 0f;
            }
            if (kothRing != null)
            {
                bool show = mm != null && mm.Mode == GameMode.KingOfTheHill && mm.Phase != MatchPhase.Lobby;
                if (kothRing.activeSelf != show) kothRing.SetActive(show);
                if (show && kothMat != null)
                {
                    Color c = mm.kothContestedNv.Value ? new Color(1f, 0.85f, 0.2f) : mm.kothOwnerNv.Value >= 0 ? TeamInfo.Of(mm.kothOwnerNv.Value) : new Color(0.9f, 0.9f, 1f);
                    c *= 1.6f + Mathf.Sin(t * 4f) * 0.3f;
                    kothMat.SetColor("_TintColor", c);
                    kothRing.transform.rotation = Quaternion.Euler(0, t * 12f, 0);
                }
            }
        }

        static Booth BuildBooth(Vector3 at)
        {
            var b = new Booth { root = new GameObject("Kiosk").transform };
            b.root.position = at;
            var prefab = Resources.Load<GameObject>("Props/Kiosk");
            if (prefab != null)
            {
                b.model = Instantiate(prefab, b.root).transform;
                b.model.localPosition = Vector3.zero;
                foreach (var c in b.model.GetComponentsInChildren<Collider>()) Destroy(c);
            }
            else b.model = b.root;
            // the boost on offer, on all four sides of the sign on the roof
            b.sign = new Material(FxManager.Mat("fx_soft", false));
            for (int i = 0; i < 4; i++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(q.GetComponent<Collider>());
                q.transform.SetParent(b.root, false);
                var r = Quaternion.Euler(0, i * 90f, 0);
                q.transform.localPosition = Vector3.up * 2.64f + r * Vector3.forward * 0.47f;
                q.transform.localRotation = r * Quaternion.Euler(0, 180f, 0);
                q.transform.localScale = Vector3.one * 0.6f;
                var mr = q.GetComponent<MeshRenderer>();
                mr.sharedMaterial = b.sign;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            b.ring = FxManager.GroundRing(b.root, Color.white, 2.3f, 1.2f);
            b.ringMat = b.ring.GetComponent<Renderer>().sharedMaterial;
            b.light = new GameObject("Light").AddComponent<Light>();
            b.light.transform.SetParent(b.root, false);
            b.light.transform.localPosition = new Vector3(0, 2.9f, 0);
            b.light.type = LightType.Point; b.light.range = 6f; b.light.shadows = LightShadows.None;
            return b;
        }

        void UpdateBooths(MatchManager mm, bool inMatch, float t)
        {
            KioskPunch = Mathf.MoveTowards(KioskPunch, 0f, Time.deltaTime * 5f);
            var k = inMatch ? mm.kioskNv.Value : default;
            for (int i = 0; i < booths.Count; i++)
            {
                var b = booths[i];
                bool open = inMatch && k.open && k.spot == i;
                if (b.shown != (open ? k.boost : 9))
                {
                    b.shown = open ? k.boost : 9;
                    var tex = Resources.Load<Texture2D>("Glyphs/" + (open ? BoostInfo.Icon(k.boost) : "lock"));
                    if (tex != null) b.sign.SetTexture("_MainTex", tex);
                }
                Color c = open ? BoostInfo.Color(k.boost) : new Color(0.5f, 0.45f, 0.65f);
                b.sign.SetColor("_TintColor", open ? Color.white * (1.05f + Mathf.Sin(t * 5f) * 0.12f) : new Color(0.55f, 0.5f, 0.65f, 0.75f));
                if (b.ring.activeSelf != open) b.ring.SetActive(open);
                if (open) b.ringMat.SetColor("_TintColor", c * (1f + Mathf.Sin(t * 4f) * 0.3f));
                b.light.enabled = open;
                b.light.color = c;
                b.light.intensity = 2.4f;
                float p = open || KioskPunch > 0f && inMatch && k.spot != i ? KioskPunch : 0f;
                b.model.localRotation = Quaternion.Euler(Mathf.Sin(t * 60f) * 2.5f * p, 0, Mathf.Cos(t * 55f) * 2.5f * p);
                b.model.localScale = new Vector3(1f + 0.05f * p, 1f - 0.06f * p, 1f + 0.05f * p);
            }
        }

        public static string NearbyThrowablePrompt(Vector3 pos)
        {
            var mm = MatchManager.I;
            if (mm == null || mm.Phase != MatchPhase.Playing) return null;
            if (MatchManager.DownedNear(MatchManager.Local) is Brawler down) return Loc.S("[E]  Hold: get ", "[E]  Basılı tut: kaldır, ") + down.DisplayName;
            uint tmask = mm.throwMaskNv.Value;
            for (int i = 0; i < Arena.Throwables.Count; i++)
            {
                if ((tmask & (1u << i)) == 0) continue;
                Vector3 d = Arena.Throwables[i].pos - pos;
                if (Mathf.Abs(d.y) > 1.8f) continue;
                d.y = 0;
                if (d.magnitude < 2.4f) return Arena.Throwables[i].barrel ? Loc.S("[E]  Lift the powder drum   •   hit it: it blows", "[E]  Barut fıçısını kaldır   •   vur: patlar")
                                                                         : Loc.S("[E]  Lift the road case", "[E]  Sandığı kaldır");
            }
            uint imask = mm.interactMaskNv.Value;
            for (int i = 0; i < Arena.Interactables.Count; i++)
            {
                var it = Arena.Interactables[i];
                Vector3 d = it.pos - pos;
                if (Mathf.Abs(d.y) > 2f) continue;
                d.y = 0;
                if (d.magnitude > MatchManager.InteractRange) continue;
                bool ready = (imask & (1u << i)) != 0;
                if (!ready) return it.kind == 0 ? Loc.S("Amp is recharging...", "Amfi şarj oluyor...") : Loc.S("Brazier is relit soon...", "Mangal yeniden yanıyor...");
                return it.kind == 0 ? Loc.S("[E]  Feedback blast", "[E]  Amfiyi patlat") : Loc.S("[E]  Kick the brazier", "[E]  Mangalı devir");
            }
            return null;
        }
    }
}
