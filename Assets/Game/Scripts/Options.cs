using System;
using UnityEngine;

namespace Likhtarnyk
{
    /// <summary>Усі налаштування гравця. Зберігаються разом із прогресом.</summary>
    [Serializable]
    public sealed class Options
    {
        /// <summary>Діючі налаштування — для ефектів, яким не потрібен увесь Game.</summary>
        public static Options Active { get; set; } = new Options();

        /// <summary>Код мови; порожній — мова системи.</summary>
        public string language = "";

        // Звук, 0..1
        public float master = 1f, music = 0.7f, sound = 0.8f;

        // Графіка
        public bool fullscreen;
        public int width, height; // 0 — типовий розмір вікна
#if UNITY_WEBGL
        public int quality = 1;   // у браузері типова середня
#else
        public int quality = 2;   // 0 низька, 1 середня, 2 висока
#endif
        public bool vsync = true;
        public int fpsLimit;      // 0 — без обмеження
        public int brightness;    // –5..5
        public bool showFps;

        // Гра
        public float shake = 1f;
        public bool numbers = true, flashes = true, pointers = true, pauseInBackground = true, autoPick, rumble = true;
        public float hudScale = 1f;
        /// <summary>Стік на екрані стоїть на місці; інакше з'являється там, де торкнулися.</summary>
        public bool fixedStick = true;

        /// <summary>Перепризначені клавіші за порядком KeySlot; порожній рядок — типова.</summary>
        public string[] keys = new string[Enum.GetValues(typeof(KeySlot)).Length];

        /// <summary>Типові налаштування для цього пристрою.</summary>
        public static Options Defaults(string language = "")
        {
            var options = new Options { language = language };
            if (Application.isMobilePlatform) options.quality = 0;
            return options;
        }

        public void Repair()
        {
            master = Mathf.Clamp01(master);
            music = Mathf.Clamp01(music);
            sound = Mathf.Clamp01(sound);
            shake = Mathf.Clamp(shake, 0f, 1.5f);
            hudScale = Mathf.Clamp(hudScale, 0.7f, 1.4f);
            quality = Mathf.Clamp(quality, 0, 2);
            if (language != "" && L.IndexOf(language) < 0) language = "";
            brightness = Mathf.Clamp(brightness, -5, 5);
            int slots = Enum.GetValues(typeof(KeySlot)).Length;
            if (keys == null || keys.Length != slots) Array.Resize(ref keys, slots);
        }
    }
}
