using UnityEngine;
using UnityEngine.UI;

namespace Ruckus
{
    /// <summary>HUD of everything you can pick a fight over: the two item pockets, the health gauge, what is on you, the booth.</summary>
    public partial class GameUI
    {
        UIKit.Bar regenBar;
        readonly Image[] pockets = new Image[2];
        Image pocketGauge;
        Text pocketHint;
        RectTransform pocketRoot, boothMarker;
        float pocketHintUntil;
        int pocketShown = -1;
        Image boothIcon, boothRing, boothA, boothB;
        Text boothText;
        static readonly (Buff f, string glyph)[] buffGlyphs =
        {
            (Buff.Super, "super"), (Buff.Guard, "armor"), (Buff.Fast, "speed"), (Buff.Boxed, "it_box"), (Buff.Stuck, "it_jelly"), (Buff.Poisoned, "it_poison"),
        };
        readonly RectTransform[] buffIcons = new RectTransform[6];

        void BuildItemHud(Transform panel)
        {
            // fills in the time since the last hit; full = health comes back fast
            regenBar = UIKit.MakeBar(panel, "regen", new Vector2(0, 1), new Vector2(0, 1), new Vector2(164, -127), new Vector2(380, 12), new Color(0.45f, 1f, 0.6f), false);

            for (int i = 0; i < buffIcons.Length; i++)
            {
                var bg = UIKit.Img(hud, "buff" + i, Vector2.zero, Vector2.zero, new Vector2(24, 194), new Vector2(50, 50), new Color(0.03f, 0.025f, 0.03f, 0.85f), UIKit.Rounded);
                UIKit.Img(bg.transform, "g", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40, 40), Color.white, UIKit.Glyph(buffGlyphs[i].glyph), false);
                buffIcons[i] = bg.rectTransform;
            }

            // two pockets to the right of the special; Q uses the big one
            pocketRoot = UIKit.Box(hud, "items", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(382, 40), new Vector2(170, 96));
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? 84f : 60f;
                var bg = UIKit.Img(pocketRoot, "p" + i, new Vector2(0, 0), new Vector2(0, 0), new Vector2(i == 0 ? 0 : 92, 12), new Vector2(s, s), new Color(0.03f, 0.025f, 0.03f, 0.9f), UIKit.Rounded);
                pockets[i] = UIKit.Img(bg.transform, "icon", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(s - 14, s - 14), Color.white, null, false);
            }
            var gb = UIKit.Img(pocketRoot, "gaugeBg", new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, -2), new Vector2(152, 9), new Color(0, 0, 0, 0.8f), UIKit.RoundedSmall);
            pocketGauge = UIKit.Img(gb.transform, "f", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(2, 0), new Vector2(148, 5), UIKit.Yellow, UIKit.White, false);
            pocketGauge.type = Image.Type.Filled; pocketGauge.fillMethod = Image.FillMethod.Horizontal; pocketGauge.fillOrigin = 0;
            var kb = UIKit.Img(pocketRoot, "keyBg", new Vector2(0, 0), new Vector2(0.5f, 0.5f), new Vector2(42, 14), new Vector2(34, 24), new Color(0, 0, 0, 0.9f), UIKit.RoundedSmall);
            UIKit.Txt(kb.transform, "key", "Q", 15, UIKit.Yellow, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34, 24), FontStyle.Bold, false, false);
            pocketHint = UIKit.Txt(hud, "itemHint", "", 20, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 218), new Vector2(1000, 30), FontStyle.Bold, true);
        }

        void UpdateItemHud(MatchManager mm, Brawler local, float dt)
        {
            float g = local.regenNv.Value;
            bool hurt = local.Hp < local.MaxHp - 1f && !local.IsDead;
            regenBar.rt.gameObject.SetActive(hurt);
            regenBar.Set(g, dt);
            regenBar.fill.color = g >= 1f ? Color.Lerp(new Color(0.45f, 1f, 0.6f), Color.white, 0.5f + 0.5f * Mathf.Sin(Time.time * 10f)) : new Color(0.3f, 0.75f, 0.5f);

            int n = 0;
            for (int i = 0; i < buffIcons.Length; i++)
            {
                bool on = local.Is(buffGlyphs[i].f) && !local.IsDead;
                if (buffIcons[i].gameObject.activeSelf != on) buffIcons[i].gameObject.SetActive(on);
                if (on) buffIcons[i].anchoredPosition = new Vector2(24 + 56 * n++, 194);
            }

            int it = local.itemNv.Value;
            for (int i = 0; i < 2; i++)
            {
                int id = (it >> (4 * i)) & 15;
                pockets[i].enabled = id != 0;
                if (id != 0) pockets[i].sprite = UIKit.Glyph(ItemInfo.Icon(id));
            }
            pocketGauge.fillAmount = local.itemGaugeNv.Value;
            int first = it & 15;
            if (first != pocketShown)
            {
                pocketShown = first;
                pocketHintUntil = first != 0 ? Time.time + 4.5f : 0f;
                pocketHint.text = first != 0 ? "[Q]  " + ItemInfo.Name(first) + ":  " + ItemInfo.What(first) : "";
            }
            pocketHint.color = new Color(1f, 0.9f, 0.55f, Mathf.Clamp01((pocketHintUntil - Time.time) * 2f));
        }

        void BuildBoothMarker()
        {
            boothMarker = UIKit.Box(world, "booth", Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120, 100));
            boothRing = UIKit.Img(boothMarker, "ring", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 14), new Vector2(62, 62), new Color(0.05f, 0.04f, 0.08f, 0.9f), UIKit.Circle, false);
            boothIcon = UIKit.Img(boothMarker, "icon", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 14), new Vector2(46, 46), Color.white, null, false);
            Image Bar(string n, float y)
            {
                var bg = UIKit.Img(boothMarker, n + "bg", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, y), new Vector2(92, 9), new Color(0, 0, 0, 0.85f), UIKit.White, false);
                var f = UIKit.Img(bg.transform, n, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(88, 6), Color.white, UIKit.White, false);
                f.type = Image.Type.Filled; f.fillMethod = Image.FillMethod.Horizontal; f.fillOrigin = 0;
                return f;
            }
            boothA = Bar("a", -24);
            boothB = Bar("b", -35);
            boothText = UIKit.Txt(boothMarker, "t", "", 16, Color.white, TextAnchor.LowerCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0), new Vector2(0, 46), new Vector2(300, 22), FontStyle.Bold, true);
        }

        /// <summary>Over the booth while it is open: the boost and how far each team has got breaking it.</summary>
        void UpdateBoothMarker(MatchManager mm, Camera cam, Brawler local)
        {
            var k = mm.kioskNv.Value;
            bool on = mm.Phase == MatchPhase.Playing && k.open && k.spot < Arena.Kiosks.Count && local != null && !local.IsDead;
            if (boothMarker.gameObject.activeSelf != on) boothMarker.gameObject.SetActive(on);
            if (!on) return;
            Vector3 sp = cam.WorldToScreenPoint(Arena.Kiosks[k.spot] + Vector3.up * 3.9f);
            if (sp.z < 0) { sp.x = Screen.width - sp.x; sp.y = 0; }
            float m = Screen.height / 1080f;
            sp.x = Mathf.Clamp(sp.x, 90 * m, Screen.width - 90 * m);
            sp.y = Mathf.Clamp(sp.y, 250 * m, Screen.height - 190 * m);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(world, sp, null, out var lp);
            boothMarker.anchoredPosition = lp + new Vector2(world.rect.width * 0.5f, world.rect.height * 0.5f);
            boothIcon.sprite = UIKit.Glyph(BoostInfo.Icon(k.boost));
            bool two = mm.Mode != GameMode.NightWatch;
            float hp = mm.KioskHp;
            boothA.fillAmount = Mathf.Clamp01(k.a / hp);
            boothB.fillAmount = Mathf.Clamp01(k.b / hp);
            boothA.color = TeamInfo.A;
            boothB.color = TeamInfo.B;
            boothB.transform.parent.gameObject.SetActive(two);
            float d = Vector3.Distance(local.transform.position, Arena.Kiosks[k.spot]);
            boothText.text = d < 9f ? BoostInfo.Name(k.boost) : Mathf.RoundToInt(d) + " m";
            boothText.color = BoostInfo.Color(k.boost);
        }
    }
}
