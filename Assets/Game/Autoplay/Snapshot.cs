using System.IO;
using UnityEngine;

namespace Likhtarnyk.Autoplay
{
    /// <summary>Знімок кадру разом з інтерфейсом. Працює без вікна.</summary>
    public static class Snapshot
    {
        public static void Take(Game game, string path, int width = 1600, int height = 900)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, Render(game, width, height));
        }

        /// <summary>Малює кадр і повертає JPEG.</summary>
        public static byte[] Render(Game game, int width, int height, int samples = 4)
        {
            var camera = game.cameraRig.GetComponent<Camera>();
            var canvas = game.Canvas;
            var target = new RenderTexture(width, height, 24) { antiAliasing = samples };
            camera.targetTexture = target;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 0.6f;
            Canvas.ForceUpdateCanvases();
            // Підписи й стрілки рахуються від розміру екрана, а він щойно змінився.
            game.RefreshOverlays();
            Canvas.ForceUpdateCanvases();
            camera.Render();

            RenderTexture.active = target;
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            RenderTexture.active = null;
            var bytes = image.EncodeToJPG(88);

            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            camera.targetTexture = null;
            Object.Destroy(image);
            Object.Destroy(target);
            return bytes;
        }
    }
}
