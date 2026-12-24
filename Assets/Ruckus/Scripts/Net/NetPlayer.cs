using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Ruckus
{
    /// <summary>One per connected client (the NetworkManager player prefab). Holds lobby choices and forwards input.</summary>
    public class NetPlayer : NetworkBehaviour
    {
        public static readonly List<NetPlayer> All = new List<NetPlayer>();
        public static NetPlayer LocalPlayer;

        public NetworkVariable<byte> heroNv = new NetworkVariable<byte>();
        public NetworkVariable<byte> teamNv = new NetworkVariable<byte>();
        public NetworkVariable<FixedString32Bytes> nameNv = new NetworkVariable<FixedString32Bytes>();
        public NetworkVariable<bool> readyNv = new NetworkVariable<bool>();
        /// <summary>Equipped looks for the selected hero (skin/head/back).</summary>
        public NetworkVariable<ushort> looksNv = new NetworkVariable<ushort>();
        /// <summary>Public profile badge: rp (16 bits) | level (8 bits) | title (8 bits).</summary>
        public NetworkVariable<uint> profileNv = new NetworkVariable<uint>();

        public string DisplayName => nameNv.Value.Length > 0 ? nameNv.Value.ToString() : Loc.S("Player ", "Oyuncu ") + OwnerClientId;
        public HeroId Hero => (HeroId)heroNv.Value;

        ushort sendSeq, lastSeq;
        bool gotInput;
        float sendAcc;

        public override void OnNetworkSpawn()
        {
            All.Add(this);
            if (IsServer)
            {
                // balance teams on join
                int a = 0, b = 0;
                foreach (var p in All) { if (p == this) continue; if (p.teamNv.Value == 0) a++; else b++; }
                teamNv.Value = (byte)(a <= b ? 0 : 1);
            }
            if (IsOwner)
            {
                LocalPlayer = this;
                var s = Game.Settings;
                SetProfileRpc(NetText.F32(s.playerName), (byte)s.hero);
                SendProfile();
            }
            GameUI.I?.OnPlayersChanged();
        }

        public override void OnNetworkDespawn()
        {
            All.Remove(this);
            if (LocalPlayer == this) LocalPlayer = null;
            GameUI.I?.OnPlayersChanged();
        }

        [Rpc(SendTo.Server)]
        void SetProfileRpc(FixedString32Bytes name, byte hero)
        {
            nameNv.Value = name;
            heroNv.Value = (byte)Mathf.Clamp(hero, 0, HeroDB.All.Length - 1);
        }

        public void SetHero(HeroId h)
        {
            Game.Settings.hero = (int)h;
            Game.SaveSettings();
            SetHeroRpc((byte)h);
            SendProfile();
        }

        /// <summary>Owner: publish equipped looks for the current hero and the profile badge.</summary>
        public void SendProfile()
        {
            if (!IsOwner || !IsSpawned) return;
            var p = Profile.P;
            uint badge = (uint)Mathf.Clamp(p.rp, 0, 65535) | ((uint)Mathf.Clamp(p.level, 0, 255) << 16) | ((uint)Mathf.Clamp(p.title, 0, 255) << 24);
            SetLooksRpc(Profile.LooksFor(Game.Settings.hero), badge);
        }

        [Rpc(SendTo.Server)]
        void SetLooksRpc(ushort looks, uint badge)
        {
            looksNv.Value = looks;
            profileNv.Value = badge;
        }

        /// <summary>Owner: ask to change hero in the middle of a match (MatchManager decides if now is a good time).</summary>
        public void SwapHero(HeroId h)
        {
            if (IsOwner && IsSpawned) SwapHeroRpc((byte)h, Profile.LooksFor((int)h));
        }

        [Rpc(SendTo.Server)]
        void SwapHeroRpc(byte h, ushort looks)
        {
            if (h < GameConst.HeroCount) MatchManager.I?.TrySwapHero(MatchManager.FindByController(OwnerClientId), h, looks);
        }

        public void SetTeam(int t) => SetTeamRpc((byte)Mathf.Clamp(t, 0, 1));
        public void SetReady(bool r) => SetReadyRpc(r);

        [Rpc(SendTo.Server)]
        void SetHeroRpc(byte h)
        {
            var mm = MatchManager.I;
            if (mm != null && mm.Phase != MatchPhase.Lobby) return;
            heroNv.Value = (byte)Mathf.Clamp(h, 0, HeroDB.All.Length - 1);
        }

        [Rpc(SendTo.Server)]
        void SetTeamRpc(byte t)
        {
            var mm = MatchManager.I;
            if (mm != null && mm.Phase != MatchPhase.Lobby) return;
            teamNv.Value = t;
        }

        [Rpc(SendTo.Server)]
        void SetReadyRpc(bool r) { readyNv.Value = r; }

        // ------------------------------------------------------------ input
        void Update()
        {
            if (!IsSpawned || !IsOwner) return;
            var inp = LocalInput.Current;
            if (IsServer)
            {
                var b = MatchManager.FindByController(OwnerClientId);
                if (b != null) b.input = inp;
                return;
            }
            sendAcc += Time.unscaledDeltaTime;
            if (sendAcc < 1f / 60f) return;
            sendAcc = 0;
            SubmitInputRpc(inp, ++sendSeq);
        }

        [Rpc(SendTo.Server, Delivery = RpcDelivery.Unreliable)]
        void SubmitInputRpc(BrawlInput inp, ushort seq)
        {
            // drop out-of-order packets (with wrap-around)
            if (gotInput && (short)(seq - lastSeq) <= 0) return;
            gotInput = true;
            lastSeq = seq;
            var b = MatchManager.FindByController(OwnerClientId);
            if (b != null && !b.IsBot) b.input = inp;
        }

        // ------------------------------------------------------------ host commands from chat/menu
        [Rpc(SendTo.ClientsAndHost)]
        public void ChatRpc(FixedString128Bytes text)
        {
            GameUI.I?.Announce(text.ToString(), 0);
        }
    }
}
