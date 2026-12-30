using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Likhtarnyk.EditorTools
{
    /// <summary>
    /// Меню «Ліхтарник»: генерує моделі, іконки, звук і сцену та збирає гру.
    /// Увага: Generate перезаписує Assets/Game/Generated і сцену Main.
    /// </summary>
    public static class ProjectBuilder
    {
        const string Generated = "Assets/Game/Generated";
        const string ScenePath = "Assets/Game/Main.unity";

        [MenuItem("Ліхтарник/Згенерувати все")]
        public static void GenerateAll() => Generate(true);

        [MenuItem("Ліхтарник/Згенерувати все, крім звуку")]
        public static void GenerateWithoutAudio() => Generate(false);

        /// <summary>Після заміни файлів у Assets/Game/Sounds: музики й моделей не чіпає.</summary>
        [MenuItem("Ліхтарник/Оновити звуки")]
        public static void GenerateSounds()
        {
            AssetDatabase.Refresh();
            var art = AssetDatabase.LoadAssetAtPath<Art>(Generated + "/Art.asset");
            art.sounds = AudioBaker.Sounds();
            EditorUtility.SetDirty(art);
            AssetDatabase.SaveAssets();
            Debug.Log("[Ліхтарник] Звуки оновлено");
        }

        static void Generate(bool audio)
        {
            Directory.CreateDirectory(Generated);
            AssetDatabase.Refresh();

            string artPath = Generated + "/Art.asset";
            var art = AssetDatabase.LoadAssetAtPath<Art>(artPath);
            if (!art)
            {
                art = ScriptableObject.CreateInstance<Art>();
                AssetDatabase.CreateAsset(art, artPath);
                audio = true;
            }

            BuildMaterials(art);
            new Models(art, Generated + "/Models").BuildAll();
            BuildGrounds(art);
            var icons = new IconBaker(Generated + "/Icons");
            icons.Common(art);
            var biomeIcons = icons.Worlds();
            for (int i = 0; i < art.biomes.Length; i++) art.biomes[i].icon = biomeIcons[i];
            art.debuffIcons = icons.DebuffSet();
            art.mealIcons = icons.Meals();
            art.weaponIcons = icons.Weapons();
            art.passiveIcons = icons.Passives();
            art.metaIcons = icons.Meta();
            art.titleFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/Game/Fonts/Philosopher-Bold.ttf");
            art.bodyFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/Game/Fonts/Philosopher-Regular.ttf");
            art.titleFontExtended = AssetDatabase.LoadAssetAtPath<Font>("Assets/Game/Fonts/AlegreyaSans-Bold.ttf");
            art.bodyFontExtended = AssetDatabase.LoadAssetAtPath<Font>("Assets/Game/Fonts/AlegreyaSans-Regular.ttf");
            art.strings = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Game/Localization/strings.txt");
            if (audio)
            {
                var baker = new AudioBaker(Generated + "/Audio");
                art.sounds = AudioBaker.Sounds();
                baker.Music(art);
            }
            EditorUtility.SetDirty(art);

            ConfigureProject(icons.AppIcon());
            // Портрети малює сама гра, тож шари й рендерер уже мають бути налаштовані.
            Portraits.Bake(artPath, icons);
            BuildScene(artPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Ліхтарник] Згенеровано");
        }

        // ---------- Матеріали ----------

        static T Save<T>(T asset, string file) where T : Object
        {
            AssetDatabase.CreateAsset(asset, Generated + "/" + file);
            return asset;
        }

        static void BuildMaterials(Art art)
        {
            int size = Palette.Size;
            var colors = new Color[size * size];
            var emission = new Color[size * size];
            foreach (Pal pal in Enum.GetValues(typeof(Pal)))
            {
                colors[(int)pal] = Palette.Of(pal);
                emission[(int)pal] = Palette.Emission(pal);
                emission[(int)pal].a = 1f;
            }

            art.palette = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            art.palette.SetTexture("_BaseMap", Texture("Palette", size, colors, FilterMode.Point));
            art.palette.SetTexture("_EmissionMap", Texture("Palette Emission", size, emission, FilterMode.Point));
            art.palette.SetColor("_EmissionColor", Color.white * 1.7f);
            // В URP 17.7 саме цей прапорець вмикає _EMISSION під час перевірки матеріалу.
            art.palette.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission;
            art.palette.EnableKeyword("_EMISSION");
            art.palette.SetFloat("_Smoothness", 0.12f);
            Save(art.palette, "Palette.mat");

            art.flash = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            art.flash.SetColor("_BaseColor", new Color(1f, 0.93f, 0.86f));
            Save(art.flash, "Flash.mat");

            var glow = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Game/Shaders/Glow.shader");
            art.glowAdd = Save(new Material(glow), "Glow Add.mat");
            var alpha = new Material(glow);
            alpha.SetFloat("_Dst", (float)BlendMode.OneMinusSrcAlpha);
            art.glowAlpha = Save(alpha, "Glow Alpha.mat");
            art.spark = new Material(glow);
            art.spark.SetColor("_Color", new Color(1.9f, 1.9f, 1.9f, 1f));
            Save(art.spark, "Spark.mat");
            Silhouette(glow, "Hero Silhouette", new Color(1f, 0.72f, 0.35f, 0.55f));
            Silhouette(glow, "Enemy Silhouette", new Color(0.11f, 0.04f, 0.18f, 0.5f));
        }

        static void Silhouette(Shader shader, string name, Color color)
        {
            var material = new Material(shader);
            material.SetFloat("_Dst", (float)BlendMode.OneMinusSrcAlpha);
            material.SetColor("_Color", color);
            Save(material, name + ".mat");
        }

        static Texture2D Texture(string name, int size, Color[] pixels, FilterMode filter)
        {
            string path = $"{Generated}/{name}.png";
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.SetPixels(pixels);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.filterMode = filter;
            importer.mipmapEnabled = filter != FilterMode.Point;
            importer.anisoLevel = filter == FilterMode.Point ? 1 : 8;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Material Lit(string name, Texture2D texture, float smoothness)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetTexture("_BaseMap", texture);
            material.SetFloat("_Smoothness", smoothness);
            return Save(material, name + ".mat");
        }

        /// <summary>Земля кожного світу та небезпечні місця на ній.</summary>
        static void BuildGrounds(Art art)
        {
            var c = new System.Func<float, float, float, Color>((r, g, b) => new Color(r, g, b));
            var grounds = new[]
            {
                GroundTexture("Ground", c(0.125f, 0.19f, 0.165f), c(0.19f, 0.275f, 0.20f), c(0.19f, 0.185f, 0.165f), 0.58f),
                GroundTexture("Ground Swamp", c(0.115f, 0.15f, 0.10f), c(0.20f, 0.225f, 0.13f), c(0.12f, 0.11f, 0.085f), 0.5f),
                GroundTexture("Ground Frost", c(0.46f, 0.54f, 0.66f), c(0.66f, 0.74f, 0.84f), c(0.33f, 0.38f, 0.44f), 0.68f),
                GroundTexture("Ground Ashes", c(0.115f, 0.095f, 0.10f), c(0.21f, 0.175f, 0.17f), c(0.235f, 0.105f, 0.07f), 0.64f)
            };
            for (int i = 0; i < grounds.Length; i++)
            {
                art.biomes[i].ground = Lit(grounds[i].name, grounds[i], 0.05f);
                art.biomes[i].ground.SetTextureScale("_BaseMap", Vector2.one * 20f);
            }
            art.biomes[(int)BiomeId.Swamp].hazard = Hazard("Mire", 0.82f, (r, cell, edge, noise) => (Color.Lerp(c(0.13f, 0.125f, 0.06f), c(0.31f, 0.36f, 0.12f), Mathf.Clamp01(noise * 1.5f - 0.4f + (cell < 0.16f ? 0.5f : 0f)) + Mathf.Clamp01(r * 5f - 4f) * 0.4f), 0f));
            art.biomes[(int)BiomeId.Frost].hazard = Hazard("Ice", 0.93f, (r, cell, edge, noise) => (Color.Lerp(Color.Lerp(c(0.30f, 0.52f, 0.72f), c(0.55f, 0.76f, 0.9f), noise), c(0.93f, 0.97f, 1f), Mathf.Max(edge < 0.035f ? 0.75f : 0f, Mathf.Clamp01(r * 6f - 5f))), 0f));
            art.biomes[(int)BiomeId.Ashes].hazard = Hazard("Lava", 0.3f, (r, cell, edge, noise) =>
            {
                float heat = Mathf.Clamp01(1f - edge * (7f - noise * 4f)) * Mathf.Clamp01((0.97f - r) * 6f);
                return (Color.Lerp(c(0.10f, 0.07f, 0.07f), c(1f, 0.42f, 0.1f), heat), heat);
            });
        }

        /// <summary>Кругла пляма: колір і жар залежать від відстані до центру, клітинок Вороного та шуму.</summary>
        static Material Hazard(string name, float smoothness, System.Func<float, float, float, float, (Color color, float heat)> paint)
        {
            const int size = 256, count = 34;
            var random = new System.Random(name.Length * 31);
            var seeds = new Vector2[count];
            for (int i = 0; i < count; i++) seeds[i] = new Vector2((float)random.NextDouble(), (float)random.NextDouble());
            var pixels = new Color[size * size];
            var glow = new Color[size * size];
            bool hot = false;
            for (int i = 0; i < pixels.Length; i++)
            {
                var p = new Vector2((i % size + 0.5f) / size, (i / size + 0.5f) / size);
                p += new Vector2(Mathf.PerlinNoise(p.x * 9f, p.y * 9f) - 0.5f, Mathf.PerlinNoise(p.y * 9f + 7f, p.x * 9f) - 0.5f) * 0.05f;
                float first = 9f, second = 9f;
                foreach (var seed in seeds)
                {
                    float d = (seed - p).magnitude;
                    if (d < first) { second = first; first = d; }
                    else if (d < second) second = d;
                }
                var (color, heat) = paint((p - Vector2.one * 0.5f).magnitude * 2f, first * 6f, (second - first) * 2f, Mathf.PerlinNoise(p.x * 6f + 3f, p.y * 6f + 5f));
                color.a = 1f;
                pixels[i] = color;
                hot |= heat > 0f;
                glow[i] = new Color(1f, 0.32f + 0.3f * heat, 0.08f) * (heat * heat);
                glow[i].a = 1f;
            }
            var material = Lit(name, Texture(name, size, pixels, FilterMode.Trilinear), smoothness);
            if (!hot) return material;
            material.SetTexture("_EmissionMap", Texture(name + " Emission", size, glow, FilterMode.Trilinear));
            material.SetColor("_EmissionColor", Color.white * 2.1f);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission;
            material.EnableKeyword("_EMISSION");
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Безшовна земля: два тони та плями третього.</summary>
        static Texture2D GroundTexture(string name, Color dark, Color light, Color soil, float soilFrom)
        {
            const int size = 512;
            float Noise(float x, float y, float scale)
            {
                // Змішування чотирьох зсунутих зразків робить шум періодичним.
                float u = x / size, v = y / size, s = scale;
                float a = Mathf.PerlinNoise(u * s + 50f, v * s + 50f);
                float b = Mathf.PerlinNoise((u - 1f) * s + 50f, v * s + 50f);
                float c = Mathf.PerlinNoise(u * s + 50f, (v - 1f) * s + 50f);
                float d = Mathf.PerlinNoise((u - 1f) * s + 50f, (v - 1f) * s + 50f);
                return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
            }
            var random = new System.Random(5);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float big = Noise(x, y, 5f), fine = Noise(x, y, 26f), grain = (float)random.NextDouble();
                    var color = Color.Lerp(dark, light, Mathf.Clamp01(big * 0.8f + fine * 0.5f - 0.25f));
                    color = Color.Lerp(color, soil, Mathf.SmoothStep(0f, 0.75f, (Noise(x + 90, y + 40, 4f) - soilFrom) * 6f));
                    pixels[y * size + x] = color * (0.92f + 0.16f * grain);
                    pixels[y * size + x].a = 1f;
                }
            return Texture(name, size, pixels, FilterMode.Trilinear);
        }

        // ---------- Проєкт і сцена ----------

        static void ConfigureProject(Texture2D icon)
        {
            NameLayer(Models.HeroLayer, "Hero");
            NameLayer(Models.EnemyLayer, "Enemy");
            PlayerSettings.companyName = "Likhtarnyk";
            PlayerSettings.productName = "Ліхтарник";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "ua.likhtarnyk.game");
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);

            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            pipeline.shadowDistance = 42f;
            pipeline.shadowCascadeCount = 2;
            pipeline.msaaSampleCount = 4;
            // Шари освітлення: ліхтар не засліплює самого героя.
            var serialized = new SerializedObject(pipeline);
            serialized.FindProperty("m_SupportsLightLayers").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);
            ConfigureRenderer();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.vSyncCount = 1;
            }
        }

        /// <summary>
        /// Герой і вороги малюються після лісу: спершу силует там, де їх затуляють дерева,
        /// потім звичайний вигляд.
        /// </summary>
        static void ConfigureRenderer()
        {
            const string path = "Assets/Settings/PC_Renderer.asset";
            int actors = 1 << Models.HeroLayer | 1 << Models.EnemyLayer;
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
            for (int i = data.rendererFeatures.Count - 1; i >= 0; i--)
            {
                if (!(data.rendererFeatures[i] is RenderObjects old)) continue;
                data.rendererFeatures.RemoveAt(i);
                Object.DestroyImmediate(old, true);
            }
            data.opaqueLayerMask = ~actors;
            data.prepassLayerMask = ~actors;
            AddPass("Enemy Silhouette", 1 << Models.EnemyLayer, true);
            AddPass("Hero Silhouette", 1 << Models.HeroLayer, true);
            AddPass("Actors", actors, false);
            data.SetDirty();
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

            void AddPass(string name, int layers, bool silhouette)
            {
                var feature = ScriptableObject.CreateInstance<RenderObjects>();
                feature.name = name;
                feature.settings.passTag = name;
                feature.settings.Event = RenderPassEvent.AfterRenderingOpaques;
                feature.settings.filterSettings.RenderQueueType = RenderQueueType.Opaque;
                feature.settings.filterSettings.LayerMask = layers;
                feature.settings.overrideDepthState = true;
                feature.settings.depthCompareFunction = silhouette ? CompareFunction.Greater : CompareFunction.LessEqual;
                feature.settings.enableWrite = !silhouette;
                if (silhouette) feature.settings.overrideMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{Generated}/{name}.mat");
                else feature.settings.overrideMode = RenderObjects.RenderObjectsSettings.OverrideMaterialMode.None;
                AssetDatabase.AddObjectToAsset(feature, data);
                data.rendererFeatures.Add(feature);
            }
        }

        static void NameLayer(int index, string name)
        {
            var tags = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            tags.FindProperty("layers").GetArrayElementAtIndex(index).stringValue = name;
            tags.ApplyModifiedPropertiesWithoutUndo();
        }

        static void BuildScene(string artPath)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Нова сцена вивантажує ресурси, тож каталог беремо вже після неї.
            var art = AssetDatabase.LoadAssetAtPath<Art>(artPath);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.skybox = null;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;

            var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
            var camera = cameraObject.GetComponent<Camera>();
            camera.fieldOfView = 42f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.nearClipPlane = 0.5f;
            camera.farClipPlane = 120f;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;

            var moon = new GameObject("Moon").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.shadows = LightShadows.Soft;
            moon.shadowStrength = 0.75f;
            moon.transform.rotation = Quaternion.Euler(48f, -38f, 0f);
            moon.gameObject.AddComponent<UniversalAdditionalLightData>().renderingLayers = Models.AllLights;

            var profile = Save(ScriptableObject.CreateInstance<VolumeProfile>(), "Post Processing.asset");
            var bloom = profile.Add<Bloom>();
            bloom.intensity.Override(0.75f);
            bloom.threshold.Override(0.9f);
            bloom.scatter.Override(0.62f);
            var tone = profile.Add<Tonemapping>();
            tone.mode.Override(TonemappingMode.Neutral);
            var vignette = profile.Add<Vignette>();
            vignette.intensity.Override(0.3f);
            vignette.smoothness.Override(0.5f);
            var grading = profile.Add<ColorAdjustments>();
            grading.saturation.Override(12f);
            grading.contrast.Override(8f);
            grading.postExposure.Override(0.25f);
            foreach (var component in profile.components) AssetDatabase.AddObjectToAsset(component, profile);
            EditorUtility.SetDirty(profile);
            var volume = new GameObject("Post Processing").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;

            var game = new GameObject("Game").AddComponent<Game>();
            game.art = art;
            game.cameraRig = cameraObject.AddComponent<CameraRig>();
            game.audioHub = new GameObject("Audio").AddComponent<AudioHub>();
            game.atmosphere = new GameObject("Atmosphere").AddComponent<Atmosphere>();
            game.atmosphere.moon = moon;
            game.atmosphere.view = camera;
            game.volume = volume;

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        // ---------- Збірка ----------

        [MenuItem("Ліхтарник/Зібрати для Linux")]
        public static void BuildLinux() => Build("Build/Linux/Likhtarnyk.x86_64", new string[0]);

        [MenuItem("Ліхтарник/Зібрати для браузера")]
        public static void BuildWeb() => BuildWeb("Build/Web", new string[0]);

        public static void BuildWebAutoplay()
        {
            // Міст до сторінки потрібен лише перевірочній збірці, тому існує тільки під час неї.
            const string bridge = "Assets/Game/Autoplay/AutoReport.jslib";
            File.WriteAllText(bridge, @"mergeInto(LibraryManager.library, {
  AutoReport: function (name, data) {
    fetch('/report/' + UTF8ToString(name), { method: 'POST', body: UTF8ToString(data) });
  }
});");
            AssetDatabase.ImportAsset(bridge);
            var exceptions = PlayerSettings.WebGL.exceptionSupport;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.FullWithStacktrace;
            PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.Embedded;
            try { BuildWeb("Build/WebAutoplay", new[] { "AUTOPLAY" }); }
            finally
            {
                PlayerSettings.WebGL.exceptionSupport = exceptions;
                PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.Off;
                AssetDatabase.DeleteAsset(bridge);
            }
        }

        static void BuildWeb(string path, string[] defines)
        {
            PlayerSettings.WebGL.template = "PROJECT:Likhtarnyk";
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            // Розпакування на сторінці: працює з будь-яким простим сервером без налаштувань.
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            PlayerSettings.WebGL.dataCaching = true;
            if (Directory.Exists(path)) Directory.Delete(path, true);
            Build(path, defines, BuildTarget.WebGL);
        }

        /// <summary>Перевірочна збірка: грає сама й зберігає знімки екрана.</summary>
        public static void BuildAutoplay() => Build("Build/Autoplay/Autoplay.x86_64", new[] { "AUTOPLAY" });

        static void Build(string path, string[] defines, BuildTarget target = BuildTarget.StandaloneLinux64)
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath }, locationPathName = path,
                target = target, extraScriptingDefines = defines
            });
            Debug.Log($"[Ліхтарник] Збірка: {report.summary.result}, помилок: {report.summary.totalErrors}");
            if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
