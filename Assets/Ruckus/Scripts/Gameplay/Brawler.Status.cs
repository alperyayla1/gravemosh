using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace Ruckus
{
    /// <summary>States that last a while: what items do to you and what the booster booth gives you.</summary>
    [Flags]
    public enum Buff : byte { None = 0, Boxed = 1, Stuck = 2, Poisoned = 4, Guard = 8, Super = 16, Fast = 32 }

    /// <summary>One-use items (Q). A gauge fills by hitting things; two fit in your pockets.</summary>
    public enum ItemId : byte { None = 0, Box = 1, Ghost = 2, Bomb = 3, Jelly = 4, Poison = 5, Phone = 6 }

    public static class ItemInfo
    {
        public const int Count = 6;
        static readonly string[] icons = { "none", "it_box", "it_ghost", "it_bomb", "it_jelly", "it_poison", "it_phone" };
        static readonly LStr[] names =
        {
            new LStr("", ""), new LStr("CRATE", "KUTU"), new LStr("GHOST", "HAYALET"), new LStr("HAND BOMB", "EL BOMBASI"),
            new LStr("SLIME", "BALÇIK"), new LStr("POISON", "ZEHİR"), new LStr("PHONE", "TELEFON"),
        };
        static readonly LStr[] what =
        {
            new LStr("", ""),
            new LStr("a crate over the heads of everyone near: they can't attack", "yakındakilerin kafasına kutu: saldıramazlar"),
            new LStr("nearly invisible, your first hit is critical", "neredeyse görünmezsin, ilk vuruşun kritik"),
            new LStr("throws everyone away", "herkesi savurur"),
            new LStr("whoever it hits is glued to the floor", "değdiğini yere yapıştırır"),
            new LStr("10 seconds of damage, no healing", "10 sn hasar, iyileşme yok"),
            new LStr("appear behind an enemy", "bir düşmanın arkasında belir"),
        };
        public static string Icon(int i) => icons[Mathf.Clamp(i, 0, Count)];
        public static string Name(int i) => names[Mathf.Clamp(i, 0, Count)];
        public static string What(int i) => what[Mathf.Clamp(i, 0, Count)];
    }

    public partial class Brawler
    {
        public NetworkVariable<byte> buffNv = new NetworkVariable<byte>();
        /// <summary>0..1: fills while nobody hits you; once full, health comes back fast.</summary>
        public NetworkVariable<float> regenNv = new NetworkVariable<float>(1f);
        /// <summary>Two pockets: the low four bits are used first.</summary>
        public NetworkVariable<byte> itemNv = new NetworkVariable<byte>();
        public NetworkVariable<float> itemGaugeNv = new NetworkVariable<float>();

        float regenGauge = 1f, itemGauge;
        float boxedUntil, stuckUntil, poisonUntil, poisonNext, guardUntil, superUntil;
        Brawler poisoner;
        /// <summary>A lunge that ran into something is over: no sliding along it.</summary>
        bool lungeStopped;

        public const float RegenDelay = 15f, RegenRate = 0.11f, SuperDamage = 3f;

        public bool Is(Buff f) => (buffNv.Value & (byte)f) != 0;
        public bool Boxed => Now < boxedUntil;
        public bool Stuck => Now < stuckUntil;

        void TickStatus(float dt, float now)
        {
            // health comes back like in the original: a gauge fills in the time since the last hit (it stands still while you
            // dash or sprint), and once it is full you heal fast
            if (!IsMob)
            {
                if (hpNv.Value >= MaxHp) regenGauge = 1f;
                else if (regenGauge < 1f) { if (!sprinting && !(cur != null && cur.isDash)) regenGauge = Mathf.Min(1f, regenGauge + dt / RegenDelay); }
                else if (now >= poisonUntil) Heal(null, MaxHp * RegenRate * dt, false);
                if (Mathf.Abs(regenNv.Value - regenGauge) > 0.03f || (regenGauge >= 1f && regenNv.Value < 1f)) regenNv.Value = regenGauge;
            }
            if (now < poisonUntil && now >= poisonNext)
            {
                poisonNext = now + 1f;
                if (!Invulnerable) ReceiveHit(poisoner, DamageInfo.Make(8, HitKind.Zone, 0, 0, false, 0, FxId.HitSpark).Stop(0f), Chest);
            }
            byte f = 0;
            if (now < boxedUntil) f |= (byte)Buff.Boxed;
            if (now < stuckUntil) f |= (byte)Buff.Stuck;
            if (now < poisonUntil) f |= (byte)Buff.Poisoned;
            if (now < guardUntil) f |= (byte)Buff.Guard;
            if (now < superUntil) f |= (byte)Buff.Super;
            if (now < hasteUntil) f |= (byte)Buff.Fast;
            if (f != buffNv.Value) buffNv.Value = f;
        }

        void ClearStatus()
        {
            boxedUntil = stuckUntil = poisonUntil = guardUntil = superUntil = 0f;
            regenGauge = 1f;
            regenNv.Value = 1f;
            buffNv.Value = 0;
        }

        // ------------------------------------------------------------ what others do to you
        public void PutInBox(float time, Brawler by)
        {
            if (IsBoss || IsDead) return;
            if (cur != null && !cur.isDash) StopAct();
            boxedUntil = Mathf.Max(boxedUntil, Now + time);
            MatchManager.I?.HitText(this, 0, Head + Vector3.up * 0.4f, 13, by);
        }

        public void Stick(float time, Brawler by)
        {
            if (IsBoss || IsDead) return;
            stuckUntil = Mathf.Max(stuckUntil, Now + time);
            knock = momentum = planarVel = Vector3.zero;
            MatchManager.I?.HitText(this, 0, Head + Vector3.up * 0.4f, 14, by);
        }

        public void Poison(Brawler by)
        {
            if (IsDead) return;
            if (Now >= poisonUntil) poisonNext = Now + 0.4f;
            poisonUntil = Now + 10f;
            poisoner = by;
            BreakInvisible();
            MatchManager.I?.HitText(this, 0, Head + Vector3.up * 0.4f, 15, by);
        }

        // ------------------------------------------------------------ booth boosts
        public void GiveBoost(Boost b)
        {
            float now = Now;
            switch (b)
            {
                case Boost.Heal: Heal(this, MaxHp * 0.3f, true); break;
                case Boost.Guard: guardUntil = now + 20f; break;
                case Boost.Speed: ApplyHaste(1.3f, 20f); break;
                case Boost.Super:
                    superUntil = now + 10f;
                    invulnUntil = Mathf.Max(invulnUntil, now + 10f);
                    ApplyHaste(1.3f, 10f);
                    break;
            }
            Fx(FxId.UltCast, Chest, Forward, (float)Hero);
        }

        /// <summary>Everything that scales a hit besides armor: the attacker's super strength, stealth and luck, our guard.</summary>
        float StatusDamage(Brawler src, DamageInfo d, float amount, ref bool crit)
        {
            if (src != null && src != this && !src.IsMob)
            {
                if (src.Invisible && d.kind != HitKind.Zone)
                {
                    // out of nowhere: always a critical hit, and you are seen again
                    crit = true;
                    amount *= 1.6f;
                    src.BreakInvisible();
                }
                else if (IsMob && (d.kind == HitKind.Light || d.kind == HitKind.Heavy) && UnityEngine.Random.value < 0.12f)
                {
                    crit = true;
                    amount *= 1.5f;
                }
                if (Now < src.superUntil) amount *= SuperDamage;
            }
            if (Now < guardUntil) amount *= 0.5f;
            return amount;
        }

        // ------------------------------------------------------------ items
        /// <summary>Hitting enemies fills the item gauge slowly, smashing things in the yard faster.</summary>
        public void GainItem(float damage, bool prop)
        {
            if (IsMob || IsDead) return;
            bool full = (itemNv.Value & 0xF0) != 0;
            itemGauge = Mathf.Min(1f, itemGauge + damage / (prop ? 450f : 1500f));
            if (itemGauge >= 1f && !full)
            {
                itemGauge = 0f;
                int it = UnityEngine.Random.Range(1, ItemInfo.Count + 1);
                if (it == (itemNv.Value & 15)) it = it % ItemInfo.Count + 1; // two different ones are more fun
                itemNv.Value = (byte)(itemNv.Value == 0 ? it : itemNv.Value | (it << 4));
                Fx(FxId.Pickup, Chest, Vector3.up, 0);
            }
            if (Mathf.Abs(itemGaugeNv.Value - itemGauge) > 0.02f || itemGauge == 0f || itemGauge >= 1f) itemGaugeNv.Value = itemGauge;
        }

        bool UseItem()
        {
            int it = itemNv.Value & 15;
            if (it == 0) return false;
            itemNv.Value = (byte)(itemNv.Value >> 4);
            var id = (ItemId)it;
            Debug.Log($"[Ruckus] ITEM {DisplayName} {id}");
            if (id == ItemId.Ghost)
            {
                SetInvisible(8f);
                Fx(FxId.Smoke, Chest, Vector3.up);
                return true;
            }
            if (id == ItemId.Phone) { Call(); return true; }
            var a = new Act(ActId.Throw, 0.45f) { moveMul = 0.4f, isAbility = true };
            a.At(0.16f, () =>
            {
                if (id == ItemId.Box)
                {
                    Fx(FxId.Shockwave, transform.position, Vector3.up, 4.5f);
                    foreach (var t in new List<Brawler>(Combat.Radius(this, transform.position, 4.5f))) t.PutInBox(3f, this);
                    return;
                }
                Vector3 from = Chest + Forward * 0.6f + Vector3.up * 0.4f;
                Vector3 dir = (AimDirFrom(from) + Vector3.up * 0.18f).normalized;
                var none = DamageInfo.Make(10, HitKind.Throw, 1f, 0.1f, false, 0, FxId.HitSpark);
                var type = id == ItemId.Bomb ? ProjType.NovaGrenade : id == ItemId.Jelly ? ProjType.NovaBlob : ProjType.VoltOrb;
                var p = Projectiles.Fire(this, type, from, dir * 19f, 15f, 0.35f, 26f, none, (pos, hit) => Burst(id, pos));
                if (p != null) p.explodeAtEnd = true;
                Fx(FxId.Throw, from, dir);
            });
            StartAct(a);
            return true;
        }

        void Burst(ItemId id, Vector3 pos)
        {
            if (id == ItemId.Bomb) { Explode(pos, 4.2f, 60f, 16f, 8f); return; }
            float r = id == ItemId.Jelly ? 3.2f : 3f;
            if (Physics.Raycast(pos + Vector3.up * 0.5f, Vector3.down, out var h, 5f, Layers.EnvMask, QueryTriggerInteraction.Ignore)) pos = h.point;
            Zones.Spawn(this, id == ItemId.Jelly ? ZoneType.NovaGoo : ZoneType.VexSmoke, pos, r, id == ItemId.Jelly ? 2.6f : 1.6f, 0f, null);
            foreach (var t in new List<Brawler>(Combat.Radius(this, pos, r)))
                if (id == ItemId.Jelly) t.Stick(2.6f, this); else t.Poison(this);
        }

        /// <summary>The phone: you turn up right behind somebody.</summary>
        void Call()
        {
            Brawler best = null;
            float bestScore = -1f;
            foreach (var e in All)
            {
                if (!Combat.IsEnemy(this, e) || !e.Targetable) continue;
                float score = UnityEngine.Random.value + (e.IsMob ? e.IsBoss ? 1f : 0f : 2f);
                if (score > bestScore) { bestScore = score; best = e; }
            }
            if (best == null) return;
            Vector3 to = best.transform.position - best.Forward * (best.Radius + 1.3f);
            if (!NavMesh.SamplePosition(to, out var h, 2.5f, NavMesh.AllAreas)) return;
            Fx(FxId.Blink, Chest, Vector3.up);
            Vector3 look = Combat.FlatDir(h.position, best.transform.position, Forward);
            TeleportTo(h.position + Vector3.up * 0.05f, Quaternion.LookRotation(look));
            Fx(FxId.Blink, Chest, Vector3.up);
        }
    }
}
