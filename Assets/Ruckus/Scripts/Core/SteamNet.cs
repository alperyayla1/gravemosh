using System;
using System.Text.RegularExpressions;
using Steamworks;
using UnityEngine;

namespace Ruckus
{
    /// <summary>
    /// Steam: start-up, a friends-only lobby per hosted game, invites and joins.
    /// The match itself runs on Netcode over <see cref="SteamTransport"/>; without Steam the game plays over IP as before.
    /// </summary>
    public class SteamNet : MonoBehaviour
    {
        public static SteamNet I;
        public static bool Available { get; private set; }
        public static CSteamID Lobby { get; private set; } = CSteamID.Nil;
        public static bool InLobby => Available && Lobby.IsValid();
        public static string LobbyCode => InLobby ? Lobby.m_SteamID.ToString() : "";

        const string VersionKey = "gm_version";

        Callback<GameLobbyJoinRequested_t> joinRequested;
        Callback<GameRichPresenceJoinRequested_t> presenceJoin;
        CallResult<LobbyCreated_t> lobbyCreated;
        CallResult<LobbyEnter_t> lobbyEntered;

        void Awake()
        {
            I = this;
            if (Game.TestRun) return; // the bot tests never touch Steam
            try
            {
                if (!Packsize.Test() || !DllCheck.Test()) { Debug.LogWarning("[Steam] Steamworks binaries do not match"); return; }
                Available = SteamAPI.Init();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Steam] not available: " + e.Message);
                Available = false;
            }
            Debug.Log("[Steam] available=" + Available);
            if (!Available) return;

            joinRequested = Callback<GameLobbyJoinRequested_t>.Create(r => JoinLobby(r.m_steamIDLobby));
            presenceJoin = Callback<GameRichPresenceJoinRequested_t>.Create(r => JoinFromConnectString(r.m_rgchConnect));
            lobbyCreated = CallResult<LobbyCreated_t>.Create(OnLobbyCreated);
            lobbyEntered = CallResult<LobbyEnter_t>.Create(OnLobbyEntered);

            // the random default name ("Mosher123") becomes the Steam name
            var s = Game.Settings;
            if (string.IsNullOrWhiteSpace(s.playerName) || Regex.IsMatch(s.playerName, @"^Mosher\d{3}$"))
            {
                string n = SteamFriends.GetPersonaName();
                if (!string.IsNullOrWhiteSpace(n)) s.playerName = n.Length > 16 ? n.Substring(0, 16) : n;
            }
        }

        void Start()
        {
            if (!Available) return;
            // started by accepting an invite while the game was closed
            JoinFromConnectString(string.Join(" ", Environment.GetCommandLineArgs()));
        }

        void Update()
        {
            if (Available) SteamAPI.RunCallbacks();
        }

        void OnApplicationQuit()
        {
            if (!Available) return;
            LeaveLobby();
            SteamAPI.Shutdown();
            Available = false;
        }

        // ------------------------------------------------------------ host
        /// <summary>Starts the server on Steam, then opens a friends-only lobby so friends can join it.</summary>
        public void HostLobby()
        {
            if (!Available || Game.I.InSession) return;
            if (!Game.I.StartSteamHost()) return;
            lobbyCreated.Set(SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypeFriendsOnly, GameConst.MaxPlayers));
        }

        void OnLobbyCreated(LobbyCreated_t r, bool ioFailure)
        {
            var id = new CSteamID(r.m_ulSteamIDLobby);
            if (ioFailure || r.m_eResult != EResult.k_EResultOK)
            {
                GameUI.I?.ShowError(Loc.S("Could not open the Steam lobby: ", "Steam lobisi açılamadı: ") + r.m_eResult);
                return;
            }
            if (!Game.I.IsHost) { SteamMatchmaking.LeaveLobby(id); return; } // left in the meantime
            Lobby = id;
            SteamMatchmaking.SetLobbyData(id, VersionKey, GameConst.Version);
            SteamFriends.SetRichPresence("connect", "+connect_lobby " + id.m_SteamID);
            Debug.Log("[Steam] lobby " + id.m_SteamID);
        }

        /// <summary>Steam's invite window (Shift+Tab overlay) for the current lobby.</summary>
        public void Invite()
        {
            if (InLobby) SteamFriends.ActivateGameOverlayInviteDialog(Lobby);
        }

        public void CopyCode()
        {
            if (InLobby) GUIUtility.systemCopyBuffer = LobbyCode;
        }

        // ------------------------------------------------------------ join
        public bool JoinByCode(string code)
        {
            code = (code ?? "").Trim();
            if (!ulong.TryParse(code, out ulong id)) return false;
            JoinLobby(new CSteamID(id));
            return true;
        }

        void JoinFromConnectString(string s)
        {
            if (string.IsNullOrEmpty(s)) return;
            var m = Regex.Match(s, @"\+connect_lobby\s+(\d+)");
            if (m.Success && ulong.TryParse(m.Groups[1].Value, out ulong id)) JoinLobby(new CSteamID(id));
        }

        public void JoinLobby(CSteamID id)
        {
            if (!Available || !id.IsValid()) return;
            if (Game.I.InSession)
            {
                GameUI.I?.ShowError(Loc.S("Leave the current game first, then accept the invite again.", "Önce şu anki oyundan çık, sonra daveti yeniden kabul et."));
                return;
            }
            lobbyEntered.Set(SteamMatchmaking.JoinLobby(id));
        }

        void OnLobbyEntered(LobbyEnter_t r, bool ioFailure)
        {
            var id = new CSteamID(r.m_ulSteamIDLobby);
            if (ioFailure || r.m_EChatRoomEnterResponse != (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
            {
                GameUI.I?.ShowError(Loc.S("Could not join the Steam lobby (it may be closed or full).", "Steam lobisine girilemedi (kapanmış ya da dolu olabilir)."));
                return;
            }
            var owner = SteamMatchmaking.GetLobbyOwner(id);
            if (owner == SteamUser.GetSteamID()) return; // our own lobby
            string ver = SteamMatchmaking.GetLobbyData(id, VersionKey);
            if (!string.IsNullOrEmpty(ver) && ver != GameConst.Version)
            {
                SteamMatchmaking.LeaveLobby(id);
                GameUI.I?.ShowError(Loc.S("Version mismatch (host ", "Sürüm uyuşmuyor (sunucu ") + ver + ").");
                return;
            }
            Lobby = id;
            if (!Game.I.StartSteamClient(owner)) LeaveLobby();
        }

        /// <summary>Called when a session ends, whichever side we were on.</summary>
        public static void LeaveLobby()
        {
            if (!Available) return;
            if (Lobby.IsValid()) SteamMatchmaking.LeaveLobby(Lobby);
            Lobby = CSteamID.Nil;
            SteamFriends.ClearRichPresence();
        }
    }
}
