using System.Collections.Generic;
using UnityEngine;

namespace Ruckus
{
    /// <summary>Server-side hero ability logic. One instance per Brawler.
    /// Kits follow the Brawl Busters / ZombiRock classes with a souls-like rhythm. LMB strings come in pairs: one click
    /// swings the opener and its follow-up together; the opener locks the target, so the follow-up is guaranteed. Between
    /// pairs the target has a window to roll out. Holding LMB keeps attacking. Swinging at the air plays out exactly like hitting.
    /// The original's ramp: the opener is the quickest, weakest hit with the shortest stun; every hit after it is slower,
    /// harder and stuns longer; the last one throws. Roughly 4 : 9 : 12 : 18 percent of a light fighter's health, a special 28-32.
    /// Swings are swept: the weapon travels along its arc and hits whoever it reaches, one after another (WeaponSweep).
    ///   Slugger (Siren):    right swing -> left swing that sends them flying.
    ///   Guitarist (Voltaj): right -> left, then (if they stayed) right -> a spinning swing that flings them.
    ///   Drummer (Tokmak):   right -> left, then a slow overhead with a short stun that guarantees nothing.
    /// RMB is the class's secondary (usable in the air), R charges the special. Sprint + LMB, or LMB out of a roll,
    /// is the hero's own signature attack, outside the string.</summary>
    public abstract class HeroKit
    {
        protected Brawler b;
        protected static float Now => MatchManager.Now;

        public virtual int ComboLength => 3;
        public virtual float AttackSpeed => 1f;
        public virtual float MoveMul => 1f;
        public virtual float SkillCdMul => 1f;
        public virtual bool HealingAura => false;
        public virtual bool UltActive => false;
        /// <summary>Hits don't move or stagger this one (the boss).</summary>
        public virtual bool Unstaggerable => false;
        public virtual float BotRange => 1.9f;
        /// <summary>Pause after the last hit of a string before a new one can start.</summary>
        public virtual float ComboPause => 0.05f;

        public static HeroKit Create(HeroId id, Brawler b)
        {
            HeroKit k;
            switch (id)
            {
                case HeroId.Tokmak: k = new KitTokmak(); break;
                case HeroId.Voltaj: k = new KitVoltaj(); break;
                case HeroId.Siren: k = new KitSiren(); break;
                default: k = new KitMob(); break;
            }
            k.b = b;
            return k;
        }

        public virtual void Tick(float dt) { }
        public abstract Act Light(int i);
        public abstract Act Skill();
        public abstract Act Ult();
        /// <summary>The hero's own attack out of a roll (riposte = after a perfect dodge).</summary>
        protected abstract Act Signature(bool fromRoll, bool riposte);
        /// <summary>LMB while sprinting: a short dash and a strike that pops them up (a combo starter).</summary>
        protected abstract Act SprintStrike();
        public virtual float ModifyOutgoing(Brawler target, DamageInfo d, float amount, ref bool crit) => amount;
        public virtual float ModifyIncoming(Brawler src, DamageInfo d, float amount) => amount;
        public virtual void OnHitLanded(Brawler target, DamageInfo d, float amount) { }
        public virtual void OnRespawn() { }

        // bot hints
        public virtual bool BotSkill(Brawler t, float dist) => dist < 4f;
        public virtual bool BotUlt(Brawler t, float dist) => dist < 5f;

        // ---------------------------------------------------------------- shared moves
        /// <summary>LMB in the air: a quick swing all around (behind you too) with a little lunge. Little damage but a
        /// long stun that holds them for your landing; hits a thrown target again (a juggle). Once per jump.</summary>
        public virtual Act AirAttack()
        {
            var a = new Act(ActId.Light2, 0.42f, 1) { moveMul = 0.7f, cancelable = false };
            Vector3 dir = b.Forward;
            a.onUpdate = (t, dt) => { if (t < 0.14f) b.actionVel = dir * 4.5f; };
            a.At(0.05f, () => b.Fx(FxId.Spin, b.Chest, dir, 2.6f));
            a.At(0.14f, () => b.AreaHit(b.transform.position + Vector3.up * 0.4f, 2.7f,
                DamageInfo.Make(25, HitKind.Light, 3, 0.8f, false, 2.5f, FxId.HitSpark).Lock().Stop(0.08f)));
            return a;
        }

        /// <summary>LMB while sprinting.</summary>
        public Act DashAttack() => SprintStrike();

        /// <summary>A short burst forward (stops at the first enemy) and a rising hit that pops them into the air.
        /// Jump, RMB or the string can follow once the hit is out.</summary>
        protected Act DashStrike(ActId anim, byte variant, float dur, float dashTime, float hitAt, float range, float angle,
                                 float dmg, float launch, float knock, FxId hitFx = FxId.HitBig)
        {
            Vector3 dir = b.Forward;
            var a = new Act(anim, dur, variant) { moveMul = 0f, faceAim = false, dir = dir, cancelable = false, hitAt = hitAt };
            var d = DamageInfo.Make(dmg, HitKind.Heavy, knock, 0f, true, launch, hitFx).Stop(0.12f);
            d.dirOverride = dir;
            // the upswing starts at the floor and follows them up: a wide lane straight ahead
            var blade = new WeaponSweep(ArcUp, range, angle, hitAt, 1.7f);
            a.At(0f, () => b.Fx(FxId.Dash, b.Chest, dir));
            a.onUpdate = (t, dt) =>
            {
                if (t < dashTime && !EnemyWithin(1.2f)) b.actionVel = dir * Mathf.Lerp(17f, 9f, t / dashTime);
                b.Sweep(blade, t, d);
                if (t > hitAt + 0.02f) a.cancelable = true;
                if (t > hitAt + 0.08f) a.lightCancel = true;
            };
            a.At(hitAt * 0.7f, () => b.Fx(FxId.SwingHeavy, b.Chest, dir, SwingFx(ArcUp, range)));
            return a;
        }

        /// <summary>LMB as a roll ends; after a perfect dodge it is a riposte (faster, harder, shown as COUNTER).</summary>
        public Act CounterAttack(bool riposte = false) => Signature(true, riposte);

        protected static DamageInfo SigDmg(float dmg, float knock, float launch, bool riposte, Vector3 dir)
        {
            var d = DamageInfo.Make(riposte ? dmg * 1.4f : dmg, HitKind.Heavy, knock, 0f, true, launch, FxId.HitBig).Stop(0.14f);
            d.counter = riposte;
            if (dir.sqrMagnitude > 0.01f) d.dirOverride = dir;
            return d;
        }

        // ---------------------------------------------------------------- helpers
        /// <summary>One hit of the LMB string. Movement is locked like in the original: each swing steps forward a little
        /// on its own, a bigger step while W is held; A/S/D cuts the recovery once the hit is out (not inside a pair).
        /// autoNext: the next hit follows on its own (the opener of a pair).</summary>
        /// <summary>Swing arc drawn for a hit (FxManager): which way the weapon travels.</summary>
        public const int ArcFromRight = 1, ArcFromLeft = 2, ArcOverhead = 3, ArcChop = 4, ArcUp = 5;

        /// <summary>Packed for the effect: hero, arc and the weapon's reach, so the paint is exactly as long as the hit.</summary>
        protected float SwingFx(int arc, float reach) => (float)b.Hero + 8 * arc + 64 * Mathf.Round(reach * 10f);

        protected Act MeleeAct(ActId anim, byte variant, float dur, float hitAt, float range, float angle, DamageInfo dmg,
                               float step = 1.5f, FxId swing = FxId.Swing, float comboWindow = 0.82f, bool autoNext = false, int arc = 0)
        {
            var a = new Act(anim, dur, variant) { moveMul = 0f, comboWindow = comboWindow, hitAt = hitAt, turnRate = 720f, autoNext = autoNext };
            var blade = new WeaponSweep(arc, range, angle, hitAt);
            a.onUpdate = (t, dt) =>
            {
                if (t < hitAt && !EnemyWithin(range * 0.55f)) b.actionVel = b.Forward * step * (ForwardHeld() ? 2.2f : 1f);
                b.Sweep(blade, t, dmg);
            };
            a.At(hitAt * 0.7f, () => b.Fx(swing, b.Chest, b.Forward, SwingFx(arc, range)));
            return a;
        }

        protected bool ForwardHeld()
        {
            Vector3 m = new Vector3(b.input.move.x, 0, b.input.move.y);
            return m.sqrMagnitude > 0.25f && Vector3.Dot(m.normalized, b.Forward) > 0.7f;
        }

        protected bool EnemyWithin(float r)
        {
            Vector3 p = b.transform.position;
            foreach (var e in Brawler.All)
            {
                if (!Combat.IsEnemy(b, e) || !e.Targetable) continue;
                Vector3 d = e.transform.position - p; d.y = 0;
                if (d.magnitude - e.Radius < r && Vector3.Dot(d.normalized, b.Forward) > 0.3f) return true;
            }
            return false;
        }

        protected Vector3 Muzzle(float side = 0.3f)
        {
            return b.Chest + b.Forward * 0.55f + b.transform.right * side + Vector3.up * 0.1f;
        }

        protected void Ring(Vector3 p, float radius, DamageInfo d, System.Action<Brawler> after = null)
        {
            foreach (var t in new List<Brawler>(Combat.Radius(b, p, radius)))
            {
                if (b.hitThisAct.Contains(t)) continue;
                b.hitThisAct.Add(t);
                var dd = d;
                dd.dirOverride = Combat.FlatDir(p, t.transform.position, b.Forward);
                if (t.ReceiveHit(b, dd, t.Chest) && !t.IsDead) after?.Invoke(t);
            }
        }

        /// <summary>The enemy closest to the aim line (within cone degrees and range), for guided shots.</summary>
        protected Brawler AimTarget(Vector3 from, Vector3 aim, float range, float cone)
        {
            Brawler best = null;
            float bestScore = 1e9f;
            foreach (var e in Brawler.All)
            {
                if (!Combat.IsEnemy(b, e) || !e.Targetable || e.Has(BFlags.Invisible)) continue;
                Vector3 d = e.Chest - from;
                float dist = d.magnitude;
                if (dist > range) continue;
                float ang = Vector3.Angle(aim, d);
                if (ang > cone) continue;
                float score = ang * 0.6f + dist;
                if (score < bestScore) { bestScore = score; best = e; }
            }
            return best;
        }
    }

    // =================================================================== TOKMAK (drummer; plays like the Blitzer / Forvet)
    // Highest HP and attack, slow swings, double jump, hop-and-slam quake, lunge-and-slam special.
    public class KitTokmak : HeroKit
    {
        public override float BotRange => 2.4f;

        public override Act Light(int i)
        {
            switch (i)
            {
                // right stick locks them, the left one follows on its own
                case 0: return MeleeAct(ActId.Light1, 0, 0.82f, 0.36f, 3.6f, 80, DamageInfo.Make(72, HitKind.Light, 2f, 0.8f).Lock().Stop(0.09f), 1.7f, FxId.Swing, 0.62f, true, ArcFromRight);
                case 1: return MeleeAct(ActId.Light2, 0, 0.98f, 0.38f, 3.6f, 80, DamageInfo.Make(112, HitKind.Light, 3f, 0.44f, false, 0, FxId.HitBig).Stop(0.12f), 1.7f, FxId.Swing, 0.62f, false, ArcFromLeft);
                default:
                    // if they stayed: a slow overhead, a short stun that guarantees nothing
                    // (straight ahead only, but it reaches high, and where the sticks land the floor shakes)
                    var smash = DamageInfo.Make(170, HitKind.Light, 4f, 0.4f, false, 3f, FxId.HitBig).Stop(0.16f);
                    var a = MeleeAct(ActId.Light3, 0, 1.15f, 0.53f, 3.8f, 90, smash, 2.0f, FxId.SwingHeavy, 0.7f, false, ArcOverhead);
                    a.At(0.55f, () =>
                    {
                        Vector3 p = b.transform.position + b.Forward * 2.3f;
                        b.Fx(FxId.Slam, p, Vector3.up, 1.9f);
                        b.AreaHit(p, 1.9f, smash);
                    });
                    return a;
            }
        }

        // Ground Beat (the Forvet's Earthquake): a short hop forward and both sticks into the floor; the quake runs on ahead.
        // In the air he drops first. Reaches floored enemies.
        public override Act Skill()
        {
            if (!b.Grounded)
            {
                var air = new Act(ActId.JumpAttack, 1.0f) { moveMul = 0.2f, cancelable = false };
                bool landed = false;
                air.onUpdate = (t, dt) =>
                {
                    if (landed) return;
                    b.SetVerticalVelocity(Mathf.Min(b.VerticalVelocity, -20f));
                    if ((b.Grounded && t > 0.05f) || t > 0.9f)
                    {
                        landed = true;
                        Slam(b.transform.position, b.Forward);
                        b.SetAnim(ActId.JumpAttack, 0.4f, 1);
                        b.actT = Mathf.Max(b.actT, 0.62f);
                    }
                };
                return air;
            }
            Vector3 dir = b.AimFlatDir();
            var a = new Act(ActId.CastE, 0.85f) { moveMul = 0f, faceAim = false, dir = dir, cancelable = false };
            a.At(0f, () => { b.SetVerticalVelocity(4.5f); b.Fx(FxId.Jump, b.transform.position, Vector3.up); });
            a.onUpdate = (t, dt) => { if (t < 0.34f && !EnemyWithin(1.0f)) b.actionVel = dir * 6.5f; };
            a.At(0.38f, () => Slam(b.transform.position + dir * 1.4f, dir));
            return a;
        }

        void Slam(Vector3 p, Vector3 dir)
        {
            b.Fx(FxId.Shockwave, p, Vector3.up, 3.8f);
            b.Fx(FxId.Slam, p, Vector3.up, 2.4f);
            Ring(p, 3.8f, DamageInfo.Make(70, HitKind.Ability, 3, 0.6f, false, 1.5f, FxId.HitBig).OnDowned(1.8f).Stop(0.1f));
            // the quake runs on along the floor ahead
            for (int k = 1; k <= 3; k++) b.Fx(FxId.Slam, p + dir * (1.6f * k + 0.6f), Vector3.up, 1.3f);
            b.Melee(6.5f, 22, DamageInfo.Make(55, HitKind.Ability, 3, 0.5f, false, 1f, FxId.HitBig).OnDowned(1.8f), p - dir * 1.4f);
        }

        // Final Beat (the Forvet's Touchdown): short lunge forward, then a big slam that throws everyone in it
        public override Act Ult()
        {
            Vector3 dir = b.AimFlatDir();
            var a = new Act(ActId.CastR, 1.05f) { moveMul = 0f, faceAim = false, dir = dir, unstoppable = true, cancelable = false };
            a.At(0f, () => { b.SetVerticalVelocity(5f); b.Fx(FxId.Dash, b.Chest, dir); });
            a.onUpdate = (t, dt) => { if (t < 0.3f && !EnemyWithin(1.0f)) b.actionVel = dir * 15f; };
            a.At(0.34f, () =>
            {
                Vector3 p = b.transform.position + dir * 1.2f;
                b.SetAnim(ActId.CastR, 0.6f, 1);
                b.AreaHit(p, 3.8f, DamageInfo.Make(235, HitKind.Ult, 10, 0, true, 8f, FxId.HitBig).Stop(0.18f));
                b.Fx(FxId.Shockwave, p, Vector3.up, 4.5f);
                b.Fx(FxId.Slam, p, Vector3.up, 3.5f);
            });
            return a;
        }

        // running: a short shoulder rush that heaves them up
        protected override Act SprintStrike() => DashStrike(ActId.CastQ, 1, 0.6f, 0.2f, 0.26f, 3.1f, 100, 80, 8f, 3f);

        // Shoulder Charge: he plows forward with his shoulder, throwing everyone in his path
        protected override Act Signature(bool fromRoll, bool riposte)
        {
            float k = riposte ? 0.8f : 1f;
            Vector3 dir = fromRoll ? b.AimFlatDir() : b.Forward;
            var a = new Act(ActId.CastQ, 0.85f * k) { moveMul = 0f, faceAim = false, dir = dir, cancelable = false, superArmor = riposte, plow = true };
            var dmg = SigDmg(120, 12f, 6f, riposte, dir);
            if (riposte) a.At(0f, () => b.Fx(FxId.Blink, b.Chest, dir));
            a.At(0f, () => b.Fx(FxId.Dash, b.Chest, dir));
            a.onUpdate = (t, dt) =>
            {
                if (t > 0.45f * k) return;
                b.actionVel = dir * (fromRoll ? 12f : 14f);
                if (b.Melee(2.1f, 85, dmg) > 0) b.Fx(FxId.Slam, b.Chest + dir * 0.8f, dir, 1.2f);
            };
            return a;
        }

        public override bool BotSkill(Brawler t, float d) => d < 5.5f;
        public override bool BotUlt(Brawler t, float d) => d < 5.5f;
    }

    // =================================================================== VOLTAJ (guitarist; plays like the Rocker)
    // Fast, widest reach: a 4-hit string in two pairs that hits everyone in a wide arc, a short wide stun beam,
    // a charged radial blast.
    public class KitVoltaj : HeroKit
    {
        public override int ComboLength => 4;
        public override float BotRange => 2.8f;
        public override float ComboPause => 0f;

        public override Act Light(int i)
        {
            switch (i)
            {
                // pair 1: right (locks) -> left backhand
                case 0: return MeleeAct(ActId.Light1, 0, 0.72f, 0.28f, 3.9f, 95, DamageInfo.Make(32, HitKind.Light, 1.5f, 0.75f).Lock().Stop(0.06f), 1.6f, FxId.Swing, 0.6f, true, ArcFromRight);
                case 1: return MeleeAct(ActId.Light2, 0, 0.88f, 0.3f, 3.9f, 95, DamageInfo.Make(66, HitKind.Light, 2.5f, 0.48f).Stop(0.09f), 1.6f, FxId.Swing, 0.64f, false, ArcFromLeft);
                // pair 2 (if they stayed): right (locks) -> a spinning swing that flings them
                // the third one lifts them a little off the floor, right into the fourth
                case 2: return MeleeAct(ActId.Light3, 0, 0.92f, 0.38f, 3.9f, 95, DamageInfo.Make(90, HitKind.Light, 1.5f, 1.05f, false, 2.8f, FxId.HitBig).Lock().Stop(0.11f), 1.8f, FxId.SwingHeavy, 0.72f, true, ArcChop);
                default:
                    var a = MeleeAct(ActId.Light2, 2, 1.12f, 0.42f, 4.0f, 150, DamageInfo.Make(138, HitKind.Light, 11f, 0f, true, 5f, FxId.HitBig).Stop(0.16f), 1.8f, FxId.SwingHeavy, 0.64f, false, ArcFromLeft);
                    a.At(0.43f, () => b.Fx(FxId.ZapHit, b.Chest + b.Forward * 1.8f, b.Forward, 0));
                    return a;
            }
        }

        // Lightning Lick (the Rocker's Electric Emission): a short, wide burst of lightning that stuns everyone it hits
        public override Act Skill()
        {
            var a = new Act(ActId.ShootHeavy, 0.55f) { moveMul = 0.2f };
            a.At(0.14f, () =>
            {
                const float range = 6.5f;
                Vector3 from = Muzzle(0.3f);
                Vector3 f = b.Forward;
                b.Melee(range, 28, DamageInfo.Make(45, HitKind.Ability, 3, 0.9f, false, 0, FxId.ZapHit).Stop(0.08f));
                foreach (var t in b.hitThisAct)
                    if (t != null) b.Fx(FxId.Lightning, from, t.Chest - from, (t.Chest - from).magnitude);
                for (int k = -2; k <= 2; k++)
                {
                    Vector3 dir = Quaternion.Euler(0, k * 12f, 0) * f;
                    Vector3 to = from + dir * range * (0.75f + 0.25f * Random.value) + Vector3.down * 0.4f;
                    b.Fx(FxId.Lightning, from, to - from, (to - from).magnitude);
                }
                b.Fx(FxId.MuzzleZap, from, f, 2);
            });
            return a;
        }

        // Sonic Boom (the Rocker's Sonic Explosion): slow charge, then a blast that throws everyone around away
        public override Act Ult()
        {
            var a = new Act(ActId.CastR, 0.7f) { moveMul = 0f, superArmor = true, cancelable = false };
            a.At(0.2f, () =>
            {
                Vector3 p = b.transform.position;
                b.Fx(FxId.Explosion, p, Vector3.up, 5.2f);
                b.Fx(FxId.Shockwave, p, Vector3.up, 5.2f);
                for (int k = 0; k < 6; k++)
                {
                    float ang = k * Mathf.PI / 3f;
                    b.Fx(FxId.StormStrike, p + new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * 3.4f, Vector3.up, 0);
                }
                Ring(p, 5.2f, DamageInfo.Make(205, HitKind.Ult, 12, 0f, true, 6f, FxId.ZapHit).Stop(0.14f));
            });
            return a;
        }

        // running: a short knee slide into a guitar upswing
        protected override Act SprintStrike() => DashStrike(ActId.CastQ, 1, 0.6f, 0.22f, 0.28f, 3.2f, 110, 72, 8.5f, 2.5f);

        // Knee Slide: slides in on his knees and swings the guitar up, launching them into the air
        protected override Act Signature(bool fromRoll, bool riposte)
        {
            float k = riposte ? 0.8f : 1f;
            Vector3 dir = fromRoll ? b.AimFlatDir() : b.Forward;
            var a = new Act(ActId.CastQ, 0.85f * k) { moveMul = 0f, faceAim = false, dir = dir, cancelable = false, superArmor = riposte };
            float slide = 0.38f * k;
            if (riposte) a.At(0f, () => b.Fx(FxId.Blink, b.Chest, dir));
            a.At(0f, () => { b.Fx(FxId.Dust, b.transform.position, Vector3.up); b.Fx(FxId.Dash, b.transform.position + Vector3.up * 0.4f, dir); });
            a.onUpdate = (t, dt) => { if (t < slide && !EnemyWithin(1.3f)) b.actionVel = dir * Mathf.Lerp(15f, 6f, t / slide); };
            a.At(slide * 0.75f, () => b.Fx(FxId.SwingHeavy, b.Chest, dir, SwingFx(ArcUp, 3.6f)));
            a.At(0.4f * k, () =>
            {
                b.Melee(3.6f, 110, SigDmg(110, 5f, 10f, riposte, dir));
                b.Fx(FxId.ZapHit, b.Chest + dir * 1.5f + Vector3.up * 0.6f, Vector3.up, 0);
            });
            return a;
        }

        public override bool BotSkill(Brawler t, float d) => d < 5.5f;
        public override bool BotUlt(Brawler t, float d) => d < 4.5f;
    }

    // =================================================================== SIREN (slugger; plays like the Slugger)
    // Low HP, slow, long range: 2-hit bat (the second sends them flying), three guided balls, a huge guided ball.
    public class KitSiren : HeroKit
    {
        public override int ComboLength => 2;
        public override float BotRange => 12f;

        public override Act Light(int i)
        {
            // right swing locks them, the left backhand follows on its own and sends them flying
            if (i == 0) return MeleeAct(ActId.Light1, 0, 0.76f, 0.33f, 3.8f, 85, DamageInfo.Make(48, HitKind.Light, 1.5f, 0.85f).Lock().Stop(0.08f), 1.5f, FxId.Swing, 0.62f, true, ArcChop);
            return MeleeAct(ActId.Light2, 0, 1.15f, 0.45f, 3.8f, 100, DamageInfo.Make(148, HitKind.Light, 13, 0f, true, 7f, FxId.HitBig).Stop(0.17f), 1.8f, FxId.SwingHeavy, 0.62f, false, ArcFromLeft);
        }

        // Trinity Ball: three guided baseballs at once
        public override Act Skill()
        {
            var a = new Act(ActId.ShootHeavy, 0.6f) { moveMul = 0.2f };
            a.At(0.22f, () =>
            {
                Vector3 from = Muzzle(0.2f);
                Vector3 aim = b.AimDirFrom(from);
                Brawler tgt = AimTarget(from, aim, 30f, 40f);
                for (int k = -1; k <= 1; k++)
                {
                    Vector3 dir = Quaternion.AngleAxis(k * 11f, Vector3.up) * aim;
                    var dmg = DamageInfo.Make(38, HitKind.Projectile, 2.5f, 0.25f, false, 0, FxId.HitSpark);
                    var p = Projectiles.Fire(b, ProjType.Baseball, from + dir * 0.2f, dir * 26f, 0, 0.3f, 30f, dmg);
                    Projectiles.Home(p, tgt, 170f);
                }
                b.Fx(FxId.SwingHeavy, b.Chest, aim, (float)b.Hero);
            });
            return a;
        }

        // Grand Slam (the Slugger's Big Ball): a huge guided ball that explodes
        public override Act Ult()
        {
            var a = new Act(ActId.CastR, 0.7f) { moveMul = 0f, superArmor = true, cancelable = false };
            a.At(0.24f, () =>
            {
                Vector3 from = Muzzle(0.2f) + b.Forward * 0.4f;
                Vector3 aim = b.AimDirFrom(from);
                Brawler tgt = AimTarget(from, aim, 38f, 35f);
                var dmg = DamageInfo.Make(235, HitKind.Ult, 10, 0f, true, 8f, FxId.HitBig);
                var p = Projectiles.Fire(b, ProjType.BigBall, from, aim * 20f, 0, 0.8f, 36f, dmg, (pos, hit) =>
                {
                    b.Fx(FxId.Explosion, pos, Vector3.up, 4f);
                    foreach (var t in new List<Brawler>(Combat.Radius(b, pos, 4f)))
                    {
                        if (t == hit) continue;
                        var d2 = DamageInfo.Make(175, HitKind.Explosion, 9, 0f, true, 7f, FxId.HitBig);
                        d2.dirOverride = Combat.FlatDir(pos, t.transform.position, b.Forward);
                        t.ReceiveHit(b, d2, t.Chest);
                    }
                });
                if (p != null) p.explodeAtEnd = true;
                Projectiles.Home(p, tgt, 95f);
                b.Fx(FxId.SwingHeavy, b.Chest, aim, (float)b.Hero);
            });
            return a;
        }

        // running: a dashing backhand that pops them up
        protected override Act SprintStrike() => DashStrike(ActId.Light2, 0, 0.62f, 0.2f, 0.25f, 3.2f, 100, 78, 8f, 3.5f);

        // Home Run: a full spinning swing that sends them flying far away
        protected override Act Signature(bool fromRoll, bool riposte)
        {
            float k = riposte ? 0.8f : 1f;
            Vector3 dir = fromRoll ? b.AimFlatDir() : b.Forward;
            var a = new Act(ActId.CastQ, 0.9f * k) { moveMul = 0f, faceAim = false, dir = dir, cancelable = false, superArmor = riposte };
            if (riposte) a.At(0f, () => b.Fx(FxId.Blink, b.Chest, dir));
            a.onUpdate = (t, dt) => { if (t < 0.22f * k && !EnemyWithin(1.2f)) b.actionVel = dir * 10f; };
            a.At(0.16f * k, () => b.Fx(FxId.Spin, b.Chest, dir, 2.4f));
            a.At(0.36f * k, () =>
            {
                b.Melee(4.2f, 150, SigDmg(125, 20f, 9f, riposte, dir));
                b.Fx(FxId.SwingHeavy, b.Chest, dir, SwingFx(ArcFromRight, 4.2f));
            });
            return a;
        }

        public override bool BotSkill(Brawler t, float d) => d > 2.5f && d < 26f;
        public override bool BotUlt(Brawler t, float d) => d > 4f && d < 30f;
    }
}
