using UnityEngine;

namespace Likhtarnyk
{
    public enum WeatherKind { Clear, Fog, Rain, Snow, Blizzard, Ash }

    /// <summary>
    /// Погода світу. Лише краса: на перебіг ночі не впливає, тому й випадковість має власну.
    /// Легкий сніг — це звичне повітря Карпат (див. Fx.SetBiome), хуртовина лише здіймає його вітром.
    /// </summary>
    public sealed class Weather
    {
        const float RiseTime = 2.5f, CalmTime = 5f;
        // Прямокутник туману довкола героя: трохи ширший за екран, щоб клуби зникали поза кадром.
        const float FogWidth = 27f, FogDepth = 17f, FogAhead = 3f, FogEdge = 5f;
        const int Drops = 420, Hits = 90, Flakes = 640, AshFlakes = 130, Puffs = 110;
        static readonly int TextureId = Shader.PropertyToID("_MainTex");

        struct Puff
        {
            public Vector3 position, drift;
            public Vector2 size;
            public float angle, spin, alpha, phase;
        }

        /// <summary>Як погода змінює небо: множники й зсуви, щоб колір світу чи боса лишався впізнаваним.</summary>
        public struct Air { public float sky, light, near, far; }

        readonly Art art;
        readonly Fx fx;
        readonly Transform root;
        // Друге — для вигляду клубів: їх кількість залежить від якості, а погода від неї залежати не має.
        readonly System.Random random, looks;
        readonly bool alwaysCalm;
        readonly MaterialPropertyBlock soft = new MaterialPropertyBlock();
        BiomeDef biome;
        GameObject sky;
        ParticleSystem rain, splashes, ash, fog;
        Puff[] puffs;
        ParticleSystem.Particle[] cloud;
        float ambientRate, rainRate, splashRate, ashRate, age;
        int quality;

        public WeatherKind Kind { get; private set; }
        /// <summary>0 — тихо, 1 — на повну. Росте з першим кроком ночі, тому в меню погоди немає.</summary>
        public float Power { get; private set; }

        public Air Now
        {
            get
            {
                switch (Kind)
                {
                    case WeatherKind.Fog: return Blend(2f, 0.8f, 2f, -5f);
                    case WeatherKind.Rain: return Blend(1.1f, 0.75f, 0f, -2f);
                    case WeatherKind.Blizzard: return Blend(1.9f, 0.85f, 1f, -6f);
                    default: return Blend(1f, 1f, 0f, 0f);
                }
            }
        }

        Air Blend(float sky, float light, float near, float far) =>
            new Air { sky = Mathf.Lerp(1f, sky, Power), light = Mathf.Lerp(1f, light, Power), near = near * Power, far = far * Power };

        public Weather(Art art, Fx fx, Transform parent, int seed, bool alwaysCalm)
        {
            this.art = art;
            this.fx = fx;
            this.alwaysCalm = alwaysCalm;
            random = new System.Random(seed ^ 0x3E7A51);
            looks = new System.Random(seed);
            root = new GameObject("Weather").transform;
            root.SetParent(parent, false);
            soft.SetTexture(TextureId, art.glow.texture);
        }

        /// <summary>Скільки частинок лишити за вибраної якості.</summary>
        public static int Scaled(int best) => Options.Active.quality == 0 ? best / 3 : Options.Active.quality == 1 ? best * 2 / 3 : best;

        /// <summary>Повітря й погода нового світу.</summary>
        public void Enter(BiomeDef next)
        {
            var was = biome == null ? (WeatherKind?)null : Kind;
            biome = next;
            Become(alwaysCalm ? next.weather[0].kind : Pick(next.weather, was));
        }

        /// <summary>За брамою погода інша, ніж була, якщо світ узагалі має з чого обрати.</summary>
        WeatherKind Pick(WeatherChance[] chances, WeatherKind? was)
        {
            int total = 0;
            foreach (var chance in chances) if (chance.kind != was) total += chance.weight;
            int roll = random.Next(total);
            foreach (var chance in chances)
                if (chance.kind != was && (roll -= chance.weight) < 0) return chance.kind;
            return chances[0].kind;
        }

        /// <summary>Нова погода починається з тиші; частинки з'являться з першим кроком.</summary>
        public void Become(WeatherKind kind)
        {
            fx.SetBiome(biome.id);
            Kind = kind;
            Power = 0f;
            quality = -1;
            Clear();
        }

        void Clear()
        {
            if (sky) Object.Destroy(sky);
            sky = null;
            rain = splashes = ash = fog = null;
        }

        /// <param name="over">Ніч виграно: погода вщухає.</param>
        public void Tick(Vector3 hero, bool over, float dt)
        {
            if (quality != Options.Active.quality)
            {
                // Якість змінили посеред ночі: сніг теж рахується, тож оновлюємо й повітря світу.
                if (quality >= 0) fx.SetBiome(biome.id);
                quality = Options.Active.quality;
                Clear();
                Build();
            }
            age += dt;
            Power = Mathf.MoveTowards(Power, over ? 0f : 1f, dt / (over ? CalmTime : RiseTime));
            if (sky) sky.transform.position = hero;
            switch (Kind)
            {
                case WeatherKind.Rain:
                    SetRate(rain, rainRate * Power);
                    SetRate(splashes, splashRate * Power);
                    // Світлячки ховаються від дощу.
                    SetRate(fx.Ambient, ambientRate * Mathf.Lerp(1f, 0.3f, Power));
                    break;
                case WeatherKind.Ash:
                    SetRate(ash, ashRate * Power);
                    break;
                case WeatherKind.Fog:
                    // У Карпатах замість снігу видно імлу.
                    if (biome.id == BiomeId.Frost) SetRate(fx.Ambient, ambientRate * Mathf.Lerp(1f, 0.35f, Power));
                    DriftFog(hero, dt);
                    break;
                case WeatherKind.Blizzard:
                    Blow();
                    break;
            }
        }

        static void SetRate(ParticleSystem system, float rate)
        {
            var emission = system.emission;
            emission.rateOverTime = rate;
        }

        // ---------- Системи частинок ----------

        void Build()
        {
            ambientRate = fx.Ambient.emission.rateOverTime.constant;
            if (Kind == WeatherKind.Clear || Kind == WeatherKind.Snow) return;
            if (Kind == WeatherKind.Blizzard) { PrepareBlizzard(); return; }
            sky = new GameObject(Kind.ToString());
            sky.transform.SetParent(root, false);
            if (Kind == WeatherKind.Rain) BuildRain();
            else if (Kind == WeatherKind.Ash) BuildAsh();
            else BuildFog();
        }

        ParticleSystem NewSystem(string name, int max, Material material)
        {
            var system = fx.NewSystem(name, max, sky.transform);
            var emission = system.emission;
            emission.rateOverTime = 0f;
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            // Під усім прозорим: зони ударів, сліди снарядів і цифри лишаються поверх погоди.
            renderer.sortingOrder = -1;
            return system;
        }

        static void Box(ParticleSystem system, Vector3 center, Vector3 size)
        {
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.position = center;
            shape.scale = size;
        }

        static void Move(ParticleSystem system, float x, float y, float z, float spread)
        {
            var velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.x = new ParticleSystem.MinMaxCurve(x * (1f - spread), x * (1f + spread));
            velocity.y = new ParticleSystem.MinMaxCurve(y * (1f + spread), y * (1f - spread));
            velocity.z = new ParticleSystem.MinMaxCurve(z * (1f - spread), z * (1f + spread));
        }

        void BuildRain()
        {
            const float life = 0.36f, splashLife = 0.25f;
            int drops = Scaled(Drops), hits = Scaled(Hits);
            rain = NewSystem("Drops", drops, art.glowAlpha);
            var main = rain.main;
            main.startSpeed = 0f;
            main.startLifetime = life;
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.11f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.62f, 0.72f, 0.9f, 0.3f), new Color(0.75f, 0.84f, 1f, 0.55f));
            Box(rain, new Vector3(2f, 6f, 2f), new Vector3(38f, 7f, 26f));
            Move(rain, -9f, -19f, 0f, 0.1f);
            var size = rain.sizeOverLifetime;
            size.enabled = false;
            var renderer = rain.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.05f;
            renderer.lengthScale = 1f;
            renderer.SetPropertyBlock(soft);
            rainRate = drops / life;

            splashes = NewSystem("Splashes", hits, art.glowAlpha);
            main = splashes.main;
            main.startSpeed = 0f;
            main.startLifetime = splashLife;
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
            main.startColor = new Color(0.75f, 0.82f, 0.95f, 0.45f);
            Box(splashes, new Vector3(0f, 0.06f, 2f), new Vector3(36f, 0f, 24f));
            size = splashes.sizeOverLifetime;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.15f, 1f, 1f));
            var fade = splashes.colorOverLifetime;
            fade.enabled = true;
            fade.color = Fading();
            renderer = splashes.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            renderer.SetPropertyBlock(soft);
            splashRate = hits / splashLife;
        }

        static ParticleSystem.MinMaxGradient Fading()
        {
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            return gradient;
        }

        /// <summary>
        /// Попіл: пласкі клаптики, що перевертаються й поволі осідають. Це сплющений gem: у плоских сіток
        /// кольори вершин дробові, і система частинок читає їх хибно.
        /// </summary>
        void BuildAsh()
        {
            const float life = 9f;
            int flakes = Scaled(AshFlakes);
            ash = NewSystem("Flakes", flakes, art.glowAlpha);
            var main = ash.main;
            main.startSpeed = 0f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life - 2f, life + 2f);
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(0.1f, 0.24f);
            main.startSizeY = 0.015f;
            main.startSizeZ = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.3f, 0.28f, 0.28f, 0.6f), new Color(0.52f, 0.49f, 0.48f, 0.75f));
            main.startRotation3D = true;
            main.startRotationX = main.startRotationY = main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            Box(ash, new Vector3(1f, 5f, 2f), new Vector3(38f, 5f, 26f));
            Move(ash, -0.35f, -0.42f, 0.1f, 0.5f);
            var size = ash.sizeOverLifetime;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.1f, 1f), new Keyframe(0.85f, 1f), new Keyframe(1f, 0f)));
            var spin = ash.rotationOverLifetime;
            spin.enabled = true;
            spin.separateAxes = true;
            spin.x = spin.y = spin.z = new ParticleSystem.MinMaxCurve(-1.3f, 1.3f);
            var noise = ash.noise;
            noise.enabled = true;
            noise.strength = 0.45f;
            noise.frequency = 0.25f;
            var renderer = ash.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.alignment = ParticleSystemRenderSpace.World;
            renderer.mesh = art.gem;
            ashRate = flakes / life;
            SetRate(ash, ashRate);
            // На згарищі попіл був у повітрі ще до героя.
            main.prewarm = true;
            ash.Stop();
            ash.Play();
        }

        // ---------- Хуртовина ----------

        void PrepareBlizzard()
        {
            var main = fx.Ambient.main;
            main.maxParticles = Scaled(Flakes);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.8f, 0.88f, 1f, 0.7f), new Color(1f, 1f, 1f, 1f));
            var renderer = fx.Ambient.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = art.glowAlpha;
            renderer.sortingOrder = -1;
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.045f;
            renderer.lengthScale = 1f;
            renderer.SetPropertyBlock(soft);
        }

        /// <summary>Вітер здіймає той самий сніг: пластівці летять навскіс поривами, частіше й коротше.</summary>
        void Blow()
        {
            const float life = 1.3f;
            float gust = 1f + 0.22f * Mathf.Sin(age * 0.7f) + 0.12f * Mathf.Sin(age * 1.9f);
            float wind = -9f * gust;
            var snow = fx.Ambient;
            Move(snow, wind * Power, -3.2f * Power, -2f * Power, 0.25f);
            Box(snow, Vector3.Lerp(Vector3.up * 6f, new Vector3(-wind * life * 0.5f, 3f, 3f), Power), Vector3.Lerp(new Vector3(34f, 2f, 26f), new Vector3(34f, 6f, 22f), Power));
            var main = snow.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(Mathf.Lerp(4f, life - 0.3f, Power), Mathf.Lerp(8f, life + 0.3f, Power));
            main.startSize = new ParticleSystem.MinMaxCurve(Mathf.Lerp(0.1f, 0.13f, Power), Mathf.Lerp(0.22f, 0.3f, Power));
            SetRate(snow, Mathf.Lerp(ambientRate, Scaled(Flakes) / life, Power));
        }

        // ---------- Туман ----------

        /// <summary>
        /// Клуби рухаємо самі: лише так туман рідшає довкола героя, хоч куди б той ішов.
        /// </summary>
        void BuildFog()
        {
            int count = Scaled(Puffs);
            fog = NewSystem("Puffs", count, art.glowAlpha);
            var main = fog.main;
            main.startSpeed = 0f;
            main.startSize3D = main.startRotation3D = true;
            var size = fog.sizeOverLifetime;
            size.enabled = false;
            var emission = fog.emission;
            emission.enabled = false;
            var renderer = fog.GetComponent<ParticleSystemRenderer>();
            // Лежить на землі; HorizontalBillboard не вміє повертати витягнуті клуби.
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.alignment = ParticleSystemRenderSpace.World;
            renderer.maxParticleSize = 10f;
            renderer.SetPropertyBlock(soft);

            bool low = biome.id == BiomeId.Swamp;
            puffs = new Puff[count];
            cloud = new ParticleSystem.Particle[count];
            for (int i = 0; i < count; i++)
            {
                // Навпіл: широка слабка імла й довгі пасма за вітром, що дають їй рух.
                bool strand = i % 2 == 1;
                float width = strand ? Range(7f, 15f) : Range(12f, 18f);
                puffs[i] = new Puff
                {
                    position = new Vector3(Range(-FogWidth, FogWidth), low ? Range(0.1f, 0.35f) : Range(0.15f, 0.55f), Range(-FogDepth, FogDepth)),
                    drift = new Vector3(strand ? Range(0.9f, 2f) : Range(0.3f, 0.8f), 0f, Range(-0.3f, 0.3f)),
                    size = new Vector2(width, width * (strand ? Range(0.24f, 0.42f) : Range(0.55f, 0.8f))),
                    angle = strand ? Range(-40f, 40f) : Range(0f, 360f), spin = strand ? Range(-2f, 2f) : Range(-8f, 8f),
                    alpha = strand ? 0.6f : 0.75f, phase = Range(0f, 6.28f)
                };
                cloud[i].startLifetime = 1000f;
            }
        }

        float Range(float min, float max) => min + (max - min) * (float)looks.NextDouble();

        void DriftFog(Vector3 hero, float dt)
        {
            var light = RenderSettings.ambientLight;
            var color = Color.Lerp(light, Color.white * light.grayscale, 0.5f) * (biome.id == BiomeId.Frost ? 2.8f : 2.2f);
            // Мало клубів — кожен густіший.
            float density = Power * (biome.id == BiomeId.Forest ? 0.48f : 0.58f) * Mathf.Sqrt((float)Puffs / puffs.Length);
            for (int i = 0; i < puffs.Length; i++)
            {
                ref var puff = ref puffs[i];
                puff.position += puff.drift * dt;
                puff.angle += puff.spin * dt;
                float x = Mathf.Repeat(puff.position.x - hero.x + FogWidth, FogWidth * 2f) - FogWidth;
                float z = Mathf.Repeat(puff.position.z - hero.z - FogAhead + FogDepth, FogDepth * 2f) - FogDepth;
                puff.position.x = hero.x + x;
                puff.position.z = hero.z + z + FogAhead;
                float edge = Mathf.Clamp01((FogWidth - Mathf.Abs(x)) / FogEdge) * Mathf.Clamp01((FogDepth - Mathf.Abs(z)) / FogEdge);
                float ahead = (z + FogAhead) / (z + FogAhead > 0f ? 12f : 8f);
                float far = Mathf.Sqrt(x * x / 196f + ahead * ahead);
                float breath = Mathf.Sin(age * 0.5f + puff.phase);
                // Плямиста густина повільно міняється: туман збирається пасмами й розходиться.
                float bank = Mathf.SmoothStep(0.3f, 1f, (Mathf.PerlinNoise(puff.position.x * 0.13f + 50f, puff.position.z * 0.17f + 50f + age * 0.06f) - 0.25f) * 2f);

                ref var particle = ref cloud[i];
                particle.position = puff.position;
                particle.rotation3D = new Vector3(90f, 0f, puff.angle);
                particle.startSize3D = new Vector3(puff.size.x * (1f + 0.1f * breath), puff.size.y * (1f - 0.12f * breath), 1f);
                particle.remainingLifetime = 999f;
                color.a = density * edge * bank * puff.alpha * (1f + 0.2f * breath) * Mathf.Lerp(0.1f, 1f, Mathf.SmoothStep(0f, 1f, (far - 0.3f) / 0.8f));
                particle.startColor = color;
            }
            fog.SetParticles(cloud, cloud.Length);
        }
    }
}
