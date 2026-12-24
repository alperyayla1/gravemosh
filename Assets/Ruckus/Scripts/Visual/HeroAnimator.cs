using System.Collections.Generic;
using UnityEngine;

namespace Ruckus
{
    /// <summary>Joint rotation offsets (degrees, character space) for the rigid-part hero rigs.</summary>
    public class Pose
    {
        public const int N = 17;
        public const int HIPS = 0, SPINE = 1, CHEST = 2, NECK = 3, HEAD = 4, UAR = 5, LAR = 6, HR = 7, UAL = 8, LAL = 9, HL = 10,
                         ULR = 11, LLR = 12, FR = 13, ULL = 14, LLL = 15, FL = 16;
        public static readonly string[] Names =
        {
            "Hips", "Spine", "Chest", "Neck", "Head", "UpperArm.R", "LowerArm.R", "Hand.R", "UpperArm.L", "LowerArm.L", "Hand.L",
            "UpperLeg.R", "LowerLeg.R", "Foot.R", "UpperLeg.L", "LowerLeg.L", "Foot.L"
        };
        public const int R = 0, L = 1;

        public readonly Vector3[] r = new Vector3[N];
        public Vector3 hip;

        public Pose Clone() { var p = new Pose(); p.CopyFrom(this); return p; }
        public void CopyFrom(Pose o) { System.Array.Copy(o.r, r, N); hip = o.hip; }

        /// <summary>Upper arm / forearm in right-side convention; mirrored automatically for the left side.</summary>
        public Pose Arm(int side, float ux, float uy, float uz, float lx, float ly = 0, float lz = 0)
        {
            int b = side == R ? UAR : UAL;
            float m = side == R ? 1f : -1f;
            r[b] = new Vector3(ux, uy * m, uz * m);
            r[b + 1] = new Vector3(lx, ly * m, lz * m);
            return this;
        }
        public Pose Arms(float ux, float uy, float uz, float lx, float ly = 0, float lz = 0) => Arm(R, ux, uy, uz, lx, ly, lz).Arm(L, ux, uy, uz, lx, ly, lz);
        public Pose Hand(int side, float x, float y, float z) { float m = side == R ? 1 : -1; r[side == R ? HR : HL] = new Vector3(x, y * m, z * m); return this; }

        public Pose Leg(int side, float ux, float uy, float uz, float lx, float fx = 0)
        {
            int b = side == R ? ULR : ULL;
            float m = side == R ? 1f : -1f;
            r[b] = new Vector3(ux, uy * m, uz * m);
            r[b + 1] = new Vector3(lx, 0, 0);
            r[b + 2] = new Vector3(fx, 0, 0);
            return this;
        }
        public Pose Legs(float ux, float uy, float uz, float lx, float fx = 0) => Leg(R, ux, uy, uz, lx, fx).Leg(L, ux, uy, uz, lx, fx);
        public Pose Torso(float sx, float sy, float sz, float cx, float cy, float cz) { r[SPINE] = new Vector3(sx, sy, sz); r[CHEST] = new Vector3(cx, cy, cz); return this; }
        public Pose Head(float x, float y, float z) { r[HEAD] = new Vector3(x, y, z); return this; }
        public Pose Neck(float x, float y, float z) { r[NECK] = new Vector3(x, y, z); return this; }
        public Pose Hips(float x, float y, float z) { r[HIPS] = new Vector3(x, y, z); return this; }
        public Pose Hip(float y, float z = 0) { hip = new Vector3(0, y, z); return this; }

        public static void Lerp(Pose dst, Pose a, Pose b, float k)
        {
            for (int i = 0; i < N; i++) dst.r[i] = Vector3.LerpUnclamped(a.r[i], b.r[i], k);
            dst.hip = Vector3.LerpUnclamped(a.hip, b.hip, k);
        }

        /// <summary>Blend only a range of bones from b into dst.</summary>
        public static void LerpRange(Pose dst, Pose b, float k, int from, int to, bool hip)
        {
            for (int i = from; i <= to; i++) dst.r[i] = Vector3.LerpUnclamped(dst.r[i], b.r[i], k);
            if (hip) dst.hip = Vector3.LerpUnclamped(dst.hip, b.hip, k);
        }
    }

    public class Clip
    {
        public float[] t;
        public Pose[] p;

        public static Clip Of(params object[] kv)
        {
            var c = new Clip { t = new float[kv.Length / 2], p = new Pose[kv.Length / 2] };
            for (int i = 0; i < kv.Length / 2; i++)
            {
                c.t[i] = System.Convert.ToSingle(kv[i * 2]);
                c.p[i] = (Pose)kv[i * 2 + 1];
            }
            return c;
        }

        public void Eval(Pose dst, float time)
        {
            if (time <= t[0]) { dst.CopyFrom(p[0]); return; }
            for (int i = 0; i < t.Length - 1; i++)
            {
                if (time <= t[i + 1])
                {
                    float k = Mathf.InverseLerp(t[i], t[i + 1], time);
                    k = k * k * (3f - 2f * k);
                    Pose.Lerp(dst, p[i], p[i + 1], k);
                    return;
                }
            }
            dst.CopyFrom(p[p.Length - 1]);
        }
    }

    /// <summary>Per-hero pose library.</summary>
    public class HeroPoses
    {
        public Pose stance, block, air, carry, dash, pickup, stunned, hit0, hit1;
        public readonly Dictionary<int, Clip> clips = new Dictionary<int, Clip>();
        public float armSwing = 30f, legSwing = 38f, lean = 10f;
        public bool ranged;
        /// <summary>0..1: drags one leg and rolls the body (the dead).</summary>
        public float limp;
        public float cadence = 1f;

        static readonly Dictionary<HeroId, HeroPoses> cache = new Dictionary<HeroId, HeroPoses>();
        const int R = Pose.R, L = Pose.L;

        public static int Key(ActId a, int variant) => (int)a * 16 + variant;
        public Clip Get(ActId a, int variant)
        {
            if (clips.TryGetValue(Key(a, variant), out var c)) return c;
            if (clips.TryGetValue(Key(a, 0), out c)) return c;
            return null;
        }
        void Add(ActId a, int v, Clip c) { clips[Key(a, v)] = c; }

        public static HeroPoses For(HeroId h)
        {
            if (cache.TryGetValue(h, out var p)) return p;
            p = new HeroPoses();
            p.Build(h);
            cache[h] = p;
            return p;
        }

        Pose S() => stance.Clone();

        void Build(HeroId h)
        {
            // ------------------------------------------------ stances (validated in the Blender renders)
            switch (h)
            {
                case HeroId.Tokmak:
                    stance = new Pose().Arms(-20, -30, 25, -80).Torso(4, 0, 0, 8, 0, 0).Head(-6, 0, 0).Legs(0, 0, 8, 6).Hip(-0.03f);
                    armSwing = 22f; legSwing = 32f; lean = 6f;
                    break;
                case HeroId.Voltaj:
                    stance = new Pose().Arm(R, -25, 0, 20, -105).Arm(L, -40, -10, 10, -75).Torso(4, 0, 0, 6, 10, 0).Head(-4, -8, 0)
                                       .Leg(R, 8, -4, 0, 10).Leg(L, -10, -4, 0, 10).Hip(-0.04f);
                    armSwing = 20f; legSwing = 40f; lean = 10f;
                    break;
                case HeroId.Roadie:
                    stance = new Pose().Arm(R, -58, 6, 10, -24).Arm(L, -76, -4, 6, -14).Torso(16, 0, 7, 10, 0, 4).Head(-8, 0, 14)
                                       .Leg(R, 8, 6, 0, 14).Leg(L, -12, -4, 0, 16).Hip(-0.05f);
                    armSwing = 7f; legSwing = 26f; lean = 6f; limp = 0.75f; cadence = 1.15f;
                    break;
                case HeroId.Diver:
                    stance = new Pose().Arms(18, 0, 26, -58).Torso(26, 0, 0, 16, 0, 0).Head(-34, 0, 6).Leg(R, -18, 0, 4, 34).Leg(L, 6, 0, 4, 26).Hip(-0.13f);
                    armSwing = 34f; legSwing = 50f; lean = 14f;
                    break;
                case HeroId.Feedback:
                    stance = new Pose().Arms(-14, 0, 40, -34).Torso(-8, 0, 0, -4, 0, 0).Head(12, 0, 0).Legs(-4, 8, 6, 10).Hip(-0.03f);
                    armSwing = 10f; legSwing = 20f; lean = 0f; limp = 0.35f; cadence = 1.25f;
                    break;
                case HeroId.Headliner:
                    stance = new Pose().Arm(R, -30, 0, 26, -98).Arm(L, -22, -10, 24, -48).Torso(12, 0, 0, 10, 8, 0).Head(-14, -6, 0)
                                       .Leg(R, 8, -4, 4, 12).Leg(L, -12, -4, 4, 14).Hip(-0.08f);
                    armSwing = 12f; legSwing = 32f; lean = 6f; limp = 0.2f; cadence = 0.62f;
                    break;
                default:
                    stance = new Pose().Arm(R, -25, 0, 25, -80).Arm(L, -35, -10, 15, -70).Torso(0, 0, 0, 0, -10, 0).Head(2, 8, 0)
                                       .Leg(R, 6, 0, 0, 8).Leg(L, -10, -6, 0, 14);
                    ranged = true;
                    break;
            }

            block = S().Arm(R, -75, 0, -12, -105).Arm(L, -75, 0, -12, -105).Torso(6, 0, 0, 8, 0, 0).Head(8, 0, 0).Hip(-0.08f)
                       .Leg(R, 10, 0, 6, 20).Leg(L, -16, 0, 6, 20);
            air = S().Legs(-35, 0, 4, 65, 10).Leg(L, -10, 0, 4, 35).Hip(0.05f);
            if (!ranged) air.Arms(-30, 0, 45, -40);
            carry = S().Arms(-168, 0, 14, -38).Torso(0, 0, 0, -6, 0, 0).Head(-6, 0, 0);
            dash = S().Torso(22, 0, 0, 12, 0, 0).Arms(45, 0, 18, -25).Head(-20, 0, 0).Leg(R, -45, 0, 0, 70).Leg(L, 30, 0, 0, 25).Hip(-0.08f);
            pickup = S().Torso(30, 0, 0, 12, 0, 0).Arms(-55, 0, 12, -15).Legs(-45, 0, 8, 80, -30).Hip(-0.35f);
            stunned = S().Arms(12, 0, 10, -15).Torso(12, 0, 0, 8, 0, 0).Head(20, 0, 0).Legs(0, 0, 5, 18).Hip(-0.08f);
            hit0 = S().Torso(-18, 0, 0, -14, 0, 0).Head(-22, 0, 0).Arms(25, 0, 38, -45).Legs(10, 0, 6, 20).Hip(-0.06f);
            hit1 = S().Torso(-8, 25, 10, -10, 20, 8).Head(-12, 20, 0).Arm(R, 20, 0, 50, -30).Arm(L, -30, 0, 20, -70).Legs(6, 0, 4, 15).Hip(-0.05f);

            var st = stance;
            Add(ActId.Hit, 0, Clip.Of(0f, st, 0.12f, hit0, 0.5f, hit0, 1f, st));
            Add(ActId.Hit, 1, Clip.Of(0f, st, 0.12f, hit1, 0.5f, hit1, 1f, st));

            // knockdown / death (how far down the hips go depends on how tall the body is)
            float hs = h == HeroId.Headliner ? 1.62f : h == HeroId.Feedback ? 0.74f : 1f;
            var kdFly = S().Hips(-62, 0, 0).Hip(-0.25f * hs).Arms(-150, 0, 45, -30).Legs(-45, 0, 8, 50).Head(-15, 0, 0);
            var kdLie = S().Hips(-88, 0, 0).Hip(-0.74f * hs).Arms(-100, 0, 70, -10).Torso(0, 0, 0, 0, 0, 0).Head(10, 0, 0).Leg(R, -10, 0, 12, 10).Leg(L, -25, 0, 8, 35);
            var kdSit = S().Hips(-35, 0, 0).Hip(-0.62f * hs).Torso(35, 0, 0, 15, 0, 0).Arms(30, 0, 25, -20).Head(10, 0, 0).Legs(-85, 0, 10, 105, -15);
            var kdCrouch = S().Torso(30, 0, 0, 10, 0, 0).Legs(-55, 0, 8, 90, -30).Hip(-0.35f).Arms(-40, 0, 25, -60);
            Add(ActId.Knockdown, 0, Clip.Of(0f, hit0, 0.12f, kdFly, 0.32f, kdLie, 0.6f, kdLie, 0.76f, kdSit, 0.9f, kdCrouch, 1f, st));
            Add(ActId.Death, 0, Clip.Of(0f, hit0, 0.1f, kdFly, 0.3f, kdLie, 1f, kdLie));
            var spawnC = S().Torso(35, 0, 0, 10, 0, 0).Legs(-60, 0, 8, 100, -30).Hip(-0.4f).Arms(-30, 0, 35, -40).Head(-10, 0, 0);
            Add(ActId.Spawn, 0, Clip.Of(0f, spawnC, 0.6f, spawnC, 1f, st));
            Add(ActId.PickUp, 0, Clip.Of(0f, st, 0.4f, pickup, 0.7f, pickup, 1f, carry));
            var throwB = S().Arms(-195, 0, 12, -60).Torso(-15, 0, 0, -10, 0, 0).Leg(L, -25, 0, 0, 15).Leg(R, 15, 0, 0, 10);
            var throwF = S().Arms(-70, 0, 12, -5).Torso(22, 0, 0, 12, 0, 0).Leg(L, -40, 0, 0, 30).Leg(R, 30, 0, 0, 15).Hip(-0.08f);
            Add(ActId.Throw, 0, Clip.Of(0f, carry, 0.25f, throwB, 0.45f, throwF, 0.7f, throwF, 1f, st));
            // roll: tuck into a ball (the somersault itself is procedural, see Step)
            var tuck = S().Torso(40, 0, 0, 30, 0, 0).Head(20, 0, 0).Arms(-60, 0, 20, -120).Legs(-110, 0, 8, 140, -20).Hip(-0.5f);
            Add(ActId.Dash, 0, Clip.Of(0f, st, 0.12f, tuck, 0.72f, tuck, 1f, st));
            Add(ActId.Dash, 1, Clip.Of(0f, st, 0.12f, tuck, 0.72f, tuck, 1f, st));
            // air attack: arms out, a full spin (procedural)
            var spinP = S().Arms(-10, 0, 80, -10).Torso(-6, 0, 0, -4, 0, 0).Legs(-30, 0, 6, 55).Hip(0.04f);
            Add(ActId.Light2, 1, Clip.Of(0f, st, 0.12f, spinP, 0.75f, spinP, 1f, st));

            // jump attack (generic overhead slam)
            var jaUp = S().Arms(-170, 0, 18, -35).Torso(-12, 0, 0, -8, 0, 0).Legs(-40, 0, 6, 75).Hip(0.05f).Head(-10, 0, 0);
            var jaDown = S().Arms(-55, 0, 12, -10).Torso(38, 0, 0, 15, 0, 0).Legs(-55, 0, 12, 90, -30).Hip(-0.42f).Head(-20, 0, 0);
            Add(ActId.JumpAttack, 0, Clip.Of(0f, st, 0.15f, jaUp, 1f, jaUp));
            Add(ActId.JumpAttack, 1, Clip.Of(0f, jaUp, 0.15f, jaDown, 0.6f, jaDown, 1f, st));

            // victory default
            Add(ActId.Victory, 0, Clip.Of(0f, st, 1f, st));

            switch (h)
            {
                case HeroId.Tokmak: BuildTokmak(); break;
                case HeroId.Voltaj: BuildVoltaj(); break;
                case HeroId.Roadie: case HeroId.Diver: case HeroId.Feedback: case HeroId.Headliner: BuildMob(h); break;
                default: BuildSiren(); break;
            }
        }

        // ------------------------------------------------ the dead: slow, high wind-ups that hang for a moment, then drop fast
        void BuildMob(HeroId h)
        {
            Clip Rake(int s, float hit)
            {
                float tw = s == R ? 1f : -1f;
                var w = S().Arm(s, -168, -20, 42, -32).Torso(-10, 0, 0, -8, 34 * tw, 0).Head(-10, -16 * tw, 0).Hip(-0.03f);
                var x = S().Arm(s, -46, 26, -16, -8).Hand(s, 30, 0, 0).Torso(26, 0, 0, 16, -34 * tw, 0).Head(-16, 20 * tw, 0).Hip(-0.12f, 0.1f)
                           .Leg(s, 22, 0, 0, 12).Leg(1 - s, -28, 0, 0, 24);
                return Clip.Of(0f, stance, hit - 0.2f, w, hit - 0.06f, w, hit + 0.03f, x, hit + 0.22f, x, 1f, stance);
            }
            float at = h == HeroId.Diver ? 0.45f : 0.48f;
            Add(ActId.Light1, 0, Rake(R, at));
            Add(ActId.Light2, 0, Rake(L, at));

            // out of the ground: claws first
            var reach = S().Arms(-172, 0, 16, -12).Torso(10, 0, 0, 0, 0, 0).Head(-30, 0, 0);
            var climb = S().Arms(-70, 0, 34, -40).Torso(38, 0, 0, 14, 0, 0).Head(-34, 0, 0);
            Add(ActId.Spawn, 0, Clip.Of(0f, reach, 0.4f, reach, 0.72f, climb, 1f, stance));

            var howl = S().Arms(-60, 0, 78, -30).Torso(-20, 0, 0, -16, 0, 0).Head(-38, 0, 0).Legs(-8, 0, 12, 16).Hip(-0.08f);
            Add(ActId.Victory, 0, Clip.Of(0f, stance, 0.2f, howl, 1f, howl));

            // Diver: crouch, then thrown flat through the air
            var coil = S().Torso(40, 0, 0, 20, 0, 0).Head(-45, 0, 0).Arms(45, 0, 30, -60).Legs(-65, 0, 8, 105, -30).Hip(-0.42f);
            var fly = S().Hips(48, 0, 0).Torso(-6, 0, 0, -8, 0, 0).Head(-40, 0, 0).Arms(-150, 0, 16, -14).Leg(R, 25, 0, 4, 20).Leg(L, 10, 0, 4, 45);
            var sprawl = S().Torso(44, 0, 0, 20, 0, 0).Head(-45, 0, 0).Arms(-60, 0, 26, -20).Legs(-55, 0, 14, 90, -25).Hip(-0.4f);
            Add(ActId.CastQ, 0, Clip.Of(0f, stance, 0.14f, coil, 0.34f, coil, 0.44f, fly, 0.76f, fly, 0.86f, sprawl, 1f, stance));

            // Feedback: belly out, arms wide, about to pop
            var swell = S().Arms(-30, 0, 74, -18).Torso(-20, 0, 0, -10, 0, 0).Head(-24, 0, 0).Legs(-4, 10, 12, 14).Hip(-0.06f);
            Add(ActId.CastE, 0, Clip.Of(0f, stance, 0.2f, swell, 1f, swell));

            if (h != HeroId.Headliner) return;
            // the tombstone, held like a bat: a wide swing from the right, then the backhand
            var wR = S().Arm(R, -118, -34, 52, -10).Arm(L, -60, -20, 20, -70).Torso(-10, 0, 0, -8, 62, 0).Head(-8, -34, 0).Leg(R, 18, 0, 4, 16).Leg(L, -20, 0, 4, 12).Hip(-0.1f);
            var xR = S().Arm(R, -48, 30, -20, 0).Hand(R, 72, 0, 0).Arm(L, 10, 0, 40, -40).Torso(18, 0, 0, 14, -52, 0).Head(-14, 34, 0).Hip(-0.22f, 0.12f).Leg(L, -34, 0, 4, 30).Leg(R, 26, 0, 4, 12);
            var fR = S().Arm(R, -96, 58, -56, -20).Arm(L, 10, 0, 40, -50).Torso(10, 0, 0, 8, -76, 0).Head(-10, 40, 0).Hip(-0.16f, 0.08f).Leg(L, -28, 0, 4, 24).Leg(R, 26, 0, 4, 12);
            Add(ActId.Light1, 0, Clip.Of(0f, stance, 0.28f, wR, 0.5f, wR, 0.58f, xR, 0.68f, fR, 0.84f, fR, 1f, stance));
            var xL = S().Arm(R, -52, -26, 50, -4).Hand(R, 68, 0, 0).Arm(L, -30, 0, 30, -50).Torso(18, 0, 0, 14, 48, 0).Head(-14, -30, 0).Hip(-0.22f, 0.12f).Leg(R, -30, 0, 4, 26).Leg(L, 24, 0, 4, 12);
            Add(ActId.Light2, 0, Clip.Of(0f, stance, 0.22f, fR, 0.39f, fR, 0.48f, xL, 0.72f, xL, 1f, stance));
            // Grave Slam: up with both hands, hangs, then straight down
            var up = S().Arms(-174, 0, 14, -34).Torso(-18, 0, 0, -12, 0, 0).Head(-6, 0, 0).Hip(0.04f).Legs(-4, 0, 8, 8);
            var down = S().Arms(-52, 0, 8, -4).Hand(R, 82, 0, 0).Torso(44, 0, 0, 18, 0, 0).Head(-34, 0, 0).Hip(-0.5f, 0.1f).Legs(-48, 0, 14, 80, -26);
            Add(ActId.JumpAttack, 2, Clip.Of(0f, stance, 0.2f, up, 0.49f, up, 0.56f, down, 0.82f, down, 1f, stance));
            // Last Encore: draws breath, then lets it out
            var breath = S().Arms(-20, 0, 40, -80).Torso(30, 0, 0, 18, 0, 0).Head(20, 0, 0).Legs(-24, 0, 12, 44, -14).Hip(-0.24f);
            Add(ActId.HeavyCharge, 0, Clip.Of(0f, stance, 0.4f, breath, 1f, breath));
            Add(ActId.CastR, 0, Clip.Of(0f, breath, 0.1f, howl, 0.75f, howl, 1f, stance));
        }

        // ------------------------------------------------ generic attacks
        Clip Punch(int side, float wind = 0.22f, float hit = 0.38f, float lunge = 0.06f)
        {
            float tw = side == R ? 1f : -1f;
            var w = S().Arm(side, 15, 0, 25, -125).Torso(2, 0, 0, 6, 22 * tw, 0);
            var x = S().Arm(side, -90, 0, 4, -4).Torso(10, 0, 0, 10, -28 * tw, 0).Head(0, 18 * tw, 0).Hip(-0.06f, lunge);
            return Clip.Of(0f, stance, wind, w, hit, x, 0.62f, x, 1f, stance);
        }

        Clip Hook(int side)
        {
            float tw = side == R ? 1f : -1f;
            var w = S().Arm(side, -50, 0, 80, -95).Torso(4, 0, 0, 6, 35 * tw, 0);
            var x = S().Arm(side, -85, 0, -5, -80).Torso(12, 0, 0, 8, -45 * tw, 0).Head(0, 25 * tw, 0).Hip(-0.08f, 0.08f)
                       .Leg(R, -20, 0, 4, 25).Leg(L, 20, 0, 4, 10);
            return Clip.Of(0f, stance, 0.3f, w, 0.45f, x, 0.7f, x, 1f, stance);
        }

        // weapons (mallets, guitar, mic stand) point along the fist's forward axis:
        // forearm forward = weapon up; Hand(+x) flexes the wrist so the weapon tip comes down on impact.
        void BuildTokmak()
        {
            var w1 = S().Arm(R, -160, -10, 20, -40).Torso(-4, 0, 0, 0, 28, 0).Head(0, -12, 0);
            var x1 = S().Arm(R, -40, 0, 5, 0).Hand(R, 70, 0, 0).Torso(14, 0, 0, 14, -25, 0).Head(-8, 15, 0).Hip(-0.1f, 0.08f);
            Add(ActId.Light1, 0, Clip.Of(0f, stance, 0.22f, w1, 0.4f, x1, 0.65f, x1, 1f, stance));
            var w2 = S().Arm(L, -160, -10, 20, -40).Torso(-4, 0, 0, 0, -28, 0).Head(0, 12, 0);
            var x2 = S().Arm(L, -40, 0, 5, 0).Hand(L, 70, 0, 0).Torso(14, 0, 0, 14, 25, 0).Head(-8, -15, 0).Hip(-0.1f, 0.08f);
            Add(ActId.Light2, 0, Clip.Of(0f, stance, 0.22f, w2, 0.4f, x2, 0.65f, x2, 1f, stance));
            var smU = S().Arms(-172, 0, 15, -40).Torso(-15, 0, 0, -10, 0, 0).Head(-15, 0, 0).Hip(0.04f);
            var smD = S().Arms(-50, 0, 10, -5).Hand(R, 85, 0, 0).Hand(L, 85, 0, 0).Torso(38, 0, 0, 16, 0, 0).Head(-25, 0, 0).Hip(-0.32f).Legs(-40, 0, 14, 70, -25);
            Add(ActId.Light3, 0, Clip.Of(0f, stance, 0.3f, smU, 0.44f, smD, 0.7f, smD, 1f, stance));
            Add(ActId.HeavyCharge, 0, Clip.Of(0f, stance, 0.3f, smU, 1f, smU));
            Add(ActId.HeavyRelease, 0, Clip.Of(0f, smU, 0.3f, smD, 0.65f, smD, 1f, stance));
            var shoulder = S().Arm(R, 10, 0, 20, -95).Arm(L, -50, 0, 10, -105).Torso(30, 0, 0, 10, -32, 0).Head(-25, 30, 0).Hip(-0.1f);
            Add(ActId.CastQ, 0, Clip.Of(0f, stance, 0.1f, shoulder, 0.8f, shoulder, 1f, stance));
            // sprint strike: shoulder rush, then heave them up
            Add(ActId.CastQ, 1, Clip.Of(0f, stance, 0.1f, shoulder, 0.33f, shoulder, 0.45f, smU, 0.75f, smU, 1f, stance));
            var crashU = S().Arms(-150, 0, 40, -50).Torso(-10, 0, 0, -8, 0, 0).Head(-12, 0, 0).Hip(0.03f);
            var crashD = S().Arms(-60, 0, 55, 0).Hand(R, 70, 0, 0).Hand(L, 70, 0, 0).Torso(25, 0, 0, 12, 0, 0).Head(-15, 0, 0).Hip(-0.25f).Legs(-35, 0, 16, 60, -20);
            Add(ActId.CastE, 0, Clip.Of(0f, stance, 0.3f, crashU, 0.46f, crashD, 0.75f, crashD, 1f, stance));
            var lCrouch = S().Torso(25, 0, 0, 10, 0, 0).Arms(35, 0, 25, -30).Legs(-55, 0, 10, 90, -30).Hip(-0.35f);
            var lAir = S().Arms(-165, 0, 30, -25).Torso(-10, 0, 0, -6, 0, 0).Legs(-40, 0, 8, 75).Head(-10, 0, 0).Hip(0.05f);
            Add(ActId.CastR, 0, Clip.Of(0f, stance, 0.08f, lCrouch, 0.18f, lAir, 1f, lAir));
            var lLand = S().Arms(-45, 0, 25, -8).Hand(R, 80, 0, 0).Hand(L, 80, 0, 0).Torso(45, 0, 0, 18, 0, 0).Head(-30, 0, 0).Legs(-60, 0, 18, 95, -30).Hip(-0.5f);
            Add(ActId.CastR, 1, Clip.Of(0f, lAir, 0.12f, lLand, 0.6f, lLand, 1f, stance));
            var roar = S().Arms(-160, 0, 35, -30).Torso(-14, 0, 0, -10, 0, 0).Head(-25, 0, 0).Legs(0, 0, 14, 8).Hip(-0.05f);
            Add(ActId.Victory, 0, Clip.Of(0f, stance, 0.1f, roar, 1f, roar));
        }

        void BuildVoltaj()
        {
            var w1 = S().Arm(R, -165, -15, 30, -30).Arm(L, -60, 0, 10, -60).Torso(-4, 0, 0, 2, 30, 0).Head(0, -12, 0);
            var x1 = S().Arm(R, -45, 10, -10, 0).Hand(R, 70, 0, 0).Torso(12, 0, 0, 14, -35, 0).Head(-8, 18, 0).Hip(-0.1f, 0.08f)
                        .Leg(R, -25, 0, 0, 25).Leg(L, 20, 0, 0, 10);
            // 1st hit: a wide, flat swing from the right, the guitar held like a bat (the Rocker's big arcs)
            var wH = S().Arm(R, -118, -30, 50, -8).Arm(L, -70, -30, 10, -90).Torso(-10, 0, 0, -6, 60, 0).Head(0, -25, 0)
                        .Leg(R, 15, 0, 0, 15).Leg(L, -20, 0, 0, 10).Hip(-0.04f);
            var xH = S().Arm(R, -45, 30, -20, 0).Hand(R, 75, 0, 0).Arm(L, -70, 30, -10, -30).Torso(16, 0, 0, 14, -55, 0).Head(-10, 28, 0).Hip(-0.12f, 0.1f)
                        .Leg(L, -30, 0, 0, 25).Leg(R, 25, 0, 0, 10);
            var fH = S().Arm(R, -110, 60, -60, -20).Arm(L, -90, 40, -20, -60).Torso(8, 0, 0, 8, -80, 0).Head(-6, 35, 0).Hip(-0.06f, 0.06f)
                        .Leg(L, -25, 0, 0, 20).Leg(R, 25, 0, 0, 10);
            Add(ActId.Light1, 0, Clip.Of(0f, stance, 0.22f, wH, 0.42f, xH, 0.6f, fH, 0.8f, fH, 1f, stance));
            _ = w1; _ = x1;
            var w2 = S().Arm(R, -120, 40, -40, -80).Torso(4, 0, 0, 6, -30, 0).Head(0, 15, 0);
            var x2 = S().Arm(R, -50, -20, 45, 0).Hand(R, 60, 0, 0).Torso(12, 0, 0, 14, 32, 0).Head(-8, -18, 0).Hip(-0.1f, 0.08f);
            Add(ActId.Light2, 0, Clip.Of(0f, stance, 0.2f, w2, 0.38f, x2, 0.62f, x2, 1f, stance));
            // 4th hit: the same backhand, wound up further, with a full spin (procedural) that flings them
            var w2b = w2.Clone().Torso(-8, 0, 0, -4, -50, 0).Hip(-0.08f);
            Add(ActId.Light2, 2, Clip.Of(0f, stance, 0.18f, w2b, 0.36f, x2, 0.66f, x2, 1f, stance));
            // 3rd hit: a diagonal chop from the right, stepping in
            var w4 = S().Arm(R, -140, -20, 45, -15).Arm(L, -55, -20, 10, -70).Torso(-6, 0, 0, -2, 42, 0).Head(0, -16, 0).Hip(0f);
            var x4 = S().Arm(R, -48, 22, -12, 0).Hand(R, 65, 0, 0).Arm(L, -60, 20, -10, -45).Torso(14, 0, 0, 12, -40, 0).Head(-8, 20, 0).Hip(-0.12f, 0.12f)
                        .Leg(L, -30, 0, 0, 25).Leg(R, 22, 0, 0, 10);
            Add(ActId.Light3, 0, Clip.Of(0f, stance, 0.2f, w4, 0.42f, x4, 0.68f, x4, 1f, stance));
            var w3 = S().Arms(-175, 0, 15, -35).Torso(-14, 0, 0, -10, 0, 0).Head(-14, 0, 0).Hip(0.04f);
            var x3 = S().Arms(-50, 0, 8, 0).Hand(R, 85, 0, 0).Torso(35, 0, 0, 16, 0, 0).Head(-22, 0, 0).Hip(-0.28f, 0.1f).Leg(L, -50, 0, 0, 45).Leg(R, 35, 0, 0, 20);
            // guitar at the hip, pointed like a gun
            var aim = S().Arm(R, -15, 0, 15, -5).Arm(L, -55, 0, -5, -60).Torso(-4, 0, 0, -6, 18, 0).Head(0, -14, 0).Hip(-0.05f)
                         .Leg(R, 10, 0, 0, 15).Leg(L, -15, 0, 0, 15);
            Add(ActId.HeavyCharge, 0, Clip.Of(0f, stance, 0.2f, aim, 1f, aim));
            var blast = aim.Clone().Torso(-12, 0, 0, -12, 18, 0).Hip(-0.06f, -0.08f);
            Add(ActId.ShootHeavy, 0, Clip.Of(0f, aim, 0.15f, blast, 0.55f, blast, 1f, stance));
            // knee slide: on his knees leaning back, guitar low, then swung up to launch
            var slide = S().Arm(R, 25, 0, 35, -35).Hand(R, -25, 0, 0).Arm(L, -30, 0, 30, -60).Torso(-28, 0, 0, -16, 15, 0).Head(12, 0, 0)
                           .Legs(-5, 0, 12, 105, -10).Hip(-0.55f);
            var slideUp = S().Arm(R, -172, 0, 20, -8).Hand(R, 20, 0, 0).Arm(L, -120, 0, 40, -20).Torso(-18, 0, 0, -12, -15, 0).Head(-25, 0, 0)
                             .Legs(-35, 0, 10, 60, -15).Hip(-0.25f);
            Add(ActId.CastQ, 0, Clip.Of(0f, stance, 0.1f, slide, 0.4f, slide, 0.52f, slideUp, 0.8f, slideUp, 1f, stance));
            // sprint strike: a short slide into the upswing
            Add(ActId.CastQ, 1, Clip.Of(0f, stance, 0.08f, slide, 0.33f, slide, 0.47f, slideUp, 0.8f, slideUp, 1f, stance));
            var dCrouch = S().Torso(25, 0, 0, 10, 0, 0).Arm(L, 35, 0, 25, -30).Legs(-55, 0, 10, 90, -30).Hip(-0.35f);
            var dAir = S().Arm(R, -175, 0, 15, -30).Arm(L, -120, 0, 50, -10).Torso(-12, 0, 0, -8, 0, 0).Legs(-45, 0, 8, 80).Head(-12, 0, 0).Hip(0.05f);
            Add(ActId.CastE, 0, Clip.Of(0f, stance, 0.08f, dCrouch, 0.2f, dAir, 1f, dAir));
            Add(ActId.CastE, 1, Clip.Of(0f, dAir, 0.12f, x3, 0.6f, x3, 1f, stance));
            var storm = S().Arm(R, -175, 0, 12, -5).Arm(L, -40, 0, -15, -115).Torso(-14, 0, 0, -10, 0, 0).Head(-28, 0, 0);
            Add(ActId.CastR, 0, Clip.Of(0f, stance, 0.25f, storm, 0.8f, storm, 1f, stance));
            var horns = S().Arm(L, -165, 0, 15, -20).Torso(-8, 0, 0, -6, 10, 0).Head(-18, 0, 0).Legs(0, 0, 10, 6);
            Add(ActId.Victory, 0, Clip.Of(0f, stance, 0.1f, horns, 1f, horns));
        }

        // the slugger: the bat sits up by the shoulder; swings are flat and wide, the home run wraps all the way round
        void BuildSiren()
        {
            // diagonal swing: cocked high over the right shoulder -> down across the front
            var w1 = S().Arm(R, -130, -20, 40, -10).Arm(L, -50, -20, 10, -80).Torso(-4, 0, 0, 0, 40, 0).Head(0, -15, 0);
            var x1 = S().Arm(R, -50, 20, -10, 0).Hand(R, 60, 0, 0).Arm(L, -60, 20, -10, -40).Torso(12, 0, 0, 12, -35, 0).Head(-6, 18, 0).Hip(-0.1f, 0.08f)
                        .Leg(L, -25, 0, 0, 20).Leg(R, 20, 0, 0, 10);
            Add(ActId.Light1, 0, Clip.Of(0f, stance, 0.2f, w1, 0.43f, x1, 0.7f, x1, 1f, stance));
            // home run: bigger wind-up, swing through, follow round
            var w2 = S().Arm(R, -118, -30, 50, -8).Arm(L, -70, -30, 10, -90).Torso(-10, 0, 0, -6, 60, 0).Head(0, -25, 0)
                        .Leg(R, 15, 0, 0, 15).Leg(L, -20, 0, 0, 10).Hip(-0.04f);
            var x2 = S().Arm(R, -45, 30, -20, 0).Hand(R, 75, 0, 0).Arm(L, -70, 30, -10, -30).Torso(16, 0, 0, 14, -55, 0).Head(-10, 28, 0).Hip(-0.12f, 0.1f)
                        .Leg(L, -30, 0, 0, 25).Leg(R, 25, 0, 0, 10);
            var f2 = S().Arm(R, -110, 60, -60, -20).Arm(L, -90, 40, -20, -60).Torso(8, 0, 0, 8, -80, 0).Head(-6, 35, 0).Hip(-0.06f, 0.06f)
                        .Leg(L, -25, 0, 0, 20).Leg(R, 25, 0, 0, 10);
            // 2nd hit: a backhand from the left that sends them flying
            var wB = S().Arm(R, -125, 40, -40, -70).Arm(L, -85, 30, -10, -80).Torso(-8, 0, 0, -4, -55, 0).Head(0, 26, 0)
                        .Leg(L, 15, 0, 0, 15).Leg(R, -20, 0, 0, 10).Hip(-0.04f);
            var xB = S().Arm(R, -55, -30, 50, -5).Hand(R, 70, 0, 0).Arm(L, -55, -20, 25, -55).Torso(16, 0, 0, 14, 58, 0).Head(-10, -28, 0).Hip(-0.12f, 0.1f)
                        .Leg(R, -30, 0, 0, 25).Leg(L, 25, 0, 0, 10);
            var fB = S().Arm(R, -105, -60, 65, -20).Arm(L, -80, -40, 25, -60).Torso(8, 0, 0, 8, 80, 0).Head(-6, -35, 0).Hip(-0.06f, 0.06f)
                        .Leg(R, -25, 0, 0, 20).Leg(L, 25, 0, 0, 10);
            Add(ActId.Light2, 0, Clip.Of(0f, stance, 0.26f, wB, 0.38f, xB, 0.55f, fB, 0.8f, fB, 1f, stance));
            // Home Run (after Shift): the big right-side swing with a full spin (procedural)
            Add(ActId.CastQ, 0, Clip.Of(0f, stance, 0.16f, w2, 0.4f, x2, 0.6f, f2, 0.85f, f2, 1f, stance));
            // dash attack / counter: low-to-high uppercut that launches
            var w3 = S().Arm(R, 20, 0, 30, -40).Hand(R, -30, 0, 0).Torso(20, 0, 0, 10, 30, 0).Head(-10, 0, 0).Hip(-0.2f).Legs(-30, 0, 8, 50, -10);
            var x3 = S().Arm(R, -170, 0, 20, -10).Hand(R, 20, 0, 0).Arm(L, -40, 0, 30, -60).Torso(-15, 0, 0, -10, -20, 0).Head(-20, 0, 0).Hip(0.05f)
                        .Leg(R, -30, 0, 0, 20).Leg(L, 20, 0, 0, 10);
            Add(ActId.Light3, 0, Clip.Of(0f, stance, 0.25f, w3, 0.4f, x3, 0.7f, x3, 1f, stance));
            Add(ActId.Light3, 2, Clip.Of(0f, stance, 0.25f, w3, 0.4f, x3, 0.7f, x3, 1f, stance));
            // Trinity Ball: a quick fungo swing at the aim
            Add(ActId.ShootHeavy, 0, Clip.Of(0f, stance, 0.2f, w1, 0.38f, x1, 0.65f, x1, 1f, stance));
            for (int v = 0; v < 3; v++) Add(ActId.Shoot, v, Clip.Of(0f, stance, 0.2f, w1, 0.38f, x1, 0.65f, x1, 1f, stance));
            // Grand Slam: charge cocked, then the home run
            Add(ActId.HeavyCharge, 0, Clip.Of(0f, stance, 0.25f, w2, 1f, w2));
            Add(ActId.CastR, 0, Clip.Of(0f, w2, 0.3f, x2, 0.55f, f2, 0.85f, f2, 1f, stance));
            // called shot: bat pointed at the sky
            var called = S().Arm(R, -120, 0, 15, 0).Hand(R, 40, 0, 0).Arm(L, -30, 0, 30, -40).Torso(-8, 0, 0, -6, 0, 0).Head(-20, 0, 0).Legs(-6, 0, 8, 12);
            Add(ActId.Victory, 0, Clip.Of(0f, stance, 0.1f, called, 1f, called));
        }
    }

    /// <summary>Drives the rig every frame from replicated state (locomotion + action clips + procedural loops).</summary>
    public class HeroAnimator
    {
        readonly Transform[] bones = new Transform[Pose.N];
        readonly Quaternion[] rest = new Quaternion[Pose.N];
        readonly Quaternion[] conj = new Quaternion[Pose.N];
        readonly Quaternion[] conjInv = new Quaternion[Pose.N];
        Vector3 hipRest;
        readonly HeroPoses P;
        readonly Pose cur = new Pose(), target = new Pose(), tmp = new Pose(), loco = new Pose();
        public float phase;
        float lastStepSign;
        float extraYaw, extraPitch;
        bool first = true;
        public bool valid;

        public struct State
        {
            public ActId act;
            public int variant;
            public float t;        // normalized 0..1
            public float elapsed;  // seconds since action start
            public float speed;    // planar m/s
            public Vector3 localVel;
            public bool grounded, blocking, stunned, carrying, charging, dead, grabbed, frozen;
            public float heroSpeed;
            public float time;
        }

        public HeroAnimator(Transform root, HeroId hero)
        {
            P = HeroPoses.For(hero);
            var all = root.GetComponentsInChildren<Transform>(true);
            Quaternion rootInv = Quaternion.Inverse(root.rotation);
            valid = true;
            for (int i = 0; i < Pose.N; i++)
            {
                foreach (var t in all) if (t.name == Pose.Names[i]) { bones[i] = t; break; }
                if (bones[i] == null) { valid = false; continue; }
                rest[i] = bones[i].localRotation;
                Quaternion charRest = rootInv * bones[i].rotation;
                conj[i] = charRest;
                conjInv[i] = Quaternion.Inverse(charRest);
            }
            if (bones[0] != null) hipRest = bones[0].localPosition;
        }

        public Transform Bone(int i) => bones[i];

        public bool Step(ref State s, float dt, Transform root)
        {
            if (!valid) return false;
            float time = s.time;
            // ---------------------------------------------------- locomotion layer
            target.CopyFrom(P.stance);
            // breathing
            float br = Mathf.Sin(time * 2.2f);
            target.r[Pose.CHEST].x += br * 2f;
            target.r[Pose.UAR].z += br * 1.5f;
            target.r[Pose.UAL].z -= br * 1.5f;
            target.hip.y += br * 0.006f;

            float runW = Mathf.Clamp01(s.speed / Mathf.Max(2f, s.heroSpeed * 0.75f));
            float fwd = s.localVel.z, side = s.localVel.x;
            float dir = fwd < -0.3f ? -1f : 1f;
            phase += dt * s.speed * 1.55f * P.cadence * dir;
            if (runW > 0.01f && s.grounded)
            {
                BuildRun(loco, runW, side);
                Pose.Lerp(target, target, loco, runW);
                // footstep events
                float sgn = Mathf.Sign(Mathf.Sin(phase));
                if (sgn != lastStepSign && runW > 0.5f) { lastStepSign = sgn; footstep = true; }
            }
            if (!s.grounded && !s.dead && !s.grabbed) Pose.Lerp(target, target, P.air, 0.85f);
            if (s.blocking) Pose.LerpRange(target, P.block, 1f, 0, Pose.HL, true);
            if (s.carrying && s.act == ActId.None) Pose.LerpRange(target, P.carry, 1f, Pose.SPINE, Pose.HL, false);

            // ---------------------------------------------------- action layer
            float rate = 18f;
            extraYaw = 0;
            extraPitch = 0;
            if (s.act != ActId.None)
            {
                bool legsLoco = false;
                switch (s.act)
                {
                    case ActId.Stun:
                        tmp.CopyFrom(P.stunned);
                        tmp.r[Pose.SPINE].z += Mathf.Sin(s.elapsed * 5f) * 8f;
                        tmp.r[Pose.HEAD] += new Vector3(Mathf.Sin(s.elapsed * 6f) * 10f, Mathf.Cos(s.elapsed * 6f) * 14f, 0);
                        Pose.Lerp(target, target, tmp, 1f);
                        break;
                    case ActId.Grabbed:
                        tmp.CopyFrom(P.stance);
                        float w = s.elapsed * 14f;
                        tmp.Arms(-120 + Mathf.Sin(w) * 30f, 0, 40, -60).Legs(-20 + Mathf.Sin(w * 1.3f) * 25f, 0, 8, 35).Torso(-10, 0, 0, -6, 0, 0).Head(-20, 0, 0);
                        Pose.Lerp(target, target, tmp, 1f);
                        break;
                    case ActId.Victory:
                    {
                        var c = P.Get(ActId.Victory, 0);
                        c.Eval(tmp, Mathf.Min(1f, s.elapsed / 0.8f));
                        float b = Mathf.Abs(Mathf.Sin(s.elapsed * 4f));
                        tmp.hip.y += b * 0.04f;
                        tmp.r[Pose.CHEST].x += Mathf.Sin(s.elapsed * 4f) * 3f;
                        Pose.Lerp(target, target, tmp, 1f);
                        break;
                    }
                    default:
                    {
                        var clip = P.Get(s.act, s.variant);
                        if (clip != null)
                        {
                            clip.Eval(tmp, s.t);
                            // procedural extras
                            if (s.act == ActId.HeavyCharge || (s.act == ActId.CastR && s.t < 0.55f && s.variant == 0))
                            {
                                float tr = Mathf.Sin(time * 60f) * 1.2f;
                                tmp.r[Pose.CHEST].z += tr;
                                tmp.r[Pose.UAR].x += tr;
                            }
                            // roll: a forward somersault, lifted so the head clears the floor
                            if (s.act == ActId.Dash)
                            {
                                float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.08f, 0.74f, s.t));
                                extraPitch = k * 360f;
                                tmp.hip.y += Mathf.Sin(k * Mathf.PI) * 0.32f;
                            }
                            // air attack: a full spin; the guitarist's second hit is a spinning backhand
                            if (s.act == ActId.Light2 && s.variant == 1)
                                extraYaw = Mathf.SmoothStep(0f, 360f, Mathf.InverseLerp(0.12f, 0.62f, s.t));
                            if (s.act == ActId.Light2 && s.variant == 2)
                                extraYaw = Mathf.SmoothStep(0f, 360f, Mathf.InverseLerp(0.06f, 0.42f, s.t));
                            if (s.act == ActId.CastQ && P == HeroPoses.For(HeroId.Siren))
                                extraYaw = Mathf.SmoothStep(0f, 360f, Mathf.InverseLerp(0.12f, 0.5f, s.t));
                            if (s.act == ActId.CastQ && P == HeroPoses.For(HeroId.Tokmak))
                            {
                                // charging run legs
                                BuildRun(loco, 1f, 0, 2.2f);
                                Pose.LerpRange(tmp, loco, 1f, Pose.ULR, Pose.FL, false);
                            }
                            legsLoco = s.act == ActId.Shoot || s.act == ActId.ShootHeavy || s.act == ActId.Throw || s.act == ActId.HeavyCharge;
                            if (legsLoco && runW > 0.05f && s.grounded)
                            {
                                tmp.r[Pose.HIPS] = target.r[Pose.HIPS];
                                Pose.LerpRange(tmp, target, runW, Pose.ULR, Pose.FL, true);
                            }
                            // attacks read bigger: push the pose further from the stance, and snap to it faster
                            bool attack = s.act == ActId.Light1 || s.act == ActId.Light2 || s.act == ActId.Light3 || s.act == ActId.CastQ ||
                                          s.act == ActId.CastE || s.act == ActId.CastR || s.act == ActId.ShootHeavy || s.act == ActId.HeavyRelease;
                            if (attack)
                            {
                                Vector3 hip = tmp.hip;
                                Pose.Lerp(tmp, P.stance, tmp, 1.22f);
                                tmp.hip = new Vector3(hip.x, hip.y, hip.z * 1.5f);
                            }
                            Pose.Lerp(target, target, tmp, 1f);
                            rate = attack ? 40f : 30f;
                        }
                        break;
                    }
                }
            }
            if (s.carrying && (s.act == ActId.None || s.act == ActId.Hit))
                Pose.LerpRange(target, P.carry, 1f, Pose.UAR, Pose.HL, false);

            // ---------------------------------------------------- smoothing + apply
            if (first) { cur.CopyFrom(target); first = false; }
            else
            {
                float k = 1f - Mathf.Exp(-rate * dt);
                Pose.Lerp(cur, cur, target, k);
            }
            for (int i = 0; i < Pose.N; i++)
            {
                var b = bones[i];
                if (b == null) continue;
                Vector3 e = cur.r[i];
                if (i == Pose.HIPS) { e.y += extraYaw; e.x += extraPitch; }
                Quaternion off = Quaternion.Euler(e);
                b.localRotation = rest[i] * (conjInv[i] * off * conj[i]);
            }
            if (bones[0] != null) bones[0].localPosition = hipRest + LocalHip(root, cur.hip);
            return true;
        }

        public bool footstep;

        Vector3 LocalHip(Transform root, Vector3 hip)
        {
            // hip offset is in character space (meters); convert into hips' parent space
            var parent = bones[0].parent;
            if (parent == null) return hip;
            Vector3 world = root.TransformVector(hip);
            return parent.InverseTransformVector(world);
        }

        void BuildRun(Pose dst, float w, float side, float speedMul = 1f)
        {
            dst.CopyFrom(P.stance);
            float p = phase * speedMul;
            float s = Mathf.Sin(p), c = Mathf.Cos(p);
            float ls = P.legSwing, asw = P.armSwing;
            // legs (right leg forward when s > 0)
            dst.r[Pose.ULR] = new Vector3(-s * ls - 8f, 0, 3f);
            dst.r[Pose.LLR] = new Vector3(12f + Mathf.Max(0, c) * 65f, 0, 0);
            dst.r[Pose.FR] = new Vector3(Mathf.Max(0, -s) * -10f + 8f, 0, 0);
            dst.r[Pose.ULL] = new Vector3(s * ls - 8f, 0, -3f);
            dst.r[Pose.LLL] = new Vector3(12f + Mathf.Max(0, -c) * 65f, 0, 0);
            dst.r[Pose.FL] = new Vector3(Mathf.Max(0, s) * -10f + 8f, 0, 0);
            // arms counter-swing on top of stance
            if (!P.ranged)
            {
                dst.r[Pose.UAR].x += s * asw;
                dst.r[Pose.UAL].x -= s * asw;
            }
            else
            {
                dst.r[Pose.UAL].x -= s * asw;
            }
            dst.r[Pose.SPINE].x += P.lean;
            dst.r[Pose.SPINE].y += s * 6f;
            dst.r[Pose.CHEST].y -= s * 9f;
            dst.r[Pose.SPINE].z += -side * 8f;
            dst.hip.y = P.stance.hip.y - 0.04f + Mathf.Abs(c) * 0.06f;
            if (P.limp > 0f)
            {
                // the bad leg trails behind, straight, and the whole body tips over it
                float l = P.limp;
                dst.r[Pose.ULR].x = Mathf.Lerp(dst.r[Pose.ULR].x, 14f - s * ls * 0.45f, l);
                dst.r[Pose.LLR].x = Mathf.Lerp(dst.r[Pose.LLR].x, 8f, l);
                dst.r[Pose.SPINE].z += s * 9f * l;
                dst.r[Pose.HEAD].z -= s * 12f * l;
                dst.hip.y -= Mathf.Max(0f, s) * 0.05f * l;
            }
        }
    }
}
