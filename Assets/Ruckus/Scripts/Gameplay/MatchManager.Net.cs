using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Ruckus
{
    /// <summary>Network events: effects, hit numbers, kill feed, announcements.</summary>
    public partial class MatchManager
    {
        public void Fx(FxId id, Vector3 pos, Vector3 dir, float param, ulong src)
        {
            if (!IsServer) return;
            FxRpc((byte)id, pos, dir, param, src);
        }

        [Rpc(SendTo.ClientsAndHost, Delivery = RpcDelivery.Unreliable)]
        void FxRpc(byte id, Vector3 pos, Vector3 dir, float param, ulong src)
        {
            FxManager.Play((FxId)id, pos, dir, param, FindBrawler(src));
        }

        /// <summary>type: 0 hit, 1 blocked, 2 crit, 3 immune, 4 heal</summary>
        public void HitText(Brawler target, float amount, Vector3 point, int type, Brawler src, FxId fx = FxId.HitSpark, HitKind kind = HitKind.Light)
        {
            if (!IsServer || target == null) return;
            HitRpc(target.NetworkObjectId, amount, point, (byte)type, src != null ? src.NetworkObjectId : ulong.MaxValue, (byte)fx, (byte)kind);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void HitRpc(ulong targetId, float amount, Vector3 point, byte type, ulong srcId, byte fx, byte kind)
        {
            var target = FindBrawler(targetId);
            var src = srcId != ulong.MaxValue ? FindBrawler(srcId) : null;
            HitFeedback.OnHit(target, amount, point, type, src, (FxId)fx, (HitKind)kind);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void KillRpc(ulong victimId, ulong killerId, FixedString32Bytes victimName, FixedString32Bytes killerName, byte vHero, byte kHero,
                     byte vTeam, byte kTeam, byte streak)
        {
            GameUI.I?.OnKill(victimId, killerId, victimName.ToString(), killerName.ToString(), vHero, kHero, vTeam, kTeam, streak);
        }

        public void Announce(string text, byte style)
        {
            if (!IsServer) return;
            AnnounceRpc(NetText.F128(text), style);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void AnnounceRpc(FixedString128Bytes text, byte style)
        {
            GameUI.I?.Announce(text.ToString(), style);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void MatchStartRpc()
        {
            GameUI.I?.OnMatchStarting();
            Sfx.PlayMusic(true);
        }

        void ClearVisualsAll()
        {
            foreach (var kv in projVisuals) if (kv.Value) Destroy(kv.Value.gameObject);
            projVisuals.Clear();
        }
    }
}
