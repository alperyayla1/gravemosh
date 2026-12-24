using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Ruckus
{
    /// <summary>Profile (league, level, stats, mastery, recent matches, titles) and Locker (skins + accessories) screens.</summary>
    public partial class GameUI
    {
        RectTransform profilePanel, lockerPanel;
        bool profileDirty = true, lockerDirty = true;

        // profile widgets
        Image pfEmblem, pfXpFill, pfRpFill, pfPeakEmblem, pfWrFill;
        Text pfRank, pfRp, pfPeak, pfName, pfTitle, pfLevel, pfXp, pfWr, pfWl, pfKda;
        UIKit.Btn pfTitleBtn;
        readonly List<Text> pfChips = new List<Text>();
        readonly List<(Image face, List<Image> pips, Image fill, Text games, Text wr, Text kda)> pfHeroes = new List<(Image, List<Image>, Image, Text, Text, Text)>();
        readonly List<(RectTransform rt, Image bar, Image face, Image star, Text kda, Image arrow, Text rp)> pfRecent = new List<(RectTransform, Image, Image, Image, Text, Image, Text)>();
        Text pfRecentEmpty;

        // locker widgets
        int lockerHero, lkHover = -1;
        readonly List<UIKit.Btn> lkHeroTabs = new List<UIKit.Btn>();
        class LkTile { public UIKit.Btn btn; public Image main, lockI, reqI; public Text reqT; }
        readonly List<LkTile> lkSkins = new List<LkTile>(), lkHeads = new List<LkTile>(), lkBacks = new List<LkTile>();
        Text lkCaption;

        // end-of-match reward
        float recordAt = -1;
        MatchReward lastReward;
        Text endReward, endRankUp;
        Image endEmblem;

        public bool LockerOpen => menuSub == 4;

        /// <summary>Autotest helper: open a menu sub-screen (0 main, 3 profile, 4 locker).</summary>
        public void DebugMenu(int sub, int hero = 0)
        {
            menuSub = sub;
            lockerHero = hero;
            profileDirty = lockerDirty = true;
        }

        void ClearProfileRefs()
        {
            pfChips.Clear(); pfHeroes.Clear(); pfRecent.Clear();
            lkHeroTabs.Clear(); lkSkins.Clear(); lkHeads.Clear(); lkBacks.Clear();
            profileDirty = lockerDirty = true;
        }

        static Sprite RankSprite(int tier) => UIKit.TexSprite("UI/Rank_" + Mathf.Clamp(tier, 0, Profile.TopTier));

        // ================================================================ PROFILE
        static readonly string[] StatGlyphs = { "matches", "kills", "deaths", "assists", "mvp", "streak", "damage", "heal" };

        void BuildProfile()
        {
            profilePanel = UIKit.Fill(root, "Profile");
            var bg = profilePanel.gameObject.AddComponent<Image>();
            bg.color = new Color(0.025f, 0.02f, 0.03f, 0.96f);
            UIKit.FillImg(profilePanel, "vig", new Color(0.35f, 0.02f, 0.06f, 0.35f), UIKit.Vignette).raycastTarget = false;
            var top = new Vector2(0, 1);
            var mid = new Vector2(0.5f, 0.5f);

            UIKit.Txt(profilePanel, "head", Loc.S("PROFILE", "PROFİL"), 54, Color.white, TextAnchor.MiddleLeft, top, top, new Vector2(60, -30), new Vector2(600, 70), FontStyle.Bold, true);
            UIKit.Img(profilePanel, "rule", top, top, new Vector2(60, -104), new Vector2(1800, 3), new Color(UIKit.Pink.r, UIKit.Pink.g, UIKit.Pink.b, 0.8f), UIKit.White);

            // ---- league card: emblem, rank, RP bar, peak
            var card = (RectTransform)UIKit.Img(profilePanel, "league", top, top, new Vector2(60, -130), new Vector2(520, 560), UIKit.Dark2, UIKit.Rounded).transform;
            pfEmblem = UIKit.Img(card, "emblem", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -30), new Vector2(300, 300), Color.white, null, false);
            pfEmblem.preserveAspect = true;
            pfRank = UIKit.Txt(card, "rank", "", 46, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -338), new Vector2(500, 58), FontStyle.Bold, true);
            var rpBar = UIKit.MakeBar(card, "rpBar", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -410), new Vector2(420, 24), UIKit.Pink, false);
            pfRpFill = rpBar.fill;
            pfRp = UIKit.Txt(rpBar.rt, "rp", "", 18, Color.white, TextAnchor.MiddleCenter, mid, mid, Vector2.zero, new Vector2(420, 24), FontStyle.Bold, true);
            var peakG = UIKit.Img(card, "peakG", new Vector2(0.5f, 0), new Vector2(1, 0.5f), new Vector2(-96, 52), new Vector2(30, 30), Color.white, UIKit.Glyph("up"), false);
            peakG.preserveAspect = true;
            pfPeakEmblem = UIKit.Img(card, "peakE", new Vector2(0.5f, 0), new Vector2(1, 0.5f), new Vector2(-50, 52), new Vector2(50, 50), Color.white, null, false);
            pfPeakEmblem.preserveAspect = true;
            pfPeak = UIKit.Txt(card, "peak", "", 22, UIKit.TextDim, TextAnchor.MiddleLeft, new Vector2(0.5f, 0), new Vector2(0, 0.5f), new Vector2(-40, 52), new Vector2(260, 30), FontStyle.Bold);

            // ---- identity + level
            float x0 = 620;
            pfName = UIKit.Txt(profilePanel, "name", "", 52, Color.white, TextAnchor.MiddleLeft, top, top, new Vector2(x0, -128), new Vector2(760, 64), FontStyle.Bold, true);
            pfTitle = UIKit.Txt(profilePanel, "title", "", 26, UIKit.Pink, TextAnchor.MiddleLeft, top, top, new Vector2(x0, -190), new Vector2(560, 34), FontStyle.Bold);
            pfTitleBtn = UIKit.Button(profilePanel, "titleBtn", "", top, top, new Vector2(x0 + 640, -186), new Vector2(132, 42), CycleTitle, null, 20, UIKit.Pink);
            var tg = UIKit.Img(pfTitleBtn.rt, "g", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(16, 0), new Vector2(28, 28), Color.white, UIKit.Glyph("wins"), false);
            tg.preserveAspect = true;
            pfTitleBtn.label.rectTransform.anchoredPosition = new Vector2(18, 0);
            var lvlBadge = UIKit.Img(profilePanel, "lvlBadge", top, top, new Vector2(x0, -236), new Vector2(110, 54), new Color(0.45f, 0.05f, 0.1f, 0.95f), UIKit.Slant);
            pfLevel = UIKit.Txt(lvlBadge.transform, "lvl", "", 28, Color.white, TextAnchor.MiddleCenter, mid, mid, Vector2.zero, new Vector2(110, 54), FontStyle.Bold, true);
            var xpBar = UIKit.MakeBar(profilePanel, "xpBar", top, top, new Vector2(x0 + 126, -250), new Vector2(646, 24), UIKit.Yellow, false);
            pfXpFill = xpBar.fill;
            pfXp = UIKit.Txt(xpBar.rt, "xp", "", 17, Color.white, TextAnchor.MiddleCenter, mid, mid, Vector2.zero, new Vector2(646, 24), FontStyle.Bold, true);

            // ---- win-rate ring + KDA
            var ring = UIKit.Img(profilePanel, "wrRing", top, top, new Vector2(x0, -310), new Vector2(214, 214), new Color(0.55f, 0.07f, 0.12f, 0.85f), UIKit.Ring, false);
            pfWrFill = UIKit.Img(ring.transform, "fill", mid, mid, Vector2.zero, new Vector2(214, 214), UIKit.Green, UIKit.Ring, false);
            pfWrFill.type = Image.Type.Filled; pfWrFill.fillMethod = Image.FillMethod.Radial360; pfWrFill.fillOrigin = 2; pfWrFill.fillClockwise = true;
            var crown = UIKit.Img(ring.transform, "crown", mid, mid, new Vector2(0, 44), new Vector2(46, 46), Color.white, UIKit.Glyph("wins"), false);
            crown.preserveAspect = true;
            pfWr = UIKit.Txt(ring.transform, "wr", "", 48, Color.white, TextAnchor.MiddleCenter, mid, mid, new Vector2(0, -4), new Vector2(200, 60), FontStyle.Bold, true);
            pfWl = UIKit.Txt(ring.transform, "wl", "", 19, UIKit.TextDim, TextAnchor.MiddleCenter, mid, mid, new Vector2(0, -46), new Vector2(200, 26), FontStyle.Bold);
            pfKda = UIKit.Txt(profilePanel, "kda", "", 26, UIKit.Yellow, TextAnchor.MiddleCenter, top, top, new Vector2(x0, -530), new Vector2(214, 34), FontStyle.Bold, true);

            // ---- stat chips (glyph + number, no labels)
            for (int i = 0; i < StatGlyphs.Length; i++)
            {
                int cx = i % 4, cy = i / 4;
                pfChips.Add(UIKit.Chip(profilePanel, "chip" + i, StatGlyphs[i], top, new Vector2(x0 + 238 + cx * 134, -310 - cy * 122), new Vector2(126, 112), 30, 48));
            }

            // ---- hero mastery: face, mastery diamonds, progress, games / win rate / KDA
            UIKit.Txt(profilePanel, "mastLbl", Loc.S("MASTERY", "USTALIK"), 24, UIKit.TextDim, TextAnchor.MiddleLeft, top, top, new Vector2(x0, -572), new Vector2(500, 30), FontStyle.Bold);
            for (int i = 0; i < GameConst.HeroCount; i++)
            {
                var def = HeroDB.All[i];
                var row = (RectTransform)UIKit.Img(profilePanel, "hero" + i, top, top, new Vector2(x0, -608 - i * 96), new Vector2(772, 86), UIKit.Dark2, UIKit.Rounded).transform;
                var face = UIKit.Img(row, "face", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(8, 0), new Vector2(72, 72), Color.white, UIKit.HeroFace((HeroId)i), false);
                face.preserveAspect = true;
                UIKit.Txt(row, "name", def.name, 28, def.color, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(92, 16), new Vector2(200, 34), FontStyle.Bold, true);
                var pips = new List<Image>();
                for (int k = 0; k < Profile.MasteryThresholds.Length; k++)
                {
                    var d = UIKit.Img(row, "pip" + k, new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(102 + k * 22, -18), new Vector2(13, 13), Color.white, UIKit.White, false);
                    d.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
                    pips.Add(d);
                }
                var bar = UIKit.MakeBar(row, "mBar", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(262, -18), new Vector2(150, 12), def.color, false);
                Text Inline(string glyph, float x)
                {
                    var gi = UIKit.Img(row, "g" + glyph, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(x, 0), new Vector2(36, 36), Color.white, UIKit.Glyph(glyph), false);
                    gi.preserveAspect = true;
                    return UIKit.Txt(row, "t" + glyph, "", 24, Color.white, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(x + 42, 0), new Vector2(76, 32), FontStyle.Bold);
                }
                var games = Inline("matches", 440);
                var wr = Inline("wins", 552);
                var kda = Inline("kills", 664);
                pfHeroes.Add((face, pips, bar.fill, games, wr, kda));
            }

            // ---- recent matches: cards (win/loss colour, face, MVP star, K/D/A, RP arrow)
            float rx = 1440;
            UIKit.Txt(profilePanel, "recLbl", Loc.S("LAST MATCHES", "SON MAÇLAR"), 24, UIKit.TextDim, TextAnchor.MiddleLeft, top, top, new Vector2(rx, -128), new Vector2(420, 30), FontStyle.Bold);
            for (int i = 0; i < 10; i++)
            {
                int col = i % 2, rowi = i / 2;
                var row = UIKit.Box(profilePanel, "rec" + i, top, top, top, new Vector2(rx + col * 214, -164 - rowi * 126), new Vector2(206, 116));
                var rbg = row.gameObject.AddComponent<Image>();
                rbg.sprite = UIKit.Rounded; rbg.type = Image.Type.Sliced; rbg.color = UIKit.Dark2;
                var bar = UIKit.Img(row, "bar", new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(8, 104), Color.white, UIKit.RoundedSmall);
                var face = UIKit.Img(row, "face", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(16, 0), new Vector2(84, 84), Color.white, null, false);
                face.preserveAspect = true;
                var star = UIKit.Img(row, "star", new Vector2(0, 1), new Vector2(0.5f, 0.5f), new Vector2(92, -18), new Vector2(34, 34), Color.white, UIKit.Glyph("mvp"), false);
                var kda = UIKit.Txt(row, "kda", "", 24, Color.white, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(108, 18), new Vector2(96, 30), FontStyle.Bold);
                var arrow = UIKit.Img(row, "arrow", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(108, -22), new Vector2(24, 24), Color.white, null, false);
                var rp = UIKit.Txt(row, "rp", "", 22, Color.white, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(136, -22), new Vector2(70, 28), FontStyle.Bold);
                pfRecent.Add((row, bar, face, star, kda, arrow, rp));
            }
            pfRecentEmpty = UIKit.Txt(profilePanel, "recEmpty", Loc.S("No matches yet.", "Henüz maç yok."),
                                      22, UIKit.TextDim, TextAnchor.UpperLeft, top, top, new Vector2(rx, -170), new Vector2(420, 40));

            UIKit.Button(profilePanel, "back", Loc.S("BACK", "GERİ"), new Vector2(0, 0), new Vector2(0, 0), new Vector2(60, 40), new Vector2(240, 70), () => { menuSub = 0; }, null, 30, UIKit.TextDim, true);
        }

        void CycleTitle()
        {
            var p = Profile.P;
            int n = Profile.Titles.Length;
            for (int k = 1; k <= n; k++)
            {
                int t = (p.title + k) % n;
                if (Profile.Titles[t].unlocked(p)) { p.title = t; break; }
            }
            Profile.Save();
            profileDirty = true;
            OnLooksChanged();
        }

        void UpdateProfile()
        {
            if (!profileDirty) return;
            profileDirty = false;
            var p = Profile.P;
            int tier = Profile.Tier(p.rp);
            pfEmblem.sprite = RankSprite(tier);
            pfRank.text = Profile.RankName(p.rp);
            pfRank.color = Profile.TierColors[tier];
            bool top = tier >= Profile.TopTier;
            pfRpFill.fillAmount = top ? 1f : Profile.DivProgress(p.rp) / (float)Profile.DivSize;
            pfRpFill.color = Profile.TierColors[tier];
            pfRp.text = top ? p.rp + " RP" : Profile.DivProgress(p.rp) + " / " + Profile.DivSize;
            pfPeakEmblem.sprite = RankSprite(Profile.Tier(p.peakRp));
            pfPeak.text = Profile.RankName(p.peakRp);
            pfName.text = Game.Settings.playerName;
            pfTitle.text = "« " + Profile.TitleName + " »";
            int unlockedTitles = 0;
            foreach (var t in Profile.Titles) if (t.unlocked(p)) unlockedTitles++;
            pfTitleBtn.label.text = unlockedTitles + "/" + Profile.Titles.Length;
            pfLevel.text = Loc.S("LVL ", "SVY ") + p.level;
            int need = Profile.XpToNext(p.level);
            pfXpFill.fillAmount = p.xp / (float)need;
            pfXp.text = p.xp + " / " + need + " XP";

            float wr = Profile.WinRate;
            pfWrFill.fillAmount = p.matches > 0 ? wr : 0f;
            pfWr.text = p.matches > 0 ? Mathf.RoundToInt(wr * 100) + "%" : "–";
            pfWr.color = p.matches == 0 ? UIKit.TextDim : wr >= 0.5f ? UIKit.Green : Color.white;
            pfWl.text = p.wins + " – " + p.losses;
            pfKda.text = "KDA " + Profile.Kda.ToString("0.00");
            string[] val =
            {
                p.matches.ToString(), p.kills.ToString(), p.deaths.ToString(), p.assists.ToString(), p.mvps.ToString(), p.bestWinStreak.ToString(),
                p.matches > 0 ? Short(p.damage / p.matches) : "–", Short(p.healing),
            };
            for (int i = 0; i < pfChips.Count; i++) pfChips[i].text = val[i];

            for (int i = 0; i < pfHeroes.Count; i++)
            {
                var h = Profile.Hero(i);
                var def = HeroDB.All[i];
                int ml = Profile.MasteryLevel(h.masteryXp);
                int a = Profile.MasteryThresholds[Mathf.Min(ml - 1, Profile.MasteryThresholds.Length - 1)];
                int b = ml < Profile.MasteryThresholds.Length ? Profile.MasteryThresholds[ml] : a;
                var r = pfHeroes[i];
                for (int k = 0; k < r.pips.Count; k++) r.pips[k].color = k < ml ? def.color : new Color(1, 1, 1, 0.12f);
                r.fill.fillAmount = b > a ? (h.masteryXp - a) / (float)(b - a) : 1f;
                float hwr = h.matches > 0 ? h.wins / (float)h.matches : 0;
                float kda = (h.kills + h.assists) / (float)Mathf.Max(1, h.deaths);
                r.games.text = h.matches.ToString();
                r.wr.text = h.matches > 0 ? Mathf.RoundToInt(hwr * 100) + "%" : "–";
                r.kda.text = h.matches > 0 ? kda.ToString("0.0") : "–";
            }
            pfRecentEmpty.gameObject.SetActive(p.recent.Count == 0);
            for (int i = 0; i < pfRecent.Count; i++)
            {
                var r = pfRecent[i];
                bool on = i < p.recent.Count;
                r.rt.gameObject.SetActive(on);
                if (!on) continue;
                var m = p.recent[i];
                Color c = m.result > 0 ? UIKit.Green : m.result < 0 ? UIKit.Red : UIKit.TextDim;
                r.bar.color = c;
                r.face.sprite = UIKit.HeroFace((HeroId)Mathf.Clamp(m.hero, 0, GameConst.HeroCount - 1));
                r.face.color = m.result < 0 ? new Color(0.75f, 0.7f, 0.7f) : Color.white;
                r.star.gameObject.SetActive(m.mvp);
                r.kda.text = m.kills + "/" + m.deaths + "/" + m.assists;
                r.arrow.gameObject.SetActive(m.rpDelta != 0);
                r.arrow.sprite = UIKit.Glyph(m.rpDelta > 0 ? "up" : "down");
                r.rp.text = (m.rpDelta > 0 ? "+" : "") + m.rpDelta;
                r.rp.color = m.rpDelta > 0 ? UIKit.Green : m.rpDelta < 0 ? UIKit.Red : UIKit.TextDim;
            }
        }

        static string Short(long v) => v >= 10000 ? (v / 1000) + "k" : v.ToString();

        // ================================================================ LOCKER
        LkTile LockerTile(string name, Vector2 pos, Vector2 size, float mainSize, Sprite mainSprite, UnityEngine.Events.UnityAction click, int code)
        {
            var top = new Vector2(1, 1);
            var t = new LkTile();
            t.btn = UIKit.Button(lockerPanel, name, "", top, top, pos, size, click, null, 18, UIKit.Yellow);
            t.btn.label.gameObject.SetActive(false);
            t.main = UIKit.Img(t.btn.rt, "main", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 6), new Vector2(mainSize, mainSize), Color.white, mainSprite, false);
            t.main.preserveAspect = true;
            t.lockI = UIKit.Img(t.btn.rt, "lock", new Vector2(1, 1), new Vector2(1, 1), new Vector2(-6, -6), new Vector2(30, 30), Color.white, UIKit.Glyph("lock"), false);
            t.lockI.preserveAspect = true;
            t.reqI = UIKit.Img(t.btn.rt, "req", new Vector2(0.5f, 0), new Vector2(1, 0), new Vector2(4, 4), new Vector2(26, 26), Color.white, null, false);
            t.reqI.preserveAspect = true;
            t.reqT = UIKit.Txt(t.btn.rt, "reqT", "", 18, UIKit.TextDim, TextAnchor.MiddleLeft, new Vector2(0.5f, 0), new Vector2(0, 0), new Vector2(6, 4), new Vector2(60, 26), FontStyle.Bold);
            UIKit.OnHover(t.btn.bg, () => { lkHover = code; lockerDirty = true; }, () => { if (lkHover == code) { lkHover = -1; lockerDirty = true; } });
            return t;
        }

        void BuildLocker()
        {
            lockerPanel = UIKit.Fill(root, "Locker");
            var grad = UIKit.FillImg(lockerPanel, "grad", new Color(0.02f, 0.015f, 0.02f, 0.92f), UIKit.HGrad);
            grad.rectTransform.anchorMin = new Vector2(0.5f, 0);
            grad.raycastTarget = false;
            var top = new Vector2(1, 1);
            float x = -60, w = 760;
            UIKit.Txt(lockerPanel, "head", Loc.S("LOCKER", "DOLAP"), 54, Color.white, TextAnchor.MiddleLeft, top, top, new Vector2(x, -30), new Vector2(w, 70), FontStyle.Bold, true);
            for (int i = 0; i < GameConst.HeroCount; i++)
            {
                int h = i;
                var b = UIKit.Button(lockerPanel, "tab" + i, HeroDB.All[i].name, top, top, new Vector2(x - (2 - i) * 256, -112), new Vector2(244, 70),
                                     () => { lockerHero = h; lockerDirty = true; }, null, 28, HeroDB.All[i].color, true);
                b.label.rectTransform.anchoredPosition = new Vector2(26, 0);
                var f = UIKit.Img(b.rt, "face", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(58, 58), Color.white, UIKit.HeroFace((HeroId)i), false);
                f.preserveAspect = true;
                lkHeroTabs.Add(b);
            }
            // one caption line: the hovered (or equipped) piece and what unlocks it
            lkCaption = UIKit.Txt(lockerPanel, "caption", "", 30, Color.white, TextAnchor.MiddleLeft, top, top, new Vector2(x, -196), new Vector2(w, 40), FontStyle.Bold, true);
            for (int i = 0; i < 4; i++)
            {
                int s = i;
                lkSkins.Add(LockerTile("skin" + i, new Vector2(x - (3 - i) * 190, -244), new Vector2(182, 124), 80, UIKit.Circle, () => Equip(0, s), i));
            }
            UIKit.Txt(lockerPanel, "headLbl", Loc.S("HEAD", "KAFA"), 22, UIKit.TextDim, TextAnchor.MiddleLeft, top, top, new Vector2(x, -384), new Vector2(w, 28), FontStyle.Bold);
            for (int i = 0; i < Cosmetics.Heads.Length; i++)
            {
                int s = i;
                var a = Cosmetics.Heads[i];
                lkHeads.Add(LockerTile("head" + i, new Vector2(x - (Cosmetics.Heads.Length - 1 - i) * 152, -418), new Vector2(144, 120), 80,
                                       UIKit.Glyph(a == null ? "none" : a.model.ToLowerInvariant()), () => Equip(1, s), 10 + i));
            }
            UIKit.Txt(lockerPanel, "backLbl", Loc.S("BACK", "SIRT"), 22, UIKit.TextDim, TextAnchor.MiddleLeft, top, top, new Vector2(x, -556), new Vector2(w, 28), FontStyle.Bold);
            for (int i = 0; i < Cosmetics.Backs.Length; i++)
            {
                int s = i;
                var a = Cosmetics.Backs[i];
                lkBacks.Add(LockerTile("back" + i, new Vector2(x - (Cosmetics.Backs.Length - 1 - i) * 190, -590), new Vector2(182, 120), 86,
                                       UIKit.Glyph(a == null ? "none" : a.model.ToLowerInvariant()), () => Equip(2, s), 20 + i));
            }
            // the hero on the left can be turned around
            var turn = UIKit.Txt(lockerPanel, "turnHint", Loc.S("DRAG TO TURN  ·  A / D", "DÖNDÜRMEK İÇİN SÜRÜKLE  ·  A / D"), 22, new Color(0.86f, 0.82f, 0.76f, 0.85f), TextAnchor.MiddleCenter,
                                 new Vector2(0.27f, 0), new Vector2(0.5f, 0), new Vector2(0, 44), new Vector2(560, 36), FontStyle.Bold, true);
            turn.raycastTarget = false;
            UIKit.Button(lockerPanel, "backBtn", Loc.S("BACK", "GERİ"), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-60, 40), new Vector2(240, 70), () => { menuSub = 0; }, null, 30, UIKit.TextDim, true);
        }

        void Equip(int slot, int index)
        {
            var hr = Profile.Hero(lockerHero);
            Cosmetics.Unlock u = slot == 0 ? Cosmetics.Skins[lockerHero][index].unlock
                               : slot == 1 ? (index == 0 ? new Cosmetics.Unlock(0) : Cosmetics.Heads[index].unlock)
                               : (index == 0 ? new Cosmetics.Unlock(0) : Cosmetics.Backs[index].unlock);
            if (!u.Met) { Sfx.Play2D("ui_click", 0.5f, 0.6f); return; }
            if (slot == 0) hr.skin = index; else if (slot == 1) hr.head = index; else hr.back = index;
            Profile.Save();
            lockerDirty = true;
            OnLooksChanged();
        }

        void OnLooksChanged()
        {
            var lp = NetPlayer.LocalPlayer;
            if (lp != null) lp.SendProfile();
        }

        void UpdateLocker()
        {
            HeroShowcase.I?.Show((HeroId)lockerHero, Profile.LooksFor(lockerHero));
            if (!lockerDirty) return;
            lockerDirty = false;
            var hr = Profile.Hero(lockerHero);
            var def = HeroDB.All[lockerHero];
            for (int i = 0; i < lkHeroTabs.Count; i++) lkHeroTabs[i].SetSelected(i == lockerHero, HeroDB.All[i].color);

            void Req(LkTile t, Cosmetics.Unlock u, bool ok)
            {
                t.lockI.gameObject.SetActive(!ok);
                t.reqI.gameObject.SetActive(!ok);
                t.reqT.gameObject.SetActive(!ok && u.rank < 0);
                if (ok) return;
                if (u.rank >= 0) { t.reqI.sprite = RankSprite(u.rank); t.reqI.rectTransform.anchoredPosition = new Vector2(13, 4); }
                else { t.reqI.sprite = UIKit.Glyph("level"); t.reqI.rectTransform.anchoredPosition = new Vector2(4, 4); t.reqT.text = u.level.ToString(); }
            }

            for (int i = 0; i < lkSkins.Count; i++)
            {
                var sk = Cosmetics.Skins[lockerHero][i];
                var t = lkSkins[i];
                bool ok = sk.unlock.Met;
                t.main.color = ok ? sk.swatch : Color.Lerp(sk.swatch, Color.black, 0.6f);
                Req(t, sk.unlock, ok);
                t.btn.SetSelected(hr.skin == i, def.color);
            }
            void Acc(List<LkTile> list, Cosmetics.Accessory[] arr, int equipped)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    var a = arr[i];
                    bool ok = a == null || a.unlock.Met;
                    list[i].main.color = ok ? Color.white : new Color(0.35f, 0.33f, 0.33f, 0.8f);
                    Req(list[i], a == null ? new Cosmetics.Unlock(0) : a.unlock, ok);
                    list[i].btn.SetSelected(equipped == i, def.color);
                }
            }
            Acc(lkHeads, Cosmetics.Heads, hr.head);
            Acc(lkBacks, Cosmetics.Backs, hr.back);

            // caption: hovered piece, else the equipped skin
            string name; Cosmetics.Unlock un; bool met;
            if (lkHover >= 20 && lkHover - 20 < Cosmetics.Backs.Length) { var a = Cosmetics.Backs[lkHover - 20]; name = a == null ? Cosmetics.NoneName : a.name; un = a == null ? new Cosmetics.Unlock(0) : a.unlock; }
            else if (lkHover >= 10 && lkHover - 10 < Cosmetics.Heads.Length) { var a = Cosmetics.Heads[lkHover - 10]; name = a == null ? Cosmetics.NoneName : a.name; un = a == null ? new Cosmetics.Unlock(0) : a.unlock; }
            else { var sk = Cosmetics.Skins[lockerHero][lkHover >= 0 && lkHover < 4 ? lkHover : hr.skin]; name = sk.name; un = sk.unlock; }
            met = un.Met;
            lkCaption.text = Loc.Up(name) + (met ? "" : "   <size=22><color=#9a9088>" + un.Label + "</color></size>");
            lkCaption.color = met ? Color.white : new Color(1, 1, 1, 0.6f);
        }

        // ================================================================ END-OF-MATCH REWARD
        void BuildRewardWidgets()
        {
            endEmblem = UIKit.Img(endScreen, "emblem", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-330, -268), new Vector2(84, 84), Color.white, null, false);
            endEmblem.preserveAspect = true;
            endReward = UIKit.Txt(endScreen, "reward", "", 28, Color.white, TextAnchor.MiddleLeft, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(60, -288), new Vector2(700, 44), FontStyle.Bold, true);
            endRankUp = UIKit.Txt(endScreen, "rankup", "", 30, UIKit.Yellow, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -332), new Vector2(1000, 40), FontStyle.Bold, true);
            endEmblem.gameObject.SetActive(false);
        }

        void ScheduleRecord() { recordAt = Time.unscaledTime + 0.8f; lastReward = default; }

        void TickRecord()
        {
            if (recordAt < 0 || Time.unscaledTime < recordAt) return;
            recordAt = -1;
            var mm = MatchManager.I;
            if (mm == null || mm.Phase != MatchPhase.Ended) return;
            ulong me = Unity.Netcode.NetworkManager.Singleton != null ? Unity.Netcode.NetworkManager.Singleton.LocalClientId : 0;
            ScoreRow? mine = null;
            bool bots = false;
            foreach (var r in mm.rows)
            {
                if (r.bot) bots = true;
                else if (r.client == me) mine = r;
            }
            if (!mine.HasValue) return;
            var row = mine.Value;
            int w = mm.winnerNv.Value;
            int result = w < 0 ? 0 : (w == row.team ? 1 : -1);
            bool mvp = mm.mvpSlotNv.Value == row.slot;
            int mineScore = row.team == 0 ? mm.scoreANv.Value : mm.scoreBNv.Value;
            int theirs = row.team == 0 ? mm.scoreBNv.Value : mm.scoreANv.Value;
            lastReward = mm.Mode == GameMode.NightWatch ? Profile.RecordNight(row, result > 0, mvp, mm.starsNv.Value)
                                                        : Profile.Record(row, result, mvp, bots, mm.BotDiff, mineScore, theirs);
            profileDirty = lockerDirty = true;
            ShowReward();
            OnLooksChanged();
        }

        void ShowReward()
        {
            if (endReward == null) return;
            var rw = lastReward;
            endEmblem.gameObject.SetActive(rw.valid);
            if (!rw.valid) { endReward.text = ""; endRankUp.text = ""; return; }
            endEmblem.sprite = RankSprite(Profile.Tier(rw.newRp));
            string rp = (rw.rpDelta > 0 ? "<color=#3dff8a>+" : rw.rpDelta < 0 ? "<color=#ff3b4a>" : "<color=#c8c0b0>+") + rw.rpDelta + " RP</color>";
            endReward.text = rw.night ? "+" + rw.xp + " XP" : "+" + rw.xp + " XP     " + rp + "     " + Profile.RankName(rw.newRp);
            string up = "";
            if (rw.rankUp) up = Loc.S("RANK UP!  ", "RÜTBE ATLADIN!  ") + Profile.RankName(rw.newRp);
            else if (rw.rankDown) up = Loc.S("Demoted to ", "Düştün: ") + Profile.RankName(rw.newRp);
            if (rw.newLevel > rw.oldLevel) up += (up.Length > 0 ? "     •     " : "") + Loc.S("LEVEL UP!  ", "SEVİYE ATLADIN!  ") + rw.newLevel;
            if (rw.masteryLevelUp > 0) up += (up.Length > 0 ? "     •     " : "") + Loc.S("MASTERY ", "USTALIK ") + rw.masteryLevelUp;
            endRankUp.text = up;
            endRankUp.color = rw.rankDown ? UIKit.TextDim : UIKit.Yellow;
            if (rw.rankUp || rw.newLevel > rw.oldLevel) Sfx.Play2D("ult_ready", 0.8f);
        }
    }
}
