using System.Collections.Generic;
using UnityEngine;

namespace Ruckus
{
    public enum HitKind : byte { Light, Heavy, Ability, Ult, Projectile, Throw, Explosion, Zone, Passive }

    public struct DamageInfo
    {
        public float amount;
        public float knock;
        public float launch;
        public float stun;
        public bool knockdown;
        public bool unblockable;
        public bool heal;
        public bool hitsDowned;
        public float downedMul;
        public HitKind kind;
        public Vector3 dirOverride;
        public float slowMul, slowTime;
        public FxId fx;
        public float hitStop;
        /// <summary>Combo opener: the target can't roll out until the stun ends, so the next hit is guaranteed.</summary>
        public bool lockStun;
        /// <summary>Riposte after a perfect dodge (shown as COUNTER).</summary>
        public bool counter;

        public static DamageInfo Make(float amount, HitKind kind, float knock = 0, float stun = 0.25f, bool knockdown = false,
                                      float launch = 0, FxId fx = FxId.HitSpark)
        {
            return new DamageInfo { amount = amount, kind = kind, knock = knock, stun = stun, knockdown = knockdown, launch = launch, fx = fx,
                                    hitStop = kind == HitKind.Light ? 0.05f : kind == HitKind.Heavy ? 0.09f : kind == HitKind.Ult ? 0.1f : 0.06f };
        }

        public static DamageInfo Heal(float amount, HitKind kind = HitKind.Ability)
        {
            return new DamageInfo { amount = amount, heal = true, kind = kind, fx = FxId.Heal };
        }

        public DamageInfo WithSlow(float mul, float time) { slowMul = mul; slowTime = time; return this; }
        /// <summary>Also hits enemies lying on the floor (no extra CC), for mul x damage.</summary>
        public DamageInfo OnDowned(float mul) { hitsDowned = true; downedMul = mul; return this; }
        public DamageInfo Unblockable() { unblockable = true; return this; }
        public DamageInfo Lock() { lockStun = true; return this; }
        public DamageInfo Stop(float t) { hitStop = t; return this; }
        public DamageInfo Dir(Vector3 d) { dirOverride = d; return this; }
        public DamageInfo Fx(FxId f) { fx = f; return this; }
    }

    public static class Combat
    {
        static readonly List<Brawler> tmp = new List<Brawler>();

        public static bool IsEnemy(Brawler a, Brawler b) => a != null && b != null && a != b && a.Team != b.Team;
        public static bool IsAlly(Brawler a, Brawler b) => a != null && b != null && a.Team == b.Team;

        /// <summary>Enemies inside a horizontal cone in front of src.</summary>
        public static List<Brawler> Cone(Brawler src, Vector3 origin, Vector3 fwd, float range, float halfAngle, float vRange = 2.4f)
        {
            tmp.Clear();
            fwd.y = 0;
            if (fwd.sqrMagnitude < 1e-4f) fwd = src.transform.forward;
            fwd.Normalize();
            foreach (var b in Brawler.All)
            {
                if (!IsEnemy(src, b) || !b.Targetable) continue;
                Vector3 d = b.transform.position - origin;
                float dy = d.y;
                d.y = 0;
                float dist = d.magnitude - b.Radius;
                if (dist > range || dy > vRange || dy < -vRange) continue;
                if (dist > 0.35f && Vector3.Angle(fwd, d) > halfAngle) continue;
                tmp.Add(b);
            }
            return tmp;
        }

        /// <summary>Brawlers within a sphere-ish radius (horizontal + vertical band).</summary>
        public static List<Brawler> Radius(Brawler src, Vector3 center, float radius, bool allies = false, bool includeSelf = false, float vRange = 3f)
        {
            tmp.Clear();
            foreach (var b in Brawler.All)
            {
                if (!b.Targetable) continue;
                if (b == src && !includeSelf) continue;
                if (src != null && b != src)
                {
                    bool ally = IsAlly(src, b);
                    if (allies != ally) continue;
                }
                Vector3 d = b.transform.position - center;
                float dy = d.y;
                d.y = 0;
                if (d.magnitude - b.Radius > radius || Mathf.Abs(dy) > vRange) continue;
                tmp.Add(b);
            }
            return tmp;
        }

        /// <summary>Closest distance between segments p1-q1 and p2-q2.</summary>
        public static float SegSegDist(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2)
        {
            Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
            float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
            float s, t;
            if (a <= 1e-6f && e <= 1e-6f) return (p1 - p2).magnitude;
            if (a <= 1e-6f) { s = 0; t = Mathf.Clamp01(f / e); }
            else
            {
                float c = Vector3.Dot(d1, r);
                if (e <= 1e-6f) { t = 0; s = Mathf.Clamp01(-c / a); }
                else
                {
                    float b = Vector3.Dot(d1, d2);
                    float denom = a * e - b * b;
                    s = denom != 0 ? Mathf.Clamp01((b * f - c * e) / denom) : 0;
                    t = (b * s + f) / e;
                    if (t < 0) { t = 0; s = Mathf.Clamp01(-c / a); }
                    else if (t > 1) { t = 1; s = Mathf.Clamp01((b - c) / a); }
                }
            }
            return ((p1 + d1 * s) - (p2 + d2 * t)).magnitude;
        }

        public static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

        public static Vector3 FlatDir(Vector3 from, Vector3 to, Vector3 fallback)
        {
            Vector3 d = to - from;
            d.y = 0;
            return d.sqrMagnitude > 1e-4f ? d.normalized : fallback;
        }
    }
}
