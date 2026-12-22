using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Noreut
{
    /// <summary>설정 값의 저장과 적용. 화면(설정 창)은 Hud가 만든다.</summary>
    public static class Options
    {
        const string Key = "noreut.options";
        /// <summary>축제 부스용 빌드. 껐다 켜면 게임 기록이 처음으로 돌아간다.</summary>
#if BOOTH
        public static readonly bool Booth = true;
#else
        public static readonly bool Booth = false;
#endif

        [Serializable]
        public sealed class Data
        {
            public int width, height;        // 0이면 모니터 기본 해상도
            public int window;               // 0 테두리 없는 전체화면, 1 전체화면, 2 창
            public int version;
            public int quality = 3, fps = 1; // Qualities, Fps의 순번
            public bool vsync = true;
            public float renderScale = 1, brightness = 0, fov = 60, uiScale = 1;
            public float master = .8f, music = .6f, effects = .9f, ambience = .7f;
            public bool muteUnfocused = true;
            public float look = 1;           // 마우스 감도
            public bool invertY;
            public int difficulty;           // 0 쉬움, 1 보통, 2 어려움
            public bool shake = true, guide = true, labels = true, aimHelp = true, autoQuality = true, colorSafe, fpsCounter;
        }

        public static readonly string[] Windows = { "테두리 없는 창", "전체 화면", "창 모드" }, Qualities = { "매우 낮음", "낮음", "보통", "높음", "최고" };
        public static readonly int[] Fps = { 30, 60, 120, 144, 240, -1 };
        public static Data Now { get; private set; } = new Data();

        static Volume volume;
        static float baseExposure;
        static (int msaa, float shadow, float scale, bool hdr, int shadowMap, int lights)? original;

        /// <summary>저장된 값을 읽는다. 가게를 만들기 전에 불러, 저사양에서 무거운 재질을 읽지도 않게 한다.</summary>
        public static void Read()
        {
            try { Now = JsonUtility.FromJson<Data>(PlayerPrefs.GetString(Key, "{}")) ?? new Data(); }
            catch (ArgumentException) { Now = new Data(); } // 저장이 깨졌으면 기본값으로 시작
            if (Booth)
            {
                // 화면, 그래픽, 소리는 그 컴퓨터에 맞춘 값이라 남기고, 앞사람이 바꾼 난이도와 조작만 되돌린다.
                var d = new Data();
                Now.difficulty = d.difficulty; Now.look = d.look; Now.invertY = d.invertY; Now.fov = d.fov; Now.uiScale = d.uiScale;
                Now.guide = d.guide; Now.labels = d.labels; Now.aimHelp = d.aimHelp; Now.shake = d.shake; Now.colorSafe = d.colorSafe;
            }
            squeeze = 1;
            Suggest();
            Now.quality = Mathf.Clamp(Now.quality, 0, Qualities.Length - 1);
            Now.difficulty = Mathf.Clamp(Now.difficulty, 0, 2);
            Now.fps = Mathf.Clamp(Now.fps, 0, Fps.Length - 1);
            Now.window = Mathf.Clamp(Now.window, 0, Windows.Length - 1);
            Now.renderScale = Mathf.Clamp(Now.renderScale, .5f, 1.25f);
            Now.uiScale = Mathf.Clamp(Now.uiScale, .85f, 1.15f);
            Now.fov = Mathf.Clamp(Now.fov, 50, 90);
            Now.look = Mathf.Clamp(Now.look, .1f, 3);
            Lib.UseLite(Now.quality == 0);
            QualitySettings.globalTextureMipmapLimit = Now.quality < 2 ? 1 : 0;
        }

        public static void Load()
        {
            if (PlayerPrefs.HasKey(Key) && Now.width > 0) ApplyWindow();
            Application.quitting += Restore;
            Apply();
        }

        const int Version = 3;
        /// <summary>처음 켰을 때 컴퓨터에 맞는 품질을 고른다.</summary>
        static void Suggest()
        {
            if (Now.version >= Version) return;
            Now.version = Version;
            string gpu = SystemInfo.graphicsDeviceName.ToLowerInvariant();
            bool apple = gpu.Contains("apple");
            // 내장 그래픽은 메인 메모리를 빌려 써서 그래픽 메모리 크기로는 구분되지 않는다. 이름으로 가린다.
            bool card = System.Text.RegularExpressions.Regex.IsMatch(gpu, @"\b(rtx|gtx|rx|quadro|geforce|arc(\(tm\))? a\d|arc(\(tm\))? b\d{3}|radeon pro)");
            int memory = SystemInfo.graphicsMemorySize;
            Now.quality = apple ? 2 : !card || memory < 1500 || SystemInfo.systemMemorySize < 5000 ? 0 : memory < 3500 ? 1 : memory < 7000 ? 2 : 3;
            if (Now.quality == 0) { Now.vsync = false; Now.fps = 1; } // 60에 조금 못 미치면 수직동기화가 30으로 묶어 버린다
        }

        static float slow, settle, squeeze = 1;
        static int seenHeight;

        /// <summary>품질마다 3D를 그리는 세로 화소의 한도. 글씨와 버튼은 늘 화면 해상도 그대로 그린다.</summary>
        static readonly int[] MaxHeight = { 720, 900, 1080, 1440, 4320 };
        static float Scale()
        {
            seenHeight = Screen.height;
            float s = Now.renderScale * Mathf.Min(1, MaxHeight[Now.quality] / (float)Mathf.Max(1, seenHeight));
            return Mathf.Clamp(s * (Now.quality == 0 ? squeeze : 1), .3f, 1.25f);
        }

        /// <summary>이 컴퓨터가 내야 할 초당 장수. 모니터 주사율과 직접 정한 한도를 넘겨 바라지 않는다.</summary>
        static float Goal()
        {
            float hz = (float)Screen.currentResolution.refreshRateRatio.value; if (!(hz > 20)) hz = 60;
            float cap = Now.vsync || Fps[Now.fps] < 0 ? hz : Fps[Now.fps];
            return Mathf.Min(60, hz, cap);
        }

        /// <summary>장사 중 매 프레임 부른다. 목표의 78%(보통 47장)에 못 미치는 상태가 4초 쌓이면 품질을 한 단계 내린다.
        /// 매우 낮음에서도 느리면 3D 해상도만 더 줄인다.</summary>
        public static bool Watch(float dt)
        {
            if (Screen.height != seenHeight) Apply(); // 창 크기나 해상도가 바뀌었다
            if (!Now.autoQuality || Now.quality == 0 && squeeze <= .7f) return false;
            if (settle > 0 || dt > .5f) { settle -= dt; return false; } // 시작 직후나 순간 멈춤은 세지 않는다
            slow = dt > 1 / (Goal() * .78f) ? slow + dt : Mathf.Max(0, slow - dt * 2);
            if (slow < 4) return false;
            slow = 0; settle = 5;
            if (Now.quality == 0) { squeeze -= .15f; Apply(); return false; }
            Now.quality--; Apply(); Save();
            return true;
        }
        public static void Settle() { slow = 0; settle = 3; }

        public static void Save() { PlayerPrefs.SetString(Key, JsonUtility.ToJson(Now)); PlayerPrefs.Save(); }

        public static void Reset() { squeeze = 1; Now = new Data(); Suggest(); ApplyWindow(); Apply(); Save(); }

        /// <summary>고를 수 있는 해상도. 주사율만 다른 항목은 합친다.</summary>
        public static List<Vector2Int> Resolutions()
        {
            var all = Screen.resolutions.Select(r => new Vector2Int(r.width, r.height)).Where(r => r.x >= 1024 && r.y >= 576).Distinct().ToList();
            var native = Native();
            if (!all.Contains(native)) all.Add(native);
            return all.OrderBy(r => r.x).ThenBy(r => r.y).ToList();
        }

        static Vector2Int Native() => new Vector2Int(Display.main.systemWidth, Display.main.systemHeight);
        public static Vector2Int Size => Now.width > 0 ? new Vector2Int(Now.width, Now.height) : Native();

        /// <summary>해상도와 창 모드. 화면이 깜빡이므로 따로 적용한다.</summary>
        public static void ApplyWindow()
        {
            var s = Size;
            Screen.SetResolution(s.x, s.y, Now.window == 0 ? FullScreenMode.FullScreenWindow : Now.window == 1 ? FullScreenMode.ExclusiveFullScreen : FullScreenMode.Windowed);
        }

        public static void Apply()
        {
            var o = Now;
            QualitySettings.vSyncCount = o.vsync ? 1 : 0;
            Application.targetFrameRate = Fps[o.fps];
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp)
            {
                if (!original.HasValue) original = (urp.msaaSampleCount, urp.shadowDistance, urp.renderScale, urp.supportsHDR, urp.additionalLightsShadowmapResolution, urp.maxAdditionalLightsCount);
                urp.renderScale = Scale();
                urp.msaaSampleCount = o.quality < 2 ? 1 : o.quality < 4 ? 2 : 4;
                urp.shadowDistance = o.quality < 2 ? 5 : o.quality == 2 ? 7 : 12;
                urp.supportsHDR = o.quality > 0;
                urp.additionalLightsShadowmapResolution = o.quality < 2 ? 1024 : o.quality < 4 ? 2048 : 4096;
                urp.maxAdditionalLightsCount = o.quality == 0 ? 2 : o.quality == 1 ? 4 : 8;
            }
            QualitySettings.globalTextureMipmapLimit = o.quality < 2 ? 1 : 0;
            QualitySettings.lodBias = o.quality < 3 ? 1 : 2;
            QualitySettings.skinWeights = o.quality < 2 ? SkinWeights.TwoBones : SkinWeights.FourBones;
            QualitySettings.anisotropicFiltering = o.quality < 2 ? AnisotropicFiltering.Disable : AnisotropicFiltering.ForceEnable;
            Lib.UseLite(o.quality == 0);
            KitchenBuilder.Tune(o.quality, o.brightness);
            var cam = Camera.main;
            if (cam)
            {
                cam.fieldOfView = o.fov;
                cam.allowHDR = o.quality > 0;
                var data = cam.GetUniversalAdditionalCameraData();
                data.SetRenderer(o.quality < 3 ? 1 : 0); // 1번 렌더러에는 구석 음영(SSAO)이 없다
                data.renderPostProcessing = o.quality > 0;
                data.antialiasing = o.quality == 0 ? AntialiasingMode.None : o.quality < 4 ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            }
            if (!volume)
            {
                volume = UnityEngine.Object.FindFirstObjectByType<Volume>();
                if (volume && volume.profile.TryGet<ColorAdjustments>(out var c0)) baseExposure = c0.postExposure.value;
            }
            if (volume)
            {
                if (volume.profile.TryGet<ColorAdjustments>(out var c)) c.postExposure.value = baseExposure + o.brightness;
                if (volume.profile.TryGet<Bloom>(out var b)) b.active = o.quality > 1;
            }
            Sfx.ApplyVolumes();
        }

        // 에디터에서 재생을 멈췄을 때 URP 에셋이 바뀐 채로 남지 않게 되돌린다.
        static void Restore()
        {
            Application.quitting -= Restore;
            if (original.HasValue && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
                (urp.msaaSampleCount, urp.shadowDistance, urp.renderScale, urp.supportsHDR, urp.additionalLightsShadowmapResolution, urp.maxAdditionalLightsCount) = original.Value;
            original = null; volume = null;
        }
    }
}
