using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Ruckus
{
    public partial class GameUI
    {
        class SbRow { public RectTransform rt; public Image bg, face, team; public Text name, hero, k, d, a, dmg, heal; }
        readonly List<SbRow> sbRows = new List<SbRow>();
        Text sbTitle, sbTeamA, sbTeamB;
        RectTransform sbBox;
        float sbRefresh;

        Text endTitle, endSub, endTimer, mvpName, mvpStats;
        Image mvpImage, endGlow;
        RectTransform mvpCard;
        int endBuiltFor = -1;

        void BuildScoreboard()
        {
            scoreboard = UIKit.Fill(root, "Scoreboard");
            sbBox = (RectTransform)UIKit.Img(scoreboard, "box", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(1240, 660), UIKit.Dark2, UIKit.Rounded).transform;
            sbTitle = UIKit.Txt(sbBox, "title", Loc.S("SCOREBOARD", "SKOR TABLOSU"), 40, Color.white, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(30, -18), new Vector2(700, 50), FontStyle.Bold, true);
            string[] heads = { Loc.S("PLAYER", "OYUNCU"), Loc.S("KILLS", "LEŞ"), Loc.S("DEATHS", "ÖLÜM"), Loc.S("ASSISTS", "ASİST"), Loc.S("DAMAGE", "HASAR"), Loc.S("HEALING", "İYİLEŞTİRME") };
            float[] xs = { 90, 640, 740, 840, 950, 1090 };
            for (int i = 0; i < heads.Length; i++)
                UIKit.Txt(sbBox, "h" + i, heads[i], 18, UIKit.TextDim, i == 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter, new Vector2(0, 1), new Vector2(i == 0 ? 0 : 0.5f, 0.5f),
                          new Vector2(xs[i], -88), new Vector2(i == 0 ? 300 : 130, 26), FontStyle.Bold);
            sbTeamA = UIKit.Txt(sbBox, "ta", "", 22, TeamInfo.A, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(30, -120), new Vector2(600, 28), FontStyle.Bold);
            sbTeamB = UIKit.Txt(sbBox, "tb", "", 22, TeamInfo.B, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(30, -390), new Vector2(600, 28), FontStyle.Bold);
            for (int i = 0; i < 8; i++)
            {
                var r = new SbRow();
                r.rt = UIKit.Box(sbBox, "row" + i, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -140 - i * 58), new Vector2(1192, 52));
                r.bg = r.rt.gameObject.AddComponent<Image>();
                r.bg.sprite = UIKit.RoundedSmall; r.bg.type = Image.Type.Sliced; r.bg.raycastTarget = false;
                r.team = UIKit.Img(r.rt, "team", new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(6, 44), Color.white, UIKit.RoundedSmall);
                r.face = UIKit.Img(r.rt, "face", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(46, 46), Color.white, null, false);
                r.face.preserveAspect = true;
                r.name = UIKit.Txt(r.rt, "name", "", 22, Color.white, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(68, 8), new Vector2(420, 28), FontStyle.Bold);
                r.hero = UIKit.Txt(r.rt, "hero", "", 15, UIKit.TextDim, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(68, -13), new Vector2(420, 20));
                Text Col(string n, float x) => UIKit.Txt(r.rt, n, "", 24, Color.white, TextAnchor.MiddleCenter, new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x - 24, 0), new Vector2(130, 40), FontStyle.Bold);
                r.k = Col("k", 640); r.d = Col("d", 740); r.a = Col("a", 840); r.dmg = Col("dmg", 950); r.heal = Col("heal", 1090);
                sbRows.Add(r);
            }
        }

        void UpdateScoreboard(MatchManager mm)
        {
            sbRefresh -= Time.unscaledDeltaTime;
            if (sbRefresh > 0) return;
            sbRefresh = 0.25f;
            var local = MatchManager.Local;
            var mode = mm.Mode;
            bool team = ModeInfo.IsTeam(mode);
            var rows = new List<ScoreRow>();
            foreach (var r in mm.rows) rows.Add(r);
            List<ScoreRow> ordered;
            if (team) ordered = rows.OrderBy(r => r.team).ThenByDescending(r => r.kills).ThenBy(r => r.deaths).ToList();
            else ordered = rows.OrderByDescending(r => r.kills).ThenBy(r => r.deaths).ToList();
            sbTitle.text = ModeInfo.Name(mode) + (team ? "   " + mm.scoreANv.Value + " - " + mm.scoreBNv.Value : "");
            sbTeamA.gameObject.SetActive(team);
            sbTeamB.gameObject.SetActive(team);
            int countA = ordered.Count(r => r.team == 0);
            float y = -140;
            if (team) { sbTeamA.text = Loc.S("CRIMSON  •  ", "KIZIL  •  ") + mm.scoreANv.Value; sbTeamA.rectTransform.anchoredPosition = new Vector2(30, -124); y = -142; }
            for (int i = 0; i < sbRows.Count; i++)
            {
                var row = sbRows[i];
                bool on = i < ordered.Count;
                row.rt.gameObject.SetActive(on);
                if (!on) continue;
                var r = ordered[i];
                if (team && i == countA)
                {
                    y -= 40;
                    sbTeamB.text = Loc.S("FROST  •  ", "AYAZ  •  ") + mm.scoreBNv.Value;
                    sbTeamB.rectTransform.anchoredPosition = new Vector2(30, y + 14);
                    y -= 4;
                }
                row.rt.anchoredPosition = new Vector2(24, y);
                y -= 56;
                bool me = local != null && r.slot == local.slotNv.Value;
                var def = HeroDB.Get(r.hero);
                row.face.sprite = UIKit.HeroFace(def.id);
                row.name.text = r.name.ToString() + (me ? Loc.S("  (YOU)", "  (SEN)") : "");
                row.name.color = me ? UIKit.Yellow : Color.white;
                row.hero.text = def.name + (r.bot ? "  •  BOT" : "");
                row.team.color = team ? TeamInfo.Of(r.team) : TeamInfo.FfaColor(r.team);
                row.bg.color = me ? new Color(0.35f, 0.28f, 0.05f, 0.8f) : new Color(0.07f, 0.06f, 0.065f, 0.88f);
                row.k.text = r.kills.ToString();
                row.d.text = r.deaths.ToString();
                row.a.text = r.assists.ToString();
                row.dmg.text = r.damage.ToString();
                row.heal.text = r.healing.ToString();
                bool isMvp = mm.Phase == MatchPhase.Ended && r.slot == mm.mvpSlotNv.Value;
                if (isMvp) row.hero.text += "  •  MVP";
            }
            float h = -y + 30;
            sbBox.sizeDelta = new Vector2(1240, Mathf.Max(300, h));
            sbBox.anchoredPosition = mm.Phase == MatchPhase.Ended ? new Vector2(250, -110) : new Vector2(0, 10);
            sbBox.localScale = Vector3.one * (mm.Phase == MatchPhase.Ended ? 0.82f : 1f);
        }

        void BuildEnd()
        {
            endScreen = UIKit.Fill(root, "End");
            var dim = endScreen.gameObject.AddComponent<Image>();
            dim.color = new Color(0.02f, 0.01f, 0.05f, 0.55f);
            dim.raycastTarget = false;
            endGlow = UIKit.Img(endScreen, "glow", new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -150), new Vector2(1400, 360), new Color(1, 0.8f, 0.2f, 0.25f), FxSprite("fx_glow"), false);
            endTitle = UIKit.Txt(endScreen, "title", "", 150, UIKit.Yellow, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -50), new Vector2(1600, 180), FontStyle.Bold, true);
            endSub = UIKit.Txt(endScreen, "sub", "", 34, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -220), new Vector2(1400, 50), FontStyle.Bold, true);
            mvpCard = (RectTransform)UIKit.Img(endScreen, "mvp", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(60, -110), new Vector2(380, 640), UIKit.Dark2, UIKit.Rounded).transform;
            UIKit.Txt(mvpCard, "lbl", Loc.S("MATCH MVP", "MAÇIN YILDIZI"), 30, UIKit.Yellow, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -16), new Vector2(380, 40), FontStyle.Bold, true);
            mvpImage = UIKit.Img(mvpCard, "img", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -56), new Vector2(330, 440), Color.white, null, false);
            mvpImage.preserveAspect = true;
            mvpName = UIKit.Txt(mvpCard, "name", "", 30, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 92), new Vector2(360, 40), FontStyle.Bold, true);
            mvpStats = UIKit.Txt(mvpCard, "stats", "", 20, UIKit.TextDim, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 30), new Vector2(360, 60), FontStyle.Bold);
            BuildRewardWidgets();
            endTimer = UIKit.Txt(endScreen, "timer", "", 24, new Color(1, 1, 1, 0.75f), TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 30), new Vector2(900, 34), FontStyle.Bold, true);
        }

        void UpdateEnd(MatchManager mm)
        {
            var local = MatchManager.Local;
            int w = mm.winnerNv.Value;
            float remain = Mathf.Max(0, mm.PhaseEnd - MatchManager.Now);
            endTimer.text = Loc.S("Back to lobby in ", "Lobiye dönülüyor: ") + Mathf.CeilToInt(remain);
            if (endBuiltFor != w * 1000 + mm.mvpSlotNv.Value)
            {
                endBuiltFor = w * 1000 + mm.mvpSlotNv.Value;
                bool team = ModeInfo.IsTeam(mm.Mode);
                bool won = local != null && w >= 0 && local.Team == w;
                if (w < 0) { endTitle.text = Loc.S("DRAW", "BERABERE"); endTitle.color = Color.white; }
                else if (won) { endTitle.text = Loc.S("VICTORY!", "ZAFER!"); endTitle.color = UIKit.Yellow; }
                else { endTitle.text = Loc.S("DEFEAT", "YENİLGİ"); endTitle.color = UIKit.Red; }
                endGlow.color = won ? new Color(1, 0.8f, 0.2f, 0.3f) : w < 0 ? new Color(1, 1, 1, 0.12f) : new Color(1, 0.1f, 0.15f, 0.25f);
                if (team) endSub.text = TeamInfo.Name(0) + " " + mm.scoreANv.Value + "  -  " + mm.scoreBNv.Value + " " + TeamInfo.Name(1);
                else
                {
                    ScoreRow best = default; bool any = false;
                    foreach (var r in mm.rows) if (!any || r.kills > best.kills) { best = r; any = true; }
                    endSub.text = any ? Loc.S("Winner: ", "Kazanan: ") + best.name + " (" + best.kills + Loc.S(" kills)", " leş)") : "";
                }
                var mvp = mm.RowFor(mm.mvpSlotNv.Value);
                mvpCard.gameObject.SetActive(mvp.HasValue);
                if (mvp.HasValue)
                {
                    var r = mvp.Value;
                    var def = HeroDB.Get(r.hero);
                    mvpImage.sprite = UIKit.HeroFull(def.id);
                    mvpName.text = r.name.ToString();
                    mvpName.color = def.color;
                }
            }
            {
                // refresh every frame: the last hits of the match can sync in after the card is built
                var mvpRow = mm.RowFor(mm.mvpSlotNv.Value);
                if (mvpRow.HasValue)
                {
                    var r = mvpRow.Value;
                    mvpStats.text = HeroDB.Get(r.hero).name + "\n" + r.kills + " / " + r.deaths + " / " + r.assists + "   •   " + r.damage + Loc.S(" damage", " hasar");
                }
            }
            float t = Time.time;
            endTitle.rectTransform.localScale = Vector3.one * (1f + Mathf.Sin(t * 3f) * 0.02f);
        }
    }
}
