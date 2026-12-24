using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Ruckus
{
    public enum Boost : byte { Heal = 0, Guard = 1, Speed = 2, Super = 3 }

    public static class BoostInfo
    {
        static readonly string[] icons = { "heal", "armor", "speed", "super" };
        static readonly LStr[] names =
        {
            new LStr("HEALTH +30%", "CAN +%30"), new LStr("GUARD: HALF DAMAGE", "SAVUNMA: YARI HASAR"),
            new LStr("SPEED +30%", "HIZ +%30"), new LStr("SUPER STRENGTH", "SÜPER GÜÇ"),
        };
        static readonly Color[] colors = { new Color(0.35f, 1f, 0.45f), new Color(0.45f, 0.75f, 1f), new Color(1f, 0.82f, 0.25f), new Color(1f, 0.4f, 0.25f) };
        public static string Icon(int b) => icons[Mathf.Clamp(b, 0, 3)];
        public static string Name(int b) => names[Mathf.Clamp(b, 0, 3)];
        public static Color Color(int b) => colors[Mathf.Clamp(b, 0, 3)];
    }

    /// <summary>The booster booth: shows one boost, takes damage from each team separately, and pays out to the team that breaks it.</summary>
    public struct KioskState : INetworkSerializable, IEquatable<KioskState>
    {
        public byte spot, boost;
        public bool open;
        public float a, b;      // damage done by each team
        public float reopen;    // closed: when it opens again

        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            s.SerializeValue(ref spot);
            s.SerializeValue(ref boost);
            s.SerializeValue(ref open);
            s.SerializeValue(ref a);
            s.SerializeValue(ref b);
            s.SerializeValue(ref reopen);
        }

        public bool Equals(KioskState o) => spot == o.spot && boost == o.boost && open == o.open && a == o.a && b == o.b && reopen == o.reopen;
    }

    /// <summary>Things in the yard that weapons can hit: the booster booth, powder barrels, road cases.</summary>
    public partial class MatchManager
    {
        public const float KioskPause = 25f, BarrelPause = 30f, CratePause = 20f;
        const int KioskProp = 100;

        public NetworkVariable<KioskState> kioskNv = new NetworkVariable<KioskState>();
        public float KioskHp => Mode == GameMode.NightWatch ? 520f : 420f;

        void ResetProps()
        {
            kioskNv.Value = new KioskState { spot = (byte)Random.Range(0, 2), reopen = Now + GameConst.CountdownTime + 8f };
        }

        void UpdateKiosk(float now)
        {
            var k = kioskNv.Value;
            if (k.open || now < k.reopen || Arena.Kiosks.Count == 0 || Mode == GameMode.FreeForAll) return;
            k.open = true;
            k.spot = (byte)(k.spot % Arena.Kiosks.Count);
            k.a = k.b = 0f;
            // super strength is only for the fight against the dead
            k.boost = (byte)Random.Range(0, Mode == GameMode.NightWatch ? 4 : 3);
            kioskNv.Value = k;
            AnnounceKey(12, k.boost.ToString(), 0);
        }

        /// <summary>A hit that may also cover things standing around. done: what this swing has already hit.</summary>
        public void HitProps(Brawler src, Func<Vector3, float, bool> covers, float amount, HashSet<int> done)
        {
            if (!IsServer || Phase != MatchPhase.Playing || src == null || amount <= 0f) return;
            var k = kioskNv.Value;
            if (k.open && k.spot < Arena.Kiosks.Count && !done.Contains(KioskProp) && covers(Arena.Kiosks[k.spot], 1.05f))
            {
                done.Add(KioskProp);
                HitKiosk(src, amount);
            }
            for (int i = 0; i < Arena.Throwables.Count; i++)
            {
                if ((throwMaskNv.Value & (1u << i)) == 0 || done.Contains(i) || !covers(Arena.Throwables[i].pos, 0.5f)) continue;
                done.Add(i);
                SmashThrowable(src, i);
            }
        }

        public void HitKiosk(Brawler src, float amount)
        {
            var k = kioskNv.Value;
            if (!k.open || src == null || src.Team > 1) return;
            if (src.Team == 0) k.a += amount; else k.b += amount;
            src.GainItem(amount, true);
            Vector3 at = Arena.Kiosks[k.spot];
            PropHitRpc(at + Combat.FlatDir(at, src.transform.position, Vector3.back) * 1.1f + Vector3.up * 1.2f, amount, src.NetworkObjectId);
            float hp = KioskHp;
            if ((src.Team == 0 ? k.a : k.b) >= hp)
            {
                // whoever is down when it breaks gets nothing
                foreach (var b in Brawler.All) if (!b.IsMob && !b.IsDead && b.Team == src.Team) b.GiveBoost((Boost)k.boost);
                Fx(FxId.CrateBreak, at + Vector3.up * 1.4f, Vector3.up, 1, src.NetworkObjectId);
                Fx(FxId.Shockwave, at, Vector3.up, 3.5f, src.NetworkObjectId);
                Debug.Log($"[Ruckus] KIOSK team={src.Team} boost={(Boost)k.boost}");
                AnnounceKey(13, src.Team + ":" + k.boost, 5);
                k.open = false;
                k.spot = (byte)((k.spot + 1) % Mathf.Max(1, Arena.Kiosks.Count));
                k.reopen = Now + KioskPause;
            }
            kioskNv.Value = k;
        }

        /// <summary>A weapon hits a barrel or a case: the barrel goes up at once (only the hitter's enemies are hurt) and leaves a fire.</summary>
        void SmashThrowable(Brawler src, int i)
        {
            var spot = Arena.Throwables[i];
            throwMaskNv.Value &= ~(1u << i);
            throwRespawn[i] = Now + (spot.barrel ? BarrelPause : CratePause);
            src.GainItem(spot.barrel ? 60f : 110f, true);
            Fx(FxId.CrateBreak, spot.pos + Vector3.up * 0.6f, Vector3.up, spot.barrel ? 2 : 1, src.NetworkObjectId);
            if (!spot.barrel) { PropHitRpc(spot.pos + Vector3.up, 0f, src.NetworkObjectId); return; }
            Debug.Log($"[Ruckus] BARREL by {src.DisplayName}");
            src.Explode(spot.pos + Vector3.up * 0.5f, 3.8f, 140f);
            Zones.Spawn(src, ZoneType.Fire, spot.pos, 2.6f, 8f, 0.5f, z =>
            {
                foreach (var t in new List<Brawler>(Combat.Radius(src, z.pos, z.radius)))
                    if (!t.Invulnerable) t.ReceiveHit(src, DamageInfo.Make(12, HitKind.Zone, 0, 0, false, 0, FxId.HitSpark).Stop(0f), t.Chest);
            });
        }

        /// <summary>A guided ball or a thrown case runs into a barrel.</summary>
        bool ShotHitsBarrel(ServerProj p, Vector3 step)
        {
            if (p.owner == null || p.owner.IsMob || Phase != MatchPhase.Playing) return false;
            for (int i = 0; i < Arena.Throwables.Count; i++)
            {
                if (!Arena.Throwables[i].barrel || (throwMaskNv.Value & (1u << i)) == 0) continue;
                Vector3 a = Arena.Throwables[i].pos;
                if (Combat.SegSegDist(p.pos, p.pos + step, a + Vector3.up * 0.2f, a + Vector3.up * 1f) > p.radius + 0.45f) continue;
                SmashThrowable(p.owner, i);
                return true;
            }
            return false;
        }

        [Rpc(SendTo.ClientsAndHost)]
        void PropHitRpc(Vector3 at, float amount, ulong srcId)
        {
            var src = FindBrawler(srcId);
            FxManager.Play(FxId.HitSpark, at, src != null ? at - src.Chest : Vector3.up, 0, src);
            if (ArenaVisuals.I != null) ArenaVisuals.I.KioskPunch = 1f;
            if (src == null || src != Local) return;
            if (amount > 0f) GameUI.I?.DamageNumber(at + Vector3.up * 0.4f, Mathf.RoundToInt(amount).ToString(), new Color(1f, 0.9f, 0.6f), 36);
            CameraRig.I?.Shake(0.08f);
        }
    }
}
