using System;

namespace Likhtarnyk
{
    public enum WeaponId { Fireflies, Saber, Lightning, Bonfire, Horseshoes, Water, Bell, Axe }
    public enum PassiveId { Flint, Boots, Hourglass, Amulet, Embroidery, Necklace, Viburnum, Candle }
    public enum EnemyKind
    {
        Shadow, Bat, Upyr, Swamp, Wolf, WolfKing, Mara, Viy,
        Leech, Drowned, Frostling, SnowWisp, Imp, Ashling, Witch, Vodianyk, Khuha, Zmii, Moth
    }
    public enum HeroId { Lamplighter, Cossack, Molfar }
    /// <summary>Частування в шинку: діє одну ніч.</summary>
    public enum MealId { None, Borshch, Uzvar, Honey, Varenyky }
    public enum MetaId { Health, Power, Speed, Magnet, Greed, Reroll, Revive, Wormwood }

    public struct WeaponLevel
    {
        public float damage, cooldown, area, speed, duration, knockback;
        public int count, pierce;
    }

    public sealed class WeaponDef
    {
        public WeaponId id;
        string nameKey;
        public string name { get => L.T(nameKey); set => nameKey = value; }
        string descriptionKey;
        public string description { get => L.T(descriptionKey); set => descriptionKey = value; }
        string evolvedNameKey;
        public string evolvedName { get => L.T(evolvedNameKey); set => evolvedNameKey = value; }
        string evolvedDescriptionKey;
        public string evolvedDescription { get => L.T(evolvedDescriptionKey); set => evolvedDescriptionKey = value; }
        public PassiveId evolvesWith;
        /// <summary>Індекси 0–4 — звичайні рівні, 5 — пробуджена форма. Вищі рівні рахує WeaponAt.</summary>
        public WeaponLevel[] levels;
    }

    public sealed class PassiveDef
    {
        public PassiveId id;
        string nameKey;
        public string name { get => L.T(nameKey); set => nameKey = value; }
        string descriptionKey;
        public string description { get => L.T(descriptionKey); set => descriptionKey = value; }
    }

    public sealed class EnemyDef
    {
        public EnemyKind kind;
        string nameKey;
        public string name { get => L.T(nameKey); set => nameKey = value; }
        string aboutKey;
        /// <summary>Порада з книги шинкаря.</summary>
        public string about { get => L.T(aboutKey); set => aboutKey = value; }
        public float hp, speed, damage, radius;
        public int xp;
        public bool flying, boss;
        /// <summary>Коли бос приходить звичайної ночі; пізніше він міцніший.</summary>
        public float bossTime;
    }

    public sealed class HeroDef
    {
        public HeroId id;
        string nameKey;
        public string name { get => L.T(nameKey); set => nameKey = value; }
        string descriptionKey;
        public string description { get => L.T(descriptionKey); set => descriptionKey = value; }
        public WeaponId weapon;
        public int price;
        public float hp = 1f, speed = 1f, damage = 1f, area = 1f;
        public int armor;
    }

    public sealed class MetaDef
    {
        public MetaId id;
        string nameKey;
        public string name { get => L.T(nameKey); set => nameKey = value; }
        string descriptionKey;
        public string description { get => L.T(descriptionKey); set => descriptionKey = value; }
        public int maxLevel, price;
        public int PriceFor(int level) => price * (level + 1);
    }

    public sealed class MealDef
    {
        public MealId id;
        string nameKey;
        public string name { get => L.T(nameKey); set => nameKey = value; }
        string descriptionKey;
        public string description { get => L.T(descriptionKey); set => descriptionKey = value; }
        public int price;
    }

    /// <summary>Усі числа балансу в одному місці.</summary>
    public static class Defs
    {
        public const int MaxWeaponLevel = 5;
        public const int MaxPassiveLevel = 5;
        public const int WeaponSlots = 4;
        public const int PassiveSlots = 4;
        public const float NightLength = 480f;
        public const int MaxDarkness = 5;

        // Кожна ступінь темряви: міцніша нечисть і щедріша нагорода.
        public static float DarknessHealth(int darkness) => 1f + 0.3f * darkness;
        public static float DarknessDamage(int darkness) => 1f + 0.12f * darkness;
        public static float DarknessGold(int darkness) => 1f + 0.2f * darkness;

        public static readonly WeaponDef[] Weapons =
        {
            new WeaponDef
            {
                id = WeaponId.Fireflies, name = "Світлячки", evolvedName = "Жар-птиця", evolvesWith = PassiveId.Flint,
                description = "Вогники самі летять до найближчого ворога",
                evolvedDescription = "Вогняні птахи вибухають від дотику",
                levels = new[]
                {
                    L(12, 0.95f, 1, 0.35f, 1, 12), L(14, 0.95f, 2, 0.35f, 1, 12), L(17, 0.85f, 2, 0.35f, 2, 13),
                    L(20, 0.85f, 3, 0.35f, 2, 13), L(24, 0.75f, 4, 0.35f, 2, 14), L(40, 0.75f, 4, 1.5f, 1, 14)
                }
            },
            new WeaponDef
            {
                id = WeaponId.Saber, name = "Шабля", evolvedName = "Вихор", evolvesWith = PassiveId.Boots,
                description = "Широкий замах у бік найближчого ворога",
                evolvedDescription = "Рубає все довкола суцільним колом",
                levels = new[]
                {
                    L(30, 1.3f, 1, 2.9f, 0, 0, 0, 5), L(38, 1.3f, 1, 3.1f, 0, 0, 0, 5), L(46, 1.2f, 2, 3.2f, 0, 0, 0, 6),
                    L(58, 1.1f, 2, 3.4f, 0, 0, 0, 6), L(74, 1f, 2, 3.7f, 0, 0, 0, 7), L(95, 0.75f, 1, 4.5f, 0, 0, 0, 7)
                }
            },
            new WeaponDef
            {
                id = WeaponId.Lightning, name = "Перунова стріла", evolvedName = "Гнів Перуна", evolvesWith = PassiveId.Hourglass,
                description = "Блискавка б'є у випадкових ворогів",
                evolvedDescription = "Справжня гроза просто над лісом",
                levels = new[]
                {
                    L(24, 2.1f, 1, 1.3f), L(28, 2.1f, 2, 1.3f), L(33, 1.9f, 2, 1.5f),
                    L(39, 1.9f, 3, 1.5f), L(47, 1.7f, 4, 1.5f), L(54, 1.5f, 5, 1.8f)
                }
            },
            new WeaponDef
            {
                id = WeaponId.Bonfire, name = "Купальське коло", evolvedName = "Ватра Купала", evolvesWith = PassiveId.Amulet,
                description = "Жар довкола тебе палить усіх поруч",
                evolvedDescription = "Кожен спалений ворог повертає краплю життя",
                levels = new[]
                {
                    L(8, 0.5f, 1, 2.4f), L(11, 0.5f, 1, 2.7f), L(15, 0.5f, 1, 3f),
                    L(19, 0.5f, 1, 3.4f), L(25, 0.5f, 1, 3.8f), L(38, 0.45f, 1, 4.7f)
                }
            },
            new WeaponDef
            {
                id = WeaponId.Horseshoes, name = "Підкови", evolvedName = "Залізний табун", evolvesWith = PassiveId.Embroidery,
                description = "Кружляють довкола й відкидають нечисть",
                evolvedDescription = "Вісім підков мчать щільним колом",
                levels = new[]
                {
                    L(17, 0.5f, 2, 2.4f, 0, 2.7f, 0, 4), L(20, 0.5f, 3, 2.4f, 0, 2.7f, 0, 4), L(25, 0.5f, 3, 2.7f, 0, 3f, 0, 4),
                    L(31, 0.5f, 4, 2.7f, 0, 3f, 0, 5), L(39, 0.5f, 5, 3f, 0, 3.2f, 0, 5), L(56, 0.4f, 8, 3.6f, 0, 3.6f, 0, 6)
                }
            },
            new WeaponDef
            {
                id = WeaponId.Water, name = "Свячена вода", evolvedName = "Йорданська злива", evolvesWith = PassiveId.Necklace,
                description = "Калюжі, що печуть ворогів",
                evolvedDescription = "Величезні калюжі ще й сповільнюють",
                levels = new[]
                {
                    L(8, 3.4f, 1, 1.7f, 0, 0, 3), L(10, 3.4f, 1, 1.9f, 0, 0, 3), L(12, 3.2f, 2, 1.9f, 0, 0, 3),
                    L(15, 3.2f, 2, 2.1f, 0, 0, 3.5f), L(18, 3f, 3, 2.1f, 0, 0, 3.5f), L(18, 2.9f, 4, 2.4f, 0, 0, 4.2f)
                }
            },
            new WeaponDef
            {
                id = WeaponId.Bell, name = "Дзвін", evolvedName = "Великодній дзвін", evolvesWith = PassiveId.Viburnum,
                description = "Хвиля звуку відштовхує всіх довкола",
                evolvedDescription = "Гул приголомшує нечисть на секунду",
                levels = new[]
                {
                    L(20, 4f, 1, 4.2f, 0, 0, 0, 10), L(27, 4f, 1, 4.7f, 0, 0, 0, 11), L(36, 3.5f, 1, 5f, 0, 0, 0, 11),
                    L(47, 3.5f, 1, 5.5f, 0, 0, 0, 12), L(60, 3f, 1, 6f, 0, 0, 0, 13), L(76, 2.6f, 1, 7.2f, 0, 0, 1f, 14)
                }
            },
            new WeaponDef
            {
                id = WeaponId.Axe, name = "Бартка", evolvedName = "Золота бартка", evolvesWith = PassiveId.Candle,
                description = "Летить крізь ворогів і повертається",
                evolvedDescription = "Чотири величезні бартки на всі боки",
                levels = new[]
                {
                    L(32, 1.9f, 1, 0.7f, 0, 13), L(42, 1.8f, 1, 0.75f, 0, 13), L(48, 1.8f, 2, 0.8f, 0, 14),
                    L(60, 1.6f, 2, 0.85f, 0, 14), L(74, 1.5f, 3, 0.9f, 0, 15), L(112, 1.3f, 4, 1.25f, 0, 15)
                }
            }
        };

        public static readonly PassiveDef[] Passives =
        {
            new PassiveDef { id = PassiveId.Flint, name = "Кресало", description = "+10% шкоди" },
            new PassiveDef { id = PassiveId.Boots, name = "Чоботи-скороходи", description = "+7% швидкості" },
            new PassiveDef { id = PassiveId.Hourglass, name = "Пісковий годинник", description = "Зброя б'є на 7% частіше" },
            new PassiveDef { id = PassiveId.Amulet, name = "Оберіг", description = "+15% здоров'я" },
            new PassiveDef { id = PassiveId.Embroidery, name = "Вишиванка", description = "–1 до отриманої шкоди" },
            new PassiveDef { id = PassiveId.Necklace, name = "Мамине намисто", description = "+30% радіуса збирання" },
            new PassiveDef { id = PassiveId.Viburnum, name = "Калина", description = "+0,4 здоров'я за секунду" },
            new PassiveDef { id = PassiveId.Candle, name = "Воскова свічка", description = "+9% площі ударів" }
        };

        public static readonly EnemyDef[] Enemies =
        {
            new EnemyDef { kind = EnemyKind.Shadow, name = "Тінь", about = "Тінь тих, хто заблукав і не повернувся. Бере числом.",
                hp = 11, speed = 2.3f, damage = 8, radius = 0.45f, xp = 1 },
            new EnemyDef { kind = EnemyKind.Bat, name = "Нічниця", about = "Літає хвилями, влучити важко. Не ганяйся — чекай.",
                hp = 7, speed = 3.7f, damage = 6, radius = 0.38f, xp = 1, flying = true },
            new EnemyDef { kind = EnemyKind.Upyr, name = "Упир", about = "Повільний, та б'є боляче. Не давай загнати себе в кут.",
                hp = 46, speed = 1.7f, damage = 15, radius = 0.6f, xp = 4 },
            new EnemyDef { kind = EnemyKind.Swamp, name = "Болотяник", about = "Тримається осторонь і плюється отрутою.",
                hp = 26, speed = 1.9f, damage = 10, radius = 0.55f, xp = 3 },
            new EnemyDef { kind = EnemyKind.Wolf, name = "Вовкулака", about = "Завмирає на мить — і стрибає. Відходь убік, а не назад.",
                hp = 58, speed = 2.8f, damage = 16, radius = 0.6f, xp = 5 },
            new EnemyDef { kind = EnemyKind.WolfKing, name = "Ватажок вовкулак", about = "Жених із заклятого весілля. Стрибає тричі поспіль, тоді виє й кличе зграю.",
                hp = 1050, speed = 3f, damage = 18, radius = 1.15f, xp = 60, boss = true, bossTime = 150 },
            new EnemyDef { kind = EnemyKind.Mara, name = "Мара", about = "Показує те, за чим тужиш. Зникає й з'являється за спиною, а її вогні проклинають.",
                hp = 4600, speed = 2.4f, damage = 20, radius = 0.95f, xp = 120, flying = true, boss = true, bossTime = 300 },
            new EnemyDef { kind = EnemyKind.Viy, name = "Вій", about = "На що гляне, те западається під землю. Коли підіймаються повіки, не стій перед його очима.",
                hp = 20000, speed = 1.5f, damage = 30, radius = 1.8f, xp = 240, boss = true, bossTime = 480 },
            new EnemyDef { kind = EnemyKind.Leech, name = "П'явка", about = "Слабка, та отрута від кожного укусу додається.",
                hp = 9, speed = 3.1f, damage = 4, radius = 0.36f, xp = 1 },
            new EnemyDef { kind = EnemyKind.Drowned, name = "Потопельник", about = "Хапає мокрими руками й тягне в твань.",
                hp = 54, speed = 1.55f, damage = 13, radius = 0.6f, xp = 4 },
            new EnemyDef { kind = EnemyKind.Frostling, name = "Крижаник", about = "Кидає крижані скалки здалеку. Підбігай по черзі.",
                hp = 32, speed = 1.9f, damage = 9, radius = 0.52f, xp = 3 },
            new EnemyDef { kind = EnemyKind.SnowWisp, name = "Завірюха", about = "Кожен дотик — два кроки до того, щоб замерзнути.",
                hp = 8, speed = 3.7f, damage = 5, radius = 0.38f, xp = 1, flying = true },
            new EnemyDef { kind = EnemyKind.Imp, name = "Чорт", about = "Стрибає на вила й підпалює. Ривок збиває полум'я.",
                hp = 42, speed = 2.9f, damage = 12, radius = 0.5f, xp = 4 },
            new EnemyDef { kind = EnemyKind.Ashling, name = "Попелюх", about = "Вибухає, коли гине. Нечисті поруч теж дістанеться.",
                hp = 24, speed = 2.3f, damage = 8, radius = 0.48f, xp = 2 },
            new EnemyDef { kind = EnemyKind.Witch, name = "Відьма", about = "Літає в ступі й малює під тобою коло прокляття.",
                hp = 44, speed = 2.6f, damage = 8, radius = 0.5f, xp = 6, flying = true },
            new EnemyDef { kind = EnemyKind.Vodianyk, name = "Водяник", about = "Господар болота, любить грітися коло чужого вогню. Стрибає туди, де ти щойно стояв.",
                hp = 1300, speed = 2.1f, damage = 18, radius = 1.35f, xp = 80, boss = true, bossTime = 150 },
            new EnemyDef { kind = EnemyKind.Khuha, name = "Хуга", about = "Мати завірюх, боїться відлиги. Крутить спіралі скалок і морозить землю.",
                hp = 1200, speed = 2.6f, damage = 16, radius = 1f, xp = 80, flying = true, boss = true, bossTime = 150 },
            new EnemyDef { kind = EnemyKind.Zmii, name = "Шаркань", about = "Був ящіркою, та дев'ять літ не чув людського голосу. Три голови дихають разом: ставай між струменями.",
                hp = 1450, speed = 2.3f, damage = 20, radius = 1.6f, xp = 80, boss = true, bossTime = 150 },
            new EnemyDef { kind = EnemyKind.Moth, name = "Нетля", about = "Летить на світло й гасить ліхтарі. Збивай її першою.",
                hp = 10, speed = 3.6f, damage = 4, radius = 0.4f, xp = 2, flying = true }
        };

        public static readonly HeroDef[] Heroes =
        {
            new HeroDef
            {
                id = HeroId.Lamplighter, name = "Ліхтарник", weapon = WeaponId.Fireflies,
                description = "Знає кожну стежку в лісі. Рівновага в усьому."
            },
            new HeroDef
            {
                id = HeroId.Cossack, name = "Козак", weapon = WeaponId.Saber, price = 250, hp = 1.25f, speed = 0.95f, armor = 1,
                description = "+25% здоров'я, +1 броні, але повільніший на 5%."
            },
            new HeroDef
            {
                id = HeroId.Molfar, name = "Мольфар", weapon = WeaponId.Lightning, price = 500, hp = 0.85f, damage = 1.1f, area = 1.15f,
                description = "+15% площі, +10% шкоди, але –15% здоров'я."
            }
        };

        public static readonly MetaDef[] Meta =
        {
            new MetaDef { id = MetaId.Health, name = "Міцне коріння", description = "+8% здоров'я", maxLevel = 5, price = 40 },
            new MetaDef { id = MetaId.Power, name = "Гаряче серце", description = "+6% шкоди", maxLevel = 5, price = 50 },
            new MetaDef { id = MetaId.Speed, name = "Легкий крок", description = "+4% швидкості", maxLevel = 3, price = 60 },
            new MetaDef { id = MetaId.Magnet, name = "Чуйні руки", description = "+20% радіуса збирання", maxLevel = 3, price = 40 },
            new MetaDef { id = MetaId.Greed, name = "Щедра доля", description = "+12% монет", maxLevel = 5, price = 45 },
            new MetaDef { id = MetaId.Reroll, name = "Ворожіння", description = "+1 заміна карток за ніч", maxLevel = 3, price = 70 },
            new MetaDef { id = MetaId.Revive, name = "Жива вода", description = "Одне воскресіння за ніч", maxLevel = 1, price = 400 },
            new MetaDef { id = MetaId.Wormwood, name = "Полин", description = "Чари тримаються на 15% менше", maxLevel = 4, price = 45 }
        };

        /// <summary>Без MealId.None, тому індекс на одиницю менший.</summary>
        public static readonly MealDef[] Meals =
        {
            new MealDef { id = MealId.Borshch, name = "Борщ", description = "+25% здоров'я на одну ніч", price = 30 },
            new MealDef { id = MealId.Uzvar, name = "Узвар", description = "+0,6 здоров'я за секунду на одну ніч", price = 30 },
            new MealDef { id = MealId.Honey, name = "Медовуха", description = "+15% шкоди, та чари тримаються на 25% довше", price = 40 },
            new MealDef { id = MealId.Varenyky, name = "Вареники", description = "Зайва картка на самому початку ночі", price = 50 }
        };

        public static MealDef Of(MealId id) => Meals[(int)id - 1];
        public static WeaponDef Of(WeaponId id) => Weapons[(int)id];
        public static PassiveDef Of(PassiveId id) => Passives[(int)id];
        public static EnemyDef Of(EnemyKind kind) => Enemies[(int)kind];
        public static HeroDef Of(HeroId id) => Heroes[(int)id];
        public static MetaDef Of(MetaId id) => Meta[(int)id];

        /// <summary>Скільки досвіду треба, щоб піднятися з цього рівня.</summary>
        public static int XpToNext(int level)
        {
            // Після 35 рівня (це буває лише в безкінечному режимі) зростання лінійне.
            const int bend = 35;
            int curved = Math.Min(level, bend);
            return (int)Math.Round(4 + curved * 4.2 + curved * curved * 0.55) + Math.Max(0, level - bend) * 26;
        }

        // Наскільки сильнішою стає зброя з кожним рівнем понад п'ятий (безкінечний режим).
        static readonly int[] CountCap = { 24, 2, 20, 1, 22, 14, 1, 16 };

        /// <summary>Параметри зброї будь-якого рівня.</summary>
        public static WeaponLevel WeaponAt(WeaponId id, int level, bool evolved)
        {
            var levels = Of(id).levels;
            var result = levels[evolved ? MaxWeaponLevel : Math.Max(1, Math.Min(level, MaxWeaponLevel)) - 1];
            int extra = level - MaxWeaponLevel;
            if (extra <= 0) return result;
            bool many = CountCap[(int)id] > 2;
            result.damage *= 1f + (many ? 0.16f : 0.26f) * extra;
            result.area *= 1f + 0.02f * extra;
            if (many) result.count = Math.Max(result.count, Math.Min(CountCap[(int)id], result.count + (extra + 1) / 2));
            return result;
        }

        /// <summary>Множник здоров'я ворогів залежно від хвилини ночі.</summary>
        public static float EnemyHealthScale(float time)
        {
            float minutes = time / 60f;
            float known = Math.Min(minutes, 8f);
            // Після восьмої хвилини (безкінечний режим) міць росте щохвилини у стільки ж разів.
            return (1f + 0.16f * known + 0.019f * known * known * known) * (float)Math.Pow(1.26, minutes - known);
        }

        /// <summary>Множник шкоди ворогів залежно від хвилини ночі.</summary>
        public static float EnemyDamageScale(float time)
        {
            float minutes = time / 60f, known = Math.Min(minutes, 8f);
            return (1f + 0.08f * known) * (float)Math.Pow(1.09, minutes - known);
        }

        static WeaponLevel L(float damage, float cooldown, int count, float area, int pierce = 0, float speed = 0,
            float duration = 0, float knockback = 1.5f) => new WeaponLevel
        {
            damage = damage, cooldown = cooldown, count = count, area = area,
            pierce = pierce, speed = speed, duration = duration, knockback = knockback
        };
    }
}
