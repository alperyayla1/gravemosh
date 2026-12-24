using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ruckus
{
    /// <summary>The weapon as a hitbox. A blade as long as the drawn arc travels along the swing's path; everyone it passes is
    /// hit the moment it reaches them, one after another, instead of a whole cone being hit at once.
    ///   Side swings (from the right, from the left, chop) turn around the body.
    ///   Overhead and upswings run along a lane straight ahead: narrow, but they reach high.</summary>
    public class WeaponSweep
    {
        /// <summary>How long the blade takes to cross its path (seconds, centred on the hit moment).</summary>
        public const float Window = 0.17f;
        const float Blade = 0.22f;

        public readonly float reach, t0, t1, from, to, lane;
        public readonly bool straight;
        float prev;
        bool started, done;
        public int hits;

        public WeaponSweep(int arc, float reach, float halfAngle, float hitAt, float lane = 1.35f)
        {
            this.reach = reach;
            this.lane = lane;
            straight = arc == HeroKit.ArcOverhead || arc == HeroKit.ArcUp;
            t0 = hitAt - Window * 0.5f;
            t1 = hitAt + Window * 0.5f;
            bool rightToLeft = arc == HeroKit.ArcFromRight || arc == HeroKit.ArcChop;
            from = rightToLeft ? halfAngle : -halfAngle;
            to = -from;
        }

        /// <summary>Moves the blade to time t. Returns false while there is nothing to hit (before, or after the last part).</summary>
        public bool Advance(float t, out float a0, out float a1)
        {
            a0 = a1 = 0f;
            if (done || t < t0) return false;
            float k = Mathf.Clamp01((t - t0) / (t1 - t0));
            // a lane hits when the weapon comes down (or up): halfway, all along its length
            if (straight)
            {
                if (k < 0.5f) return false;
                done = k >= 1f;
                return true;
            }
            a0 = started ? prev : from;
            a1 = Mathf.Lerp(from, to, k);
            prev = a1;
            started = true;
            done = k >= 1f;
            return true;
        }

        /// <summary>Does the blade touch a body of this radius while it moves from angle a0 to a1? order: how early along the path.</summary>
        public bool Touches(Vector3 origin, Vector3 fwd, Vector3 at, float radius, float a0, float a1, out float order)
        {
            order = 0f;
            Vector3 d = at - origin;
            float dy = d.y;
            d.y = 0f;
            float dist = d.magnitude;
            if (straight)
            {
                if (dy > 3.2f || dy < -1.7f) return false;
                float f = Vector3.Dot(d, fwd);
                order = f;
                return f > -radius && f - radius <= reach && Mathf.Abs(Vector3.Dot(d, new Vector3(fwd.z, 0f, -fwd.x))) <= lane + radius;
            }
            if (dist - radius > reach || dy > 2.2f || dy < -1.7f) return false;
            float ang = dist > 0.05f ? Vector3.SignedAngle(fwd, d, Vector3.up) : 0f;
            float half = dist <= radius + Blade ? 180f : Mathf.Asin((radius + Blade) / dist) * Mathf.Rad2Deg;
            order = Mathf.Abs(ang - from);
            return ang >= Mathf.Min(a0, a1) - half && ang <= Mathf.Max(a0, a1) + half;
        }
    }

    public partial class Brawler
    {
        readonly HashSet<int> propsThisAct = new HashSet<int>();

        /// <summary>Server, every step of a swing: moves the weapon on and hits whoever it just reached.</summary>
        public int Sweep(WeaponSweep w, float t, DamageInfo dmg)
        {
            if (!w.Advance(t, out float a0, out float a1)) return 0;
            Vector3 origin = transform.position, fwd = Forward;
            List<(Brawler e, float order)> touched = null;
            foreach (var e in All)
            {
                if (!Combat.IsEnemy(this, e) || !e.Targetable || hitThisAct.Contains(e)) continue;
                if (!w.Touches(origin, fwd, e.transform.position, e.Radius, a0, a1, out float order) || Walled(e)) continue;
                (touched ??= new List<(Brawler, float)>()).Add((e, order));
            }
            HitProps((p, r) => w.Touches(origin, fwd, p, r, a0, a1, out _), dmg.amount);
            if (touched == null) return 0;
            touched.Sort((x, y) => x.order.CompareTo(y.order));
            var myAct = cur;
            int n = 0;
            foreach (var (e, _) in touched)
            {
                hitThisAct.Add(e);
                if (myAct != null && myAct.isLight && TryClash(e)) return -1;
                var d = dmg;
                // the weapon catches on the first body and drags through the rest
                if (w.hits > 0) d.hitStop *= 0.4f;
                w.hits++;
                if (d.dirOverride == Vector3.zero) d.dirOverride = Combat.FlatDir(origin, e.transform.position, fwd);
                if (e.ReceiveHit(this, d, Vector3.Lerp(Chest, e.Chest, 0.6f))) n++;
            }
            return n;
        }

        /// <summary>A wall (or a booth) between us stops the weapon.</summary>
        bool Walled(Brawler e)
        {
            return Physics.Linecast(Chest, e.Chest, Layers.EnvMask, QueryTriggerInteraction.Ignore) &&
                   Physics.Linecast(Head, e.Head, Layers.EnvMask, QueryTriggerInteraction.Ignore);
        }

        void HitProps(Func<Vector3, float, bool> covers, float amount, bool fresh = false)
        {
            if (!IsMob) MatchManager.I?.HitProps(this, covers, amount, fresh ? new HashSet<int>() : propsThisAct);
        }
    }
}
