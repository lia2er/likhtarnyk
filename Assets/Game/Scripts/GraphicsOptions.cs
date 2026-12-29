using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Likhtarnyk
{
    /// <summary>Застосовує графічні налаштування. У редакторі файли проєкту не чіпає.</summary>
    public static class GraphicsOptions
    {
        public static bool IsWeb => Application.platform == RuntimePlatform.WebGLPlayer;

        public static readonly Vector2Int[] Sizes =
        {
            new Vector2Int(1280, 720), new Vector2Int(1600, 900), new Vector2Int(1920, 1080), new Vector2Int(2560, 1440), new Vector2Int(3840, 2160)
        };

        public static void Apply(Options options, Volume volume)
        {
            // volume.profile — власна копія сцени, тому спільний файл не змінюється.
            if (volume && volume.profile.TryGet(out ColorAdjustments grading)) grading.postExposure.Override(0.25f + options.brightness * 0.14f);
            if (Application.isEditor) return;

            Application.runInBackground = !options.pauseInBackground;
            if (!IsWeb)
            {
                QualitySettings.vSyncCount = options.vsync ? 1 : 0;
                Application.targetFrameRate = options.fpsLimit > 0 ? options.fpsLimit : -1;
                if (!Application.isBatchMode) ApplyWindow(options);
            }
            ApplyQuality(options.quality);
        }

        static void ApplyWindow(Options options)
        {
            var mode = options.fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            var size = options.width > 0 ? new Vector2Int(options.width, options.height)
                : options.fullscreen ? new Vector2Int(Display.main.systemWidth, Display.main.systemHeight)
                : new Vector2Int(1600, 900);
            // Розмір вікна, який гравець змінив мишею, не чіпаємо.
            bool resize = options.width > 0 || options.fullscreen;
            if (UnityEngine.Screen.fullScreenMode == mode && (!resize || (UnityEngine.Screen.width == size.x && UnityEngine.Screen.height == size.y))) return;
            UnityEngine.Screen.SetResolution(size.x, size.y, mode);
        }

        static void ApplyQuality(int quality)
        {
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline)) return;
            pipeline.msaaSampleCount = quality == 0 ? 1 : quality == 1 ? 2 : 4;
            pipeline.renderScale = quality == 0 ? 0.75f : 1f;
            pipeline.shadowDistance = quality == 0 ? 26f : quality == 1 ? 34f : 42f;
            foreach (var data in pipeline.rendererDataList)
            {
                if (!data) continue;
                foreach (var feature in data.rendererFeatures)
                    if (feature && feature.name == "ScreenSpaceAmbientOcclusion") feature.SetActive(quality == 2 && !IsWeb);
            }
        }

        /// <summary>Тіні від ліхтаря найдорожчі: на низькій якості їх немає.</summary>
        public static LightShadows LanternShadows(LightShadows best)
        {
            int quality = Options.Active.quality;
            return quality == 0 ? LightShadows.None : quality == 1 && best == LightShadows.Soft ? LightShadows.Hard : best;
        }
    }
}
