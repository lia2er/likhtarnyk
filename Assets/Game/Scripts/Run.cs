using System.Collections.Generic;
using UnityEngine;

namespace Likhtarnyk
{
    public enum Outcome { None, Dead, Won }

    /// <summary>Команди героєві на один крок. Їх дає гравець або бот.</summary>
    public struct HeroCommand
    {
        public Vector2 move;
        public bool dash;
    }

    /// <summary>Одна ніч: уся симуляція без інтерфейсу. Крок викликає Game.</summary>
    public sealed class Run
    {
        public readonly Art art;
        public readonly AudioHub audio;
        public readonly CameraRig camera;
        public readonly HeroDef heroDef;
        public readonly RunRules rules;
        public readonly System.Random random;
        public readonly Transform root;
        public World world { get; private set; }
        public readonly Fx fx;
        public readonly Weather weather;
        public readonly Loadout loadout;
        public readonly Hero hero;
        public readonly Enemies enemies;
        public readonly Projectiles projectiles;
        public readonly Weapons weapons;
        public readonly Pickups pickups;
        public Beacons beacons { get; private set; }
        public Gate gate { get; private set; }
        public readonly Director director;
        public readonly Strays strays;
        /// <summary>Жарини, здобуті цієї ночі: по одній за кожен світ із повним сяйвом.</summary>
        public readonly List<BiomeId> Embers = new List<BiomeId>();
        /// <summary>
        /// Чи зійде сонце, якщо цю ніч виграти: кожна жарина або вже вдома, або здобута щойно.
        /// Єдине джерело правди про «світанок чи треті півні».
        /// </summary>
        public bool SunComes
        {
            get
            {
                if (rules.embersHome == null) return false;
                foreach (var biome in Biomes.All)
                    if (!rules.embersHome[(int)biome.id] && !Embers.Contains(biome.id)) return false;
                return true;
            }
        }
        /// <summary>Скільки людей виведено до світла.</summary>
        public int Rescued { get; set; }
        public readonly float[] damageBy = new float[Defs.Weapons.Length];
        public readonly int[] slain = new int[Defs.Enemies.Length];
        /// <summary>Світи в порядку відвідин; перший — той, з якого почали.</summary>
        public readonly List<BiomeId> visited = new List<BiomeId>();

        readonly int[] meta;
        readonly int seed;
        /// <summary>Мить після брами, коли картки не затуляють нового світу.</summary>
        float arriving;

        public HeroStats Stats { get; private set; }
        public float Time { get; private set; }
        public int Level { get; private set; } = 1;
        public int Xp { get; private set; }
        public int XpNeeded => Defs.XpToNext(Level);
        public int Kills { get; set; }
        public int Coins { get; private set; }
        public int RerollsLeft { get; set; }
        public int PendingLevels { get; private set; }
        public int PendingChests { get; private set; }
        public int PendingGifts { get; private set; }
        public bool HasChoice => arriving <= 0f && (PendingGifts > 0 || PendingChests > 0 || PendingLevels > 0);
        /// <summary>Час із поправкою на швидкість ночі: за ним росте складність.</summary>
        public float NightTime => Time * rules.pace;
        /// <summary>Виклик провалено, бо минув час.</summary>
        public bool TimedOut { get; private set; }
        public int BossesKilled { get; set; }
        /// <summary>Скільки ліхтарів засвічено в усіх світах разом.</summary>
        public int TotalLit { get; set; }
        /// <summary>Скільки разів герой пройшов крізь браму.</summary>
        public int Crossings => visited.Count - 1;
        public BiomeDef Biome => Biomes.Of(world.Biome);
        public int WorldsSeen => new HashSet<BiomeId>(visited).Count;
        public Outcome Outcome { get; private set; }
        public float DawnTime { get; private set; }

        /// <summary>Події для інтерфейсу: заголовок і пояснення.</summary>
        public System.Action<string, string> Announce = delegate { };
        /// <summary>Поштовх геймпада: сила 0..1.</summary>
        public System.Action<float> Rumble = delegate { };
        /// <summary>Перехід між світами: спалах цього кольору.</summary>
        public System.Action<Color> Flash = delegate { };

        public Run(Art art, AudioHub audio, CameraRig camera, HeroId heroId, int[] meta, RunRules rules, int seed, Transform parent)
        {
            this.art = art;
            this.audio = audio;
            this.camera = camera;
            this.meta = meta;
            this.rules = rules;
            loadout = new Loadout(rules);
            heroDef = Defs.Of(heroId);
            random = new System.Random(seed);
            root = new GameObject("Run").transform;
            root.SetParent(parent, false);

            this.seed = seed;
            world = new World(art, root, seed, rules.startBiome, rules.gates);
            visited.Add(world.Biome);
            fx = new Fx(art, root);
            weather = new Weather(art, fx, root, seed, rules.mode == GameMode.Challenge);
            weather.Enter(Biome);
            if (!rules.unarmed) loadout.AddWeapon(heroDef.weapon);
            Stats = HeroStats.Compute(heroDef, meta, loadout, rules);
            PendingGifts = rules.gifts;
            RerollsLeft = Stats.rerolls;
            hero = new Hero(this);
            enemies = new Enemies(this);
            projectiles = new Projectiles(this);
            weapons = new Weapons(this);
            pickups = new Pickups(this);
            beacons = new Beacons(this);
            director = new Director(this);
            strays = new Strays(this);
            if (rules.gates) gate = new Gate(this, world.GateSpot, NextWorld());
        }

        /// <summary>Спершу світи, де ще не були цієї ночі, далі — будь-який інший.</summary>
        BiomeId NextWorld()
        {
            var options = new List<BiomeId>();
            foreach (var biome in Biomes.All)
                if (!visited.Contains(biome.id)) options.Add(biome.id);
            if (options.Count == 0)
                foreach (var biome in Biomes.All)
                    if (biome.id != world.Biome) options.Add(biome.id);
            return options[random.Next(options.Count)];
        }

        /// <summary>Крізь браму: зброя й здоров'я лишаються, усе довкола — інше.</summary>
        public void EnterWorld(BiomeId biome)
        {
            Flash(Gate.Colors[(int)biome]);
            enemies.VanishAll();
            projectiles.ClearAll();
            weapons.ClearGround();
            pickups.TakeEverything();
            gate.Destroy();
            beacons.Destroy();
            world.Destroy();

            arriving = 1.8f;
            visited.Add(biome);
            world = new World(art, root, seed + visited.Count * 7919, biome, true);
            beacons = new Beacons(this);
            gate = new Gate(this, world.GateSpot, NextWorld());
            weather.Enter(Biome);
            hero.Arrive(new Vector3(0f, 0f, -2.2f));
            strays.OnCrossing();
            hero.Heal(Stats.maxHp * 0.2f);
            camera.Snap(hero.Position);
            // Скриня чекає біля вогнища: спершу хай видно новий світ, а картки потім.
            pickups.Drop(PickupKind.Chest, new Vector3(2.6f, 0f, -0.6f), 0);
            audio.Play(Sound.Portal, 1f, 0.75f);
            Rumble(0.7f);
            Announce(Biome.name, Biome.hint);
        }

        public void Destroy()
        {
            world.Destroy();
            fx.Destroy();
            Object.Destroy(root.gameObject);
        }

        /// <summary>Лише краса для меню: герой стоїть біля вогнища.</summary>
        public void TickIdle(float dt)
        {
            hero.TickIdle(dt);
            beacons.Tick(dt);
            fx.Tick(dt);
            fx.FollowAmbient(hero.Position);
        }

        public void Tick(HeroCommand command, float dt)
        {
            arriving -= dt;
            if (Outcome == Outcome.Won)
            {
                DawnTime += dt;
                command = default;
            }
            else if (Outcome == Outcome.None && !director.FinalBattle) Time += dt;

            if (Outcome != Outcome.Dead) hero.Tick(command, dt);
            if (Outcome == Outcome.None)
            {
                director.Tick(dt);
                weapons.Tick(dt);
            }
            enemies.Tick(dt);
            projectiles.Tick(dt);
            pickups.Tick(dt);
            beacons.Tick(dt);
            strays.Tick(dt);
            gate?.Tick(dt);
            fx.Tick(dt);
            fx.FollowAmbient(hero.Position);
            weather.Tick(hero.Position, Outcome == Outcome.Won, dt);
        }

        /// <summary>Сяйво світу повне: хвиля світла, скриня й жарина світанку.</summary>
        public void TakeEmber()
        {
            // Жарина у світу одна: якщо її вже знайдено, вона лише озивається.
            bool known = Embers.Contains(world.Biome) || (rules.embersHome != null && rules.embersHome[(int)world.Biome]);
            Embers.Add(world.Biome);
            var gold = new Color(2.4f, 1.6f, 0.5f, 1f);
            Flash(gold);
            fx.Ring(hero.Position, 1f, 26f, 1.3f, gold);
            fx.Burst(hero.Position + Vector3.up, gold, 80, 1.6f);
            audio.Play(Sound.Evolve);
            Rumble(0.8f);
            camera.Shake(0.5f);
            hero.debuffs.Clear();
            hero.Heal(Stats.maxHp * 0.3f);
            hero.Protect(1.5f);
            enemies.HurtAround(hero.Position, 26f, 150f + NightTime, 12f);
            pickups.Drop(PickupKind.Chest, hero.Position + Vector3.back * 1.8f, 0);
            // Лише після Flash: він чистить чергу оголошень.
            if (known) Announce("Жарина озвалася!", "Та, що вдома в печі, гріє тебе й тут");
            else Announce("Жарина світанку!", EmberTale(world.Biome));
            Announce("Вій слабшає", "А ліхтарі в цих краях уже не згаснуть");
        }

        static string EmberTale(BiomeId biome)
        {
            switch (biome)
            {
                case BiomeId.Swamp: return "Спливла сама. Потопельники дивляться їй услід";
                case BiomeId.Frost: return "Крига тріснула, і в тріщині засвітилося";
                case BiomeId.Ashes: return "Серед вугілля одна не пекла, а гріла";
                default: return "Лежала під корінням, тепла, як хліб";
            }
        }

        public void GainXp(int amount)
        {
            if (Outcome != Outcome.None) return;
            Xp += Mathf.Max(1, Mathf.RoundToInt(amount * rules.xp));
            while (Xp >= XpNeeded)
            {
                Xp -= XpNeeded;
                Level++;
                PendingLevels++;
            }
        }

        public void GainCoins(int amount) => Coins += Mathf.Max(1, Mathf.RoundToInt(amount * Stats.gold * Defs.DarknessGold(rules.darkness) * (1f + 0.1f * Mathf.Min(Crossings, 5))));

        public void GainChest() => PendingChests++;

        public List<Offer> MakeOffers() => loadout.MakeOffers(random, 3);

        /// <summary>Застосовує картку й закриває один запит на вибір.</summary>
        public void Choose(Offer offer)
        {
            if (PendingGifts > 0) PendingGifts--;
            else if (PendingChests > 0) PendingChests--;
            else if (PendingLevels > 0) PendingLevels--;

            if (offer.type == OfferType.Gold) GainCoins(25);
            else if (offer.type == OfferType.Heal) hero.Heal(40f);
            else
            {
                float before = Stats.maxHp;
                loadout.Apply(offer);
                Stats = HeroStats.Compute(heroDef, meta, loadout, rules);
                if (Stats.maxHp > before) hero.Heal(Stats.maxHp - before);
                weapons.OnLoadoutChanged();
            }

            if (offer.type == OfferType.Evolve)
            {
                audio.Play(Sound.Evolve);
                fx.Ring(hero.Position, 0.5f, 9f, 0.9f, new Color(2.4f, 1.7f, 0.5f, 1f));
                fx.Burst(hero.Position + Vector3.up, new Color(2.2f, 1.5f, 0.4f), 60, 1.4f);
            }
            // Коротка безпека після вибору, щоб повернутися в ритм.
            hero.Protect(0.6f);
        }

        public void FailByTime()
        {
            TimedOut = true;
            Finish(Outcome.Dead);
        }

        public void Finish(Outcome outcome)
        {
            if (Outcome != Outcome.None) return;
            Outcome = outcome;
            weapons.Stop();
            if (outcome == Outcome.Won)
            {
                enemies.BurnAll();
                projectiles.ClearHostile();
                pickups.CollectAll();
                if (rules.goal == Goal.Dawn) GainCoins(150);
            }
        }

        public float Range(float min, float max) => min + (max - min) * (float)random.NextDouble();
        public bool Chance(float probability) => random.NextDouble() < probability;

        public Vector3 OnCircle(Vector3 center, float radius)
        {
            float angle = Range(0f, Mathf.PI * 2f);
            return center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
        }
    }
}
