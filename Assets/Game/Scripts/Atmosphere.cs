using UnityEngine;

namespace Likhtarnyk
{
    public enum Mood { Night, Boss, Dawn, Cockcrow, Tavern }

    /// <summary>Місячне світло, туман і небо: у кожного світу власні, а ранок, із сонцем чи без, для всіх один.</summary>
    public sealed class Atmosphere : MonoBehaviour
    {
        struct Look
        {
            public Color fog, ambient, moon;
            public float moonPower, fogStart, fogEnd, moonPitch;

            public Look(Color fog, Color ambient, Color moon, float moonPower, float fogStart, float fogEnd, float moonPitch)
            {
                this.fog = fog;
                this.ambient = ambient;
                this.moon = moon;
                this.moonPower = moonPower;
                this.fogStart = fogStart;
                this.fogEnd = fogEnd;
                this.moonPitch = moonPitch;
            }
        }

        static Color C(float r, float g, float b) => new Color(r, g, b);

        // Порядок як у BiomeId: сутінки, глупа ніч, бій із босом.
        static readonly Look[] Dusk =
        {
            new Look(C(0.10f, 0.075f, 0.17f), C(0.25f, 0.21f, 0.37f), C(0.72f, 0.62f, 1f), 0.8f, 19f, 46f, 48f),
            new Look(C(0.075f, 0.105f, 0.075f), C(0.20f, 0.25f, 0.21f), C(0.72f, 0.95f, 0.66f), 0.65f, 15f, 38f, 50f),
            new Look(C(0.20f, 0.26f, 0.38f), C(0.31f, 0.37f, 0.5f), C(0.72f, 0.85f, 1f), 0.95f, 18f, 48f, 44f),
            new Look(C(0.17f, 0.065f, 0.045f), C(0.29f, 0.19f, 0.19f), C(1f, 0.6f, 0.42f), 0.75f, 17f, 44f, 42f)
        };
        static readonly Look[] Midnight =
        {
            new Look(C(0.022f, 0.04f, 0.085f), C(0.12f, 0.16f, 0.29f), C(0.45f, 0.62f, 1f), 0.65f, 17f, 40f, 52f),
            new Look(C(0.03f, 0.062f, 0.045f), C(0.12f, 0.19f, 0.16f), C(0.52f, 0.9f, 0.62f), 0.5f, 14f, 34f, 54f),
            new Look(C(0.075f, 0.12f, 0.21f), C(0.19f, 0.25f, 0.38f), C(0.6f, 0.78f, 1f), 0.75f, 17f, 42f, 48f),
            new Look(C(0.085f, 0.028f, 0.026f), C(0.21f, 0.13f, 0.14f), C(1f, 0.48f, 0.32f), 0.6f, 16f, 40f, 45f)
        };
        static readonly Look[] BossLook =
        {
            new Look(C(0.075f, 0.016f, 0.04f), C(0.21f, 0.13f, 0.22f), C(1f, 0.5f, 0.52f), 0.7f, 20f, 46f, 45f),
            new Look(C(0.05f, 0.075f, 0.02f), C(0.19f, 0.22f, 0.12f), C(0.95f, 1f, 0.45f), 0.6f, 17f, 40f, 45f),
            new Look(C(0.10f, 0.10f, 0.26f), C(0.24f, 0.24f, 0.44f), C(0.7f, 0.7f, 1f), 0.8f, 18f, 44f, 42f),
            new Look(C(0.15f, 0.03f, 0.015f), C(0.29f, 0.14f, 0.12f), C(1f, 0.4f, 0.2f), 0.8f, 18f, 44f, 40f)
        };
        static readonly Look Dawn = new Look(C(1f, 0.63f, 0.36f), C(0.58f, 0.5f, 0.52f), C(1f, 0.66f, 0.36f), 3f, 19f, 70f, 24f);
        // Треті півні: уже видно, та сонця нема. Розсіяне сильніше за пряме, щоб тіней майже не було, а імла близько й з'їдає барви.
        static readonly Look Cockcrow = new Look(C(0.65f, 0.68f, 0.72f), C(0.85f, 0.89f, 0.95f), C(0.78f, 0.84f, 0.92f), 0.7f, 8f, 46f, 60f);
        static readonly Look Tavern = new Look(C(0.035f, 0.024f, 0.03f), C(0.30f, 0.23f, 0.22f), C(0.55f, 0.6f, 1f), 0.16f, 24f, 60f, 60f);

        public Light moon;
        public Camera view;

        Look current = Dusk[0];

        /// <summary>Миттєво стає таким, яким має бути на початку.</summary>
        public void Snap(BiomeId biome, bool tavern = false)
        {
            current = tavern ? Tavern : Dusk[(int)biome];
            Apply();
        }

        /// <param name="night">Частка ночі, що минула: 0..1.</param>
        /// <param name="gloom">Додаткова темрява виклику: 1 — звичайна ніч, менше — темніше.</param>
        /// <param name="weather">Погода лягає поверх ночі й кольорів боса; ранку вона не торкається.</param>
        public void Tick(BiomeId biome, float night, Mood mood, float gloom, float dt, Weather weather = null)
        {
            int i = (int)biome;
            var target = mood == Mood.Dawn ? Dawn : mood == Mood.Cockcrow ? Cockcrow : mood == Mood.Tavern ? Tavern : mood == Mood.Boss ? BossLook[i] : Blend(Dusk[i], Midnight[i], Mathf.Clamp01(night * 2.2f));
            if (mood == Mood.Night || mood == Mood.Boss)
            {
                target.ambient *= gloom;
                target.moonPower *= gloom;
                target.fog *= gloom;
                if (weather != null) target = Under(weather.Now, target);
            }
            current = Blend(current, target, 1f - Mathf.Exp(-1.1f * dt));
            Apply();
        }

        static Look Under(Weather.Air air, Look look)
        {
            look.fog *= air.sky;
            look.moonPower *= air.light;
            look.fogStart += air.near;
            look.fogEnd += air.far;
            return look;
        }

        void Apply()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = current.fog;
            RenderSettings.fogStartDistance = current.fogStart;
            RenderSettings.fogEndDistance = current.fogEnd;
            RenderSettings.ambientLight = current.ambient;
            moon.color = current.moon;
            moon.intensity = current.moonPower;
            moon.transform.rotation = Quaternion.Euler(current.moonPitch, -38f, 0f);
            view.backgroundColor = current.fog;
        }

        static Look Blend(Look a, Look b, float t) => new Look(
            Color.Lerp(a.fog, b.fog, t), Color.Lerp(a.ambient, b.ambient, t), Color.Lerp(a.moon, b.moon, t),
            Mathf.Lerp(a.moonPower, b.moonPower, t), Mathf.Lerp(a.fogStart, b.fogStart, t), Mathf.Lerp(a.fogEnd, b.fogEnd, t), Mathf.Lerp(a.moonPitch, b.moonPitch, t));
    }
}
