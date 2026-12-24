using UnityEngine;
using UnityEngine.UI;

namespace Ruckus
{
    /// <summary>HUD of the modes with the dead: wave and stars, the boss's health, hero change, reviving.</summary>
    public partial class GameUI
    {
        RectTransform nightPanel, bossPanel, swapPanel;
        readonly Image[] waveStars = new Image[4];
        Text nightText, bossName;
        UIKit.Bar bossBar;
        ulong bossShown = ulong.MaxValue;
        class SwapCard { public Image face, ring; public Text key; }
        readonly SwapCard[] swapCards = new SwapCard[GameConst.HeroCount];
        static readonly Color StarOff = new Color(1f, 1f, 1f, 0.14f);

        void BuildHordeHud()
        {
            nightPanel = UIKit.Box(hud, "night", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -106), new Vector2(520, 40));
            for (int i = 0; i < 4; i++)
                waveStars[i] = UIKit.Img(nightPanel, "star" + i, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-51 + i * 34, 0), new Vector2(32, 32), StarOff, UIKit.Star);
            nightText = UIKit.Txt(nightPanel, "txt", "", 18, UIKit.TextDim, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 1), new Vector2(0, 4), new Vector2(520, 24), FontStyle.Bold, true);

            bossPanel = UIKit.Box(hud, "boss", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -172), new Vector2(680, 56));
            bossName = UIKit.Txt(bossPanel, "name", "", 24, TeamInfo.Horde, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(680, 28), FontStyle.Bold, true);
            bossBar = UIKit.MakeBar(bossPanel, "hp", new Vector2(0.5f, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(680, 22), new Color(0.72f, 0.1f, 0.16f));

            swapPanel = UIKit.Box(hud, "swap", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 246), new Vector2(420, 110));
            UIKit.Txt(swapPanel, "t", Loc.S("CHANGE HERO", "KARAKTER DEĞİŞTİR"), 18, UIKit.TextDim, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(420, 24), FontStyle.Bold, true);
            for (int i = 0; i < swapCards.Length; i++)
            {
                var c = new SwapCard();
                float x = (i - (swapCards.Length - 1) * 0.5f) * 92f;
                c.ring = UIKit.Img(swapPanel, "ring" + i, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(x, 0), new Vector2(80, 80), Color.white, UIKit.Rounded);
                c.face = UIKit.Img(c.ring.transform, "face", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(72, 72), Color.white, UIKit.HeroFace((HeroId)i), false);
                c.face.preserveAspect = true;
                var kb = UIKit.Img(c.ring.transform, "k", new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(28, 24), new Color(0, 0, 0, 0.92f), UIKit.RoundedSmall);
                c.key = UIKit.Txt(kb.transform, "t", (i + 1).ToString(), 16, UIKit.Yellow, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(28, 24), FontStyle.Bold, false, false);
                swapCards[i] = c;
            }
        }

        /// <summary>Stars this wave is still worth right now (the clock eats them).</summary>
        static int StarsLeft(MatchManager mm, float now)
        {
            float share = (now - mm.waveTimeNv.Value) / Mathf.Max(1f, mm.waveParNv.Value);
            return share <= 0.6f ? 4 : share <= 0.85f ? 3 : share <= 1.2f ? 2 : 1;
        }

        void UpdateHordeHud(MatchManager mm, Brawler local, float now, float dt)
        {
            bool playing = mm.Phase == MatchPhase.Playing;
            bool night = mm.Mode == GameMode.NightWatch;
            nightPanel.gameObject.SetActive(night);
            if (night)
            {
                bool fight = mm.Wave == MatchManager.WaveState.Fight;
                scoreAText.text = Mathf.Max(1, mm.waveNv.Value + (fight ? 0 : playing ? 1 : 0)) + "/" + mm.wavesNv.Value;
                scoreALabel.text = Loc.S("WAVE", "DALGA");
                scoreBText.text = mm.hordeLeftNv.Value.ToString();
                scoreBLabel.text = Loc.S("DEAD LEFT", "KALAN ÖLÜ");
                scoreABg.color = TeamInfo.A;
                scoreBBg.color = new Color(0.26f, 0.42f, 0.1f);
                modeText.text = ModeInfo.Name(mm.Mode);
                float t = !playing ? 0f : fight ? now - mm.waveTimeNv.Value : Mathf.Max(0f, mm.waveTimeNv.Value - now);
                int s = fight ? Mathf.FloorToInt(t) : Mathf.CeilToInt(t);
                timerText.text = s / 60 + ":" + (s % 60).ToString("00");
                bool rage = fight && mm.rageNv.Value;
                timerText.color = rage ? Color.Lerp(UIKit.Red, Color.white, Mathf.PingPong(Time.time * 2f, 0.5f)) : fight ? Color.white : UIKit.Yellow;
                int stars = fight ? StarsLeft(mm, now) : mm.waveNv.Value > 0 ? mm.waveStarsNv.Value : 0;
                for (int i = 0; i < 4; i++) waveStars[i].color = i < stars ? (fight ? new Color(1f, 0.85f, 0.4f, 0.8f) : UIKit.Yellow) : StarOff;
                nightText.text = Loc.S("STARS ", "YILDIZ ") + mm.starsNv.Value + "   •   " + Loc.S("ENCORE x", "BİS x") + mm.encoresNv.Value +
                                 (rage ? "   •   " + Loc.S("THE DEAD ARE RAGING", "ÖLÜLER ÖFKELİ") : playing && !fight ? "   •   " + Loc.S("NEXT WAVE", "SIRADAKİ DALGA") : "");
            }

            var boss = mm.bossNv.Value != ulong.MaxValue ? MatchManager.FindBrawler(mm.bossNv.Value) : null;
            bool bossOn = boss != null && !boss.IsDead && mm.Phase != MatchPhase.Ended;
            if (bossPanel.gameObject.activeSelf != bossOn) bossPanel.gameObject.SetActive(bossOn);
            if (bossOn)
            {
                if (bossShown != mm.bossNv.Value) { bossShown = mm.bossNv.Value; bossBar.Snap(1f); }
                bossBar.Set(boss.Hp / boss.MaxHp, dt);
                bool open = boss.Has(BFlags.Stunned);
                bossName.text = boss.Def.name + (open ? Loc.S("  -  OPEN, HIT HIM!", "  -  AÇIK VERDİ, VUR!") : "");
                bossName.color = open ? UIKit.Yellow : TeamInfo.Horde;
            }

            bool swap = local != null && mm.SwapOpen(local);
            if (swapPanel.gameObject.activeSelf != swap) swapPanel.gameObject.SetActive(swap);
            if (swap)
                for (int i = 0; i < swapCards.Length; i++)
                {
                    bool me = (int)local.Hero == i;
                    swapCards[i].ring.color = me ? HeroDB.Get(i).color : new Color(0.05f, 0.04f, 0.06f, 0.85f);
                    swapCards[i].face.color = me ? Color.white : new Color(0.62f, 0.62f, 0.62f);
                }

            if (night && local != null && local.IsDead && playing)
            {
                float p = local.reviveNv.Value;
                deathTitle.text = Loc.S("YOU'RE DOWN!", "DÜŞTÜN!");
                deathSub.text = p > 0f ? Loc.S("Getting you up...  %", "Kaldırılıyorsun...  %") + Mathf.RoundToInt(p * 100f)
                                       : Loc.S("An ally next to you can hold [E] to get you up.\nClearing the wave brings you back too.", "Yanına gelen bir takım arkadaşın [E] basılı tutup seni kaldırabilir.\nDalga temizlenince de geri dönersin.");
            }
            else deathTitle.text = Loc.S("KNOCKED OUT!", "NAKAVT!");
        }

        /// <summary>One of the dead went down.</summary>
        public void OnMobKill(Brawler killer, Vector3 at, byte points)
        {
            if (killer == null || killer != MatchManager.Local) return;
            if (points > 0) DamageNumber(at, "+" + points, UIKit.Yellow, points >= 10 ? 60 : 38);
            Sfx.Play2D("kill", 0.3f);
        }

        /// <summary>Night Watch end card. Returns false in every other mode.</summary>
        bool NightEnd(MatchManager mm)
        {
            if (mm.Mode != GameMode.NightWatch) return false;
            bool won = mm.winnerNv.Value == 0;
            endTitle.text = won ? Loc.S("DAWN BREAKS!", "ŞAFAK SÖKTÜ!") : Loc.S("THE DEAD WIN", "ÖLÜLER KAZANDI");
            endTitle.color = won ? UIKit.Yellow : UIKit.Red;
            endSub.text = Loc.S("Wave ", "Dalga ") + mm.waveNv.Value + "/" + mm.wavesNv.Value + "   •   " + Loc.S("Stars ", "Yıldız ") + mm.starsNv.Value + "/" + mm.wavesNv.Value * 4;
            return true;
        }
    }
}
