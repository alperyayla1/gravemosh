using System.Collections.Generic;
using UnityEngine;

namespace Ruckus
{
    /// <summary>Attacks of the dead. They run on the same Act system as the heroes, with slow, readable wind-ups: a crowd is
    /// only fair if every hit can be seen coming, rolled through or beaten to the punch.
    ///   Roadie:    shuffles in and claws. The claw hurts but never stuns, and he stands there for a good while after it.
    ///   Diver:     fast; a very quick jab that stuns, then an uppercut that throws. Leaps at you from a distance (swat him out of the air).
    ///   Feedback:  bursts when he dies, or when his fuse runs out next to you. The burst hurts the dead too.
    ///   Headliner: the boss. Wide tombstone swings, a marked ground slam, and a charged howl that calls more of them.
    ///              Nothing staggers him, but enough damage breaks his stance and leaves him open.</summary>
    public class KitMob : HeroKit
    {
        public const float BurstRadius = 3.3f, FuseTime = 1.05f;

        bool Boss => b.Hero == HeroId.Headliner;
        bool Enraged => Boss && b.Hp < b.MaxHp * 0.45f;

        public override int ComboLength => Boss || b.Hero == HeroId.Diver ? 2 : 1;
        static bool Raging => MatchManager.I != null && MatchManager.I.rageNv.Value;
        public override float ComboPause => 0.35f;
        public override float AttackSpeed => Enraged ? 1.25f : 1f;
        public override float MoveMul => Enraged || Raging ? 1.35f : 1f;

        // ------------------------------------------------------------ the boss's stance
        float poise, brokenUntil;
        public override bool Unstaggerable => Boss && Now >= brokenUntil;

        public override float ModifyOutgoing(Brawler target, DamageInfo d, float amount, ref bool crit)
        {
            return MatchManager.I != null ? amount * MatchManager.I.HordeDamage * (Raging ? 2f : 1f) : amount;
        }

        public override float ModifyIncoming(Brawler src, DamageInfo d, float amount)
        {
            if (!Boss) return amount;
            if (Now < brokenUntil) return amount * 1.25f; // open: everything hurts more
            poise += amount * (d.kind == HitKind.Heavy || d.kind == HitKind.Ult || d.kind == HitKind.Throw ? 1.5f : 1f);
            if (poise >= b.MaxHp * 0.17f)
            {
                poise = 0;
                brokenUntil = Now + 2.6f;
                b.BreakStance(2.4f);
            }
            return amount;
        }

        // ------------------------------------------------------------ attacks
        Act Claw(float dur, float hitAt, float range, float angle, float dmg, float knock, float stun, float step)
        {
            bool left = Random.value < 0.5f;
            var a = MeleeAct(left ? ActId.Light2 : ActId.Light1, 0, dur, hitAt, range, angle, DamageInfo.Make(dmg, HitKind.Light, knock, stun).Stop(0.05f), step,
                             FxId.Swing, 0.95f, false, left ? ArcFromLeft : ArcFromRight);
            a.turnRate = 110f; // committed once the arm goes up: step aside
            return a;
        }

        public override Act Light(int i)
        {
            switch (b.Hero)
            {
                case HeroId.Diver:
                {
                    if (i == 0)
                    {
                        var jab = Claw(0.5f, 0.24f, 1.9f, 55, 14, 1f, 0.4f, 3f);
                        jab.autoNext = true;
                        jab.comboWindow = 0.8f;
                        return jab;
                    }
                    var up = MeleeAct(ActId.Light2, 0, 0.95f, 0.38f, 1.9f, 60, DamageInfo.Make(26, HitKind.Heavy, 6f, 0f, true, 6f, FxId.HitBig).Stop(0.07f), 2.5f, FxId.Swing, 0.95f, false, ArcFromLeft);
                    up.turnRate = 110f;
                    return up;
                }
                case HeroId.Feedback: return Claw(1.25f, 0.62f, 2.1f, 60, 30, 9f, 0.25f, 1.2f);
                case HeroId.Headliner:
                {
                    var d = DamageInfo.Make(i == 0 ? 70 : 85, HitKind.Heavy, 9f, 0f, true, 5f, FxId.HitBig).Stop(0.1f);
                    var a = i == 0 ? MeleeAct(ActId.Light1, 0, 1.5f, 0.82f, 4.3f, 80, d, 2.4f, FxId.SwingHeavy, 0.74f, true, ArcFromRight)
                                   : MeleeAct(ActId.Light2, 0, 1.35f, 0.6f, 4.3f, 80, d, 2.6f, FxId.SwingHeavy, 0.95f, false, ArcFromLeft);
                    a.turnRate = 90f;
                    return a;
                }
                default: return Claw(1.05f, 0.5f, 2.0f, 50, 38, 1.5f, 0f, 1.6f);
            }
        }

        public override Act AirAttack() => Light(0);

        public override Act Skill()
        {
            switch (b.Hero)
            {
                case HeroId.Diver: return Leap();
                case HeroId.Feedback: return Fuse();
                case HeroId.Headliner: return GraveSlam();
                default: return null;
            }
        }

        // crouch, then fly at where you were
        Act Leap()
        {
            Vector3 dir = b.AimFlatDir();
            var a = new Act(ActId.CastQ, 1.15f) { moveMul = 0f, faceAim = false, dir = dir, cancelable = false };
            bool landed = false;
            a.At(0.42f, () => { b.SetVerticalVelocity(6.2f); b.Fx(FxId.Jump, b.transform.position, Vector3.up); });
            a.onUpdate = (t, dt) =>
            {
                if (t < 0.42f || t > 0.92f || landed) return;
                b.actionVel = dir * 11f;
                if (!EnemyWithin(1.0f)) return;
                landed = true;
                b.Melee(1.6f, 75, DamageInfo.Make(34, HitKind.Heavy, 5f, 0.4f, false, 2f, FxId.HitBig).Dir(dir));
            };
            return a;
        }

        // the speaker starts to whine: get away, or knock him into his friends
        Act Fuse()
        {
            var a = new Act(ActId.CastE, FuseTime + 0.3f) { moveMul = 0.35f, cancelable = false, turnRate = 200f };
            a.At(0f, () => b.Fx(FxId.Telegraph, b.transform.position, Vector3.up, BurstRadius + 10f * Mathf.Round(FuseTime * 10f)));
            a.At(FuseTime, () => b.Kill(null));
            return a;
        }

        Act GraveSlam()
        {
            Vector3 dir = b.AimFlatDir();
            float R = b.Def.skill.range, wind = Enraged ? 0.85f : 1.05f;
            Vector3 at = b.transform.position + dir * 2.8f;
            var a = new Act(ActId.JumpAttack, wind + 0.75f, 2) { moveMul = 0f, faceAim = false, dir = dir, cancelable = false };
            a.At(0f, () => b.Fx(FxId.Telegraph, at, Vector3.up, R + 10f * Mathf.Round(wind * 10f)));
            a.At(wind, () =>
            {
                b.AreaHit(at, R, DamageInfo.Make(115, HitKind.Ability, 8f, 0f, true, 8f, FxId.HitBig).OnDowned(1f).Stop(0.12f));
                b.Fx(FxId.Shockwave, at, Vector3.up, R);
                b.Fx(FxId.Slam, at, Vector3.up, 2.6f);
            });
            return a;
        }

        // Last Encore: a howl that rattles everyone near and wakes up the floor
        public override Act Ult()
        {
            if (!Boss) return null;
            float R = b.Def.ult.range;
            var a = new Act(ActId.CastR, 1.3f) { moveMul = 0f, faceAim = false, dir = b.Forward, cancelable = false };
            a.At(0.12f, () =>
            {
                b.Fx(FxId.Howl, b.Head, b.Forward, R);
                b.AreaHit(b.transform.position, R, DamageInfo.Make(60, HitKind.Ult, 10f, 0.7f, false, 3f, FxId.HitBig));
                MatchManager.I?.SummonAround(b.transform.position, Enraged ? 5 : 3);
            });
            return a;
        }

        protected override Act Signature(bool fromRoll, bool riposte) => Light(0);
        protected override Act SprintStrike() => Light(0);
    }
}
