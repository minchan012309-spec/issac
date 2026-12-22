using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Noreut.EditorTools
{
    /// <summary>프로젝트를 처음 열면 URP 설정, 재질, 씬을 자동으로 만든다. 메뉴에서 다시 실행할 수 있다.</summary>
    [InitializeOnLoad]
    public static class ProjectSetup
    {
        const string Settings = "Assets/Noreut/Settings", Mats = "Assets/Noreut/Resources/Materials", Lite = "Assets/Noreut/Resources/MaterialsLite", ScenePath = "Assets/Noreut/Scenes/Main.unity";

        [Serializable] class MatSpec { public string name, tex, normal; public float r, g, b, a, metallic, smoothness, bump, tiling, emission, cutoff; }
        [Serializable] class MatFile { public MatSpec[] items; }

        static ProjectSetup()
        {
            EditorApplication.delayCall += () => { if (!Application.isBatchMode && !UpToDate) Run(); };
        }

        /// <summary>재질이나 씬 설정이 바뀌면 숫자를 올린다. 새 버전을 덮어쓴 프로젝트도 열 때 알아서 다시 설정된다.</summary>
        const string Version = "12", Stamp = Settings + "/version.txt";
        static bool UpToDate => File.Exists(ScenePath) && File.Exists(Stamp) && File.ReadAllText(Stamp) == Version;

        [MenuItem("토스트게임/프로젝트 다시 설정")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            foreach (var d in new[] { Settings, Mats, Lite, "Assets/Noreut/Scenes" }) Directory.CreateDirectory(d);
            AssetDatabase.Refresh();
            SetupPipeline();
            SetupMaterials();
            SetupPlayer();
            BuildScene();
            AssetDatabase.SaveAssets();
            File.WriteAllText(Stamp, Version);
#if !ENABLE_LEGACY_INPUT_MANAGER
            Debug.LogError("[토스트게임] Project Settings > Player > Active Input Handling을 'Both' 또는 'Input Manager (Old)'로 바꿔 주세요.");
#endif
            Debug.Log("[토스트게임] 준비 끝. 재생 버튼을 누르세요.");
        }

        static void SetupPipeline()
        {
            string rp = Settings + "/Renderer.asset", ap = Settings + "/URP.asset";
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rp);
            if (!renderer) { renderer = MakeRenderer(rp); AddAmbientOcclusion(renderer); }
            var plain = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(Settings + "/RendererLite.asset");
            if (!plain) plain = MakeRenderer(Settings + "/RendererLite.asset"); // 구석 음영이 없는 가벼운 렌더러
            foreach (var f in renderer.rendererFeatures)
            {
                if (!(f is ScreenSpaceAmbientOcclusion)) continue;
                var ao = new SerializedObject(f); Set(ao, "m_Settings.Downsample", p => p.boolValue = true); ao.ApplyModifiedPropertiesWithoutUndo(); // 구석 음영은 절반 해상도로 충분하다
            }
            foreach (var d in new[] { renderer, plain }) { d.renderingMode = RenderingMode.Forward; EditorUtility.SetDirty(d); }
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(ap);
            if (!urp) { urp = UniversalRenderPipelineAsset.Create(renderer); AssetDatabase.CreateAsset(urp, ap); }
            urp.supportsHDR = true; urp.msaaSampleCount = 4; urp.shadowDistance = 14; urp.supportsCameraOpaqueTexture = false;
            var so = new SerializedObject(urp);
            Set(so, "m_RendererDataList", p => { p.arraySize = 2; p.GetArrayElementAtIndex(0).objectReferenceValue = renderer; p.GetArrayElementAtIndex(1).objectReferenceValue = plain; });
            Set(so, "m_AdditionalLightsPerObjectLimit", p => p.intValue = 8);
            Set(so, "m_AdditionalLightShadowsSupported", p => p.boolValue = true);
            Set(so, "m_SoftShadowsSupported", p => p.boolValue = true);
            Set(so, "m_AdditionalLightsShadowmapResolution", p => p.intValue = 2048);
            Set(so, "m_MainLightShadowmapResolution", p => p.intValue = 2048);
            Set(so, "m_ReflectionProbeBoxProjection", p => p.boolValue = true);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urp);
            GraphicsSettings.defaultRenderPipeline = urp;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = urp;
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            }
            QualitySettings.SetQualityLevel(current, true);
        }

        static UniversalRendererData MakeRenderer(string path)
        {
            var r = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(r, path);
            r.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
            ResourceReloader.ReloadAllNullIn(r, "Packages/com.unity.render-pipelines.universal");
            return r;
        }

        static void AddAmbientOcclusion(UniversalRendererData data)
        {
            var ao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
            ao.name = "SSAO";
            AssetDatabase.AddObjectToAsset(ao, data);
            data.rendererFeatures.Add(ao);
            var s = new SerializedObject(ao);
            Set(s, "m_Settings.Intensity", p => p.floatValue = 1.6f);
            Set(s, "m_Settings.Radius", p => p.floatValue = .06f);
            Set(s, "m_Settings.DirectLightingStrength", p => p.floatValue = .3f);
            s.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            // 렌더러가 기능을 잃지 않도록 로컬 ID 목록도 채운다.
            if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ao, out _, out long id)) return;
            var so = new SerializedObject(data);
            Set(so, "m_RendererFeatureMap", p => { p.arraySize = 1; p.GetArrayElementAtIndex(0).longValue = id; });
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Set(SerializedObject so, string path, Action<SerializedProperty> set)
        {
            var p = so.FindProperty(path);
            if (p != null) set(p); else Debug.LogWarning($"[토스트게임] 이 URP 버전에는 {path} 설정이 없어 건너뜀");
        }

        static void SetupMaterials()
        {
            var file = JsonUtility.FromJson<MatFile>(File.ReadAllText("Assets/Noreut/Resources/Data/materials.json"));
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            foreach (var s in file.items)
            {
                var m = GetMat(s.name, lit);
                m.SetColor("_BaseColor", new Color(s.r, s.g, s.b, s.a));
                var tex = Tex(s.tex);
                m.SetTexture("_BaseMap", tex);
                m.SetTextureScale("_BaseMap", Vector2.one * s.tiling);
                m.SetFloat("_Metallic", s.metallic);
                m.SetFloat("_Smoothness", s.smoothness);
                var n = string.IsNullOrEmpty(s.normal) ? null : Tex(s.normal + "_n");
                m.SetTexture("_BumpMap", n); m.SetFloat("_BumpScale", s.bump); Key(m, "_NORMALMAP", n);
                bool glow = s.emission > 0;
                Key(m, "_EMISSION", glow);
                if (glow)
                {
                    m.SetColor("_EmissionColor", new Color(s.r, s.g, s.b).linear * s.emission); m.SetTexture("_EmissionMap", tex);
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }
                if (s.a < 1) Transparent(m, false);
                if (s.cutoff > 0) // 머리카락, 속눈썹
                {
                    m.SetFloat("_AlphaClip", 1); m.SetFloat("_Cutoff", s.cutoff); m.SetFloat("_Cull", (float)CullMode.Off);
                    m.EnableKeyword("_ALPHATEST_ON"); m.SetOverrideTag("RenderType", "TransparentCutout");
                    m.renderQueue = (int)RenderQueue.AlphaTest;
                }
                EditorUtility.SetDirty(m);
                MakeLite(s, tex);
            }
            var sky = GetMat("Sky", Shader.Find("Skybox/Panoramic"));
            sky.SetTexture("_MainTex", Tex("sky")); sky.SetFloat("_Rotation", 92); sky.SetFloat("_Exposure", 1.35f);
            sky.SetFloat("_Mapping", 1); sky.SetFloat("_ImageType", 0); sky.DisableKeyword("_MAPPING_6_FRAMES_LAYOUT");
            EditorUtility.SetDirty(sky);
            var unlit = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            foreach (var (name, tex, add) in new[] { ("FxSmoke", "smoke", false), ("FxGlow", "glow", true), ("FxCrumb", "glow", false) })
            {
                var m = GetMat(name, unlit);
                m.SetTexture("_BaseMap", Tex(tex)); m.SetColor("_BaseColor", add ? new Color(2, 2, 2, 1) : Color.white);
                Transparent(m, add); EditorUtility.SetDirty(m);
            }
        }

        /// <summary>매우 낮음용 재질: 색과 그림만 남기고 반사, 요철, 그림자 받기를 뺀다. 그림자를 안 받으니 사람이 검게 나올 일도 없다.</summary>
        static void MakeLite(MatSpec s, Texture2D tex)
        {
            var m = GetMat(s.name, Shader.Find("Universal Render Pipeline/Simple Lit"), Lite);
            m.SetColor("_BaseColor", new Color(s.r, s.g, s.b, s.a)); m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", Vector2.one * s.tiling);
            m.SetFloat("_SpecularHighlights", 0); m.SetColor("_SpecColor", Color.black); Key(m, "_SPECULAR_COLOR", false); Key(m, "_SPECGLOSSMAP", false);
            m.SetFloat("_ReceiveShadows", 0); Key(m, "_RECEIVE_SHADOWS_OFF", true);
            bool glow = s.emission > .5f; Key(m, "_EMISSION", glow);
            if (glow) { m.SetColor("_EmissionColor", new Color(s.r, s.g, s.b).linear * Mathf.Min(1, s.emission * .4f)); m.SetTexture("_EmissionMap", tex); }
            if (s.a < 1) Transparent(m, false);
            if (s.cutoff > 0)
            {
                m.SetFloat("_AlphaClip", 1); m.SetFloat("_Cutoff", s.cutoff); m.SetFloat("_Cull", (float)CullMode.Off);
                m.EnableKeyword("_ALPHATEST_ON"); m.SetOverrideTag("RenderType", "TransparentCutout"); m.renderQueue = (int)RenderQueue.AlphaTest;
            }
            EditorUtility.SetDirty(m);
        }

        static Material GetMat(string name, Shader shader, string folder = Mats)
        {
            string p = $"{folder}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (!m) { m = new Material(shader); AssetDatabase.CreateAsset(m, p); }
            m.shader = shader;
            return m;
        }

        static Texture2D Tex(string n) 
        {
            if (string.IsNullOrEmpty(n)) return null;
            foreach (var ext in new[] { "png", "jpg", "hdr" })
            {
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Noreut/Resources/Textures/{n}.{ext}");
                if (t) return t;
            }
            Debug.LogWarning("[토스트게임] 텍스처 없음: " + n);
            return null;
        }
        static void Key(Material m, string k, bool on) { if (on) m.EnableKeyword(k); else m.DisableKeyword(k); }

        static void Transparent(Material m, bool additive)
        {
            m.SetFloat("_Surface", 1); m.SetFloat("_Blend", additive ? 2 : 0);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZWrite", 0);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetShaderPassEnabled("DepthOnly", false); m.SetShaderPassEnabled("ShadowCaster", false);
            m.renderQueue = (int)RenderQueue.Transparent;
        }

        static void SetupPlayer()
        {
            PlayerSettings.productName = "꿈꾸던 순채가 되었나요";
            PlayerSettings.companyName = "Noreut"; PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.runInBackground = true; PlayerSettings.resizableWindow = true; PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow; PlayerSettings.defaultIsNativeResolution = true;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultScreenWidth = 1920; PlayerSettings.defaultScreenHeight = 1080;
            var icon = Tex("icon");
            if (icon) PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
        }

        /// <summary>카메라, 후처리, Game만 담은 씬. 가게는 재생할 때 KitchenBuilder가 조립한다.</summary>
        [MenuItem("토스트게임/씬 다시 만들기")]
        public static void BuildScene()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            string pp = Settings + "/PostFX.asset";
            AssetDatabase.DeleteAsset(pp);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, pp);
            KitchenBuilder.FillProfile(profile);
            foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);
            var v = new GameObject("PostFX").AddComponent<Volume>();
            v.isGlobal = true; v.sharedProfile = profile;
            var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
            Game.SetupCamera(cam.GetComponent<Camera>());
            new GameObject("Game").AddComponent<Game>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        [MenuItem("토스트게임/Windows 빌드")]
        public static void BuildWindows() => Build(BuildTarget.StandaloneWindows64, "Builds/Windows/Soonchae.exe");
        [MenuItem("토스트게임/축제 부스용 Windows 빌드")]
        public static void BuildBooth() => Build(BuildTarget.StandaloneWindows64, "Builds/Booth/Soonchae.exe", "BOOTH");
        [MenuItem("토스트게임/Mac 빌드")]
        public static void BuildMac() => Build(BuildTarget.StandaloneOSX, "Builds/Mac/Soonchae.app");
        static void Build(BuildTarget t, string path, params string[] defines)
        {
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { ScenePath }, locationPathName = path, target = t, targetGroup = BuildTargetGroup.Standalone, extraScriptingDefines = defines });
            Debug.Log($"[토스트게임] 빌드 {r.summary.result}: {path}");
        }
    }

    /// <summary>생성된 에셋의 임포트 옵션을 고정한다.</summary>
    sealed class ImportRules : AssetPostprocessor
    {
        public override uint GetVersion() => 3; // 규칙이 바뀌면 올려서 다시 임포트되게 한다
        bool Mine => assetPath.StartsWith("Assets/Noreut/Resources/");

        void OnPreprocessTexture()
        {
            if (!Mine) return;
            var t = (TextureImporter)assetImporter;
            string n = Path.GetFileNameWithoutExtension(assetPath);
            if (n.EndsWith("_n")) t.textureType = TextureImporterType.NormalMap;
            t.anisoLevel = 8; t.mipmapEnabled = n != "sky"; t.maxTextureSize = 2048;
            t.alphaIsTransparency = n == "smoke" || n == "glow" || n == "logo";
            if (n == "logo") { t.npotScale = TextureImporterNPOTScale.None; t.mipmapEnabled = false; }
            t.textureCompression = TextureImporterCompression.CompressedHQ;
        }

        void OnPreprocessModel()
        {
            if (!Mine) return;
            var m = (ModelImporter)assetImporter;
            bool person = Path.GetFileName(assetPath).StartsWith("person_");
            m.animationType = person ? ModelImporterAnimationType.Legacy : ModelImporterAnimationType.None; m.importAnimation = person; m.importCameras = false; m.importLights = false;
            m.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            m.isReadable = true; // 윤곽선용 법선을 계산하려면 메시를 읽을 수 있어야 한다
            m.importNormals = ModelImporterNormals.Import; m.importTangents = ModelImporterTangents.CalculateMikk;
        }

        void OnPreprocessAudio()
        {
            if (!Mine) return;
            var a = (AudioImporter)assetImporter; var s = a.defaultSampleSettings;
            bool isLong = assetPath.Contains("music") || assetPath.Contains("ambience");
            s.loadType = isLong ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            a.defaultSampleSettings = s;
        }
    }
}
