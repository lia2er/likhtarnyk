using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Likhtarnyk.EditorTools
{
    /// <summary>Знімає моделі героїв і нечисті на портрети для книги та товариства.</summary>
    static class Portraits
    {
        const int Size = 256;

        public static void Bake(string artPath, IconBaker icons)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var art = AssetDatabase.LoadAssetAtPath<Art>(artPath);
            RenderSettings.fog = false;
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.4f, 0.5f);
            NewLight(Quaternion.Euler(38f, 150f, 0f), new Color(1f, 0.86f, 0.66f), 1.7f);
            NewLight(Quaternion.Euler(20f, -40f, 0f), new Color(0.5f, 0.6f, 1f), 1.1f);

            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.fieldOfView = 24f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 60f;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            var target = new RenderTexture(Size * 2, Size * 2, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            camera.targetTexture = target;

            art.heroPortraits = new Sprite[art.heroes.Length];
            for (int i = 0; i < art.heroes.Length; i++)
                art.heroPortraits[i] = icons.Portrait("Hero " + (HeroId)i, Shoot(camera, target, art.heroes[i], new Color(0.17f, 0.13f, 0.12f)), Size * 2);
            art.enemyPortraits = new Sprite[art.enemies.Length];
            for (int i = 0; i < art.enemies.Length; i++)
                art.enemyPortraits[i] = icons.Portrait("Enemy " + (EnemyKind)i, Shoot(camera, target, art.enemies[i], Backdrop((EnemyKind)i), (EnemyKind)i == EnemyKind.Zmii), Size * 2);

            EditorUtility.SetDirty(art);
            AssetDatabase.SaveAssets();
            camera.targetTexture = null;
            Object.DestroyImmediate(target);
        }

        static Color Backdrop(EnemyKind kind)
        {
            foreach (var biome in Biomes.All)
                if (biome.id != BiomeId.Forest && (biome.firstBoss == kind || (kind != EnemyKind.Shadow && kind != EnemyKind.Upyr && kind != EnemyKind.Swamp && kind != EnemyKind.Wolf && Array.Exists(biome.spawns, s => s.kind == kind))))
                    return biome.id == BiomeId.Swamp ? new Color(0.10f, 0.15f, 0.10f) : biome.id == BiomeId.Frost ? new Color(0.13f, 0.19f, 0.30f) : new Color(0.21f, 0.09f, 0.07f);
            return new Color(0.10f, 0.10f, 0.19f);
        }

        static void NewLight(Quaternion rotation, Color color, float intensity)
        {
            var light = new GameObject("Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.transform.rotation = rotation;
            light.color = color;
            light.intensity = intensity;
            light.gameObject.AddComponent<UniversalAdditionalLightData>().renderingLayers = Models.AllLights;
        }

        /// <param name="sprawling">Низьке й широке чудовисько: спереду й згори, інакше три голови не вміщаються.</param>
        static Color[] Shoot(Camera camera, RenderTexture target, GameObject prefab, Color back, bool sprawling = false)
        {
            var model = Object.Instantiate(prefab);
            foreach (var light in model.GetComponentsInChildren<Light>()) light.enabled = false;
            var renderers = model.GetComponentsInChildren<Renderer>();
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            // Трохи збоку й згори; широкі крила не повинні робити решту крихітною.
            float side = Mathf.Max(bounds.extents.x, bounds.extents.z);
            float reach = Mathf.Max(bounds.extents.y, Mathf.Min(side * 0.78f, bounds.extents.y * 2.1f)) * 1.12f;
            var direction = Quaternion.Euler(12f, 205f, 0f) * Vector3.forward;
            var center = bounds.center;
            if (sprawling)
            {
                direction = Quaternion.Euler(40f, 180f, 0f) * Vector3.forward;
                center += Vector3.forward * (bounds.extents.z * 0.3f);
                reach = bounds.extents.x;
            }
            camera.transform.position = center - direction * (reach / Mathf.Tan(12f * Mathf.Deg2Rad));
            camera.transform.rotation = Quaternion.LookRotation(direction);
            camera.backgroundColor = back;
            // Перший кадр нової сцени ще без світла, тому малюємо двічі.
            camera.Render();
            camera.Render();
            RenderTexture.active = target;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            RenderTexture.active = null;
            var pixels = image.GetPixels();
            Object.DestroyImmediate(image);
            Object.DestroyImmediate(model);
            return pixels;
        }
    }
}
