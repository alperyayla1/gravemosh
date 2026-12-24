using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ruckus
{
    /// <summary>All screens, built in code: main menu, join/host, settings, lobby, HUD, scoreboard, pause, end screen.</summary>
    public partial class GameUI : MonoBehaviour
    {
        public static GameUI I;
        public bool forceScoreboard;

        RectTransform root, world, menu, joinPanel, hostPanel, settingsPanel, lobby, hud, scoreboard, pause, endScreen, connecting, errorBox, flashLayer;
        Text errorText;
        bool pauseOpen, settingsOpen;
        int menuSub; // 0 none, 1 join, 2 host
        MatchPhase lastPhase = (MatchPhase)255;
        bool lastInSession;

        public bool BlocksGameplay => pauseOpen || settingsOpen;

        void Awake()
        {
            I = this;
            UIKit.Init();
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                _ = es;
            }
            BuildAll();
            ShowMainMenu();
        }

        void BuildAll()
        {
            var cgo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cgo.transform.SetParent(transform, false);
            var canvas = cgo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var sc = cgo.GetComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080);
            sc.matchWidthOrHeight = 0.5f;
            root = (RectTransform)cgo.transform;

            world = UIKit.Fill(root, "World");
            flashLayer = UIKit.Fill(root, "Flash");
            BuildHud();
            BuildLobby();
            BuildMenu();
            BuildJoin();
            BuildHost();
            BuildScoreboard();
            BuildEnd();
            BuildPause();
            BuildSettings();
            BuildConnecting();
            BuildError();
            BuildProfile();
            BuildLocker();
        }

        /// <summary>Rebuilds every screen (used after a language change).</summary>
        public void RebuildAll()
        {
            bool keepSettings = settingsOpen;
            menuHeroes.Clear(); heroCards.Clear(); modeBtns.Clear(); diffBtns.Clear(); statGauges.Clear(); abRows.Clear(); playerRows.Clear();
            killFeedRows.Clear(); anns.Clear(); dmgNums.Clear(); plates.Clear(); sbRows.Clear();
            ClearProfileRefs();
            var old = root.gameObject;
            old.SetActive(false);
            Destroy(old);
            BuildAll();
            hudHero = (HeroId)255; shownHero = (HeroId)255; lobbyDirty = true; endBuiltFor = -1;
            lastPhase = (MatchPhase)255;
            settingsOpen = keepSettings;
            Update(); // apply screen visibility now, so the fresh panels never flash for a frame
        }

        // ============================================================ PUBLIC API
        public void ShowMainMenu()
        {
            menuSub = 0;
            pauseOpen = settingsOpen = false;
            HeroShowcase.I?.SetActive(false);
            Sfx.PlayMusic(false);
        }

        public void ShowError(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return;
            errorText.text = msg;
            errorBox.gameObject.SetActive(true);
            Sfx.Play2D("ui_click", 0.6f, 0.7f);
        }

        public void OnMatchManagerSpawned() { lastPhase = (MatchPhase)255; RefreshLobby(); }
        public void OnPlayersChanged() { lobbyDirty = true; }
        public void RefreshLobby() { lobbyDirty = true; }

        public void OnMatchStarting()
        {
            pauseOpen = false;
            killFeedRows.ForEach(r => { if (r.rt) Destroy(r.rt.gameObject); });
            killFeedRows.Clear();
            hintUntil = Time.time + 22f;
        }

        // ============================================================ STATE MACHINE
        void Update()
        {
            var game = Game.I;
            var nm = NetworkManager.Singleton;
            bool inSession = game != null && game.InSession;
            var mm = MatchManager.I;
            MatchPhase phase = mm != null ? mm.Phase : MatchPhase.Lobby;

            bool showMenu = !inSession;
            bool showConnecting = inSession && (mm == null || NetPlayer.LocalPlayer == null);
            bool showLobby = inSession && !showConnecting && phase == MatchPhase.Lobby;
            bool inMatch = inSession && !showConnecting && phase != MatchPhase.Lobby;

            if (!inSession && lastInSession) { pauseOpen = false; settingsOpen = false; }
            lastInSession = inSession;

            if (inSession && mm != null && phase != lastPhase)
            {
                OnPhaseChanged(lastPhase, phase);
                lastPhase = phase;
            }

            SetActive(menu, showMenu && menuSub == 0);
            SetActive(joinPanel, showMenu && menuSub == 1);
            SetActive(hostPanel, showMenu && menuSub == 2);
            SetActive(connecting, showConnecting);
            SetActive(lobby, showLobby);
            SetActive(hud, inMatch && phase != MatchPhase.Ended);
            SetActive(world, inMatch);
            SetActive(endScreen, inMatch && phase == MatchPhase.Ended);
            bool sb = inMatch && phase != MatchPhase.Ended && !pauseOpen && (forceScoreboard || (Input.GetKey(KeyCode.Tab) && !settingsOpen));
            SetActive(scoreboard, sb || (inMatch && phase == MatchPhase.Ended));
            SetActive(pause, inMatch && pauseOpen && !settingsOpen);
            SetActive(settingsPanel, settingsOpen);
            SetActive(profilePanel, showMenu && menuSub == 3);
            SetActive(lockerPanel, showMenu && menuSub == 4);

            HeroShowcase.I?.SetActive(showLobby || (showMenu && menuSub == 4));

            // escape handling
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (errorBox.gameObject.activeSelf) errorBox.gameObject.SetActive(false);
                else if (settingsOpen) CloseSettings();
                else if (inMatch && phase != MatchPhase.Ended) pauseOpen = !pauseOpen;
                else if (showMenu && menuSub != 0) menuSub = 0;
            }

            if (showMenu) UpdateMenu();
            if (showMenu && menuSub == 3) UpdateProfile();
            if (showMenu && menuSub == 4) UpdateLocker();
            TickRecord();
            if (showLobby) UpdateLobby();
            if (inMatch)
            {
                if (phase != MatchPhase.Ended) UpdateHud(mm);
                UpdateWorld(mm);
                if (scoreboard.gameObject.activeSelf) UpdateScoreboard(mm);
                if (phase == MatchPhase.Ended) UpdateEnd(mm);
            }
            UpdateAnnouncements();
            UpdateFlash();
        }

        static void SetActive(Component c, bool on)
        {
            if (c != null && c.gameObject.activeSelf != on) c.gameObject.SetActive(on);
        }

        void OnPhaseChanged(MatchPhase from, MatchPhase to)
        {
            switch (to)
            {
                case MatchPhase.Lobby:
                    Sfx.PlayMusic(false);
                    lobbyDirty = true;
                    break;
                case MatchPhase.Countdown:
                    lastCount = -1;
                    break;
                case MatchPhase.Playing:
                    Sfx.Play2D("go", 0.9f);
                    break;
                case MatchPhase.Ended:
                {
                    var mm = MatchManager.I;
                    var local = MatchManager.Local;
                    int w = mm.winnerNv.Value;
                    bool won = local != null && w >= 0 && local.Team == w;
                    Sfx.Play2D(won ? "victory" : "defeat", 0.9f);
                    Sfx.PlayMusic(false);
                    endBuiltFor = -1;
                    ScheduleRecord();
                    ShowReward();
                    break;
                }
            }
        }

        // ============================================================ MENU
        InputField nameField;
        readonly List<Image> menuHeroes = new List<Image>();

        void BuildMenu()
        {
            menu = UIKit.Fill(root, "Menu");
            var grad = UIKit.FillImg(menu, "grad", new Color(0.02f, 0.015f, 0.02f, 0.94f), UIKit.HGrad);
            grad.rectTransform.anchorMax = new Vector2(0.62f, 1f);
            grad.rectTransform.localScale = new Vector3(-1, 1, 1);
            var bottom = UIKit.FillImg(menu, "bottomGrad", new Color(0.02f, 0.015f, 0.02f, 0.88f), UIKit.VGrad);
            bottom.rectTransform.anchorMax = new Vector2(1f, 0.3f);
            bottom.rectTransform.localScale = new Vector3(1, -1, 1);

            // hero lineup (key art)
            var heroes = new[] { HeroId.Voltaj, HeroId.Tokmak, HeroId.Siren };
            for (int i = 0; i < heroes.Length; i++)
            {
                float x = -60 - (heroes.Length - 1 - i) * 270;
                bool center = heroes[i] == HeroId.Tokmak;
                var im = UIKit.Img(menu, "hero" + i, new Vector2(1, 0), new Vector2(1, 0), new Vector2(x, -10 + (center ? 0 : 20)),
                                   center ? new Vector2(400, 600) : new Vector2(330, 495), Color.white, UIKit.HeroFull(heroes[i]), false);
                im.preserveAspect = true;
                menuHeroes.Add(im);
            }
            // centre hero behind the others
            menuHeroes[1].transform.SetSiblingIndex(menuHeroes[0].transform.GetSiblingIndex());

            var logo = UIKit.Img(menu, "logo", new Vector2(0, 1), new Vector2(0, 1), new Vector2(60, -70), new Vector2(780, 210), Color.white, UIKit.TexSprite("UI/Logo"), false);
            logo.preserveAspect = true;
            logo.preserveAspect = true;

            UIKit.Txt(menu, "nameLbl", Loc.S("PLAYER NAME", "OYUNCU ADI"), 22, UIKit.TextDim, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(110, -372), new Vector2(400, 30), FontStyle.Bold);
            nameField = UIKit.Input(menu, "name", Game.Settings.playerName, Loc.S("Type your name...", "Adını yaz..."), new Vector2(0, 1), new Vector2(0, 1), new Vector2(110, -404), new Vector2(460, 58), 28);
            nameField.onEndEdit.AddListener(v =>
            {
                v = v.Trim();
                if (v.Length > 0) { Game.Settings.playerName = v; Game.SaveSettings(); }
            });

            float y = -486;
            void B(string label, UnityEngine.Events.UnityAction a, Color acc)
            {
                var b = UIKit.Button(menu, label, label, new Vector2(0, 1), new Vector2(0, 1), new Vector2(110, y), new Vector2(520, 64), a, null, 30, acc, true);
                b.accent.color = acc;
                y -= 76;
            }
            B(Loc.S("QUICK MATCH  (BOTS)", "HIZLI OYUN  (BOTLARLA)"), () => { SaveName(); Game.I.StartOffline(); }, UIKit.Yellow);
            B(Loc.S("HOST GAME", "SUNUCU KUR"), () => { SaveName(); menuSub = 2; }, UIKit.Pink);
            B(Loc.S("JOIN GAME", "SUNUCUYA KATIL"), () => { SaveName(); menuSub = 1; }, UIKit.Cyan);
            B(Loc.S("PROFILE & LEAGUE", "PROFİL & LİG"), () => { SaveName(); profileDirty = true; menuSub = 3; }, UIKit.Yellow);
            B(Loc.S("LOCKER", "DOLAP"), () => { SaveName(); lockerHero = Game.Settings.hero; lockerDirty = true; menuSub = 4; }, UIKit.Pink);
            B(Loc.S("SETTINGS", "AYARLAR"), OpenSettings, UIKit.TextDim);
            B(Loc.S("QUIT", "ÇIKIŞ"), () => { Application.Quit(); }, UIKit.Red);

            UIKit.Txt(menu, "footer", "v" + GameConst.Version,
                      18, new Color(1, 1, 1, 0.45f), TextAnchor.LowerLeft, new Vector2(0, 0), new Vector2(0, 0), new Vector2(30, 18), new Vector2(1400, 30));
        }

        void SaveName()
        {
            string v = nameField.text.Trim();
            if (v.Length > 0) Game.Settings.playerName = v;
            Game.SaveSettings();
        }

        void UpdateMenu()
        {
            float t = Time.time;
            for (int i = 0; i < menuHeroes.Count; i++)
            {
                var rt = menuHeroes[i].rectTransform;
                rt.localScale = Vector3.one * (1f + Mathf.Sin(t * 1.3f + i * 1.1f) * 0.008f);
            }
        }

        // ============================================================ JOIN / HOST
        InputField ipField, portField, hostPortField;
        Text hostInfo;

        RectTransform Modal(string name, string title, Vector2 size, Color accent)
        {
            var m = UIKit.Fill(root, name);
            var dim = m.gameObject.AddComponent<Image>();
            dim.color = new Color(0, 0, 0, 0.55f);
            var box = UIKit.Img(m, "box", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size, UIKit.Dark2, UIKit.Rounded);
            UIKit.Img(box.transform, "top", new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(size.x, 8), accent, UIKit.RoundedSmall);
            UIKit.Txt(box.transform, "title", title, 46, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(size.x - 40, 64), FontStyle.Bold, true);
            return (RectTransform)box.transform;
        }

        void BuildJoin()
        {
            var box = Modal("Join", Loc.S("JOIN GAME", "SUNUCUYA KATIL"), new Vector2(760, 660), UIKit.Cyan);
            joinPanel = (RectTransform)box.parent;
            UIKit.Txt(box, "ipl", Loc.S("SERVER IP ADDRESS", "SUNUCU IP ADRESİ"), 22, UIKit.TextDim, TextAnchor.MiddleLeft, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-40, -120), new Vector2(560, 30), FontStyle.Bold);
            ipField = UIKit.Input(box, "ip", Game.Settings.lastIp, Loc.S("e.g. 192.168.1.20", "örn. 192.168.1.20"), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-70, -154), new Vector2(500, 60));
            UIKit.Txt(box, "pl", "PORT", 22, UIKit.TextDim, TextAnchor.MiddleLeft, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(255, -120), new Vector2(140, 30), FontStyle.Bold);
            portField = UIKit.Input(box, "port", Game.Settings.port.ToString(), "7777", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(255, -154), new Vector2(140, 60));
            UIKit.Txt(box, "info", Loc.S("On the same network enter the host's local IP; over the internet enter its\npublic IP (the host must forward the port).", "Aynı ağdaysanız sunucunun yerel IP adresini, internetten bağlanıyorsanız\nsunucunun genel IP adresini girin (sunucu tarafında port yönlendirmesi gerekir)."),
                      19, new Color(1, 1, 1, 0.6f), TextAnchor.UpperCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -240), new Vector2(680, 70));
            // Steam: an invite joins by itself; the lobby code is the fallback when the overlay is off
            UIKit.Txt(box, "sl", Loc.S("STEAM LOBBY CODE", "STEAM LOBİ KODU"), 22, UIKit.TextDim, TextAnchor.MiddleLeft, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-40, -330), new Vector2(560, 30), FontStyle.Bold);
            var codeField = UIKit.Input(box, "code", "", Loc.S("paste the code your friend sent", "arkadaşının gönderdiği kodu yapıştır"), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-70, -364), new Vector2(500, 60), 22);
            var steamJoin = UIKit.Button(box, "steamJoin", Loc.S("JOIN", "KATIL"), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(255, -364), new Vector2(140, 60), () =>
            {
                if (SteamNet.I == null || !SteamNet.I.JoinByCode(codeField.text)) ShowError(Loc.S("That is not a lobby code.", "Bu bir lobi kodu değil."));
            }, new Color(0.1f, 0.14f, 0.22f, 0.95f), 26, UIKit.Cyan);
            steamJoin.button.interactable = SteamNet.Available;
            UIKit.Txt(box, "sinfo", SteamNet.Available
                          ? Loc.S("Got a Steam invite? Just accept it: the game connects by itself.", "Steam'den davet aldıysan kabul etmen yeterli, oyun kendiliğinden bağlanır.")
                          : Loc.S("Steam must be running to join over Steam.", "Steam ile katılmak için Steam açık olmalı."),
                      19, new Color(1, 1, 1, 0.6f), TextAnchor.UpperCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -440), new Vector2(680, 50));
            UIKit.Button(box, "connect", Loc.S("CONNECT", "BAĞLAN"), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(130, 40), new Vector2(320, 74), () =>
            {
                Game.Settings.lastIp = ipField.text.Trim();
                if (ushort.TryParse(portField.text.Trim(), out var p)) Game.Settings.port = p;
                Game.SaveSettings();
                Game.I.StartClient(Game.Settings.lastIp, (ushort)Game.Settings.port);
            }, new Color(0.12f, 0.1f, 0.1f, 0.95f), 32, UIKit.Cyan);
            UIKit.Button(box, "back", Loc.S("BACK", "GERİ"), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-180, 40), new Vector2(240, 74), () => menuSub = 0, null, 28);
        }

        void BuildHost()
        {
            var box = Modal("Host", Loc.S("HOST GAME", "SUNUCU KUR"), new Vector2(760, 640), UIKit.Pink);
            hostPanel = (RectTransform)box.parent;
            UIKit.Txt(box, "pl", "PORT", 22, UIKit.TextDim, TextAnchor.MiddleLeft, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-150, -120), new Vector2(300, 30), FontStyle.Bold);
            hostPortField = UIKit.Input(box, "port", Game.Settings.port.ToString(), "7777", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-150, -154), new Vector2(300, 60));
            hostInfo = UIKit.Txt(box, "info", "", 20, new Color(1, 1, 1, 0.7f), TextAnchor.UpperCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -235), new Vector2(680, 140));
            var steamHost = UIKit.Button(box, "steam", SteamNet.Available ? Loc.S("HOST ON STEAM  (INVITE FRIENDS)", "STEAM İLE KUR  (ARKADAŞ DAVETİ)") : Loc.S("STEAM IS NOT RUNNING", "STEAM AÇIK DEĞİL"),
                                         new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 134), new Vector2(620, 70), () => SteamNet.I?.HostLobby(),
                                         new Color(0.1f, 0.14f, 0.22f, 0.95f), 26, UIKit.Cyan);
            steamHost.button.interactable = SteamNet.Available;
            UIKit.Button(box, "start", Loc.S("START SERVER", "SUNUCUYU BAŞLAT"), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(130, 40), new Vector2(360, 74), () =>
            {
                if (ushort.TryParse(hostPortField.text.Trim(), out var p)) Game.Settings.port = p;
                Game.SaveSettings();
                Game.I.StartHost((ushort)Game.Settings.port);
            }, new Color(0.45f, 0.05f, 0.09f, 0.95f), 30, UIKit.Pink);
            UIKit.Button(box, "back", Loc.S("BACK", "GERİ"), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-200, 40), new Vector2(220, 74), () => menuSub = 0, null, 28);
            hostInfo.text = Loc.S("Local IP: ", "Yerel IP: ") + LocalIps() + Loc.S("\nFriends can join with this address and port. To play over the internet,\nforward this UDP port to your PC. Up to 4 players.", "\nArkadaşların bu adrese ve porta bağlanabilir. İnternet üzerinden oynamak için\nmodeminde bu portu (UDP) bilgisayarına yönlendirmen gerekir. En fazla 4 oyuncu.");
        }

        public static string LocalIps()
        {
            try
            {
                var ips = System.Net.Dns.GetHostEntry(System.Net.Dns.GetHostName()).AddressList
                    .Where(a => a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && !System.Net.IPAddress.IsLoopback(a))
                    .Select(a => a.ToString()).Take(3).ToArray();
                return ips.Length > 0 ? string.Join(", ", ips) : "127.0.0.1";
            }
            catch { return "?"; }
        }

        // ============================================================ CONNECTING / ERROR
        void BuildConnecting()
        {
            var box = Modal("Connecting", Loc.S("CONNECTING...", "BAĞLANIYOR..."), new Vector2(600, 260), UIKit.Yellow);
            connecting = (RectTransform)box.parent;
            UIKit.Button(box, "cancel", Loc.S("CANCEL", "VAZGEÇ"), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 36), new Vector2(260, 68), () => Game.I.Leave(), null, 28);
        }

        void BuildError()
        {
            var box = Modal("Error", Loc.S("WARNING", "UYARI"), new Vector2(720, 320), UIKit.Red);
            errorBox = (RectTransform)box.parent;
            errorText = UIKit.Txt(box, "msg", "", 26, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(640, 120));
            UIKit.Button(box, "ok", Loc.S("OK", "TAMAM"), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 32), new Vector2(240, 66), () => errorBox.gameObject.SetActive(false), null, 28);
            errorBox.gameObject.SetActive(false);
        }

        // ============================================================ SETTINGS
        UIKit.Btn[] qualityBtns;
        UIKit.Btn fullscreenBtn, invertBtn, langBtn;

        public void OpenSettings() { settingsOpen = true; }
        void CloseSettings() { settingsOpen = false; Game.SaveSettings(); }

        void BuildSettings()
        {
            var box = Modal("Settings", Loc.S("SETTINGS", "AYARLAR"), new Vector2(900, 880), UIKit.Cyan);
            settingsPanel = (RectTransform)box.parent;
            var s = Game.Settings;
            float y = -110;
            string Pct(float v) => Mathf.RoundToInt(v * 100) + "%";
            UIKit.SliderField(box, Loc.S("Master", "Ana Ses"), 0, 1, s.master, new Vector2(0, y), 780, Pct, v => { s.master = v; Game.ApplySettings(); }); y -= 66;
            UIKit.SliderField(box, Loc.S("Music", "Müzik"), 0, 1, s.music, new Vector2(0, y), 780, Pct, v => { s.music = v; }); y -= 66;
            UIKit.SliderField(box, Loc.S("Effects", "Efektler"), 0, 1, s.sfx, new Vector2(0, y), 780, Pct, v => { s.sfx = v; }); y -= 66;
            UIKit.SliderField(box, Loc.S("Mouse Sensitivity", "Fare Hassasiyeti"), 0.2f, 3f, s.sensitivity, new Vector2(0, y), 780, v => v.ToString("0.0"), v => { s.sensitivity = v; }); y -= 66;
            UIKit.SliderField(box, Loc.S("Field of View", "Görüş Alanı"), 55, 90, s.fov, new Vector2(0, y), 780, v => Mathf.RoundToInt(v) + "°", v => { s.fov = v; }); y -= 86;

            UIKit.Txt(box, "ql", Loc.S("GRAPHICS", "GRAFİK"), 26, Color.white, TextAnchor.MiddleLeft, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-240, y), new Vector2(300, 50), FontStyle.Bold);
            string[] qn = { Loc.S("LOW", "DÜŞÜK"), Loc.S("MEDIUM", "ORTA"), Loc.S("HIGH", "YÜKSEK") };
            qualityBtns = new UIKit.Btn[3];
            for (int i = 0; i < 3; i++)
            {
                int q = i;
                qualityBtns[i] = UIKit.Button(box, "q" + i, qn[i], new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-10 + i * 165, y), new Vector2(155, 54),
                                              () => { s.quality = q; Game.ApplySettings(); RefreshSettingsButtons(); }, null, 22);
            }
            y -= 80;
            fullscreenBtn = UIKit.Button(box, "fs", "", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-200, y), new Vector2(360, 58),
                                         () => { s.fullscreen = !s.fullscreen; Game.ApplySettings(); RefreshSettingsButtons(); }, null, 24);
            invertBtn = UIKit.Button(box, "inv", "", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(200, y), new Vector2(360, 58),
                                     () => { s.invertY = !s.invertY; RefreshSettingsButtons(); }, null, 24);
            y -= 80;
            langBtn = UIKit.Button(box, "lang", "", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(760, 58), () =>
            {
                s.lang = s.lang == 1 ? 0 : 1;
                s.langChosen = true;
                Game.SaveSettings();
                RebuildAll();
            }, null, 24, UIKit.Pink);
            UIKit.Button(box, "back", Loc.S("OK", "TAMAM"), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(280, 70), CloseSettings, new Color(0.12f, 0.1f, 0.1f, 0.95f), 30, UIKit.Cyan);
            UIKit.Txt(box, "credits", Loc.S("Music: nene (CC0), Zander Noriega (CC-BY 3.0)   •   Sounds: Kenney (CC0)   •   Fonts: Pirata One, Barlow (OFL)",
                                            "Müzik: nene (CC0), Zander Noriega (CC-BY 3.0)   •   Ses: Kenney (CC0)   •   Yazı tipi: Pirata One, Barlow (OFL)"),
                      14, new Color(1, 1, 1, 0.4f), TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 10), new Vector2(860, 22));
            RefreshSettingsButtons();
        }

        void RefreshSettingsButtons()
        {
            var s = Game.Settings;
            for (int i = 0; i < 3; i++) qualityBtns[i].SetSelected(s.quality == i, UIKit.Cyan);
            fullscreenBtn.label.text = Loc.S("FULLSCREEN: ", "TAM EKRAN: ") + (s.fullscreen ? Loc.S("ON", "AÇIK") : Loc.S("OFF", "KAPALI"));
            invertBtn.label.text = Loc.S("INVERT Y: ", "Y EKSENİ TERS: ") + (s.invertY ? Loc.S("ON", "AÇIK") : Loc.S("OFF", "KAPALI"));
            if (langBtn != null) langBtn.label.text = Loc.S("LANGUAGE:  ENGLISH   (click for Türkçe)", "DİL:  TÜRKÇE   (English için tıkla)");
        }

        // ============================================================ PAUSE
        UIKit.Btn pauseEndBtn, pauseLobbyBtn;

        void BuildPause()
        {
            var box = Modal("Pause", Loc.S("PAUSED", "DURAKLAT"), new Vector2(560, 600), UIKit.Pink);
            pause = (RectTransform)box.parent;
            float y = -120;
            UIKit.Button(box, "resume", Loc.S("RESUME", "DEVAM ET"), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(420, 70), () => pauseOpen = false, null, 30, UIKit.Green); y -= 84;
            UIKit.Button(box, "settings", Loc.S("SETTINGS", "AYARLAR"), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(420, 70), OpenSettings, null, 30, UIKit.Cyan); y -= 84;
            pauseEndBtn = UIKit.Button(box, "end", Loc.S("END MATCH", "MAÇI BİTİR"), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(420, 70),
                                       () => { MatchManager.I?.ForceEnd(); pauseOpen = false; }, null, 30, UIKit.Yellow); y -= 84;
            pauseLobbyBtn = UIKit.Button(box, "lobby", Loc.S("BACK TO LOBBY", "LOBİYE DÖN"), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(420, 70),
                                         () => { MatchManager.I?.ReturnToLobby(); pauseOpen = false; }, null, 30, UIKit.Pink); y -= 84;
            UIKit.Button(box, "leave", Loc.S("LEAVE", "AYRIL"), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(420, 70),
                         () => { pauseOpen = false; Game.I.Leave(); }, null, 30, UIKit.Red);
        }

        void LateUpdate()
        {
            if (pause.gameObject.activeSelf)
            {
                bool host = Game.I != null && Game.I.IsHost;
                pauseEndBtn.SetInteractable(host);
                pauseLobbyBtn.SetInteractable(host);
            }
        }
    }
}
