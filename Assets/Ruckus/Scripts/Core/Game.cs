using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using Steamworks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Ruckus
{
    [Serializable]
    public class GameSettings
    {
        public string playerName = "";
        public int hero = 3;
        public float master = 0.85f, music = 0.55f, sfx = 0.8f;
        public float sensitivity = 1.0f;
        public bool invertY;
        public int quality = 2;
        public bool fullscreen = true;
        public string lastIp = "127.0.0.1";
        public int port = GameConst.DefaultPort;
        public int mode;
        public int botDifficulty = 1;
        public bool botFill = true;
        public float fov = 70f;
        public int lang;        // 0 English (default), 1 Turkish
        public bool langChosen;
    }

    /// <summary>Bootstrap: owns the session (offline / host / client), settings and the auto-test harness.</summary>
    public class Game : MonoBehaviour
    {
        public static Game I;
        public static GameSettings Settings = new GameSettings();
        public static bool Offline { get; private set; }
        public static string LastDisconnectReason;

        NetworkManager nm;
        UnityTransport transport;
        SteamTransport steamTransport;
        bool quitting;

        // auto-test
        string shotDir;
        bool autotest, autoplay, loopbackOnly;

        void Awake()
        {
            if (I != null) { Destroy(gameObject); return; }
            I = this;
            LoadSettings();
            Profile.Load();
            Application.targetFrameRate = 144;
            QualitySettings.vSyncCount = 1;
            Application.runInBackground = true;

            Arena.Init();
            FixAmbient();
            nm = FindAnyObjectByType<NetworkManager>();
            transport = nm != null ? nm.GetComponent<UnityTransport>() : null;
            if (nm != null) steamTransport = nm.gameObject.AddComponent<SteamTransport>();
            new GameObject("SteamNet").AddComponent<SteamNet>();

            new GameObject("Sfx").AddComponent<Sfx>();
            new GameObject("FxManager").AddComponent<FxManager>();
            new GameObject("ArenaVisuals").AddComponent<ArenaVisuals>();
            new GameObject("LocalInput").AddComponent<LocalInput>();
            var cam = Camera.main;
            if (cam != null && cam.GetComponent<CameraRig>() == null) cam.gameObject.AddComponent<CameraRig>();
            new GameObject("GameUI").AddComponent<GameUI>();
            new GameObject("HeroShowcase").AddComponent<HeroShowcase>();
            ApplySettings();
        }

        static void FixAmbient()
        {
            var probe = RenderSettings.ambientProbe;
            if (probe[0, 0] > 0.001f || probe[1, 0] > 0.001f) return;
            // no baked lighting data: rebuild the trilight ambient into SH by hand
            var sh = new SphericalHarmonicsL2();
            Color sky = RenderSettings.ambientSkyColor.linear, eq = RenderSettings.ambientEquatorColor.linear, gr = RenderSettings.ambientGroundColor.linear;
            sh.AddAmbientLight(eq);
            sh.AddDirectionalLight(Vector3.up, (sky - eq) * 0.9f, 1f);
            sh.AddDirectionalLight(Vector3.down, (gr - eq) * 0.9f, 1f);
            RenderSettings.ambientProbe = sh;
            Debug.Log("[Ruckus] ambient probe rebuilt");
        }

        void Start()
        {
            if (nm == null)
            {
                Debug.LogError("[Ruckus] NetworkManager missing");
                return;
            }
            nm.ConnectionApprovalCallback = Approval;
            nm.OnServerStarted += OnServerStarted;
            nm.OnClientDisconnectCallback += OnClientDisconnect;
            nm.OnTransportFailure += OnTransportFailure;
            ParseArgs();
        }

        void OnApplicationQuit()
        {
            quitting = true;
            if (nm != null && nm.IsListening) nm.Shutdown();
        }

        // ============================================================ SETTINGS
        static string SettingsPath => Path.Combine(Application.persistentDataPath, TestRun ? "ruckus_settings_autotest.json" : "ruckus_settings.json");

        static int testRun = -1;
        /// <summary>Started with -mute: no sound (automatic checks).</summary>
        static bool Muted => Environment.GetCommandLineArgs().Contains("-mute");
        /// <summary>Started with -autotest: profile and settings go to separate files.</summary>
        public static bool TestRun
        {
            get
            {
                if (testRun < 0) testRun = Array.IndexOf(Environment.GetCommandLineArgs(), "-autotest") >= 0 ? 1 : 0;
                return testRun == 1;
            }
        }

        public static void LoadSettings()
        {
            try
            {
                if (File.Exists(SettingsPath)) Settings = JsonUtility.FromJson<GameSettings>(File.ReadAllText(SettingsPath)) ?? new GameSettings();
            }
            catch (Exception e) { Debug.LogWarning("[Ruckus] settings: " + e.Message); Settings = new GameSettings(); }
            if (string.IsNullOrWhiteSpace(Settings.playerName))
                Settings.playerName = "Mosher" + UnityEngine.Random.Range(100, 999);
        }

        public static void SaveSettings()
        {
            try { File.WriteAllText(SettingsPath, JsonUtility.ToJson(Settings, true)); }
            catch (Exception e) { Debug.LogWarning("[Ruckus] settings save: " + e.Message); }
        }

        public static void ApplySettings()
        {
            var s = Settings;
            // the bot test runs silent: it pops up while the player may have headphones on
            AudioListener.volume = TestRun || Muted ? 0f : s.master;
            Sfx.ApplyVolumes();
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null)
            {
                switch (s.quality)
                {
                    case 0: urp.renderScale = 0.75f; urp.shadowDistance = 35f; urp.msaaSampleCount = 1; break;
                    case 1: urp.renderScale = 1f; urp.shadowDistance = 55f; urp.msaaSampleCount = 2; break;
                    default: urp.renderScale = 1f; urp.shadowDistance = 80f; urp.msaaSampleCount = 4; break;
                }
            }
            var cam = Camera.main;
            if (cam != null)
            {
                var data = cam.GetUniversalAdditionalCameraData();
                if (data != null)
                {
                    data.renderPostProcessing = true;
                    data.antialiasing = s.quality >= 1 ? AntialiasingMode.SubpixelMorphologicalAntiAliasing : AntialiasingMode.None;
                }
            }
            if (!Application.isEditor)
            {
                var mode = s.fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
                if (Screen.fullScreenMode != mode)
                {
                    if (s.fullscreen) Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, mode);
                    else Screen.SetResolution(1600, 900, mode);
                }
            }
        }

        // ============================================================ SESSION
        public bool InSession => nm != null && (nm.IsListening || nm.IsClient);
        public bool IsHost => nm != null && nm.IsServer;
        /// <summary>The session runs over Steam (lobby + Steam networking) rather than IP.</summary>
        public bool UsingSteam => nm != null && steamTransport != null && nm.NetworkConfig.NetworkTransport == steamTransport;

        void PrepareCommon(NetworkTransport via = null)
        {
            LastDisconnectReason = null;
            nm.NetworkConfig.ConnectionData = Encoding.UTF8.GetBytes(GameConst.Version);
            nm.NetworkConfig.NetworkTransport = via != null ? via : transport;
        }

        /// <summary>Host over Steam: friends join through the Steam lobby, no IP or port needed.</summary>
        public bool StartSteamHost()
        {
            if (InSession || steamTransport == null) return false;
            PrepareCommon(steamTransport);
            Offline = false;
            if (nm.StartHost()) return true;
            nm.NetworkConfig.NetworkTransport = transport;
            GameUI.I?.ShowError(Loc.S("Could not start the Steam server. Is Steam running?", "Steam sunucusu başlatılamadı. Steam açık mı?"));
            return false;
        }

        /// <summary>Join a Steam host (the lobby owner) over Steam networking.</summary>
        public bool StartSteamClient(CSteamID host)
        {
            if (InSession || steamTransport == null) return false;
            PrepareCommon(steamTransport);
            Offline = false;
            steamTransport.HostId = host;
            if (nm.StartClient()) return true;
            nm.NetworkConfig.NetworkTransport = transport;
            GameUI.I?.ShowError(Loc.S("Could not start the Steam connection.", "Steam bağlantısı başlatılamadı."));
            return false;
        }

        public void StartOffline()
        {
            if (InSession) return;
            PrepareCommon();
            Offline = true;
            ushort port = (ushort)UnityEngine.Random.Range(40000, 60000);
            transport.SetConnectionData("127.0.0.1", port, "127.0.0.1");
            if (!nm.StartHost()) { Offline = false; GameUI.I?.ShowError(Loc.S("Could not start the game.", "Oyun başlatılamadı.")); }
        }

        public void StartHost(ushort port)
        {
            if (InSession) return;
            PrepareCommon();
            Offline = false;
            transport.SetConnectionData("127.0.0.1", port, loopbackOnly ? "127.0.0.1" : "0.0.0.0");
            if (!nm.StartHost()) GameUI.I?.ShowError(Loc.S("Could not open the server. Port may be in use: ", "Sunucu açılamadı. Port kullanımda olabilir: ") + port);
        }

        public void StartClient(string ip, ushort port)
        {
            if (InSession) return;
            PrepareCommon();
            Offline = false;
            ip = string.IsNullOrWhiteSpace(ip) ? "127.0.0.1" : ip.Trim();
            transport.SetConnectionData(ip, port);
            if (!nm.StartClient()) GameUI.I?.ShowError(Loc.S("Could not start the connection.", "Bağlantı başlatılamadı."));
        }

        public void Leave()
        {
            if (nm != null && (nm.IsListening || nm.IsClient)) nm.Shutdown();
            StartCoroutine(AfterShutdown());
        }

        IEnumerator AfterShutdown()
        {
            yield return null;
            while (nm != null && nm.ShutdownInProgress) yield return null;
            Cleanup();
            GameUI.I?.ShowMainMenu();
        }

        void Cleanup()
        {
            Offline = false;
            SteamNet.LeaveLobby();
            foreach (var b in Brawler.All.ToList()) if (b != null && b.visual != null) Destroy(b.visual.gameObject);
            Brawler.All.Clear();
            NetPlayer.All.Clear();
            NetPlayer.LocalPlayer = null;
            MatchManager.I = null;
            FxManager.ClearAll();
            ZoneVisual.ClearAll();
            ProjectileVisual.ClearAll();
            Sfx.PlayMusic(false);
        }

        void OnServerStarted()
        {
            var prefab = Resources.Load<GameObject>("Net/MatchManager");
            var go = Instantiate(prefab);
            go.GetComponent<NetworkObject>().Spawn();
            var mm = go.GetComponent<MatchManager>();
            mm.SetMode((GameMode)Mathf.Clamp(Settings.mode, 0, 4));
            mm.SetBotFill(Settings.botFill);
            mm.SetBotDifficulty((BotDifficulty)Mathf.Clamp(Settings.botDifficulty, 0, 2));
        }

        void Approval(NetworkManager.ConnectionApprovalRequest req, NetworkManager.ConnectionApprovalResponse res)
        {
            bool self = req.ClientNetworkId == NetworkManager.ServerClientId;
            string ver = req.Payload != null ? Encoding.UTF8.GetString(req.Payload) : "";
            res.CreatePlayerObject = true;
            res.Pending = false;
            if (!self && Offline) { res.Approved = false; res.Reason = Loc.S("This game is offline.", "Bu oyun çevrimdışı."); return; }
            if (ver != GameConst.Version) { res.Approved = false; res.Reason = Loc.S("Version mismatch (server ", "Sürüm uyuşmuyor (sunucu ") + GameConst.Version + ")."; return; }
            if (!self && nm.ConnectedClientsIds.Count >= GameConst.MaxPlayers) { res.Approved = false; res.Reason = Loc.S("Server is full.", "Sunucu dolu."); return; }
            res.Approved = true;
        }

        void OnClientDisconnect(ulong id)
        {
            if (quitting || nm == null) return;
            // we are a client and got disconnected (or failed to connect)
            if (!nm.IsServer && (id == nm.LocalClientId || id == NetworkManager.ServerClientId))
            {
                LastDisconnectReason = string.IsNullOrEmpty(nm.DisconnectReason) ? Loc.S("Disconnected from the server.", "Sunucuyla bağlantı kesildi.") : nm.DisconnectReason;
                StartCoroutine(ClientDropped());
            }
        }

        IEnumerator ClientDropped()
        {
            yield return null;
            if (nm.IsClient || nm.IsListening) nm.Shutdown();
            while (nm.ShutdownInProgress) yield return null;
            Cleanup();
            GameUI.I?.ShowMainMenu();
            GameUI.I?.ShowError(LastDisconnectReason);
        }

        void OnTransportFailure()
        {
            LastDisconnectReason = Loc.S("Network error.", "Ağ hatası.");
            StartCoroutine(ClientDropped());
        }

        // ============================================================ COMMAND LINE / AUTO TEST
        static string Arg(string name, string[] args)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        void ParseArgs()
        {
            var args = Environment.GetCommandLineArgs();
            shotDir = Arg("-shots", args);
            if (!string.IsNullOrEmpty(shotDir)) Directory.CreateDirectory(shotDir);
            string hero = Arg("-hero", args);
            if (hero != null && int.TryParse(hero, out int h)) Settings.hero = Mathf.Clamp(h, 0, GameConst.HeroCount - 1);
            string lang = Arg("-lang", args);
            if (lang != null) Settings.lang = lang == "tr" ? 1 : 0;
            string mode = Arg("-mode", args);
            if (mode != null && int.TryParse(mode, out int m)) Settings.mode = Mathf.Clamp(m, 0, 4);
            string wave = Arg("-wave", args);
            if (wave != null && int.TryParse(wave, out int wv)) MatchManager.StartWaveAt = Mathf.Max(1, wv);
            string diff = Arg("-diff", args);
            if (diff != null && int.TryParse(diff, out int df)) Settings.botDifficulty = Mathf.Clamp(df, 0, 2);
            string name = Arg("-name", args);
            if (name != null) Settings.playerName = name;
            autoplay = args.Contains("-autoplay");
            loopbackOnly = args.Contains("-loopback");
            string port = Arg("-port", args);
            if (port != null && ushort.TryParse(port, out ushort pp)) Settings.port = pp;
            if (args.Contains("-windowed")) { Settings.fullscreen = false; Screen.SetResolution(1600, 900, FullScreenMode.Windowed); }
            string quit = Arg("-quitafter", args);
            if (quit != null && float.TryParse(quit, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float q))
                StartCoroutine(QuitAfter(q));

            if (args.Contains("-autotest")) { autotest = true; StartCoroutine(AutoTest()); }
            else if (args.Contains("-autohost"))
            {
                int need = int.TryParse(Arg("-autohost", args), out int n) ? n : 2;
                StartCoroutine(AutoHost(need));
            }
            else if (args.Contains("-autojoin")) StartCoroutine(AutoJoin(Arg("-autojoin", args) ?? "127.0.0.1"));
            else if (args.Contains("-steamhost")) StartCoroutine(AutoSteamHost());
        }

        IEnumerator QuitAfter(float s)
        {
            yield return new WaitForSecondsRealtime(s);
            Debug.Log("[Ruckus] quit after " + s);
            Application.Quit();
        }

        public void Shot(string name)
        {
            if (string.IsNullOrEmpty(shotDir)) return;
            string p = Path.Combine(shotDir, name + ".png");
            ScreenCapture.CaptureScreenshot(p);
            Debug.Log("[Ruckus] screenshot " + p);
        }

        IEnumerator AutoTest()
        {
            Debug.Log("[Ruckus] AUTOTEST start");
            yield return new WaitForSecondsRealtime(2.5f);
            Shot("01_menu");
            yield return new WaitForSecondsRealtime(0.5f);
            int wantHero = Settings.hero;
            StartOffline();
            yield return new WaitForSecondsRealtime(1.5f);
            for (int h = 0; h < GameConst.HeroCount; h++)
            {
                NetPlayer.LocalPlayer?.SetHero((HeroId)h);
                GameUI.I?.RefreshLobby();
                yield return new WaitForSecondsRealtime(1.2f);
                Shot("02_lobby_" + h);
            }
            NetPlayer.LocalPlayer?.SetHero((HeroId)wantHero);
            yield return new WaitForSecondsRealtime(0.5f);
            MatchManager.I.SetMode((GameMode)Settings.mode);
            MatchManager.I.StartMatch();
            yield return new WaitForSecondsRealtime(2f);
            Shot("03_countdown");
            // the modes with the dead: also try changing hero before the fight starts
            if (ModeInfo.HasHorde(MatchManager.I.Mode)) NetPlayer.LocalPlayer?.SwapHero((HeroId)((wantHero + 1) % GameConst.HeroCount));
            yield return new WaitForSecondsRealtime(3f);
            int shots = int.TryParse(Arg("-shotcount", Environment.GetCommandLineArgs()), out int sc) ? sc : 8;
            for (int i = 0; i < shots && MatchManager.I != null && MatchManager.I.Phase != MatchPhase.Ended; i++)
            {
                yield return new WaitForSecondsRealtime(4f);
                Shot("04_match_" + i);
                LogState();
            }
            GameUI.I.forceScoreboard = true;
            yield return new WaitForSecondsRealtime(0.4f);
            Shot("05_scoreboard");
            GameUI.I.forceScoreboard = false;
            MatchManager.I.ForceEnd();
            yield return new WaitForSecondsRealtime(2.5f);
            Shot("06_end");
            yield return new WaitForSecondsRealtime(1f);
            // profile + locker screens (looks forced on, bypassing unlocks, just for the screenshots)
            Leave();
            yield return new WaitForSecondsRealtime(1.5f);
            GameUI.I.DebugMenu(3);
            yield return new WaitForSecondsRealtime(0.8f);
            Shot("07_profile");
            ushort[] demo = { Cosmetics.Pack(3, 1, 3), Cosmetics.Pack(1, 2, 2), Cosmetics.Pack(2, 4, 1) };
            for (int h = 0; h < GameConst.HeroCount; h++)
            {
                var hr = Profile.Hero(h);
                Cosmetics.Unpack(demo[h], out hr.skin, out hr.head, out hr.back);
                GameUI.I.DebugMenu(4, h);
                yield return new WaitForSecondsRealtime(2.2f);
                Shot("08_locker_" + h);
                if (h == 1)
                {
                    yield return null;
                    HeroShowcase.DebugYaw = 150f;
                    yield return new WaitForSecondsRealtime(0.4f);
                    Shot("08_locker_1_back");
                    yield return null;
                    HeroShowcase.DebugYaw = 0f;
                }
            }
            yield return null;
            GameUI.I.DebugMenu(0);
            yield return new WaitForSecondsRealtime(0.8f);
            Shot("08_menu_after");
            yield return null;
            Settings.lang = 1;
            GameUI.I.RebuildAll();
            GameUI.I.DebugMenu(3);
            yield return new WaitForSecondsRealtime(0.8f);
            Shot("09_profile_tr");
            yield return null;
            GameUI.I.DebugMenu(0);
            yield return new WaitForSecondsRealtime(0.6f);
            Shot("10_menu_tr");
            Settings.lang = 0;
            Debug.Log("[Ruckus] AUTOTEST done");
            Application.Quit();
        }

        IEnumerator AutoHost(int need)
        {
            yield return new WaitForSecondsRealtime(1.5f);
            StartHost((ushort)Settings.port);
            float t = 0;
            while (nm.ConnectedClientsIds.Count < need && t < 60f) { t += Time.unscaledDeltaTime; yield return null; }
            Debug.Log("[Ruckus] AUTOHOST clients=" + nm.ConnectedClientsIds.Count);
            yield return new WaitForSecondsRealtime(2f);
            Shot("h01_lobby");
            MatchManager.I.StartMatch();
            for (int i = 0; i < 5; i++)
            {
                yield return new WaitForSecondsRealtime(5f);
                Shot("h02_match_" + i);
                LogState();
            }
        }

        /// <summary>-steamhost: opens a Steam server and lobby by itself and logs the result (a check that Steam hosting works).</summary>
        IEnumerator AutoSteamHost()
        {
            yield return new WaitForSecondsRealtime(2f);
            SteamNet.I?.HostLobby();
            yield return new WaitForSecondsRealtime(8f);
            Debug.Log("[Ruckus] STEAMHOST steam=" + SteamNet.Available + " host=" + IsHost + " overSteam=" + UsingSteam + " lobby=" + SteamNet.InLobby);
        }

        IEnumerator AutoJoin(string ip)
        {
            yield return new WaitForSecondsRealtime(3f);
            StartClient(ip, (ushort)Settings.port);
            float t = 0;
            while (!nm.IsConnectedClient && t < 20f) { t += Time.unscaledDeltaTime; yield return null; }
            Debug.Log("[Ruckus] AUTOJOIN connected=" + nm.IsConnectedClient);
            yield return new WaitForSecondsRealtime(2f);
            Shot("c01_lobby");
            for (int i = 0; i < 6; i++)
            {
                yield return new WaitForSecondsRealtime(5f);
                Shot("c02_match_" + i);
                LogState();
            }
        }

        void LogState()
        {
            var mm = MatchManager.I;
            if (mm == null) { Debug.Log("[Ruckus] state: no match manager"); return; }
            var sb = new StringBuilder();
            sb.Append($"[Ruckus] phase={mm.Phase} A={mm.scoreANv.Value} B={mm.scoreBNv.Value} brawlers={Brawler.All.Count} fps={(1f / Mathf.Max(0.0001f, Time.smoothDeltaTime)):0}");
            foreach (var b in Brawler.All)
                sb.Append($"\n   {b.DisplayName} {b.Hero} t{b.Team} hp={b.Hp:0} st={b.staminaNv.Value:0} pos={b.transform.position} act={b.actNv.Value.Id} dead={b.IsDead}");
            Debug.Log(sb.ToString());
        }

        public static bool AutoPlay => I != null && I.autoplay;
        public static bool AutoTesting => I != null && I.autotest;
    }
}
