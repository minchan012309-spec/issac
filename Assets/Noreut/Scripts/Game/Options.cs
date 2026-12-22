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

        [Serializable]
        public sealed class Data
        {
            public int width, height;        // 0이면 모니터 기본 해상도
            public int window;               // 0 테두리 없는 전체화면, 1 전체화면, 2 창
            public int quality = 2, fps = 1; // Qualities, Fps의 순번
            public bool vsync = true;
            public float renderScale = 1, brightness = 0, fov = 60, uiScale = 1;
            public float master = .8f, music = .6f, effects = .9f, ambience = .7f;
            public bool muteUnfocused = true;
            public float look = 1;           // 마우스 감도
            public bool invertY;
            public int difficulty;           // 0 쉬움, 1 보통, 2 어려움
            public bool shake = true, guide = true, labels = true, colorSafe, fpsCounter;
        }

        public static readonly string[] Windows = { "테두리 없는 창", "전체 화면", "창 모드" }, Qualities = { "낮음", "보통", "높음", "최고" };
        public static readonly int[] Fps = { 30, 60, 120, 144, 240, -1 };
        public static Data Now { get; private set; } = new Data();

        static Volume volume;
        static float baseExposure;
        static (int msaa, float shadow, float scale)? original;

        public static void Load()
        {
            try { Now = JsonUtility.FromJson<Data>(PlayerPrefs.GetString(Key, "{}")) ?? new Data(); }
            catch (ArgumentException) { Now = new Data(); } // 저장이 깨졌으면 기본값으로 시작
            Now.quality = Mathf.Clamp(Now.quality, 0, Qualities.Length - 1);
            Now.difficulty = Mathf.Clamp(Now.difficulty, 0, 2);
            Now.fps = Mathf.Clamp(Now.fps, 0, Fps.Length - 1);
            Now.window = Mathf.Clamp(Now.window, 0, Windows.Length - 1);
            Now.renderScale = Mathf.Clamp(Now.renderScale, .5f, 1.25f);
            Now.uiScale = Mathf.Clamp(Now.uiScale, .85f, 1.15f);
            Now.fov = Mathf.Clamp(Now.fov, 50, 90);
            Now.look = Mathf.Clamp(Now.look, .1f, 3);
            if (PlayerPrefs.HasKey(Key) && Now.width > 0) ApplyWindow();
            Application.quitting += Restore;
            Apply();
        }

        public static void Save() { PlayerPrefs.SetString(Key, JsonUtility.ToJson(Now)); PlayerPrefs.Save(); }

        public static void Reset() { Now = new Data(); ApplyWindow(); Apply(); Save(); }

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
                if (!original.HasValue) original = (urp.msaaSampleCount, urp.shadowDistance, urp.renderScale);
                urp.renderScale = o.renderScale;
                urp.msaaSampleCount = o.quality == 0 ? 1 : o.quality == 1 ? 2 : o.quality == 2 ? 4 : 8;
                urp.shadowDistance = o.quality == 0 ? 5 : o.quality == 1 ? 9 : 14;
            }
            QualitySettings.globalTextureMipmapLimit = o.quality == 0 ? 1 : 0;
            QualitySettings.lodBias = o.quality < 2 ? 1 : 2;
            var cam = Camera.main;
            if (cam)
            {
                cam.fieldOfView = o.fov;
                var data = cam.GetUniversalAdditionalCameraData();
                data.antialiasing = o.quality == 0 ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                data.renderShadows = true;
            }
            if (!volume)
            {
                volume = UnityEngine.Object.FindFirstObjectByType<Volume>();
                if (volume && volume.profile.TryGet<ColorAdjustments>(out var c0)) baseExposure = c0.postExposure.value;
            }
            if (volume)
            {
                if (volume.profile.TryGet<ColorAdjustments>(out var c)) c.postExposure.value = baseExposure + o.brightness;
                if (volume.profile.TryGet<Bloom>(out var b)) b.active = o.quality > 0;
            }
            Sfx.ApplyVolumes();
        }

        // 에디터에서 재생을 멈췄을 때 URP 에셋이 바뀐 채로 남지 않게 되돌린다.
        static void Restore()
        {
            Application.quitting -= Restore;
            if (original.HasValue && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
                (urp.msaaSampleCount, urp.shadowDistance, urp.renderScale) = original.Value;
            original = null; volume = null;
        }
    }
}
