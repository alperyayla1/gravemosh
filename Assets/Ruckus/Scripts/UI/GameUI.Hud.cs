using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Ruckus
{
    public partial class GameUI
    {
        // ---------------------------------------------------------------- HUD widgets
        Image portrait, portraitRing, passiveIcon;
        Text hpText, nameText, heroText, timerText, modeText, scoreAText, scoreBText, scoreALabel, scoreBLabel, kothText, promptText, hintText, deathTitle, deathSub, countdownText;
        UIKit.Bar hpBar, staminaBar;
        Image scoreABg, scoreBBg, kothFillA, kothFillB, crossDot, damageVignette, lowHpVignette, deathDim, ultFlash;
        Color ultFlashColor;
        float ultFlashT;
        RectTransform kothPanel, deathPanel, crosshair, hitmarker, feedRoot, announceRoot, kothMarker;
        Image[] hitLines = new Image[4];
        Text kothMarkerText;
        float hitmarkerT, damageT;
        // combo counter: your hits in a row (resets after a short pause)
        Text comboNum, comboWord;
        RectTransform comboRoot;
        int comboCount;
        float comboLastAt = -9f, comboPop;
        Image comboBadge;
        // stamina ring beside the hero: only there while it is not full
        RectTransform stRing;
        Image stBack, stFill;
        Text stNum;
        float stAlpha;
        Color hitmarkerColor;
        float hintUntil;
        int lastCount = -1;
        HeroId hudHero = (HeroId)255;

        class Slot
        {
            public RectTransform rt;
            public Image icon, cd, ring, glow;
            public Text cdText, key;
        }
        readonly Slot[] slots = new Slot[5];

        class FeedRow { public RectTransform rt; public CanvasGroup cg; public float t; }
        readonly List<FeedRow> killFeedRows = new List<FeedRow>();

        class Ann { public Text text; public float t, life; public float scale; }
        readonly List<Ann> anns = new List<Ann>();

        class DmgNum { public Text text; public Vector3 pos; public float t, life; public Vector2 drift; }
        readonly List<DmgNum> dmgNums = new List<DmgNum>();

        class Plate { public RectTransform rt; public Text name; public UIKit.Bar bar; public Image ult; public CanvasGroup cg; public Image cast, castRing; }
        readonly Dictionary<Brawler, Plate> plates = new Dictionary<Brawler, Plate>();

        void BuildHud()
        {
            hud = UIKit.Fill(root, "HUD");

            damageVignette = UIKit.FillImg(hud, "dmgVig", new Color(1f, 0.1f, 0.1f, 0f), UIKit.Vignette);
            lowHpVignette = UIKit.FillImg(hud, "lowVig", new Color(0.8f, 0f, 0.05f, 0f), UIKit.Vignette);

            // ---- bottom-left: portrait + bars
            var pl = UIKit.Img(hud, "playerPanel", new Vector2(0, 0), new Vector2(0, 0), new Vector2(24, 24), new Vector2(560, 160), new Color(0.04f, 0.03f, 0.08f, 0.8f), UIKit.Rounded);
            var pt = pl.transform;
            portraitRing = UIKit.Img(pt, "ring", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(140, 140), Color.white, UIKit.Rounded);
            portrait = UIKit.Img(pt, "portrait", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(16, 0), new Vector2(128, 128), Color.white, null, false);
            portrait.preserveAspect = true;
            nameText = UIKit.Txt(pt, "name", "", 28, Color.white, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(166, -10), new Vector2(380, 36), FontStyle.Bold, true);
            heroText = UIKit.Txt(pt, "hero", "", 18, UIKit.TextDim, TextAnchor.UpperRight, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-14, -16), new Vector2(200, 26), FontStyle.Bold);
            hpBar = UIKit.MakeBar(pt, "hp", new Vector2(0, 1), new Vector2(0, 1), new Vector2(164, -52), new Vector2(380, 40), UIKit.Green);
            hpText = UIKit.Txt(hpBar.rt, "hpText", "", 24, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(380, 40), FontStyle.Bold, true);
            // stamina: what rolls spend
            staminaBar = UIKit.MakeBar(pt, "stamina", new Vector2(0, 1), new Vector2(0, 1), new Vector2(164, -102), new Vector2(380, 18), UIKit.Yellow, false);
            for (int k = 1; k < 4; k++)
                UIKit.Img(staminaBar.rt, "tick" + k, new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(380f * k * GameConst.EvadeCost / GameConst.MaxStamina, 0), new Vector2(3, 18), new Color(0, 0, 0, 0.7f), UIKit.White, false);

            BuildItemHud(pt);

            // ---- bottom-center: abilities
            string[] keys = { Loc.S("LMB", "SOL"), Loc.S("RMB", "SAĞ"), "SHIFT", "E", "R" };
            for (int i = 0; i < 5; i++)
            {
                float x = -228 + i * 114;
                bool ult = i == 4;
                var s = new Slot();
                var size = ult ? new Vector2(110, 110) : new Vector2(96, 96);
                s.rt = UIKit.Box(hud, "slot" + i, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(x + (ult ? 8 : 0), 40), size);
                s.glow = UIKit.Img(s.rt, "glow", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size + new Vector2(40, 40), new Color(1, 0.8f, 0.2f, 0), FxSprite("fx_glow"), false);
                var bg = UIKit.FillImg(s.rt, "bg", new Color(0.03f, 0.025f, 0.03f, 0.9f), UIKit.Rounded);
                _ = bg;
                s.icon = UIKit.Img(s.rt, "icon", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(10, 10), Color.white, null, false);
                s.cd = UIKit.Img(s.rt, "cd", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(10, 10), new Color(0, 0, 0, 0.72f), UIKit.White, false);
                s.cd.type = Image.Type.Filled; s.cd.fillMethod = Image.FillMethod.Radial360; s.cd.fillOrigin = 2; s.cd.fillClockwise = false; s.cd.fillAmount = 0;
                if (ult)
                {
                    s.ring = UIKit.Img(s.rt, "ring", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size + new Vector2(16, 16), new Color(0.86f, 0.12f, 0.2f), UIKit.Ring, false);
                    s.ring.type = Image.Type.Filled; s.ring.fillMethod = Image.FillMethod.Radial360; s.ring.fillOrigin = 2; s.ring.fillClockwise = true;
                }
                s.cdText = UIKit.Txt(s.rt, "cdText", "", 34, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size, FontStyle.Bold, true);
                float kw = keys[i].Length > 4 ? 84 : 56;
                var kb = UIKit.Img(s.rt, "keyBg", new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), new Vector2(0, -2), new Vector2(kw, 24), new Color(0, 0, 0, 0.9f), UIKit.RoundedSmall);
                s.key = UIKit.Txt(kb.transform, "key", keys[i], 15, UIKit.Yellow, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(kw, 24), FontStyle.Bold, false, false);
                slots[i] = s;
            }
            var pass = UIKit.Img(hud, "passiveBg", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-330, 52), new Vector2(64, 64), new Color(0.03f, 0.025f, 0.03f, 0.9f), UIKit.Rounded);
            passiveIcon = UIKit.Img(pass.transform, "icon", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(56, 56), Color.white, null, false);

            promptText = UIKit.Txt(hud, "prompt", "", 26, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 180), new Vector2(800, 40), FontStyle.Bold, true);
            hintText = UIKit.Txt(hud, "hint", Loc.S("LMB attack (hold: keep going)   •   RMB skill   •   R special   •   SHIFT roll   •   SPACE jump x2   •   CTRL sprint   •   E use",
                                                    "SOL saldırı (basılı: devam)   •   SAĞ yetenek   •   R özel   •   SHIFT yuvarlan   •   SPACE 2x zıpla   •   CTRL koş   •   E kullan"),
                                 18, new Color(1, 1, 1, 0.8f), TextAnchor.LowerCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 160), new Vector2(1200, 30), FontStyle.Normal, true);

            // ---- top-center: score
            var sp = UIKit.Box(hud, "score", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -16), new Vector2(560, 96));
            scoreABg = UIKit.Img(sp, "aBg", new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(170, 84), TeamInfo.A, UIKit.Slant);
            scoreBBg = UIKit.Img(sp, "bBg", new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(170, 84), TeamInfo.B, UIKit.Slant);
            scoreAText = UIKit.Txt(scoreABg.transform, "a", "0", 52, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 8), new Vector2(170, 60), FontStyle.Bold, true);
            scoreALabel = UIKit.Txt(scoreABg.transform, "al", "KIZIL", 15, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 4), new Vector2(170, 20), FontStyle.Bold);
            scoreBText = UIKit.Txt(scoreBBg.transform, "b", "0", 52, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 8), new Vector2(170, 60), FontStyle.Bold, true);
            scoreBLabel = UIKit.Txt(scoreBBg.transform, "bl", "AYAZ", 15, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 4), new Vector2(170, 20), FontStyle.Bold);
            var mid = UIKit.Img(sp, "mid", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(210, 84), new Color(0.03f, 0.025f, 0.03f, 0.9f), UIKit.Slant);
            timerText = UIKit.Txt(mid.transform, "timer", "6:00", 44, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(210, 54), FontStyle.Bold, true);
            modeText = UIKit.Txt(mid.transform, "mode", "", 13, UIKit.TextDim, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 6), new Vector2(210, 18), FontStyle.Bold);
            kothPanel = UIKit.Box(hud, "koth", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -118), new Vector2(460, 50));
            var kb2 = UIKit.Img(kothPanel, "bg", new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(460, 20), new Color(0.03f, 0.02f, 0.06f, 0.9f), UIKit.RoundedSmall);
            kothFillA = UIKit.Img(kb2.transform, "fa", new Vector2(0.5f, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(226, 14), TeamInfo.A, UIKit.White);
            kothFillA.type = Image.Type.Filled; kothFillA.fillMethod = Image.FillMethod.Horizontal; kothFillA.fillOrigin = 1;
            kothFillB = UIKit.Img(kb2.transform, "fb", new Vector2(0.5f, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(226, 14), TeamInfo.B, UIKit.White);
            kothFillB.type = Image.Type.Filled; kothFillB.fillMethod = Image.FillMethod.Horizontal; kothFillB.fillOrigin = 0;
            UIKit.Img(kb2.transform, "c", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(3, 20), Color.white, UIKit.White);
            kothText = UIKit.Txt(kothPanel, "txt", "", 18, Color.white, TextAnchor.UpperCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, -6), new Vector2(460, 26), FontStyle.Bold, true);

            // ---- crosshair
            crosshair = UIKit.Box(hud, "cross", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60, 60));
            crossDot = UIKit.Img(crosshair, "dot", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(8, 8), Color.white, UIKit.Circle, false);
            var ring = UIKit.Img(crosshair, "ring", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34, 34), new Color(1, 1, 1, 0.45f), UIKit.Ring, false);
            _ = ring;
            comboRoot = UIKit.Box(hud, "combo", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(330, 190), new Vector2(170, 170));
            comboBadge = UIKit.Img(comboRoot, "pick", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(170, 170), Color.white, UIKit.Pick, false);
            comboNum = UIKit.Txt(comboRoot, "n", "", 78, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 22), new Vector2(170, 90), FontStyle.Bold, true);
            comboWord = UIKit.Txt(comboRoot, "w", Loc.S("COMBO", "KOMBO"), 24, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -26), new Vector2(160, 30), FontStyle.Bold, true);
            stRing = UIKit.Box(world, "stRing", Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(74, 74));
            stBack = UIKit.Img(stRing, "b", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(82, 82), new Color(0.12f, 0.07f, 0.2f, 0.75f), UIKit.Circle, false);
            stFill = UIKit.Img(stRing, "f", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(74, 74), UIKit.Green, UIKit.Ring, false);
            stFill.type = Image.Type.Filled; stFill.fillMethod = Image.FillMethod.Radial360; stFill.fillOrigin = 2; stFill.fillClockwise = true;
            stNum = UIKit.Txt(stRing, "n", "", 28, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(80, 40), FontStyle.Bold, true);
            comboNum.raycastTarget = comboWord.raycastTarget = false;
            hitmarker = UIKit.Box(hud, "hitmarker", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60, 60));
            for (int i = 0; i < 4; i++)
            {
                var l = UIKit.Img(hitmarker, "l" + i, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4, 16), Color.white, UIKit.White);
                float a = 45f + i * 90f;
                l.rectTransform.localRotation = Quaternion.Euler(0, 0, a);
                l.rectTransform.anchoredPosition = Quaternion.Euler(0, 0, a) * new Vector2(0, 16);
                hitLines[i] = l;
            }

            // ---- kill feed & announcements
            feedRoot = UIKit.Box(hud, "feed", new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -24), new Vector2(560, 300));
            announceRoot = UIKit.Box(root, "announce", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -230), new Vector2(1400, 200));
            countdownText = UIKit.Txt(hud, "countdown", "", 200, UIKit.Yellow, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 80), new Vector2(600, 260), FontStyle.Bold, true);

            // ---- ultimate flash
            ultFlash = UIKit.FillImg(hud, "ultFlash", new Color(1, 1, 1, 0), UIKit.Vignette);
            ultFlash.raycastTarget = false;

            // ---- death panel
            deathPanel = UIKit.Fill(hud, "death");
            deathDim = deathPanel.gameObject.AddComponent<Image>();
            deathDim.sprite = UIKit.Vignette; deathDim.color = new Color(0.05f, 0, 0.05f, 0.85f); deathDim.raycastTarget = false;
            deathTitle = UIKit.Txt(deathPanel, "t", Loc.S("KNOCKED OUT!", "NAKAVT!"), 96, UIKit.Red, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 120), new Vector2(1000, 120), FontStyle.Bold, true);
            deathSub = UIKit.Txt(deathPanel, "s", "", 32, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 30), new Vector2(1000, 90), FontStyle.Bold, true);

            BuildHordeHud();

            BuildBoothMarker();

            // ---- KOTH world marker
            kothMarker = UIKit.Box(world, "kothMarker", new Vector2(0, 0), new Vector2(0, 0), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60, 60));
            var dia = UIKit.Img(kothMarker, "dia", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34, 34), Color.white, UIKit.RoundedSmall);
            dia.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
            kothMarkerText = UIKit.Txt(kothMarker, "d", "", 16, Color.white, TextAnchor.UpperCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 1), new Vector2(0, 2), new Vector2(120, 22), FontStyle.Bold, true);
        }

        static Sprite FxSprite(string n) => UIKit.TexSprite("FX/" + n);

        // ---------------------------------------------------------------- HUD update
        void UpdateHud(MatchManager mm)
        {
            var local = MatchManager.Local;
            float now = MatchManager.Now;
            float dt = Time.unscaledDeltaTime;
            var phase = mm.Phase;
            var mode = mm.Mode;

            // score + timer
            float remain = phase == MatchPhase.Playing ? Mathf.Max(0, mm.PhaseEnd - now) : GameConst.MatchLength;
            int sec = Mathf.CeilToInt(remain);
            timerText.text = (sec / 60) + ":" + (sec % 60).ToString("00");
            timerText.color = remain < 30f && phase == MatchPhase.Playing ? Color.Lerp(Color.white, UIKit.Red, Mathf.PingPong(Time.time * 2, 1)) : Color.white;
            modeText.text = ModeInfo.Name(mode) + "  •  " + GameConst.KillLimit(mode) + (mode == GameMode.KingOfTheHill || mode == GameMode.SoulHarvest ? Loc.S(" POINTS", " PUAN") : Loc.S(" KILLS", " LEŞ"));
            if (ModeInfo.IsTeam(mode))
            {
                scoreAText.text = mm.scoreANv.Value.ToString();
                scoreBText.text = mm.scoreBNv.Value.ToString();
                scoreALabel.text = local != null && local.Team == 0 ? Loc.S("CRIMSON (YOU)", "KIZIL (SEN)") : TeamInfo.Name(0);
                scoreBLabel.text = local != null && local.Team == 1 ? Loc.S("FROST (YOU)", "AYAZ (SEN)") : TeamInfo.Name(1);
                scoreABg.color = TeamInfo.A; scoreBBg.color = TeamInfo.B;
            }
            else
            {
                int mine = 0, best = 0; string bestName = "-";
                foreach (var r in mm.rows)
                {
                    if (local != null && r.slot == local.slotNv.Value) mine = r.kills;
                    if (r.kills > best) { best = r.kills; bestName = r.name.ToString(); }
                }
                scoreAText.text = mine.ToString();
                scoreALabel.text = Loc.S("YOU", "SEN");
                scoreBText.text = best.ToString();
                scoreBLabel.text = Loc.S("LEADER: ", "LİDER: ") + bestName;
                scoreABg.color = new Color(0.85f, 0.65f, 0.1f);
                scoreBBg.color = new Color(0.55f, 0.08f, 0.12f);
            }
            bool koth = mode == GameMode.KingOfTheHill;
            kothPanel.gameObject.SetActive(koth);
            if (koth)
            {
                float p = mm.kothProgressNv.Value;
                kothFillA.fillAmount = Mathf.Clamp01(p);
                kothFillB.fillAmount = Mathf.Clamp01(-p);
                int o = mm.kothOwnerNv.Value;
                kothText.text = mm.kothContestedNv.Value ? Loc.S("ZONE CONTESTED!", "BÖLGE ÇEKİŞMELİ!") : o >= 0 ? Loc.S("ZONE: ", "BÖLGE: ") + TeamInfo.Name(o) : Loc.S("ZONE NEUTRAL", "BÖLGE NÖTR");
                kothText.color = mm.kothContestedNv.Value ? UIKit.Yellow : o >= 0 ? TeamInfo.Of(o) : Color.white;
            }

            // countdown
            if (phase == MatchPhase.Countdown)
            {
                int c = Mathf.CeilToInt(mm.PhaseEnd - now);
                countdownText.text = c > 0 ? c.ToString() : "";
                float frac = (mm.PhaseEnd - now) - Mathf.Floor(mm.PhaseEnd - now);
                countdownText.rectTransform.localScale = Vector3.one * (1f + frac * 0.4f);
                if (c != lastCount && c > 0 && c <= 3) Sfx.Play2D("countdown", 0.9f);
                lastCount = c;
            }
            else countdownText.text = "";

            UpdateHordeHud(mm, local, now, dt);
            if (local == null) return;
            var def = local.Def;
            if (hudHero != local.Hero)
            {
                hudHero = local.Hero;
                portrait.sprite = UIKit.HeroFace(hudHero);
                portraitRing.color = def.color;
                heroText.text = def.name;
                heroText.color = def.color;
                slots[0].icon.sprite = UIKit.Icon(hudHero, "L");
                slots[1].icon.sprite = UIKit.Icon(hudHero, def.skill.icon);
                slots[2].icon.sprite = UIKit.TexSprite("Icons/Icon_Evade");
                slots[3].icon.sprite = UIKit.TexSprite("Icons/Icon_Use");
                slots[4].icon.sprite = UIKit.Icon(hudHero, "R");
                passiveIcon.sprite = UIKit.Icon(hudHero, "P");
            }
            nameText.text = local.DisplayName;
            float hpf = local.Hp / local.MaxHp;
            hpBar.Set(hpf, dt);
            hpBar.fill.color = hpf > 0.5f ? UIKit.Green : hpf > 0.25f ? UIKit.Yellow : UIKit.Red;
            hpText.text = Mathf.CeilToInt(local.Hp) + " / " + Mathf.RoundToInt(local.MaxHp);
            staminaBar.Set(local.staminaNv.Value / GameConst.MaxStamina, dt);

            UpdateItemHud(mm, local, dt);

            // abilities
            var cd = local.cdNv.Value;
            SetCd(slots[1], cd.skillReady - now, cd.skillTotal);
            SetCd(slots[0], 0, 1);
            SetCd(slots[3], 0, 1);
            // SHIFT: a roll needs stamina
            float st = local.staminaNv.Value;
            bool canRoll = st >= GameConst.EvadeCost;
            slots[2].cd.fillAmount = canRoll ? 0f : 1f - st / GameConst.EvadeCost;
            slots[2].cdText.text = "";
            slots[2].icon.color = canRoll ? Color.white : new Color(0.55f, 0.55f, 0.55f);
            slots[3].icon.color = local.carryNv.Value != 0 || ArenaVisuals.NearbyThrowablePrompt(local.transform.position) != null ? Color.white : new Color(0.55f, 0.55f, 0.55f);
            // L+R: cooldown, and the ring fills while charging
            var ult = slots[4];
            SetCd(ult, cd.ultReady - now, cd.ultTotal);
            float charge = local.ChargeProgress;
            ult.ring.fillAmount = charge;
            ult.ring.color = charge >= 1f ? Color.white : def.color;
            bool ready = now >= cd.ultReady;
            ult.glow.color = charge > 0f ? new Color(def.color.r, def.color.g, def.color.b, 0.5f + charge * 0.4f + Mathf.Sin(Time.time * 18) * 0.1f)
                           : ready ? new Color(def.color.r, def.color.g, def.color.b, 0.22f + Mathf.Sin(Time.time * 3) * 0.08f) : Color.clear;
            ult.rt.localScale = Vector3.one * (charge > 0f ? 1f + charge * 0.08f : 1f);

            // prompt
            string prompt = null;
            if (!local.IsDead)
            {
                if (local.carryNv.Value != 0) prompt = Loc.S("[LMB] Throw   •   [E] Drop", "[SOL TIK] Fırlat   •   [F] Bırak");
                else prompt = ArenaVisuals.NearbyThrowablePrompt(local.transform.position);
            }
            promptText.text = prompt ?? "";
            hintText.gameObject.SetActive(false); // the slot keys already say it

            // death
            bool dead = local.IsDead && phase == MatchPhase.Playing;
            deathPanel.gameObject.SetActive(dead);
            crosshair.gameObject.SetActive(!dead);
            if (dead && mode != GameMode.NightWatch)
            {
                var killer = MatchManager.FindBrawler(local.killerNv.Value);
                float rem = Mathf.Max(0, local.respawnAtNv.Value - now);
                deathSub.text = (killer != null && killer != local ? killer.DisplayName + " (" + killer.Def.name + Loc.S(") took you down\n", ") seni indirdi\n") : Loc.S("You fell!\n", "Düştün!\n")) +
                                Loc.S("Respawn in ", "Yeniden doğma: ") + rem.ToString("0.0");
            }

            // low hp
            float low = !local.IsDead && hpf < 0.3f ? (0.35f + Mathf.Sin(Time.time * 6f) * 0.15f) * (1f - hpf / 0.3f) : 0f;
            lowHpVignette.color = new Color(0.8f, 0f, 0.05f, low);

            // combo counter
            float sinceHit = Time.time - comboLastAt;
            if (sinceHit > 1.6f) comboCount = 0;
            bool showCombo = comboCount >= 2 && !local.IsDead;
            comboPop = Mathf.Max(0, comboPop - dt * 5f);
            float fade = Mathf.Clamp01((1.6f - sinceHit) / 0.4f);
            comboNum.text = showCombo ? comboCount.ToString() : "";
            comboWord.text = showCombo ? Loc.S("COMBO", "KOMBO") : "";
            comboNum.color = comboWord.color = new Color(1, 1, 1, fade);
            Color hot = comboCount >= 20 ? new Color(1f, 0.25f, 0.3f) : comboCount >= 10 ? new Color(1f, 0.52f, 0.12f) : comboCount >= 5 ? new Color(1f, 0.78f, 0.12f) : new Color(0.36f, 0.82f, 0.26f);
            hot.a = showCombo ? fade : 0f;
            comboBadge.color = hot;
            comboRoot.localScale = Vector3.one * ((comboCount >= 10 ? 1.12f : 1f) + comboPop * 0.4f);
            comboRoot.localRotation = Quaternion.Euler(0, 0, -8f + comboPop * 14f * (comboCount % 2 == 0 ? 1f : -1f));
            UpdateStaminaRing(local, dt);

            // hitmarker
            hitmarkerT = Mathf.Max(0, hitmarkerT - dt * 4f);
            foreach (var l in hitLines) l.color = new Color(hitmarkerColor.r, hitmarkerColor.g, hitmarkerColor.b, hitmarkerT);
            hitmarker.localScale = Vector3.one * (1f + (1f - hitmarkerT) * 0.3f);
            crossDot.color = local.carryNv.Value != 0 ? UIKit.Yellow : Color.white;

            // kill feed
            for (int i = killFeedRows.Count - 1; i >= 0; i--)
            {
                var r = killFeedRows[i];
                r.t += dt;
                r.cg.alpha = Mathf.Clamp01((7f - r.t) / 0.6f);
                if (r.t > 7f) { Destroy(r.rt.gameObject); killFeedRows.RemoveAt(i); }
            }
            for (int i = 0; i < killFeedRows.Count; i++)
            {
                var r = killFeedRows[killFeedRows.Count - 1 - i];
                r.rt.anchoredPosition = Vector2.Lerp(r.rt.anchoredPosition, new Vector2(0, -i * 46), dt * 12f);
            }
        }

        void SetCd(Slot s, float remain, float total)
        {
            if (remain > 0.05f && total > 0)
            {
                s.cd.fillAmount = Mathf.Clamp01(remain / total);
                s.cdText.text = remain < 1f ? remain.ToString("0.0") : Mathf.CeilToInt(remain).ToString();
                s.icon.color = new Color(0.6f, 0.6f, 0.6f);
            }
            else
            {
                if (s.cd.fillAmount > 0 && s.cd.fillAmount < 0.2f) s.glow.color = new Color(1, 1, 1, 0.8f);
                s.cd.fillAmount = 0;
                s.cdText.text = "";
                s.icon.color = Color.white;
                if (s.glow.color.a > 0 && s != slots[1] && s != slots[4]) s.glow.color = new Color(1, 1, 1, Mathf.Max(0, s.glow.color.a - Time.unscaledDeltaTime * 3f));
            }
        }

        // ---------------------------------------------------------------- world layer
        void UpdateWorld(MatchManager mm)
        {
            var cam = CameraRig.I != null ? CameraRig.I.Cam : Camera.main;
            if (cam == null) return;
            var local = MatchManager.Local;
            float dt = Time.unscaledDeltaTime;

            // nameplates
            foreach (var b in Brawler.All)
            {
                if (b == null) continue;
                if (!plates.TryGetValue(b, out var p)) { p = MakePlate(); plates[b] = p; }
                bool enemy = local != null ? Combat.IsEnemy(local, b) : true;
                // a fallen ally keeps a marker that can be seen from anywhere; the dead only show a bar once hurt
                bool downed = b.IsDead && !b.IsMob && !enemy && mm.Mode == GameMode.NightWatch && mm.Phase == MatchPhase.Playing;
                bool show = b != local && (!b.IsDead || downed) && mm.Phase != MatchPhase.Ended;
                if (b.IsMob && (b.IsBoss || b.Hp >= b.MaxHp - 0.5f)) show = false;
                if (show && b.Has(BFlags.Invisible) && enemy) show = false;
                Vector3 wp = b.transform.position + Vector3.up * (b.Def.height + 0.55f);
                Vector3 sp = cam.WorldToScreenPoint(wp);
                float dist = Vector3.Distance(cam.transform.position, wp);
                if (sp.z < 0.5f || (dist > (b.IsMob ? 24f : 45f) && !downed)) show = false;
                if (p.rt.gameObject.activeSelf != show) p.rt.gameObject.SetActive(show);
                if (!show) continue;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(world, sp, null, out var lp);
                p.rt.anchoredPosition = lp + new Vector2(world.rect.width * 0.5f, world.rect.height * 0.5f);
                float sc = Mathf.Clamp(14f / dist, downed ? 0.9f : 0.55f, 1.1f) * (b.IsMob ? 0.62f : 1f);
                p.rt.localScale = Vector3.one * sc;
                Color c = FxManager.TeamColorFor(b);
                p.name.text = b.IsMob ? "" : downed ? Loc.S("DOWN: ", "DÜŞTÜ: ") + b.DisplayName : b.DisplayName;
                p.name.color = Color.Lerp(c, Color.white, 0.35f);
                if (downed) p.name.color = UIKit.Yellow;
                p.bar.fill.color = b.IsMob ? TeamInfo.Horde : downed ? UIKit.Yellow : enemy ? UIKit.Red : TeamInfo.Ally;
                p.bar.Set(downed ? b.reviveNv.Value : b.Hp / b.MaxHp, dt);
                p.ult.enabled = false;
                // what is this hero doing right now: the ability's icon pops over the head (special: fills while charging)
                var st = b.actNv.Value;
                float since = MatchManager.Now - st.start;
                string icon = null;
                float fill = 1f;
                var aid = (ActId)st.id;
                if (b.IsMob || downed) { }
                else if (aid == ActId.HeavyCharge) { icon = "R"; fill = Mathf.Clamp01(since / Mathf.Max(0.3f, b.Def.ult.charge)); }
                else if (aid == ActId.CastR && since < 1.1f) icon = "R";
                else if ((aid == ActId.ShootHeavy || aid == ActId.CastE || aid == ActId.JumpAttack) && since < 0.9f) icon = b.Def.skill.icon;
                p.cast.enabled = p.castRing.enabled = icon != null;
                if (icon != null)
                {
                    p.cast.sprite = UIKit.Icon(b.Hero, icon);
                    p.castRing.fillAmount = fill;
                    p.castRing.color = fill >= 1f ? Color.white : b.Def.color;
                    float pop = since < 0.12f ? Mathf.Lerp(1.5f, 1f, since / 0.12f) : 1f + (aid == ActId.HeavyCharge ? Mathf.Sin(Time.time * 16f) * 0.06f : 0f);
                    p.cast.rectTransform.localScale = Vector3.one * pop;
                }
                p.cg.alpha = downed ? 1f : Mathf.Clamp01((45f - dist) / 8f);
            }
            var dead = plates.Keys.Where(k => k == null || !Brawler.All.Contains(k)).ToList();
            foreach (var k in dead) { if (plates[k].rt) Destroy(plates[k].rt.gameObject); plates.Remove(k); }

            // damage numbers
            for (int i = dmgNums.Count - 1; i >= 0; i--)
            {
                var d = dmgNums[i];
                d.t += dt;
                if (d.t > d.life) { d.text.gameObject.SetActive(false); continue; }
                Vector3 sp = cam.WorldToScreenPoint(d.pos + Vector3.up * (d.t * 1.1f));
                if (sp.z < 0.3f) { d.text.gameObject.SetActive(false); continue; }
                d.text.gameObject.SetActive(true);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(world, sp, null, out var lp);
                d.text.rectTransform.anchoredPosition = lp + new Vector2(world.rect.width * 0.5f, world.rect.height * 0.5f) + d.drift * d.t;
                float k = d.t / d.life;
                float pop = d.t < 0.12f ? Mathf.Lerp(2.1f, 0.92f, d.t / 0.12f) : Mathf.Min(1f, 0.92f + (d.t - 0.12f) * 1.2f);
                d.text.rectTransform.localScale = Vector3.one * pop;
                var c = d.text.color; c.a = k > 0.6f ? 1f - (k - 0.6f) / 0.4f : 1f; d.text.color = c;
            }

            // KOTH marker
            bool koth = mm.Mode == GameMode.KingOfTheHill && mm.Phase == MatchPhase.Playing;
            if (koth)
            {
                Vector3 wp = Arena.KothCenter + Vector3.up * 4f;
                Vector3 sp = cam.WorldToScreenPoint(wp);
                bool behind = sp.z < 0;
                if (behind) { sp.x = Screen.width - sp.x; sp.y = 0; }
                sp.x = Mathf.Clamp(sp.x, 60, Screen.width - 60);
                sp.y = Mathf.Clamp(sp.y, 80, Screen.height - 140);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(world, sp, null, out var lp);
                kothMarker.anchoredPosition = lp + new Vector2(world.rect.width * 0.5f, world.rect.height * 0.5f);
                int o = mm.kothOwnerNv.Value;
                kothMarker.GetChild(0).GetComponent<Image>().color = mm.kothContestedNv.Value ? UIKit.Yellow : o >= 0 ? TeamInfo.Of(o) : Color.white;
                float d = local != null ? Vector3.Distance(local.transform.position, Arena.KothCenter) : 0;
                kothMarkerText.text = d > GameConst.KothRadius ? Loc.S("ZONE ", "BÖLGE ") + Mathf.RoundToInt(d) + "m" : Loc.S("IN THE ZONE", "BÖLGEDESİN");
            }
            kothMarker.gameObject.SetActive(koth);
            UpdateBoothMarker(mm, cam, local);
        }

        Plate MakePlate()
        {
            var rt = UIKit.Box(world, "plate", Vector2.zero, Vector2.zero, new Vector2(0.5f, 0), Vector2.zero, new Vector2(160, 40));
            var cg = rt.gameObject.AddComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            var name = UIKit.Txt(rt, "name", "", 20, Color.white, TextAnchor.LowerCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 0), new Vector2(0, -18), new Vector2(260, 26), FontStyle.Bold, true);
            name.horizontalOverflow = HorizontalWrapMode.Overflow;
            var bar = UIKit.MakeBar(rt, "hp", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 0), new Vector2(130, 14), UIKit.Red, true);
            var ult = UIKit.Img(rt, "ult", new Vector2(1, 0), new Vector2(0, 0), new Vector2(-10, -2), new Vector2(18, 18), UIKit.Yellow, UIKit.Circle, false);
            var castRing = UIKit.Img(rt, "castRing", new Vector2(0.5f, 1), new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(76, 76), Color.white, UIKit.Circle, false);
            castRing.type = Image.Type.Filled; castRing.fillMethod = Image.FillMethod.Radial360; castRing.fillOrigin = 2; castRing.fillClockwise = true;
            var cast = UIKit.Img(rt, "cast", new Vector2(0.5f, 1), new Vector2(0.5f, 0), new Vector2(0, 18), new Vector2(68, 68), Color.white, null, false);
            cast.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            cast.rectTransform.anchoredPosition = new Vector2(0, 52);
            castRing.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            castRing.rectTransform.anchoredPosition = new Vector2(0, 52);
            cast.enabled = castRing.enabled = false;
            return new Plate { rt = rt, name = name, bar = bar, ult = ult, cg = cg, cast = cast, castRing = castRing };
        }

        public void DamageNumber(Vector3 pos, string text, Color color, int size)
        {
            if (!world.gameObject.activeInHierarchy) return;
            DmgNum d = dmgNums.FirstOrDefault(x => x.t > x.life);
            if (d == null)
            {
                if (dmgNums.Count > 48) d = dmgNums[0];
                else
                {
                    var t = UIKit.Txt(world, "dmg", "", size, color, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(240, 60), FontStyle.Bold, true);
                    t.horizontalOverflow = HorizontalWrapMode.Overflow;
                    d = new DmgNum { text = t };
                    dmgNums.Add(d);
                }
            }
            d.text.text = text;
            d.text.fontSize = size;
            d.text.color = color;
            d.pos = pos;
            d.t = 0;
            d.life = 0.9f;
            d.drift = new Vector2(Random.Range(-40f, 40f), Random.Range(10f, 30f));
            d.text.transform.SetAsLastSibling();
        }

        void UpdateStaminaRing(Brawler local, float dt)
        {
            float st = local.staminaNv.Value / GameConst.MaxStamina;
            bool on = st < 0.985f && !local.IsDead;
            stAlpha = Mathf.MoveTowards(stAlpha, on ? 1f : 0f, dt * (on ? 8f : 2.5f));
            var cam = CameraRig.I != null ? CameraRig.I.Cam : null;
            bool show = stAlpha > 0.01f && cam != null;
            if (stRing.gameObject.activeSelf != show) stRing.gameObject.SetActive(show);
            if (!show) return;
            Vector3 sp = cam.WorldToScreenPoint(local.Head + Vector3.up * 0.1f - cam.transform.right * 1.15f);
            if (sp.z < 0.3f) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(world, sp, null, out var lp);
            stRing.anchoredPosition = lp + new Vector2(world.rect.width * 0.5f, world.rect.height * 0.5f);
            Color c = st < 0.25f ? new Color(1f, 0.3f, 0.25f) : st < 0.55f ? new Color(1f, 0.8f, 0.2f) : new Color(0.5f, 1f, 0.35f);
            stFill.fillAmount = st;
            stFill.color = new Color(c.r, c.g, c.b, stAlpha);
            stBack.color = new Color(0.12f, 0.07f, 0.2f, 0.7f * stAlpha);
            stNum.text = Mathf.RoundToInt(st * 100f).ToString();
            stNum.color = new Color(c.r, c.g, c.b, stAlpha);
        }

        public void Hitmarker(bool crit, bool kill)
        {
            if (Time.time - comboLastAt > 1.6f) comboCount = 0;
            comboCount++;
            comboLastAt = Time.time;
            comboPop = 1f;
            hitmarkerT = 1f;
            hitmarkerColor = kill ? UIKit.Red : crit ? UIKit.Yellow : Color.white;
            Sfx.Play2D("hitmarker", 0.3f, crit ? 0.85f : 1f);
        }

        public void DamageFlash(float amount) { damageT = Mathf.Max(damageT, Mathf.Clamp01(amount)); }

        public void UltBanner(Brawler b, HeroId hero, byte team)
        {
            var def = HeroDB.Get(hero);
            var local = MatchManager.Local;
            string who = b != null ? b.DisplayName : def.name;
            string ultName = Loc.Up(def.ult.name).TrimEnd('!');
            bool mine = b != null && b == local;
            bool ally = local != null && b != null && !Combat.IsEnemy(local, b);
            Announce(mine ? ultName + "!" : who + ":  " + ultName + "!", 6, mine || ally ? def.color : TeamInfo.Enemy);
            if (mine) { ultFlashColor = def.color; ultFlashT = 1f; CameraRig.I?.Shake(0.35f); }
        }

        void UpdateFlash()
        {
            if (ultFlash != null)
            {
                ultFlashT = Mathf.Max(0, ultFlashT - Time.unscaledDeltaTime * 1.6f);
                ultFlash.color = new Color(ultFlashColor.r, ultFlashColor.g, ultFlashColor.b, ultFlashT * 0.55f);
            }
            damageT = Mathf.Max(0, damageT - Time.unscaledDeltaTime * 2.2f);
            if (damageVignette != null) damageVignette.color = new Color(1f, 0.1f, 0.12f, damageT * 0.8f);
        }

        // ---------------------------------------------------------------- kill feed / announcements
        public void OnKill(ulong victimId, ulong killerId, string victimName, string killerName, byte vHero, byte kHero, byte vTeam, byte kTeam, byte streak)
        {
            var local = MatchManager.Local;
            bool localKiller = local != null && local.NetworkObjectId == killerId;
            bool localVictim = local != null && local.NetworkObjectId == victimId;
            Color TeamC(byte t, ulong id)
            {
                if (local != null && local.NetworkObjectId == id) return UIKit.Yellow;
                if (t == 255) return Color.white;
                var mm = MatchManager.I;
                if (mm != null && !ModeInfo.IsTeam(mm.Mode)) return UIKit.TextDim;
                return local != null ? (local.Team == t ? TeamInfo.Ally : TeamInfo.Enemy) : TeamInfo.Of(t);
            }

            var rt = UIKit.Box(feedRoot, "kill", new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(0, 40), new Vector2(540, 40));
            var cg = rt.gameObject.AddComponent<CanvasGroup>();
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = UIKit.RoundedSmall; bg.type = Image.Type.Sliced;
            bg.color = localKiller ? new Color(0.45f, 0.35f, 0.05f, 0.85f) : localVictim ? new Color(0.45f, 0.05f, 0.08f, 0.85f) : new Color(0.03f, 0.02f, 0.06f, 0.75f);
            bg.raycastTarget = false;
            float x = -12;
            Text Name(string n, string s2, Color c)
            {
                var t = UIKit.Txt(rt, n, s2, 20, c, TextAnchor.MiddleRight, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(x, 0), new Vector2(220, 36), FontStyle.Bold);
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                float w = Mathf.Min(220, t.preferredWidth + 2);
                t.rectTransform.sizeDelta = new Vector2(w, 36);
                x -= w + 8;
                return t;
            }
            void Face(string n, byte hero)
            {
                var f = UIKit.Img(rt, n, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(x, 0), new Vector2(34, 34), Color.white, UIKit.HeroFace((HeroId)hero), false);
                f.preserveAspect = true;
                x -= 40;
            }
            if (string.IsNullOrEmpty(killerName)) killerName = Loc.S("The Crypt", "Mahzen");
            Name("v", victimName, TeamC(vTeam, victimId));
            Face("vf", vHero);
            UIKit.Txt(rt, "sep", "»", 26, UIKit.Red, TextAnchor.MiddleCenter, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(x, 0), new Vector2(26, 36), FontStyle.Bold);
            x -= 32;
            if (kHero != 255) Face("kf", kHero);
            Name("k", killerName, TeamC(kTeam, killerId));
            rt.sizeDelta = new Vector2(-x + 4, 40);
            killFeedRows.Add(new FeedRow { rt = rt, cg = cg, t = 0 });
            while (killFeedRows.Count > 6) { Destroy(killFeedRows[0].rt.gameObject); killFeedRows.RemoveAt(0); }

            string[] streakText = { "", Loc.S("FIRST BLOOD!", "İLK KAN!"), Loc.S("DOUBLE KO!", "ÇİFTE NAKAVT!"), Loc.S("TRIPLE KO!", "ÜÇLÜ NAKAVT!"), Loc.S("UNSTOPPABLE!", "DURDURULAMAZ!"), Loc.S("OWNER OF THE STAGE!", "SAHNENİN HAKİMİ!") };
            if (localKiller)
            {
                Sfx.Play2D("kill", 0.9f);
                if (streak > 0 && streak < streakText.Length) Announce(streakText[streak], 5);
                else Announce(victimName + Loc.S(" DOWN!", " NAKAVT!"), 7);
            }
            else if (streak == 1) Announce(Loc.S("FIRST BLOOD — ", "İLK KAN — ") + killerName, 1);
            else if (streak >= 3 && streak < streakText.Length) Announce(killerName + ": " + streakText[streak], 0);
            if (localVictim) Sfx.Play2D("death", 0.5f, 0.8f);
        }

        /// <summary>style: 0 info, 1 red, 2 big yellow, 3 blue team, 4 red team, 5 streak, 6 ult, 7 kill confirm</summary>
        public void Announce(string text, byte style) => Announce(text, style, null);

        public void Announce(string text, byte style, Color? color)
        {
            if (announceRoot == null) return;
            int size = style == 2 || style == 5 ? 76 : style == 7 ? 40 : 48;
            Color c = style == 1 ? UIKit.Red : style == 2 ? UIKit.Yellow : style == 3 ? TeamInfo.A : style == 4 ? TeamInfo.B : style == 5 ? UIKit.Yellow : style == 6 ? new Color(0.9f, 0.2f, 0.28f) : style == 7 ? Color.white : Color.white;
            if (color.HasValue) c = color.Value;
            var t = UIKit.Txt(announceRoot, "ann", text, size, c, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(1400, 100), FontStyle.Bold, true);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            anns.Add(new Ann { text = t, t = 0, life = style == 7 ? 1.4f : 2.4f, scale = style == 2 || style == 5 ? 1.6f : 1.3f });
            while (anns.Count > 3) { Destroy(anns[0].text.gameObject); anns.RemoveAt(0); }
        }

        void UpdateAnnouncements()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = anns.Count - 1; i >= 0; i--)
            {
                var a = anns[i];
                a.t += dt;
                if (a.t > a.life) { Destroy(a.text.gameObject); anns.RemoveAt(i); continue; }
                float pop = a.t < 0.15f ? Mathf.Lerp(a.scale, 1f, a.t / 0.15f) : 1f;
                a.text.rectTransform.localScale = Vector3.one * pop;
                var c = a.text.color;
                c.a = Mathf.Clamp01((a.life - a.t) / 0.4f);
                a.text.color = c;
            }
            for (int i = 0; i < anns.Count; i++)
            {
                var rt = anns[anns.Count - 1 - i].text.rectTransform;
                rt.anchoredPosition = Vector2.Lerp(rt.anchoredPosition, new Vector2(0, -i * 70), dt * 12f);
            }
        }
    }
}
