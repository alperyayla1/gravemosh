using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ruckus
{
    /// <summary>Tiny code-only uGUI toolkit with the RUCKUS look (neon street style).</summary>
    public static class UIKit
    {
        public static Font Font, TitleFont;
        public static Sprite Rounded, RoundedSmall, Circle, Ring, White, VGrad, HGrad, Vignette, Slant, Star;
        static readonly Dictionary<string, Sprite> texSprites = new Dictionary<string, Sprite>();

        // dark goth/rock palette: Pink = crimson accent, Cyan = bone white, Yellow = warm bone/gold
        public static readonly Color Pink = Hex("c8162e"), Cyan = Hex("e6dccb"), Yellow = Hex("e8c37a"), Dark = new Color(0.04f, 0.035f, 0.04f, 0.88f),
                                     Dark2 = new Color(0.07f, 0.06f, 0.065f, 0.94f), Panel = new Color(0.05f, 0.045f, 0.05f, 0.82f),
                                     TextDim = new Color(0.78f, 0.74f, 0.68f), Green = Hex("3dff8a"), Red = Hex("ff3b4a");

        public static Color Hex(string h)
        {
            ColorUtility.TryParseHtmlString("#" + h, out var c);
            return c;
        }

        public static void Init()
        {
            if (Font != null) return;
            Font = Resources.Load<Font>("Fonts/BarlowCondensed-Bold");
            TitleFont = Resources.Load<Font>("Fonts/PirataOne-Regular");
            if (Font == null) Font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (TitleFont == null) TitleFont = Font;
            Rounded = MakeRounded(64, 18, 1.5f);
            RoundedSmall = MakeRounded(32, 7, 1.2f);
            Circle = MakeCircle(128, false);
            Ring = MakeCircle(128, true);
            White = MakeRounded(8, 0, 0);
            VGrad = MakeGrad(true);
            HGrad = MakeGrad(false);
            Vignette = MakeVignette(256);
            Slant = MakeSlant();
            Star = MakeStar(96);
        }

        static Sprite MakeRounded(int size, int radius, float aa)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float a = 1f;
                    if (radius > 0)
                    {
                        float cx = Mathf.Clamp(x + 0.5f, radius, size - radius), cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                        a = Mathf.Clamp01((radius - d) / Mathf.Max(0.01f, aa) + 0.5f);
                    }
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            t.SetPixels32(px);
            t.Apply();
            int b = Mathf.Max(1, radius);
            return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        static Sprite MakeCircle(int size, bool ring)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                    float a = Mathf.Clamp01(r - 1 - d + 0.5f);
                    if (ring) a *= Mathf.Clamp01(d - (r - size * 0.09f) + 0.5f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            t.SetPixels32(px);
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100);
        }

        static Sprite MakeGrad(bool vertical)
        {
            int n = 64;
            var t = new Texture2D(vertical ? 4 : n, vertical ? n : 4, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int i = 0; i < n; i++)
                for (int j = 0; j < 4; j++)
                {
                    float a = i / (float)(n - 1);
                    if (vertical) t.SetPixel(j, i, new Color(1, 1, 1, a)); else t.SetPixel(i, j, new Color(1, 1, 1, a));
                }
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100);
        }

        static Sprite MakeVignette(int size)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2 - 1, dy = (y + 0.5f) / size * 2 - 1;
                    float d = Mathf.Sqrt(dx * dx * 0.8f + dy * dy * 0.8f);
                    float a = Mathf.Clamp01((d - 0.55f) / 0.6f);
                    t.SetPixel(x, y, new Color(1, 1, 1, a * a));
                }
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100);
        }

        /// <summary>A five-pointed star with soft edges.</summary>
        static Sprite MakeStar(int size)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float R = size * 0.48f, r = R * 0.42f, step = Mathf.PI / 5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f - size * 0.5f, y + 0.5f - size * 0.48f);
                    // fold into one half point, then measure the distance to its edge
                    float a = Mathf.Abs(Mathf.Repeat(Mathf.Atan2(p.x, p.y) + step, 2f * step) - step);
                    Vector2 q = new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * p.magnitude;
                    Vector2 tip = new Vector2(0, R), dent = new Vector2(Mathf.Sin(step), Mathf.Cos(step)) * r;
                    Vector2 e = (dent - tip).normalized;
                    float d = (q.x - tip.x) * e.y - (q.y - tip.y) * e.x;
                    t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(d / 1.5f + 0.5f)));
                }
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100);
        }

        static Sprite MakeSlant()
        {
            int w = 64, h = 64;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float edge = 12f * (y / (float)h);
                    float a = Mathf.Clamp01(x - edge + 0.5f) * Mathf.Clamp01((w - 12f + edge) - x + 0.5f);
                    t.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(14, 2, 14, 2));
        }

        public static Sprite TexSprite(string path)
        {
            if (texSprites.TryGetValue(path, out var s)) return s;
            var t = Resources.Load<Texture2D>(path);
            s = t != null ? Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100) : null;
            texSprites[path] = s;
            return s;
        }

        public static Sprite HeroFace(HeroId h) => TexSprite("Renders/Hero_" + h + "_Face");
        public static Sprite HeroFull(HeroId h) => TexSprite("Renders/Hero_" + h + "_Full");
        public static Sprite Icon(HeroId h, string slot) => TexSprite("Icons/Icon_" + h + "_" + slot);
        public static Sprite Pick => TexSprite("UI/combo_pick");
        public static Sprite Glyph(string name) => TexSprite("Glyphs/" + name);

        /// <summary>Calls enter/exit when the pointer moves over the element (makes it a raycast target).</summary>
        public static void OnHover(Component c, Action enter, Action exit = null)
        {
            var g = c.GetComponent<Graphic>();
            if (g != null) g.raycastTarget = true;
            var h = c.gameObject.GetComponent<HoverHook>() ?? c.gameObject.AddComponent<HoverHook>();
            h.enter = enter; h.exit = exit;
        }

        /// <summary>A glyph with a number under it (stats without words).</summary>
        public static Text Chip(Transform parent, string name, string glyph, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize = 30, float glyphSize = 44)
        {
            var bg = Img(parent, name, anchor, new Vector2(0, 1), pos, size, Dark2, Rounded);
            var gi = Img(bg.transform, "g", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(glyphSize, glyphSize), Color.white, Glyph(glyph), false);
            gi.preserveAspect = true;
            return Txt(bg.transform, "v", "", fontSize, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 6), new Vector2(size.x - 8, fontSize + 10), FontStyle.Bold, true);
        }

        // ------------------------------------------------------------ builders
        public static RectTransform Box(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Fill(Transform parent, string name = "fill")
        {
            var rt = Box(parent, name, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            return rt;
        }

        public static Image Img(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color color, Sprite sprite = null, bool sliced = true)
        {
            var rt = Box(parent, name, anchor, anchor, pivot, pos, size);
            var im = rt.gameObject.AddComponent<Image>();
            im.sprite = sprite;
            im.color = color;
            im.raycastTarget = false;
            if (sprite != null && sliced && sprite.border != Vector4.zero) im.type = Image.Type.Sliced;
            return im;
        }

        public static Image FillImg(Transform parent, string name, Color color, Sprite sprite = null)
        {
            var rt = Fill(parent, name);
            var im = rt.gameObject.AddComponent<Image>();
            im.sprite = sprite;
            im.color = color;
            im.raycastTarget = false;
            if (sprite != null && sprite.border != Vector4.zero) im.type = Image.Type.Sliced;
            return im;
        }

        public static Text Txt(Transform parent, string name, string text, int size, Color color, TextAnchor align, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 box,
                               FontStyle style = FontStyle.Normal, bool outline = false, bool shadow = true)
        {
            var rt = Box(parent, name, anchor, anchor, pivot, pos, box);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = size >= 46 ? TitleFont : Font;
            if (size >= 46 && style == FontStyle.Bold) style = FontStyle.Normal;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = style;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            if (outline)
            {
                var o = rt.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(0.03f, 0.02f, 0.06f, 0.95f);
                o.effectDistance = new Vector2(2, -2);
            }
            else if (shadow)
            {
                var s = rt.gameObject.AddComponent<Shadow>();
                s.effectColor = new Color(0, 0, 0, 0.6f);
                s.effectDistance = new Vector2(1.5f, -1.5f);
            }
            return t;
        }

        public class Btn
        {
            public Button button;
            public Image bg, accent;
            public Text label;
            public RectTransform rt;
            public Color baseColor;
            public void SetSelected(bool on, Color c)
            {
                accent.color = on ? c : new Color(c.r, c.g, c.b, 0.0f);
                bg.color = on ? Color.Lerp(baseColor, c, 0.25f) : baseColor;
            }
            public void SetInteractable(bool on)
            {
                button.interactable = on;
                label.color = on ? Color.white : new Color(1, 1, 1, 0.35f);
            }
        }

        public static Btn Button(Transform parent, string name, string label, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, UnityAction onClick,
                                 Color? color = null, int fontSize = 28, Color? accent = null, bool slant = false)
        {
            var rt = Box(parent, name, anchor, anchor, pivot, pos, size);
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = slant ? Slant : Rounded;
            bg.type = Image.Type.Sliced;
            Color bc = color ?? new Color(0.1f, 0.085f, 0.09f, 0.94f);
            bg.color = bc;
            var b = rt.gameObject.AddComponent<Button>();
            var cb = b.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.25f, 1.2f, 1.15f, 1f);
            cb.pressedColor = new Color(0.8f, 0.8f, 0.85f, 1f);
            cb.selectedColor = Color.white;
            cb.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.6f);
            cb.colorMultiplier = 1.4f;
            cb.fadeDuration = 0.08f;
            b.colors = cb;
            b.targetGraphic = bg;
            if (onClick != null) b.onClick.AddListener(onClick);
            b.onClick.AddListener(() => Sfx.Play2D("ui_click", 0.7f));
            var hov = rt.gameObject.AddComponent<HoverSound>();
            _ = hov;
            // accent bar on the left
            var acc = Img(rt, "accent", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(slant ? 6 : 0, 0), new Vector2(6, size.y - 14), accent ?? Pink, RoundedSmall);
            acc.color = accent ?? new Color(Pink.r, Pink.g, Pink.b, 0f);
            var txt = Txt(rt, "label", label, fontSize, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size,
                          FontStyle.Bold, false, true);
            return new Btn { button = b, bg = bg, label = txt, rt = rt, accent = acc, baseColor = bc };
        }

        public class Bar
        {
            public Image back, fill, ghost;
            public RectTransform rt;
            float shown = 1f, ghostV = 1f;
            public void Set(float v, float dt)
            {
                v = Mathf.Clamp01(v);
                shown = Mathf.MoveTowards(shown, v, dt * 3f + Mathf.Abs(v - shown) * dt * 10f);
                if (v > ghostV) ghostV = v; else ghostV = Mathf.MoveTowards(ghostV, v, dt * 0.6f);
                fill.fillAmount = shown;
                if (ghost != null) ghost.fillAmount = ghostV;
            }
            public void Snap(float v) { shown = ghostV = Mathf.Clamp01(v); fill.fillAmount = shown; if (ghost != null) ghost.fillAmount = ghostV; }
        }

        public static Bar MakeBar(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color fillColor, bool ghost = true, Color? back = null)
        {
            var rt = Box(parent, name, anchor, anchor, pivot, pos, size);
            var bk = rt.gameObject.AddComponent<Image>();
            bk.sprite = White;
            bk.color = back ?? new Color(0.025f, 0.02f, 0.025f, 0.88f);
            bk.raycastTarget = false;
            Image gh = null;
            if (ghost)
            {
                gh = FillImg(rt, "ghost", new Color(1f, 0.95f, 0.8f, 0.8f), White);
                gh.type = Image.Type.Filled; gh.fillMethod = Image.FillMethod.Horizontal; gh.fillOrigin = 0;
                ((RectTransform)gh.transform).offsetMin = new Vector2(3, 3); ((RectTransform)gh.transform).offsetMax = new Vector2(-3, -3);
            }
            var f = FillImg(rt, "fill", fillColor, White);
            f.type = Image.Type.Filled; f.fillMethod = Image.FillMethod.Horizontal; f.fillOrigin = 0;
            ((RectTransform)f.transform).offsetMin = new Vector2(3, 3); ((RectTransform)f.transform).offsetMax = new Vector2(-3, -3);
            // gloss
            var gl = FillImg(f.transform, "gloss", new Color(1, 1, 1, 0.18f), VGrad);
            ((RectTransform)gl.transform).anchorMin = new Vector2(0, 0.5f);
            return new Bar { back = bk, fill = f, ghost = gh, rt = rt };
        }

        public static InputField Input(Transform parent, string name, string value, string placeholder, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, int fontSize = 26)
        {
            var rt = Box(parent, name, anchor, anchor, pivot, pos, size);
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = Rounded; bg.type = Image.Type.Sliced; bg.color = new Color(0.025f, 0.02f, 0.025f, 0.92f);
            var ph = Txt(rt, "ph", placeholder, fontSize, new Color(1, 1, 1, 0.3f), TextAnchor.MiddleLeft, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(28, 8), FontStyle.Normal, false, false);
            var tx = Txt(rt, "text", "", fontSize, Color.white, TextAnchor.MiddleLeft, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(28, 8), FontStyle.Bold, false, false);
            tx.supportRichText = false;
            tx.horizontalOverflow = HorizontalWrapMode.Overflow;
            var inf = rt.gameObject.AddComponent<InputField>();
            inf.textComponent = tx;
            inf.placeholder = ph;
            inf.targetGraphic = bg;
            inf.text = value;
            inf.caretColor = Cyan;
            inf.selectionColor = new Color(Pink.r, Pink.g, Pink.b, 0.4f);
            inf.characterLimit = 40;
            return inf;
        }

        public class SliderRow
        {
            public Slider slider;
            public Text value;
        }

        public static SliderRow SliderField(Transform parent, string label, float min, float max, float v, Vector2 pos, float width, Func<float, string> fmt, UnityAction<float> onChange)
        {
            var row = Box(parent, "row_" + label, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), pos, new Vector2(width, 56));
            Txt(row, "lbl", label, 26, Color.white, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(width * 0.38f, 50), FontStyle.Bold);
            var srt = Box(row, "slider", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(width * 0.4f, 0), new Vector2(width * 0.45f, 22));
            var back = srt.gameObject.AddComponent<Image>();
            back.sprite = RoundedSmall; back.type = Image.Type.Sliced; back.color = new Color(0.025f, 0.02f, 0.025f, 0.92f);
            var fillArea = Fill(srt, "fillArea");
            fillArea.offsetMin = new Vector2(4, 4); fillArea.offsetMax = new Vector2(-4, -4);
            var fill = FillImg(fillArea, "fill", Pink, RoundedSmall);
            var handleArea = Fill(srt, "handleArea");
            var handle = Img(handleArea, "handle", new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30, 36), Color.white, RoundedSmall);
            var s = srt.gameObject.AddComponent<Slider>();
            s.fillRect = (RectTransform)fill.transform;
            s.handleRect = (RectTransform)handle.transform;
            s.targetGraphic = handle;
            s.minValue = min; s.maxValue = max; s.value = v;
            ((RectTransform)fill.transform).anchorMax = new Vector2(0, 1);
            var val = Txt(row, "val", fmt(v), 24, Cyan, TextAnchor.MiddleRight, new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(width * 0.14f, 50), FontStyle.Bold);
            s.onValueChanged.AddListener(x => { val.text = fmt(x); onChange(x); });
            return new SliderRow { slider = s, value = val };
        }

        public static void Stretch(RectTransform rt, float l, float b, float r, float t)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b); rt.offsetMax = new Vector2(-r, -t);
        }
    }

    public class HoverHook : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Action enter, exit;
        public void OnPointerEnter(PointerEventData e) => enter?.Invoke();
        public void OnPointerExit(PointerEventData e) => exit?.Invoke();
    }

    public class HoverSound : MonoBehaviour, IPointerEnterHandler
    {
        public void OnPointerEnter(PointerEventData e)
        {
            var b = GetComponent<Button>();
            if (b != null && b.interactable) Sfx.Play2D("ui_hover", 0.35f);
        }
    }

    /// <summary>Floating damage numbers, hit flashes, hitmarkers and camera shake from replicated hit events.</summary>
    public static class HitFeedback
    {
        public static void OnHit(Brawler target, float amount, Vector3 point, int type, Brawler src, FxId fx, HitKind kind)
        {
            if (target == null) return;
            var local = MatchManager.Local;
            bool srcLocal = src != null && src == local;
            bool tgtLocal = target == local;
            var ui = GameUI.I;
            switch (type)
            {
                case 4: // heal
                    if (amount < 10f) return; // passive aura ticks: no spam
                    if (srcLocal || tgtLocal) ui?.DamageNumber(target.Head + Vector3.up * 0.3f, "+" + Mathf.RoundToInt(amount), UIKit.Green, 30);
                    if (target.visual != null) target.visual.Flash(new Color(0.4f, 1f, 0.5f), 0.25f);
                    return;
                case 5: // crowd-control immunity kicked in
                    ui?.DamageNumber(target.Head + Vector3.up * 0.4f, Loc.S("CC IMMUNE", "SERSEMLEMEZ"), new Color(0.95f, 0.9f, 0.75f), 24);
                    return;
                case 3: // immune
                    if (srcLocal) ui?.DamageNumber(point, Loc.S("IMMUNE", "BAĞIŞIK"), new Color(0.85f, 0.8f, 0.74f), 24);
                    return;
                case 6: // perfect dodge: rolled through the hit
                    ui?.DamageNumber(point + Vector3.up * 0.5f, Loc.S("DODGED!", "SIYRILDI!"), new Color(0.6f, 0.95f, 1f), tgtLocal ? 40 : 30);
                    if (target.visual != null) target.visual.Flash(new Color(0.6f, 0.95f, 1f), 0.6f);
                    FxManager.Play(FxId.Blink, point, Vector3.up, 0, target);
                    if (tgtLocal) { ui?.Announce(Loc.S("DODGED! LMB = COUNTER", "SIYRILDIN! SOL TIK = KONTRA"), 7, new Color(0.6f, 0.95f, 1f)); CameraRig.I?.Shake(0.05f); }
                    return;
                case 7: // riposte landed
                    ui?.DamageNumber(point, Loc.S("COUNTER!", "KONTRA!"), UIKit.Yellow, srcLocal || tgtLocal ? 46 : 34);
                    if (srcLocal || tgtLocal) CameraRig.I?.Shake(0.25f);
                    return;
                case 8: // weapons clashed
                    ui?.DamageNumber(point, Loc.S("CLASH!", "ÇATIŞMA!"), new Color(1f, 0.85f, 0.55f), srcLocal || tgtLocal ? 40 : 30);
                    if (srcLocal || tgtLocal) CameraRig.I?.Shake(0.15f);
                    return;
                case 10: // a combo ran out: no more lock / juggle on this target for now
                    if (srcLocal || tgtLocal) ui?.DamageNumber(target.Head + Vector3.up * 0.5f, Loc.S("COMBO BREAK", "KOMBO BİTTİ"), new Color(0.75f, 0.85f, 1f), tgtLocal ? 30 : 24);
                    return;
                case 11: // the boss's stance gave way
                    ui?.DamageNumber(point, Loc.S("STANCE BROKEN!", "DENGESİ BOZULDU!"), UIKit.Yellow, 48);
                    CameraRig.I?.Shake(0.25f);
                    return;
                case 12: // thrown into a wall
                    ui?.DamageNumber(point, Loc.S("WALL SLAM!", "DUVARA ÇAKTI!"), new Color(1f, 0.62f, 0.2f), srcLocal || tgtLocal ? 46 : 30);
                    return;
                case 13:
                    ui?.DamageNumber(point, Loc.S("BOXED!", "KUTULANDI!"), new Color(1f, 0.75f, 0.35f), srcLocal || tgtLocal ? 40 : 28);
                    if (tgtLocal) ui?.Announce(Loc.S("A CRATE ON YOUR HEAD: NO ATTACKS", "KAFANDA KUTU VAR: SALDIRAMAZSIN"), 7, new Color(1f, 0.75f, 0.35f));
                    return;
                case 14:
                    ui?.DamageNumber(point, Loc.S("STUCK!", "YAPIŞTI!"), new Color(1f, 0.5f, 0.8f), srcLocal || tgtLocal ? 40 : 28);
                    if (tgtLocal) ui?.Announce(Loc.S("STUCK IN SLIME: ROLL TO DODGE", "BALÇIĞA YAPIŞTIN: YUVARLANIP SAVUŞTUR"), 7, new Color(1f, 0.5f, 0.8f));
                    return;
                case 15:
                    ui?.DamageNumber(point, Loc.S("POISONED!", "ZEHİRLENDİ!"), new Color(0.5f, 1f, 0.45f), srcLocal || tgtLocal ? 40 : 28);
                    return;
                case 9: // knocked out of a special charge
                    ui?.DamageNumber(point, Loc.S("INTERRUPTED!", "KESİLDİ!"), new Color(1f, 0.45f, 0.4f), srcLocal || tgtLocal ? 36 : 28);
                    return;
            }
            bool blocked = type == 1, crit = type == 2;
            if (!blocked)
            {
                Vector3 dir = src != null ? (target.Chest - src.Chest) : Vector3.up;
                FxManager.Play(fx, point, dir, 0, src);
                if (target.visual != null) {
                    bool big = crit || fx == FxId.HitBig || kind == HitKind.Heavy || kind == HitKind.Ult;
                    target.visual.Flash(new Color(1f, 0.5f, 0.08f), big ? 1.15f : 0.95f);
                    if (fx == FxId.ZapHit && amount > 1f) target.visual.Zap(kind == HitKind.Ult ? 0.8f : 0.55f);
                }
            }
            int n = Mathf.RoundToInt(amount);
            if (srcLocal && !tgtLocal)
            {
                // the harder the hit, the hotter and bigger the number
                Color c = blocked ? new Color(0.75f, 0.72f, 0.66f) : n >= 150 ? new Color(1f, 0.36f, 0.14f) : crit || n >= 85 ? new Color(1f, 0.82f, 0.18f) : Color.white;
                int size = blocked ? 24 : n >= 150 ? 66 : crit || n >= 85 ? 54 : 42;
                if (n > 0) ui?.DamageNumber(point, crit ? n + "!" : n.ToString(), c, size);
                if (crit && n > 0) ui?.DamageNumber(point + Vector3.up * 0.55f, Loc.S("CRITICAL!", "KRİTİK!"), new Color(1f, 0.55f, 0.12f), 40);
                ui?.Hitmarker(crit, target.IsDead);
                if (!blocked) CameraRig.I?.Shake(kind == HitKind.Heavy || kind == HitKind.Ult ? 0.2f : 0.11f);
            }
            if (tgtLocal)
            {
                if (n > 0) ui?.DamageNumber(target.Head + Vector3.up * 0.2f, "-" + n, UIKit.Red, 28);
                ui?.DamageFlash(Mathf.Clamp01(amount / target.MaxHp * 4f) * (blocked ? 0.3f : 1f));
                CameraRig.I?.Shake(blocked ? 0.06f : Mathf.Clamp(amount / 220f, 0.1f, 0.5f));
            }
        }
    }
}
