using System;

namespace Likhtarnyk
{
    public enum BiomeId { Forest, Swamp, Frost, Ashes }

    /// <summary>Небезпечні місця на землі.</summary>
    public enum HazardKind { None, Mire, Ice, Lava }

    public struct SpawnRule
    {
        public EnemyKind kind;
        /// <summary>Секунда ночі, з якої ворог з'являється.</summary>
        public float from;
        /// <summary>Вага на початку й наприкінці ночі.</summary>
        public float early, late;

        public SpawnRule(EnemyKind kind, float from, float early, float late)
        {
            this.kind = kind;
            this.from = from;
            this.early = early;
            this.late = late;
        }
    }

    public sealed class BiomeDef
    {
        public BiomeId id;
        string nameKey, hintKey, descriptionKey;
        public string name { get => L.T(nameKey); set => nameKey = value; }
        /// <summary>Коротка порада під час входу.</summary>
        public string hint { get => L.T(hintKey); set => hintKey = value; }
        public string description { get => L.T(descriptionKey); set => descriptionKey = value; }
        public HazardKind hazard;
        public int hazardCount;
        public SpawnRule[] spawns;
        /// <summary>Хто прилітає зграєю, хто оточує, хто буває велетнем.</summary>
        public EnemyKind swarm, ring, brute;
        /// <summary>Боси на 2:30 та 5:00.</summary>
        public EnemyKind firstBoss, secondBoss;
    }

    public static class Biomes
    {
        public static readonly BiomeDef[] All =
        {
            new BiomeDef
            {
                id = BiomeId.Forest, name = "Темний ліс", hint = "Звідси все починається",
                description = "Тіні, упирі та вовкулаки. Земля тверда, стежки знайомі.",
                swarm = EnemyKind.Bat, ring = EnemyKind.Shadow, brute = EnemyKind.Upyr,
                firstBoss = EnemyKind.WolfKing, secondBoss = EnemyKind.Mara,
                spawns = new[]
                {
                    new SpawnRule(EnemyKind.Shadow, 0, 1f, 0.35f), new SpawnRule(EnemyKind.Bat, 45, 0.35f, 0.35f), new SpawnRule(EnemyKind.Upyr, 95, 0.05f, 0.6f),
                    new SpawnRule(EnemyKind.Swamp, 160, 0.16f, 0.16f), new SpawnRule(EnemyKind.Wolf, 210, 0f, 0.36f)
                }
            },
            new BiomeDef
            {
                id = BiomeId.Swamp, name = "Чорне болото", hint = "Трясовина сповільнює, п'явки труять",
                description = "П'явки труять, потопельники тягнуть у твань. Обходь трясовину.",
                hazard = HazardKind.Mire, hazardCount = 15,
                swarm = EnemyKind.Leech, ring = EnemyKind.Drowned, brute = EnemyKind.Drowned,
                firstBoss = EnemyKind.Vodianyk, secondBoss = EnemyKind.Vodianyk,
                spawns = new[]
                {
                    new SpawnRule(EnemyKind.Leech, 0, 0.75f, 0.5f), new SpawnRule(EnemyKind.Shadow, 0, 0.5f, 0.15f),
                    new SpawnRule(EnemyKind.Swamp, 0, 0.12f, 0.35f), new SpawnRule(EnemyKind.Drowned, 0, 0.1f, 0.65f)
                }
            },
            new BiomeDef
            {
                id = BiomeId.Frost, name = "Крижані Карпати", hint = "П'ять доторків холоду — і ти замерз",
                description = "Крижаники б'ють здалеку, завірюхи морозять. На льоду ковзко.",
                hazard = HazardKind.Ice, hazardCount = 13,
                swarm = EnemyKind.SnowWisp, ring = EnemyKind.Wolf, brute = EnemyKind.Frostling,
                firstBoss = EnemyKind.Khuha, secondBoss = EnemyKind.Khuha,
                spawns = new[]
                {
                    new SpawnRule(EnemyKind.SnowWisp, 0, 0.7f, 0.5f), new SpawnRule(EnemyKind.Shadow, 0, 0.5f, 0.15f), new SpawnRule(EnemyKind.Frostling, 0, 0.12f, 0.3f),
                    new SpawnRule(EnemyKind.Wolf, 60, 0.08f, 0.4f), new SpawnRule(EnemyKind.Upyr, 95, 0.05f, 0.3f)
                }
            },
            new BiomeDef
            {
                id = BiomeId.Ashes, name = "Пекельне згарище", hint = "Ривок збиває полум'я",
                description = "Чорти підпалюють, відьми проклинають, попелюхи вибухають. Лава пече всіх.",
                hazard = HazardKind.Lava, hazardCount = 14,
                swarm = EnemyKind.Imp, ring = EnemyKind.Ashling, brute = EnemyKind.Imp,
                firstBoss = EnemyKind.Zmii, secondBoss = EnemyKind.Zmii,
                spawns = new[]
                {
                    new SpawnRule(EnemyKind.Ashling, 0, 0.7f, 0.55f), new SpawnRule(EnemyKind.Shadow, 0, 0.5f, 0.15f), new SpawnRule(EnemyKind.Imp, 0, 0.09f, 0.4f),
                    new SpawnRule(EnemyKind.Witch, 60, 0.06f, 0.2f), new SpawnRule(EnemyKind.Upyr, 95, 0.05f, 0.25f)
                }
            }
        };

        public static BiomeDef Of(BiomeId id) => All[(int)id];
    }
}
