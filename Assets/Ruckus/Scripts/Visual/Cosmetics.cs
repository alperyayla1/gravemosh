using System.Collections.Generic;
using UnityEngine;

namespace Ruckus
{
    /// <summary>
    /// Fashion: per-hero colour skins (vertex-colour palette swaps) plus head and back accessories.
    /// Looks are packed in a ushort: skin (2 bits) | head (3 bits) << 2 | back (3 bits) << 5.
    /// </summary>
    public static class Cosmetics
    {
        public struct Unlock
        {
            public int level;   // player level needed (0 = always)
            public int rank;    // rank tier needed (-1 = none)
            public Unlock(int level, int rank = -1) { this.level = level; this.rank = rank; }
            public bool Met => Profile.P.level >= level && (rank < 0 || Profile.BestTier >= rank);
            public string Label => rank >= 0 ? Loc.S("Reach ", "Ulaş: ") + Profile.TierName(rank) : Loc.S("Level ", "Seviye ") + level;
        }

        public class Skin
        {
            public LStr name;
            public Unlock unlock;
            public string[] map; // pairs: from hex, to hex
            public Color swatch;
        }

        public class Accessory
        {
            public string model;   // Resources/Cosmetics/<model>
            public LStr name;
            public Unlock unlock;
            public bool back;
        }

        // ---------------------------------------------------------------- catalogue
        public static readonly Skin[][] Skins =
        {
            new[] // TOKMAK
            {
                new Skin { name = new LStr("Blood Oath", "Kan Yemini"), unlock = new Unlock(0), map = new string[0], swatch = Hex("b0122a") },
                new Skin { name = new LStr("Bone Saint", "Kemik Aziz"), unlock = new Unlock(2), swatch = Hex("d9d2c0"),
                           map = new[] { "b0122a", "d9d2c0", "e0203a", "fff0c0", "2a2830", "4a4440", "1c1b20", "35302c" } },
                new Skin { name = new LStr("Plague Drummer", "Veba Davulcusu"), unlock = new Unlock(5), swatch = Hex("5f8a22"),
                           map = new[] { "b0122a", "4f7a1e", "e0203a", "9cff3a", "2a2830", "1f2419", "1c1b20", "151a12" } },
                new Skin { name = new LStr("Gilded Tyrant", "Yaldızlı Zorba"), unlock = new Unlock(0, 3), swatch = Hex("c9962e"),
                           map = new[] { "b0122a", "c9962e", "e0203a", "ffcc4a", "2a2830", "1a1410", "3a3b44", "5a4626", "1c1b20", "120e0b" } },
            },
            new[] // VOLTAJ
            {
                new Skin { name = new LStr("Live Wire", "Canlı Tel"), unlock = new Unlock(0), map = new string[0], swatch = Hex("8fe3ff") },
                new Skin { name = new LStr("Hellfire", "Cehennem Ateşi"), unlock = new Unlock(2), swatch = Hex("ff6a1a"),
                           map = new[] { "8fe3ff", "ff6a1a", "b0122a", "ffb020", "cfc8bb", "2b1a14", "2c303c", "1a1010" } },
                new Skin { name = new LStr("Toxic Riff", "Zehirli Riff"), unlock = new Unlock(5), swatch = Hex("9cff3a"),
                           map = new[] { "8fe3ff", "9cff3a", "cfc8bb", "1c2418", "2c303c", "233020", "b0122a", "4f7a1e" } },
                new Skin { name = new LStr("Blood Moon", "Kanlı Ay"), unlock = new Unlock(0, 3), swatch = Hex("ff2448"),
                           map = new[] { "8fe3ff", "ff2448", "cfc8bb", "120f12", "2c303c", "3a0f18", "ebe8e2", "b0122a" } },
            },
            new[] // SIREN
            {
                new Skin { name = new LStr("Requiem", "Ağıt"), unlock = new Unlock(0), map = new string[0], swatch = Hex("7a3cff") },
                new Skin { name = new LStr("Crimson Widow", "Kızıl Dul"), unlock = new Unlock(2), swatch = Hex("e0203a"),
                           map = new[] { "7a3cff", "e0203a", "3c1c6e", "5a0f1c", "2a2036", "2a1418", "a77bff", "ff3a5a" } },
                new Skin { name = new LStr("Frost Banshee", "Ayaz Perisi"), unlock = new Unlock(5), swatch = Hex("7fdcff"),
                           map = new[] { "7a3cff", "7fdcff", "3c1c6e", "1c4a6e", "2a2036", "1c2636", "141118", "aebdcf", "a77bff", "bff0ff" } },
                new Skin { name = new LStr("Gilded Elegy", "Yaldızlı Mersiye"), unlock = new Unlock(0, 3), swatch = Hex("ffc54a"),
                           map = new[] { "7a3cff", "ffc54a", "3c1c6e", "5a3e12", "2a2036", "1a1612", "a77bff", "ffd980" } },
            },
        };

        public static readonly Accessory[] Heads =
        {
            null,
            new Accessory { model = "Acc_Horns", name = new LStr("Goat Horns", "Keçi Boynuzu"), unlock = new Unlock(3) },
            new Accessory { model = "Acc_TopHat", name = new LStr("Undertaker Hat", "Mezarcı Şapkası"), unlock = new Unlock(4) },
            new Accessory { model = "Acc_Thorns", name = new LStr("Crown of Thorns", "Diken Taç"), unlock = new Unlock(7) },
            new Accessory { model = "Acc_Halo", name = new LStr("Broken Halo", "Kırık Hale"), unlock = new Unlock(0, 4) },
        };

        public static readonly Accessory[] Backs =
        {
            null,
            new Accessory { model = "Acc_Coffin", name = new LStr("Travel Coffin", "Yol Tabutu"), unlock = new Unlock(3), back = true },
            new Accessory { model = "Acc_BatWings", name = new LStr("Bat Wings", "Yarasa Kanatları"), unlock = new Unlock(6), back = true },
            new Accessory { model = "Acc_BoneWings", name = new LStr("Ossuary Wings", "Kemikhane Kanatları"), unlock = new Unlock(0, 5), back = true },
        };

        public static readonly LStr NoneName = new LStr("None", "Yok");

        // ---------------------------------------------------------------- packing
        public static ushort Pack(int skin, int head, int back) => (ushort)((skin & 3) | ((head & 7) << 2) | ((back & 7) << 5));
        public static void Unpack(ushort l, out int skin, out int head, out int back) { skin = l & 3; head = (l >> 2) & 7; back = (l >> 5) & 7; }

        public static ushort RandomBot(System.Random rnd)
        {
            int skin = rnd.Next(0, 4);
            int head = rnd.NextDouble() < 0.55 ? rnd.Next(1, Heads.Length) : 0;
            int back = rnd.NextDouble() < 0.45 ? rnd.Next(1, Backs.Length) : 0;
            return Pack(skin, head, back);
        }

        // ---------------------------------------------------------------- hero anatomy (Blender rest pose, metres)
        // head-centre height, head radius, Socket.Head height (scaled), back accessory scale
        static readonly float[,] Anatomy =
        {
            { 1.974f, 0.174f, 2.299f, 1.3f },   // Tokmak
            { 1.712f, 0.153f, 2.115f, 1.0f },   // Voltaj
            { 1.6825f, 0.150f, 2.0075f, 0.95f }, // Siren
        };

        static readonly Dictionary<(Mesh, int, int), Mesh> recolored = new Dictionary<(Mesh, int, int), Mesh>();
        static readonly Dictionary<string, GameObject> accPrefabs = new Dictionary<string, GameObject>();

        /// <summary>Applies skin + accessories to a freshly spawned (rest-pose) hero model.</summary>
        public static void Apply(GameObject model, HeroId hero, ushort looks)
        {
            if (model == null) return;
            if (HeroDB.IsMob((int)hero)) { RecolorWith(model, (int)hero, looks & 3, MobMaps[looks & 3]); return; }
            Unpack(looks, out int skin, out int head, out int back);
            int h = Mathf.Clamp((int)hero, 0, Skins.Length - 1);
            skin = Mathf.Clamp(skin, 0, Skins[h].Length - 1);
            if (skin > 0) Recolor(model, h, skin);

            Transform sockHead = null, sockBack = null, jHead = null, jChest = null;
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Socket.Head") sockHead = t;
                else if (t.name == "Socket.Back") sockBack = t;
                else if (t.name == "Head") jHead = t;
                else if (t.name == "Chest") jChest = t;
            }
            if (sockHead == null) return;
            // calibrate model scale from the head socket (robust to import scale)
            Vector3 up = model.transform.up;
            float k = Vector3.Dot(sockHead.position - model.transform.position, up) / Anatomy[h, 2];
            if (k <= 0.01f) k = 1f;
            if (head > 0 && head < Heads.Length && Heads[head] != null && jHead != null)
            {
                var a = Spawn(Heads[head].model);
                if (a != null)
                {
                    float r = Anatomy[h, 1] * k;
                    Vector3 c = model.transform.position + up * (Anatomy[h, 0] * k);
                    a.transform.SetPositionAndRotation(c, model.transform.rotation);
                    a.transform.localScale = Vector3.one * (r / 0.15f);
                    a.transform.SetParent(jHead, true);
                }
            }
            if (back > 0 && back < Backs.Length && Backs[back] != null)
            {
                var parent = sockBack != null ? sockBack : jChest;
                var a = parent != null ? Spawn(Backs[back].model) : null;
                if (a != null)
                {
                    a.transform.SetPositionAndRotation(parent.position, model.transform.rotation);
                    a.transform.localScale = Vector3.one * (Anatomy[h, 3] * k);
                    a.transform.SetParent(parent, true);
                }
            }
        }

        // the dead: skin, skin shade, shirt (see zombies.py)
        static readonly string[][] MobMaps =
        {
            new string[0],
            new[] { "8f9c78", "7f95a3", "66724f", "56697a", "2b2a33", "4a1620" },
            new[] { "8f9c78", "a89f7c", "66724f", "7a7050", "2b2a33", "2c3a2a" },
            new[] { "8f9c78", "8d7f9c", "66724f", "62546f", "2b2a33", "1f2b3a" },
        };

        static GameObject Spawn(string model)
        {
            if (!accPrefabs.TryGetValue(model, out var pf))
            {
                pf = Resources.Load<GameObject>("Cosmetics/" + model);
                accPrefabs[model] = pf;
            }
            if (pf == null) return null;
            var go = Object.Instantiate(pf);
            go.name = model;
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return go;
        }

        static void Recolor(GameObject model, int hero, int skin)
        {
            RecolorWith(model, hero, skin, Skins[hero][skin].map);
        }

        static void RecolorWith(GameObject model, int hero, int skin, string[] map)
        {
            if (map == null || map.Length < 2) return;
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
            {
                var src = mf.sharedMesh;
                if (src == null) continue;
                var key = (src, hero, skin);
                if (!recolored.TryGetValue(key, out var m))
                {
                    m = BuildRecolor(src, map);
                    recolored[key] = m;
                }
                mf.sharedMesh = m;
            }
        }

        static Mesh BuildRecolor(Mesh src, string[] map)
        {
            var cols = src.colors32;
            if (cols == null || cols.Length == 0) return src;
            int n = map.Length / 2;
            var from = new Color32[n];
            var to = new Color32[n];
            for (int i = 0; i < n; i++) { from[i] = Hex(map[i * 2]); to[i] = Hex(map[i * 2 + 1]); }
            bool any = false;
            for (int v = 0; v < cols.Length; v++)
            {
                var c = cols[v];
                for (int i = 0; i < n; i++)
                {
                    var f = from[i];
                    if (Mathf.Abs(c.r - f.r) <= 6 && Mathf.Abs(c.g - f.g) <= 6 && Mathf.Abs(c.b - f.b) <= 6)
                    {
                        cols[v] = new Color32(to[i].r, to[i].g, to[i].b, c.a);
                        any = true;
                        break;
                    }
                }
            }
            if (!any) return src;
            var m = Object.Instantiate(src);
            m.name = src.name + "_skin";
            m.colors32 = cols;
            return m;
        }

        static Color32 Hex(string h)
        {
            ColorUtility.TryParseHtmlString("#" + h, out var c);
            return c;
        }
    }
}
