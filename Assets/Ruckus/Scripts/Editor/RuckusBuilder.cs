using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Ruckus.EditorTools
{
    /// <summary>One-click project setup: layers, player settings, URP, materials, prefabs, the Main scene (with NavMesh) and the Windows build.</summary>
    public static class RuckusBuilder
    {
        const string Root = "Assets/Ruckus";
        const string ScenePath = Root + "/Scenes/Main.unity";
        /// <summary>Build/Gravemosh.exe next to the project folder, on whichever machine builds it.</summary>
        static string BuildPath => Path.Combine(Path.GetDirectoryName(Application.dataPath), "Build", "Gravemosh.exe").Replace('\\', '/');

        [MenuItem("RUCKUS/1) Kur (sahne + prefablar)")]
        public static void SetupAll()
        {
            Debug.Log("[RuckusBuilder] setup start");
            EnsureFolders();
            SetupLayers();
            SetupPlayer();
            Reimport();
            var urp = SetupUrp();
            var mats = SetupMaterials();
            var prefabs = SetupPrefabs(mats);
            BuildScene(mats, prefabs);
            AssetDatabase.SaveAssets();
            Debug.Log("[RuckusBuilder] setup done");
            _ = urp;
        }

        [MenuItem("RUCKUS/2) Kur ve Windows için derle")]
        public static void SetupAndBuild()
        {
            SetupAll();
            Build();
        }

        public static void Build()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(BuildPath));
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = BuildPath,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(opts);
            // Steam reads the App ID from this file next to the exe (and from the project folder in the editor)
            if (report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded)
            {
                string id = GameConst.SteamAppId.ToString();
                File.WriteAllText(Path.Combine(Path.GetDirectoryName(BuildPath), "steam_appid.txt"), id);
                File.WriteAllText(Path.Combine(Path.GetDirectoryName(Application.dataPath), "steam_appid.txt"), id);
            }
            Debug.Log("[RuckusBuilder] build result: " + report.summary.result + " size=" + report.summary.totalSize + " errors=" + report.summary.totalErrors);
            if (Application.isBatchMode && report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(2);
        }

        // ============================================================ basics
        static void EnsureFolders()
        {
            foreach (var f in new[] { Root + "/Scenes", Root + "/Settings", Root + "/Materials", Root + "/Resources/Net", Root + "/Resources/Heroes",
                                      Root + "/Resources/Props", Root + "/Resources/FX", Root + "/Resources/Materials", Root + "/Resources/Cosmetics" })
            {
                if (!AssetDatabase.IsValidFolder(f))
                {
                    string parent = Path.GetDirectoryName(f).Replace('\\', '/');
                    AssetDatabase.CreateFolder(parent, Path.GetFileName(f));
                }
            }
        }

        static void SetupLayers()
        {
            var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tm.FindProperty("layers");
            layers.GetArrayElementAtIndex(6).stringValue = "Env";
            layers.GetArrayElementAtIndex(7).stringValue = "Brawler";
            layers.GetArrayElementAtIndex(8).stringValue = "Pickup";
            tm.ApplyModifiedPropertiesWithoutUndo();
            // brawlers do not collide with each other (CharacterController vs CharacterController)
            Physics.IgnoreLayerCollision(7, 7, true);
            Physics.IgnoreLayerCollision(7, 8, true);
        }

        static void SetupPlayer()
        {
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.productName = "GRAVEMOSH";
            PlayerSettings.companyName = "Gravemosh";
            PlayerSettings.bundleVersion = GameConst.Version;
            PlayerSettings.runInBackground = true;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.visibleInBackground = true;
            PlayerSettings.SetApiCompatibilityLevel(NamedBuildTarget.Standalone, ApiCompatibilityLevel.NET_Standard);
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Resources/Renders/Hero_Tokmak_Face.png");
            if (icon != null) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
        }

        static void Reimport()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Root + "/Models" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                var mi = AssetImporter.GetAtPath(p) as ModelImporter;
                if (mi == null) continue;
                RuckusImport.ConfigureModel(mi, p);
                mi.SaveAndReimport();
            }
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Root }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                var ti = AssetImporter.GetAtPath(p) as TextureImporter;
                if (ti == null) continue;
                RuckusImport.ConfigureTexture(ti, p);
                ti.SaveAndReimport();
            }
        }

        // ============================================================ URP
        static UniversalRenderPipelineAsset SetupUrp()
        {
            string rdPath = Root + "/Settings/URP_Renderer.asset", urpPath = Root + "/Settings/URP_Pipeline.asset";
            var rd = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rdPath);
            if (rd == null)
            {
                rd = ScriptableObject.CreateInstance<UniversalRendererData>();
                rd.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
                AssetDatabase.CreateAsset(rd, rdPath);
            }
            rd.renderingMode = RenderingMode.ForwardPlus;
            rd.depthPrimingMode = DepthPrimingMode.Disabled;
            EditorUtility.SetDirty(rd);
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(urpPath);
            if (urp == null)
            {
                urp = UniversalRenderPipelineAsset.Create(rd);
                AssetDatabase.CreateAsset(urp, urpPath);
            }
            urp.supportsHDR = true;
            urp.msaaSampleCount = 4;
            urp.shadowDistance = 80f;
            urp.renderScale = 1f;
            var so = new SerializedObject(urp);
            void SetInt(string n, int v) { var p = so.FindProperty(n); if (p != null) p.intValue = v; else Debug.LogWarning("[RuckusBuilder] URP prop missing " + n); }
            void SetBool(string n, bool v) { var p = so.FindProperty(n); if (p != null) p.boolValue = v; else Debug.LogWarning("[RuckusBuilder] URP prop missing " + n); }
            SetInt("m_MainLightShadowmapResolution", 4096);
            SetInt("m_AdditionalLightsRenderingMode", 1);
            SetInt("m_AdditionalLightsPerObjectLimit", 8);
            SetBool("m_SupportsSoftShadows", true);
            SetInt("m_ShadowCascadeCount", 2);
            SetBool("m_MainLightShadowsSupported", true);
            SetBool("m_AdditionalLightShadowsSupported", false);
            SetInt("m_ColorGradingMode", 1);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urp);
            GraphicsSettings.defaultRenderPipeline = urp;
            int cur = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = urp;
            }
            QualitySettings.SetQualityLevel(QualitySettings.names.Length - 1, false);
            _ = cur;
            // keep our shaders in every build
            var gs = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
            var arr = gs.FindProperty("m_AlwaysIncludedShaders");
            foreach (var sh in new[] { "Ruckus/Toon", "Ruckus/Particle", "Ruckus/Decal", "Ruckus/Sky" })
            {
                var shader = Shader.Find(sh);
                if (shader == null) { Debug.LogError("[RuckusBuilder] shader not found " + sh); continue; }
                bool has = false;
                for (int i = 0; i < arr.arraySize; i++) if (arr.GetArrayElementAtIndex(i).objectReferenceValue == shader) has = true;
                if (has) continue;
                arr.InsertArrayElementAtIndex(arr.arraySize);
                arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = shader;
            }
            gs.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            return urp;
        }

        // ============================================================ MATERIALS
        class Mats
        {
            public Material hero, env, deco, far, prop, propGlow, sky, partAdd, partAlpha;
            public readonly Dictionary<string, Material> decals = new Dictionary<string, Material>();
        }

        static Material MakeMat(string path, string shader)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh = Shader.Find(shader);
            if (m == null)
            {
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, path);
            }
            else m.shader = sh;
            return m;
        }

        static Mats SetupMaterials()
        {
            var m = new Mats();
            var grunge = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Resources/FX/tex_grunge.png");
            m.hero = MakeMat(Root + "/Resources/Materials/Toon_Hero.mat", "Ruckus/Toon");
            m.hero.SetFloat("_UseVertexColor", 1); m.hero.SetFloat("_OutlineWidth", 0.011f); m.hero.SetFloat("_RimStrength", 0.35f);
            m.hero.SetFloat("_SpecStrength", 0.25f); m.hero.SetFloat("_AmbientStrength", 0.65f); m.hero.SetFloat("_EmissionStrength", 3.5f);
            m.hero.SetColor("_ShadeColor", new Color(0.5f, 0.45f, 0.7f));

            m.env = MakeMat(Root + "/Materials/Toon_Env.mat", "Ruckus/Toon");
            m.env.SetFloat("_UseVertexColor", 1); m.env.SetFloat("_OutlineWidth", 0.0f); m.env.SetFloat("_RimStrength", 0.12f);
            m.env.SetTexture("_GrungeMap", grunge); m.env.SetFloat("_GrungeStrength", 0.35f); m.env.SetFloat("_GrungeScale", 0.16f);
            m.env.SetFloat("_AmbientStrength", 0.7f); m.env.SetFloat("_EmissionStrength", 3.2f); m.env.SetFloat("_SpecStrength", 0.1f);
            m.env.SetColor("_ShadeColor", new Color(0.42f, 0.38f, 0.62f));

            m.deco = MakeMat(Root + "/Materials/Toon_Deco.mat", "Ruckus/Toon");
            m.deco.CopyPropertiesFromMaterial(m.env);
            m.deco.SetFloat("_OutlineWidth", 0.006f);
            m.deco.SetFloat("_GrungeStrength", 0.22f);

            m.far = MakeMat(Root + "/Materials/Toon_Far.mat", "Ruckus/Toon");
            m.far.SetFloat("_UseVertexColor", 1); m.far.SetFloat("_OutlineWidth", 0f); m.far.SetFloat("_AmbientStrength", 1.0f);
            m.far.SetFloat("_EmissionStrength", 3.0f); m.far.SetFloat("_RimStrength", 0f);

            m.prop = MakeMat(Root + "/Resources/Materials/Toon_Prop.mat", "Ruckus/Toon");
            m.prop.SetFloat("_UseVertexColor", 1); m.prop.SetFloat("_OutlineWidth", 0.01f); m.prop.SetTexture("_GrungeMap", grunge);
            m.prop.SetFloat("_GrungeStrength", 0.2f); m.prop.SetFloat("_AmbientStrength", 0.7f);

            m.propGlow = MakeMat(Root + "/Resources/Materials/Toon_PropGlow.mat", "Ruckus/Toon");
            m.propGlow.CopyPropertiesFromMaterial(m.prop);
            m.propGlow.SetFloat("_EmissionStrength", 5f);

            m.sky = MakeMat(Root + "/Materials/Sky.mat", "Ruckus/Sky");
            m.sky.SetColor("_ZenithColor", new Color(0.005f, 0.005f, 0.012f));
            m.sky.SetColor("_MidColor", new Color(0.03f, 0.025f, 0.045f));
            m.sky.SetColor("_HorizonColor", new Color(0.22f, 0.04f, 0.07f));
            m.sky.SetColor("_GroundColor", new Color(0.02f, 0.018f, 0.025f));
            m.sky.SetColor("_SunColor", new Color(0.8f, 0.85f, 1f));
            m.sky.SetVector("_SunDir", new Vector4(0.25f, 0.45f, 0.86f, 0f));
            m.sky.SetFloat("_StarDensity", 0.8f);

            m.partAdd = MakeMat(Root + "/Resources/FX/ParticleAdd.mat", "Ruckus/Particle");
            m.partAdd.SetFloat("_SrcBlend", 1); m.partAdd.SetFloat("_DstBlend", 1); m.partAdd.SetFloat("_Intensity", 2.2f);
            m.partAdd.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Resources/FX/fx_glow.png"));
            m.partAlpha = MakeMat(Root + "/Resources/FX/ParticleAlpha.mat", "Ruckus/Particle");
            m.partAlpha.SetFloat("_SrcBlend", 5); m.partAlpha.SetFloat("_DstBlend", 10); m.partAlpha.SetFloat("_Intensity", 1f);
            m.partAlpha.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Resources/FX/fx_smoke.png"));

            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Root + "/Textures/Decals" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                string key = Path.GetFileNameWithoutExtension(p);
                var dm = MakeMat(Root + "/Materials/Decal_" + key + ".mat", "Ruckus/Decal");
                dm.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(p));
                bool bill = key.StartsWith("bill");
                dm.SetFloat("_Emission", bill ? 1.6f : key.StartsWith("poster") ? 0.25f : 0.1f);
                dm.SetFloat("_Lit", bill ? 0f : 1f);
                m.decals[key] = dm;
            }
            foreach (var mat in new[] { m.hero, m.env, m.deco, m.far, m.prop, m.propGlow, m.sky, m.partAdd, m.partAlpha }) EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            return m;
        }

        // ============================================================ PREFABS
        class Prefabs { public GameObject brawler, netPlayer, matchManager; }

        static void ApplyMat(GameObject go, Material mat, bool shadows = true)
        {
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = true;
            }
        }

        static GameObject SaveModelPrefab(string fbx, string outPath, Material mat, float scale = 1f)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            if (src == null) { Debug.LogError("[RuckusBuilder] missing model " + fbx); return null; }
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            inst.transform.localScale = Vector3.one * scale;
            // Blender characters face -Y -> after Unity's axis conversion they face -Z; turn them to +Z
            var heroRoot = inst.transform.Find("HeroRoot");
            if (heroRoot != null) heroRoot.localRotation = Quaternion.Euler(0, 180, 0) * heroRoot.localRotation;
            ApplyMat(inst, mat);
            var p = PrefabUtility.SaveAsPrefabAsset(inst, outPath);
            Object.DestroyImmediate(inst);
            return p;
        }

        static void SaveMobPrefabs(Material mat)
        {
            foreach (var h in new[] { "Roadie", "Diver", "Feedback", "Headliner" })
            {
                var p = SaveModelPrefab(Root + "/Models/Heroes/Hero_" + h + ".fbx", Root + "/Resources/Heroes/Hero_" + h + ".prefab", mat);
                if (p != null) LogRig(p, h);
            }
        }

        /// <summary>Only the zombie prefabs (leaves the scene and everything else alone), then a build.</summary>
        public static void MobsAndBuild()
        {
            var hero = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Resources/Heroes/Hero_Tokmak.prefab");
            SaveMobPrefabs(hero.GetComponentInChildren<Renderer>().sharedMaterial);
            AssetDatabase.SaveAssets();
            Build();
        }

        static Prefabs SetupPrefabs(Mats m)
        {
            foreach (var h in new[] { "Tokmak", "Voltaj", "Siren" })
            {
                var p = SaveModelPrefab(Root + "/Models/Heroes/Hero_" + h + ".fbx", Root + "/Resources/Heroes/Hero_" + h + ".prefab", m.hero);
                if (p != null) LogRig(p, h);
            }
            SaveMobPrefabs(m.hero);
            foreach (var a in new[] { "Acc_Horns", "Acc_TopHat", "Acc_Thorns", "Acc_Halo", "Acc_Coffin", "Acc_BatWings", "Acc_BoneWings" })
                SaveModelPrefab(Root + "/Models/Cosmetics/" + a + ".fbx", Root + "/Resources/Cosmetics/" + a + ".prefab", m.hero);
            SaveModelPrefab(Root + "/Models/Props/Prop_Crate.fbx", Root + "/Resources/Props/Crate.prefab", m.prop);
            SaveModelPrefab(Root + "/Models/Props/Prop_Barrel.fbx", Root + "/Resources/Props/Barrel.prefab", m.prop);
            SaveModelPrefab(Root + "/Models/Props/Prop_Kiosk.fbx", Root + "/Resources/Props/Kiosk.prefab", m.prop);
            SaveModelPrefab(Root + "/Models/Props/Pickup_Health.fbx", Root + "/Resources/Props/HealthKit.prefab", m.propGlow);
            SaveModelPrefab(Root + "/Models/Props/Pickup_Rage.fbx", Root + "/Resources/Props/RageCrystal.prefab", m.propGlow);

            var pf = new Prefabs();
            // Brawler
            {
                var go = new GameObject("Brawler");
                go.layer = 7;
                var cc = go.AddComponent<CharacterController>();
                cc.radius = 0.45f; cc.height = 1.9f; cc.center = new Vector3(0, 0.97f, 0);
                go.AddComponent<NetworkObject>();
                var nt = go.AddComponent<NetworkTransform>();
                nt.SyncPositionX = nt.SyncPositionY = nt.SyncPositionZ = true;
                nt.SyncRotAngleX = false; nt.SyncRotAngleY = true; nt.SyncRotAngleZ = false;
                nt.SyncScaleX = nt.SyncScaleY = nt.SyncScaleZ = false;
                nt.Interpolate = true;
                nt.InLocalSpace = false;
                nt.PositionThreshold = 0.005f;
                nt.RotAngleThreshold = 0.5f;
                go.AddComponent<Brawler>();
                pf.brawler = PrefabUtility.SaveAsPrefabAsset(go, Root + "/Resources/Net/Brawler.prefab");
                Object.DestroyImmediate(go);
            }
            {
                var go = new GameObject("NetPlayer");
                go.AddComponent<NetworkObject>();
                go.AddComponent<NetPlayer>();
                pf.netPlayer = PrefabUtility.SaveAsPrefabAsset(go, Root + "/Resources/Net/NetPlayer.prefab");
                Object.DestroyImmediate(go);
            }
            {
                var go = new GameObject("MatchManager");
                go.AddComponent<NetworkObject>();
                go.AddComponent<MatchManager>();
                pf.matchManager = PrefabUtility.SaveAsPrefabAsset(go, Root + "/Resources/Net/MatchManager.prefab");
                Object.DestroyImmediate(go);
            }
            AssetDatabase.SaveAssets();
            return pf;
        }

        static void LogRig(GameObject prefab, string name)
        {
            var sb = new System.Text.StringBuilder("[RuckusBuilder] rig " + name + ":");
            foreach (var t in prefab.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "HeroRoot" || t.name == "Hips" || t.name == "UpperArm.R" || t.name == "LowerLeg.L" || t.name == "Socket.Weapon" || t == prefab.transform)
                    sb.Append($"\n  {t.name} lp={t.localPosition} lr={t.localRotation.eulerAngles} ls={t.localScale} wp={t.position}");
            }
            int bones = prefab.GetComponentsInChildren<Transform>(true).Count(t => Pose.Names.Contains(t.name));
            sb.Append("\n  bones found: " + bones + "/" + Pose.N);
            Debug.Log(sb.ToString());
        }

        // ============================================================ SCENE
        static void BuildScene(Mats m, Prefabs pf)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ---- lighting environment
            RenderSettings.skybox = m.sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.25f, 0.26f, 0.34f);
            RenderSettings.ambientEquatorColor = new Color(0.18f, 0.15f, 0.17f);
            RenderSettings.ambientGroundColor = new Color(0.07f, 0.06f, 0.065f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.06f, 0.045f, 0.06f);
            RenderSettings.fogDensity = 0.011f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.reflectionIntensity = 0.3f;

            var sunGo = new GameObject("Moon");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(0.66f, 0.72f, 1f);
            sun.intensity = 0.7f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.8f;
            sunGo.transform.rotation = Quaternion.LookRotation(new Vector3(-0.3f, -0.8f, -1f));
            RenderSettings.sun = sun;

            // ---- arena
            var arenaSrc = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Models/Arena/Arena_Cathedral.fbx");
            var arena = (GameObject)PrefabUtility.InstantiatePrefab(arenaSrc);
            PrefabUtility.UnpackPrefabInstance(arena, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            arena.name = "Arena";
            arena.transform.rotation = Quaternion.Euler(0, 180, 0); // Blender (x,y,z) -> Unity (-x,z,-y), matches Arena.cs
            int lights = 0, decals = 0;
            var all = arena.GetComponentsInChildren<Transform>(true).ToList();
            var dirs = all.Where(t => t.name.StartsWith("DECALDIR_")).ToDictionary(t => t.name.Substring("DECALDIR_".Length), t => t);
            foreach (var t in all)
            {
                string n = t.name;
                var mr = t.GetComponent<MeshRenderer>();
                if (n.StartsWith("ENV_Solid"))
                {
                    t.gameObject.layer = 6;
                    mr.sharedMaterial = m.env;
                    mr.shadowCastingMode = ShadowCastingMode.On;
                    var mc = t.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = t.GetComponent<MeshFilter>().sharedMesh;
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic);
                }
                else if (n.StartsWith("ENV_Block"))
                {
                    t.gameObject.layer = 6;
                    var mc = t.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = t.GetComponent<MeshFilter>().sharedMesh;
                    if (mr != null) Object.DestroyImmediate(mr);
                }
                else if (n.StartsWith("ENV_Deco"))
                {
                    mr.sharedMaterial = m.deco;
                    mr.shadowCastingMode = ShadowCastingMode.On;
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
                }
                else if (n.StartsWith("ENV_Far"))
                {
                    mr.sharedMaterial = m.far;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
                }
                else if (n.StartsWith("LIGHT_"))
                {
                    var parts = n.Split('_');
                    ColorUtility.TryParseHtmlString("#" + parts[1], out var c);
                    float range = float.Parse(parts[2].Substring(1));
                    float inten = float.Parse(parts[3].Substring(1)) / 10f;
                    var l = t.gameObject.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.color = c;
                    l.range = range;
                    l.intensity = inten * 1.1f;
                    l.shadows = LightShadows.None;
                    l.renderMode = LightRenderMode.ForcePixel;
                    lights++;
                }
                else if (n.StartsWith("DECAL_"))
                {
                    var parts = n.Split('_');
                    string key = parts[1];
                    float w = float.Parse(parts[2].Substring(1)) / 10f;
                    float h = float.Parse(parts[3].Substring(1)) / 10f;
                    string idx = parts[4];
                    if (!m.decals.TryGetValue(key, out var dm)) { Debug.LogWarning("[RuckusBuilder] decal tex missing " + key); continue; }
                    Vector3 normal = dirs.TryGetValue(idx, out var dt) ? (dt.position - t.position).normalized : Vector3.forward;
                    var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Object.DestroyImmediate(q.GetComponent<Collider>());
                    q.name = "Decal_" + key;
                    q.transform.SetParent(t, false);
                    q.transform.position = t.position + normal * 0.02f;
                    q.transform.rotation = Quaternion.LookRotation(-normal, Mathf.Abs(normal.y) > 0.9f ? Vector3.forward : Vector3.up);
                    q.transform.localScale = new Vector3(w, h, 1f);
                    var qr = q.GetComponent<MeshRenderer>();
                    qr.sharedMaterial = dm;
                    qr.shadowCastingMode = ShadowCastingMode.Off;
                    decals++;
                }
            }
            Debug.Log($"[RuckusBuilder] arena lights={lights} decals={decals}");

            // ---- navmesh
            var navGo = new GameObject("NavMesh");
            var surf = navGo.AddComponent<NavMeshSurface>();
            surf.collectObjects = CollectObjects.All;
            surf.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surf.layerMask = 1 << 6;
            surf.agentTypeID = 0;
            surf.BuildNavMesh();
            string navPath = Root + "/Scenes/Main_NavMesh.asset";
            AssetDatabase.DeleteAsset(navPath);
            if (surf.navMeshData != null)
            {
                AssetDatabase.CreateAsset(surf.navMeshData, navPath);
                var tri = NavMesh.CalculateTriangulation();
                Debug.Log("[RuckusBuilder] navmesh verts=" + tri.vertices.Length);
            }
            else Debug.LogError("[RuckusBuilder] navmesh build failed");

            // ---- post processing
            string volPath = Root + "/Settings/PostFX.asset";
            AssetDatabase.DeleteAsset(volPath);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, volPath);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.95f); bloom.intensity.Override(1.1f); bloom.scatter.Override(0.68f); bloom.highQualityFiltering.Override(true);
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);
            var ca = profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.3f); ca.contrast.Override(16f); ca.saturation.Override(-8f);
            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.34f); vig.smoothness.Override(0.45f);
            var wb = profile.Add<WhiteBalance>(true);
            wb.temperature.Override(-4f); wb.tint.Override(2f);
            foreach (var c in profile.components) { c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy; AssetDatabase.AddObjectToAsset(c, profile); }
            EditorUtility.SetDirty(profile);
            var volGo = new GameObject("PostFX");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;

            // ---- camera
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 500f;
            cam.fieldOfView = 60f;
            cam.clearFlags = CameraClearFlags.Skybox;
            camGo.AddComponent<AudioListener>();
            var cd = camGo.AddComponent<UniversalAdditionalCameraData>();
            cd.renderPostProcessing = true;
            cd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            cd.antialiasingQuality = AntialiasingQuality.High;
            camGo.transform.position = new Vector3(0, 14, -30);
            camGo.transform.LookAt(Vector3.zero);

            // ---- networking
            string listPath = Root + "/Settings/NetworkPrefabs.asset";
            var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(listPath);
            if (list == null) { list = ScriptableObject.CreateInstance<NetworkPrefabsList>(); AssetDatabase.CreateAsset(list, listPath); }
            foreach (var p in list.PrefabList.ToList()) list.Remove(p);
            list.Add(new NetworkPrefab { Prefab = pf.brawler });
            list.Add(new NetworkPrefab { Prefab = pf.matchManager });
            EditorUtility.SetDirty(list);
            var nmGo = new GameObject("NetworkManager");
            var nm = nmGo.AddComponent<NetworkManager>();
            var utp = nmGo.AddComponent<UnityTransport>();
            nm.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = utp,
                PlayerPrefab = pf.netPlayer,
                EnableSceneManagement = false,
                ConnectionApproval = true,
                TickRate = 50,
                ClientConnectionBufferTimeout = 15,
                EnableTimeResync = true,
            };
            nm.NetworkConfig.Prefabs.NetworkPrefabsLists = new List<NetworkPrefabsList> { list };
            nm.LogLevel = LogLevel.Normal;
            utp.ConnectionData.Port = GameConst.DefaultPort;

            // ---- game bootstrap
            new GameObject("Game").AddComponent<Game>();
            new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.EventSystems.StandaloneInputModule));

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            Debug.Log("[RuckusBuilder] scene saved");
        }
    }
}
