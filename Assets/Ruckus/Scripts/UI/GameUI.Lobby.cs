using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Ruckus
{
    public partial class GameUI
    {
        bool lobbyDirty = true;
        float lobbyRefresh;
        readonly List<UIKit.Btn> heroCards = new List<UIKit.Btn>();
        readonly List<UIKit.Btn> modeBtns = new List<UIKit.Btn>();
        readonly List<UIKit.Btn> diffBtns = new List<UIKit.Btn>();
        UIKit.Btn botBtn, startBtn, teamBtn, readyBtn;
        Text lobbyModeTitle, lobbyModeDesc, lobbyHostInfo, heroName, heroTitle, heroRole, heroDesc;
        UIKit.Btn steamInviteBtn, steamCodeBtn;
        float codeCopiedUntil;
        Image heroRoleBg;
        readonly List<(Image fill, Text val)> statGauges = new List<(Image, Text)>();
        // every ability is listed with what it does, no hovering needed
        class AbRow { public Image icon, frame; public Text name, desc; public readonly List<(Image g, Text t)> chips = new List<(Image, Text)>(); }
        readonly List<AbRow> abRows = new List<AbRow>();
        readonly List<(RectTransform rt, Image bg, Image face, Text name, Text info, Image team)> playerRows = new List<(RectTransform, Image, Image, Text, Text, Image)>();
        RectTransform rightPanel;
        HeroId shownHero = (HeroId)255;
        float looksSentAt = -10;

        static string Num(float v)
        {
            if (Mathf.Abs(v - Mathf.Round(v)) < 0.001f) return v.ToString("0");
            return v.ToString(Mathf.Abs(v * 10f - Mathf.Round(v * 10f)) < 0.01f ? "0.0" : "0.00");
        }

        /// <summary>The numbers of an ability as glyph chips, most important first (at most 4).</summary>
        static List<(string g, string t)> AbilityChips(AbilityInfo a, bool evade)
        {
            var chips = new List<(string g, string t)>();
            string sec = Loc.S("s", "sn");
            if (evade)
            {
                chips.Add(("speed", "×" + Num(GameConst.SprintMul)));
                chips.Add(("armor", "0.26" + sec));
                if (a.dmg > 0) chips.Add(("damage", Num(a.dmg)));
                if (a.knock) chips.Add(("knock", ""));
                return chips;
            }
            if (a.cooldown > 0) chips.Add(("clock", Num(a.cooldown) + sec));
            if (a.charge > 0) chips.Add(("charge", Num(a.charge) + sec));
            if (a.dmg > 0) chips.Add(("damage", a.dmgMax > a.dmg ? Num(a.dmg) + "-" + Num(a.dmgMax) : Num(a.dmg)));
            if (a.stun > 0) chips.Add(("stun", Num(Mathf.Max(a.stun, a.stunMax)) + sec));
            if (a.range > 0) chips.Add(("range", Num(a.range) + "m"));
            if (a.knock) chips.Add(("knock", ""));
            if (chips.Count > 4) chips.RemoveRange(4, chips.Count - 4);
            return chips;
        }

        void BuildLobby()
        {
            lobby = UIKit.Fill(root, "Lobby");
            var leftGrad = UIKit.FillImg(lobby, "lg", new Color(0.02f, 0.015f, 0.02f, 0.88f), UIKit.HGrad);
            leftGrad.rectTransform.anchorMax = new Vector2(0.32f, 1);
            leftGrad.rectTransform.localScale = new Vector3(-1, 1, 1);
            var rightGrad = UIKit.FillImg(lobby, "rg", new Color(0.02f, 0.01f, 0.06f, 0.88f), UIKit.HGrad);
            rightGrad.rectTransform.anchorMin = new Vector2(0.58f, 0);

            // top bar
            var logo = UIKit.Img(lobby, "logo", new Vector2(0, 1), new Vector2(0, 1), new Vector2(30, -14), new Vector2(300, 110), Color.white, UIKit.TexSprite("UI/Logo"), false);
            logo.preserveAspect = true;
            lobbyModeTitle = UIKit.Txt(lobby, "modeTitle", "", 44, UIKit.Yellow, TextAnchor.UpperCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-60, -22), new Vector2(900, 60), FontStyle.Bold, true);
            lobbyModeDesc = UIKit.Txt(lobby, "modeDesc", "", 24, Color.white, TextAnchor.UpperCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-60, -76), new Vector2(900, 34), FontStyle.Normal, true);
            UIKit.Button(lobby, "leave", Loc.S("LEAVE", "AYRIL"), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-30, -26), new Vector2(180, 60), () => Game.I.Leave(), null, 26, UIKit.Red);
            // Steam lobby: the invite window, and the lobby code for when the overlay does not open
            steamInviteBtn = UIKit.Button(lobby, "steamInvite", Loc.S("INVITE (STEAM)", "DAVET ET (STEAM)"), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-224, -26), new Vector2(260, 60),
                                          () => SteamNet.I?.Invite(), new Color(0.1f, 0.14f, 0.22f, 0.95f), 22, UIKit.Cyan);
            steamCodeBtn = UIKit.Button(lobby, "steamCode", "", new Vector2(1, 1), new Vector2(1, 1), new Vector2(-30, -96), new Vector2(454, 44),
                                        () => { SteamNet.I?.CopyCode(); codeCopiedUntil = Time.unscaledTime + 2.5f; lobbyDirty = true; }, null, 18);
            steamInviteBtn.rt.gameObject.SetActive(false);
            steamCodeBtn.rt.gameObject.SetActive(false);

            // hero cards (left)
            UIKit.Txt(lobby, "pick", Loc.S("CHOOSE YOUR HERO", "KAHRAMANINI SEÇ"), 30, Color.white, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -150), new Vector2(480, 40), FontStyle.Bold, true);
            for (int i = 0; i < HeroDB.All.Length; i++)
            {
                var def = HeroDB.All[i];
                int idx = i;
                var card = UIKit.Button(lobby, "hero" + i, "", new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -200 - i * 118), new Vector2(470, 106),
                                        () => { NetPlayer.LocalPlayer?.SetHero((HeroId)idx); lobbyDirty = true; }, new Color(0.07f, 0.06f, 0.065f, 0.94f), 20, def.color);
                card.label.gameObject.SetActive(false);
                var face = UIKit.Img(card.rt, "face", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(92, 92), Color.white, UIKit.HeroFace(def.id), false);
                face.preserveAspect = true;
                UIKit.Txt(card.rt, "name", def.name, 34, def.color, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(124, 16), new Vector2(330, 44), FontStyle.Bold, true);
                UIKit.Txt(card.rt, "role", def.role + "  •  " + def.title, 19, UIKit.TextDim, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(126, -22), new Vector2(330, 30));
                heroCards.Add(card);
            }

            // player list under hero cards
            UIKit.Txt(lobby, "plTitle", Loc.S("PLAYERS", "OYUNCULAR"), 24, UIKit.TextDim, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -800), new Vector2(300, 30), FontStyle.Bold);
            teamBtn = UIKit.Button(lobby, "team", Loc.S("SWITCH TEAM", "TAKIM DEĞİŞTİR"), new Vector2(0, 1), new Vector2(0, 1), new Vector2(300, -796), new Vector2(210, 40), () =>
            {
                var lp = NetPlayer.LocalPlayer;
                if (lp != null) lp.SetTeam(1 - lp.teamNv.Value);
            }, null, 18);
            for (int i = 0; i < GameConst.MaxPlayers; i++)
            {
                int col = i / 2, row = i % 2;
                var rt = UIKit.Box(lobby, "pl" + i, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(36 + col * 290, -846 - row * 52), new Vector2(282, 46));
                var bg = rt.gameObject.AddComponent<Image>();
                bg.sprite = UIKit.RoundedSmall; bg.type = Image.Type.Sliced; bg.color = new Color(0.07f, 0.06f, 0.065f, 0.92f);
                var team = UIKit.Img(rt, "team", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(6, 38), Color.white, UIKit.RoundedSmall);
                var face = UIKit.Img(rt, "face", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(40, 40), Color.white, null, false);
                face.preserveAspect = true;
                var name = UIKit.Txt(rt, "name", "", 19, Color.white, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(56, 8), new Vector2(220, 26), FontStyle.Bold);
                name.horizontalOverflow = HorizontalWrapMode.Overflow;
                var info = UIKit.Txt(rt, "info", "", 15, UIKit.TextDim, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(56, -12), new Vector2(222, 20));
                info.horizontalOverflow = HorizontalWrapMode.Overflow;
                playerRows.Add((rt, bg, face, name, info, team));
            }

            // right panel: hero details
            rightPanel = UIKit.Box(lobby, "right", new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-40, -110), new Vector2(700, 840));
            var rpBg = UIKit.FillImg(rightPanel, "bg", new Color(0.03f, 0.02f, 0.07f, 0.78f), UIKit.Rounded);
            rpBg.rectTransform.offsetMin = new Vector2(-22, -6); rpBg.rectTransform.offsetMax = new Vector2(22, 14);
            var tb = UIKit.Img(lobby, "titleBg", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-60, -12), new Vector2(940, 136), new Color(0.03f, 0.02f, 0.07f, 0.72f), UIKit.Rounded);
            tb.transform.SetSiblingIndex(lobbyModeTitle.transform.GetSiblingIndex());
            heroRoleBg = UIKit.Img(rightPanel, "roleBg", new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -6), new Vector2(170, 36), Color.white, UIKit.Slant);
            heroRole = UIKit.Txt(heroRoleBg.transform, "role", "", 20, Color.black, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(170, 36), FontStyle.Bold, false, false);
            heroName = UIKit.Txt(rightPanel, "name", "", 84, Color.white, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(-4, -40), new Vector2(700, 100), FontStyle.Bold, true);
            heroTitle = UIKit.Txt(rightPanel, "title", "", 28, Color.white, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -132), new Vector2(700, 40), FontStyle.Normal, true);
            // stats: glyph + word + bar (+ the number where there is one)
            string[] sg = { "hp", "power", "speed", "range", "armor", "stun" };
            string[] sl = { Loc.S("HEALTH", "CAN"), Loc.S("POWER", "GÜÇ"), Loc.S("SPEED", "HIZ"), Loc.S("RANGE", "MENZİL"), Loc.S("ARMOR", "ZIRH"), Loc.S("STUN", "SERSEMLETME") };
            for (int i = 0; i < sg.Length; i++)
            {
                float gx = (i % 2) * 352, gy = -178 - (i / 2) * 42;
                var gi = UIKit.Img(rightPanel, "sg" + i, new Vector2(0, 1), new Vector2(0, 1), new Vector2(gx, gy), new Vector2(32, 32), Color.white, UIKit.Glyph(sg[i]), false);
                gi.preserveAspect = true;
                UIKit.Txt(rightPanel, "sl" + i, sl[i], 16, new Color(0.86f, 0.82f, 0.76f), TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(gx + 38, gy - 2), new Vector2(124, 28), FontStyle.Bold);
                var bar = UIKit.MakeBar(rightPanel, "sb" + i, new Vector2(0, 1), new Vector2(0, 1), new Vector2(gx + 164, gy - 8), new Vector2(118, 16), Color.white, false);
                var val = UIKit.Txt(rightPanel, "sv" + i, "", 20, Color.white, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(gx + 290, gy - 2), new Vector2(62, 28), FontStyle.Bold);
                statGauges.Add((bar.fill, val));
            }
            // abilities: one row each (icon + key, name, numbers, what it does)
            string[] keys = { Loc.S("PASSIVE", "PASİF"), Loc.S("LMB", "SOL TIK"), Loc.S("RMB", "SAĞ TIK"), "SHIFT", "R" };
            for (int i = 0; i < 5; i++)
            {
                float ry = -310 - i * 106;
                var row = new AbRow();
                var bg = UIKit.Img(rightPanel, "abBg" + i, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, ry), new Vector2(694, 100), new Color(0.06f, 0.05f, 0.055f, 0.88f), UIKit.Rounded);
                var bt0 = bg.transform;
                row.frame = UIKit.Img(bt0, "f", new Vector2(0, 1), new Vector2(0, 1), new Vector2(6, -6), new Vector2(88, 88), Color.white, UIKit.Rounded);
                row.icon = UIKit.Img(bt0, "i", new Vector2(0, 1), new Vector2(0, 1), new Vector2(10, -10), new Vector2(80, 80), Color.white, null, false);
                var kb = UIKit.Img(bt0, "kb", new Vector2(0, 1), new Vector2(0, 1), new Vector2(6, -74), new Vector2(88, 20), new Color(0, 0, 0, 0.8f), UIKit.Rounded);
                UIKit.Txt(kb.transform, "k", keys[i], 13, UIKit.Yellow, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(88, 20), FontStyle.Bold);
                row.name = UIKit.Txt(bt0, "n", "", 23, Color.white, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(106, -4), new Vector2(262, 32), FontStyle.Bold, true);
                row.desc = UIKit.Txt(bt0, "d", "", 16, new Color(0.86f, 0.83f, 0.78f), TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(106, -36), new Vector2(578, 60));
                row.desc.resizeTextForBestFit = true; row.desc.resizeTextMinSize = 12; row.desc.resizeTextMaxSize = 16;
                for (int c = 0; c < 4; c++)
                {
                    float cx = 694 - 6 - (4 - c) * 80;
                    var g = UIKit.Img(bt0, "cg" + c, new Vector2(0, 1), new Vector2(0, 1), new Vector2(cx, -8), new Vector2(24, 24), Color.white, null, false);
                    g.preserveAspect = true;
                    var t = UIKit.Txt(bt0, "ct" + c, "", 16, Color.white, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(cx + 26, -6), new Vector2(54, 28), FontStyle.Bold);
                    t.horizontalOverflow = HorizontalWrapMode.Overflow;
                    row.chips.Add((g, t));
                }
                abRows.Add(row);
            }

            // bottom bar: match settings + start
            var bar2 = UIKit.Img(lobby, "bottom", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(250, 20), new Vector2(1340, 110), UIKit.Dark, UIKit.Rounded);
            var bt = bar2.transform;
            UIKit.Txt(bt, "ml", Loc.S("MODE", "MOD"), 16, UIKit.TextDim, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -8), new Vector2(200, 22), FontStyle.Bold);
            for (int i = 0; i < ModeInfo.Playable.Length; i++)
            {
                int m = (int)ModeInfo.Playable[i];
                var b = UIKit.Button(bt, "mode" + i, ModeInfo.Name(ModeInfo.Playable[i]), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(20 + i * 198, -10), new Vector2(190, 56),
                                     () => { if (Game.I.IsHost) { MatchManager.I?.SetMode((GameMode)m); Game.Settings.mode = m; Game.SaveSettings(); } }, null, 19);
                modeBtns.Add(b);
            }
            UIKit.Txt(bt, "bl", Loc.S("BOTS", "BOTLAR"), 16, UIKit.TextDim, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(630, -8), new Vector2(200, 22), FontStyle.Bold);
            botBtn = UIKit.Button(bt, "bots", "", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(630, -10), new Vector2(130, 56), () =>
            {
                var mm = MatchManager.I;
                if (mm != null && Game.I.IsHost) { mm.SetBotFill(!mm.BotFill); Game.Settings.botFill = !mm.BotFill; Game.SaveSettings(); }
            }, null, 20);
            string[] dn = { Loc.S("EASY", "KOLAY"), "NORMAL", Loc.S("HARD", "ZOR") };
            for (int i = 0; i < 3; i++)
            {
                int d = i;
                var b = UIKit.Button(bt, "diff" + i, dn[i], new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(775 + i * 100, -10), new Vector2(94, 56),
                                     () => { if (Game.I.IsHost) { MatchManager.I?.SetBotDifficulty((BotDifficulty)d); Game.Settings.botDifficulty = d; Game.SaveSettings(); } }, null, 18);
                diffBtns.Add(b);
            }
            startBtn = UIKit.Button(bt, "start", Loc.S("START", "BAŞLAT"), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-16, 0), new Vector2(230, 80), () =>
            {
                if (Game.I.IsHost) MatchManager.I?.StartMatch();
            }, new Color(0.55f, 0.42f, 0.05f, 0.95f), 38, UIKit.Yellow, true);
            readyBtn = UIKit.Button(bt, "ready", Loc.S("READY", "HAZIR"), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-16, 0), new Vector2(230, 80), () =>
            {
                var lp = NetPlayer.LocalPlayer;
                if (lp != null) lp.SetReady(!lp.readyNv.Value);
            }, new Color(0.12f, 0.1f, 0.1f, 0.95f), 34, UIKit.Green, true);
            lobbyHostInfo = UIKit.Txt(lobby, "hostInfo", "", 18, new Color(1, 1, 1, 0.55f), TextAnchor.UpperCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-60, -114), new Vector2(900, 26));
        }

        void UpdateLobby()
        {
            var mm = MatchManager.I;
            var lp = NetPlayer.LocalPlayer;
            if (mm == null || lp == null) return;
            bool host = Game.I.IsHost;
            var hero = lp.Hero;
            HeroShowcase.I?.Show(hero, Profile.LooksFor((int)hero));
            if (lp.looksNv.Value != Profile.LooksFor((int)hero) && Time.unscaledTime > looksSentAt + 0.5f) { looksSentAt = Time.unscaledTime; lp.SendProfile(); }

            lobbyRefresh -= Time.unscaledDeltaTime;
            if (!lobbyDirty && lobbyRefresh > 0) return;
            lobbyDirty = false;
            lobbyRefresh = 0.25f;

            bool steamLobby = SteamNet.InLobby && Game.I.UsingSteam;
            steamInviteBtn.rt.gameObject.SetActive(steamLobby);
            steamCodeBtn.rt.gameObject.SetActive(steamLobby);
            if (steamLobby)
                steamCodeBtn.label.text = Time.unscaledTime < codeCopiedUntil
                    ? Loc.S("CODE COPIED: send it to your friend", "KOD KOPYALANDI: arkadaşına gönder")
                    : Loc.S("LOBBY CODE: ", "LOBİ KODU: ") + SteamNet.LobbyCode + Loc.S("  (copy)", "  (kopyala)");

            var mode = mm.Mode;
            lobbyModeTitle.text = ModeInfo.Name(mode);
            lobbyModeDesc.text = ModeInfo.Desc(mode);
            for (int i = 0; i < modeBtns.Count; i++) { modeBtns[i].SetSelected(mode == ModeInfo.Playable[i], UIKit.Yellow); modeBtns[i].button.interactable = host; }
            botBtn.label.text = mm.BotFill ? Loc.S("ON", "AÇIK") : Loc.S("OFF", "KAPALI");
            botBtn.SetSelected(mm.BotFill, UIKit.Green);
            botBtn.button.interactable = host;
            for (int i = 0; i < diffBtns.Count; i++) { diffBtns[i].SetSelected((int)mm.BotDiff == i, UIKit.Pink); diffBtns[i].button.interactable = host; }
            startBtn.rt.gameObject.SetActive(host);
            readyBtn.rt.gameObject.SetActive(!host);
            readyBtn.label.text = lp.readyNv.Value ? Loc.S("READY!", "HAZIRIM!") : Loc.S("GET READY", "HAZIR OL");
            readyBtn.SetSelected(lp.readyNv.Value, UIKit.Green);
            teamBtn.rt.gameObject.SetActive(ModeInfo.IsTeam(mode) && mode != GameMode.NightWatch);
            lobbyHostInfo.text = Game.Offline ? "" :
                                 host && Game.I.UsingSteam ? Loc.S("Steam server open  •  Invite friends or send them the lobby code  •  You start the match", "Steam sunucusu açık  •  Arkadaşlarını davet et ya da lobi kodunu gönder  •  Maçı sen başlatırsın") :
                                 host ? Loc.S("Server open  •  Port ", "Sunucu açık  •  Port ") + Game.Settings.port + Loc.S("  •  Local IP: ", "  •  Yerel IP: ") + LocalIps() + Loc.S("  •  You start the match", "  •  Maçı sen başlatırsın") :
                                 Loc.S("Connected — waiting for the host to start", "Sunucuya bağlısın — sunucu sahibinin maçı başlatması bekleniyor");

            for (int i = 0; i < heroCards.Count; i++) heroCards[i].SetSelected(i == (int)hero, HeroDB.All[i].color);

            if (hero != shownHero)
            {
                shownHero = hero;
                var def = HeroDB.Get((byte)hero);
                heroName.text = def.name;
                heroName.color = def.color;
                heroTitle.text = def.title;
                heroRole.text = def.role;
                heroRoleBg.color = def.color2;
                float[] gv = { def.maxHp / 1150f, def.statPower / 5f, def.speed / 7f, def.statRange / 5f, 0.15f + def.armor * 6f, def.statStun / 5f };
                string[] gt = { def.maxHp.ToString("0"), "", def.speed.ToString("0.0"), "", Mathf.RoundToInt(def.armor * 100) + "%", "" };
                Color steel = new Color(0.67f, 0.75f, 0.82f);
                Color[] gc = { UIKit.Red, def.color, steel, def.color, steel, def.color };
                for (int i = 0; i < statGauges.Count; i++)
                {
                    statGauges[i].fill.fillAmount = Mathf.Clamp01(gv[i]);
                    statGauges[i].fill.color = gc[i];
                    statGauges[i].val.text = gt[i];
                }
                var abs = new[] { def.passive, def.light, def.skill, def.shift, def.ult };
                string[] slots = { "P", "L", def.skill.icon, "", "R" };
                for (int i = 0; i < abRows.Count; i++)
                {
                    var r = abRows[i];
                    var a = abs[i];
                    r.icon.sprite = i == 3 ? UIKit.TexSprite("Icons/Icon_Evade") : UIKit.Icon(hero, slots[i]);
                    r.frame.color = i == 4 ? def.color : new Color(def.color.r, def.color.g, def.color.b, 0.35f);
                    r.name.text = a.name;
                    r.name.color = i == 4 ? UIKit.Yellow : Color.white;
                    r.desc.text = a.desc;
                    var chips = AbilityChips(a, i == 3);
                    int off = r.chips.Count - Mathf.Min(chips.Count, r.chips.Count);
                    for (int c = 0; c < r.chips.Count; c++)
                    {
                        int k = c - off;
                        bool on = k >= 0 && k < chips.Count;
                        r.chips[c].g.gameObject.SetActive(on);
                        r.chips[c].t.gameObject.SetActive(on);
                        if (!on) continue;
                        r.chips[c].g.sprite = UIKit.Glyph(chips[k].g);
                        r.chips[c].t.text = chips[k].t;
                    }
                }
            }

            // players
            var players = NetPlayer.All.Where(p => p != null && p.IsSpawned).OrderBy(p => p.OwnerClientId).ToList();
            for (int i = 0; i < playerRows.Count; i++)
            {
                var r = playerRows[i];
                bool on = i < players.Count;
                r.rt.gameObject.SetActive(on);
                if (!on) continue;
                var p = players[i];
                var def = HeroDB.Get(p.heroNv.Value);
                r.face.sprite = UIKit.HeroFace(def.id);
                r.name.text = p.DisplayName + (p == lp ? Loc.S(" (you)", " (sen)") : "");
                r.name.color = p == lp ? UIKit.Yellow : Color.white;
                bool isHostPlayer = p.OwnerClientId == Unity.Netcode.NetworkManager.ServerClientId;
                uint pf = p.profileNv.Value;
                int prp = (int)(pf & 0xFFFF), plvl = (int)((pf >> 16) & 0xFF);
                r.info.text = Loc.S("LVL ", "SVY ") + Mathf.Max(1, plvl) + "  •  " + Profile.RankName(prp) +
                              (isHostPlayer ? Loc.S("  •  HOST", "  •  SUNUCU") : p.readyNv.Value ? Loc.S("  •  READY", "  •  HAZIR") : Loc.S("  •  waiting", "  •  bekliyor"));
                r.team.color = ModeInfo.IsTeam(mode) ? TeamInfo.Of(p.teamNv.Value) : new Color(1, 1, 1, 0.2f);
            }
        }
    }
}
