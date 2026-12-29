using System;

namespace Likhtarnyk
{
    public enum GameMode { Night, Endless, Challenge }
    public enum Goal { Dawn, Endless, Survive, Bosses, Lanterns, Kills, Coins, Worlds }

    public enum NightEventKind { Elite, Flock, Encircle, Boss }

    public struct NightEvent
    {
        public float time;
        public NightEventKind kind;
        public EnemyKind enemy;
        public int count;

        public NightEvent(float time, NightEventKind kind, EnemyKind enemy, int count = 1)
        {
            this.time = time;
            this.kind = kind;
            this.enemy = enemy;
            this.count = count;
        }
    }

    /// <summary>Правила однієї ночі: ціль, обмеження та множники.</summary>
    public sealed class RunRules
    {
        public GameMode mode;
        public Goal goal;
        /// <summary>Секунди для Survive, кількість для решти.</summary>
        public float goalValue;
        /// <summary>За скільки секунд треба встигнути; 0 — без обмеження.</summary>
        public float timeLimit;
        public int darkness;
        public ChallengeDef challenge;

        public int weaponSlots = Defs.WeaponSlots, passiveSlots = Defs.PassiveSlots;
        public bool unlimitedLevels, noDash, noHealing, ignoreHut, unarmed;
        /// <summary>Стільки карток герой отримує ще до початку.</summary>
        public int gifts;
        public float heroHealth = 1f, lantern = 1f;
        public float enemyHealth = 1f, enemySpeed = 1f, enemyCount = 1f, xp = 1f, coinDrop = 1f;
        /// <summary>У скільки разів швидше минає ніч.</summary>
        public float pace = 1f;
        /// <summary>Лише ці вороги; null — звичайний розклад.</summary>
        public EnemyKind[] only;
        public BiomeId startBiome;
        /// <summary>Чим герой підживився в шинку.</summary>
        public MealId meal;
        /// <summary>Чи є в цій ночі мандрівні брами й скільки ліхтарів відчиняє першу з них.</summary>
        public bool gates;
        public int gateLanterns = 3;
        /// <summary>Які жарини вже вдома на початку ночі (порядок BiomeId); null у викликах.</summary>
        public bool[] embersHome;
        /// <summary>Власний розклад подій; null — звичайний.</summary>
        public NightEvent[] events;

        public bool IsEndless => mode == GameMode.Endless;
        /// <summary>Ліхтарі догорають, росте сяйво, гублять дорогу люди. Виклики мають власні правила.</summary>
        public bool HasStory => mode != GameMode.Challenge;

        public static RunRules Night(int darkness, BiomeId start = BiomeId.Forest) =>
            new RunRules { mode = GameMode.Night, goal = Goal.Dawn, darkness = darkness, startBiome = start, gates = true };

        public static RunRules Endless(int darkness, BiomeId start = BiomeId.Forest) => new RunRules
        {
            startBiome = start, gates = true, mode = GameMode.Endless, goal = Goal.Endless, darkness = darkness,
            weaponSlots = int.MaxValue, passiveSlots = int.MaxValue, unlimitedLevels = true, xp = 1.25f
        };
    }

    public sealed class ChallengeDef
    {
        public string id;
        string nameKey;
        public string name { get => L.T(nameKey); set => nameKey = value; }
        string descriptionKey;
        public string description { get => L.T(descriptionKey); set => descriptionKey = value; }
        string goalTextKey;
        public string goalText { get => L.T(goalTextKey); set => goalTextKey = value; }
        public int reward;
        public Func<RunRules> rules;

        public RunRules CreateRules()
        {
            var result = rules();
            result.mode = GameMode.Challenge;
            result.challenge = this;
            // Виклики однакові для всіх, тому куплене в шинку в них не допомагає.
            result.ignoreHut = true;
            return result;
        }
    }

    public static class Challenges
    {
        static NightEvent Boss(float time, EnemyKind kind) => new NightEvent(time, NightEventKind.Boss, kind);
        static readonly NightEvent[] Quiet = new NightEvent[0];

        public static readonly ChallengeDef[] All =
        {
            new ChallengeDef
            {
                id = "unarmed", name = "Голіруч", reward = 120, goalText = "Протриматися 2:30",
                description = "Жодної зброї. Лише ноги, ривок і світло ліхтарів.",
                rules = () => new RunRules { goal = Goal.Survive, goalValue = 150f, unarmed = true, weaponSlots = 0, enemyCount = 2.6f, enemySpeed = 1.15f }
            },
            new ChallengeDef
            {
                id = "lanterns", name = "Ліхтарна варта", reward = 120, goalText = "Засвітити всі 6 ліхтарів за 1:15",
                description = "Ліс великий, а часу обмаль.",
                rules = () => new RunRules { goal = Goal.Lanterns, goalValue = 6, timeLimit = 75f, enemyCount = 1.6f }
            },
            new ChallengeDef
            {
                id = "nodash", name = "Важкі чоботи", reward = 120, goalText = "Протриматися 5:00",
                description = "Ривка немає. Думай наперед.",
                rules = () => new RunRules { goal = Goal.Survive, goalValue = 300f, noDash = true }
            },
            new ChallengeDef
            {
                id = "single", name = "Одна зброя", reward = 150, goalText = "Протриматися 5:00",
                description = "Нової зброї не буде. Бережи ту, що маєш.",
                rules = () => new RunRules { goal = Goal.Survive, goalValue = 300f, weaponSlots = 1 }
            },
            new ChallengeDef
            {
                id = "glass", name = "Кришталеве серце", reward = 180, goalText = "Протриматися 3:30",
                description = "Чверть здоров'я, і ніщо не лікує.",
                rules = () => new RunRules { goal = Goal.Survive, goalValue = 210f, heroHealth = 0.25f, noHealing = true, enemyCount = 0.75f }
            },
            new ChallengeDef
            {
                id = "horde", name = "Дев'ятий вал", reward = 150, goalText = "Здолати 2000 за 4:00",
                description = "Нечисті вдвічі більше, досвіду теж.",
                rules = () => new RunRules { goal = Goal.Kills, goalValue = 2000, timeLimit = 240f, enemyCount = 2.2f, xp = 1.5f }
            },
            new ChallengeDef
            {
                id = "gold", name = "Золота лихоманка", reward = 150, goalText = "Зібрати 300 монет за 4:00",
                description = "Монети сиплються щедро, та їх треба встигнути підібрати.",
                rules = () => new RunRules { goal = Goal.Coins, goalValue = 300, timeLimit = 240f, coinDrop = 7f, enemyCount = 1.3f }
            },
            new ChallengeDef
            {
                id = "blind", name = "Сліпа ніч", reward = 180, goalText = "Протриматися 5:00",
                description = "Ліхтар ледь жевріє, місяць сховався.",
                rules = () => new RunRules { goal = Goal.Survive, goalValue = 300f, lantern = 0.22f }
            },
            new ChallengeDef
            {
                id = "wings", name = "Крила ночі", reward = 160, goalText = "Протриматися 4:00",
                description = "Самі нічниці: безліч, прудкі й невтомні.",
                rules = () => new RunRules
                {
                    goal = Goal.Survive, goalValue = 240f, only = new[] { EnemyKind.Bat }, enemyCount = 2.4f, enemySpeed = 1.15f, enemyHealth = 1.3f,
                    events = new[]
                    {
                        new NightEvent(45, NightEventKind.Flock, EnemyKind.Bat, 24), new NightEvent(100, NightEventKind.Encircle, EnemyKind.Bat, 34),
                        new NightEvent(150, NightEventKind.Flock, EnemyKind.Bat, 44), new NightEvent(200, NightEventKind.Encircle, EnemyKind.Bat, 60)
                    }
                }
            },
            new ChallengeDef
            {
                id = "wolves", name = "Вовча ніч", reward = 220, goalText = "Здолати двох ватажків",
                description = "Ліс належить вовкулакам. Слухай виття.",
                rules = () => new RunRules
                {
                    goal = Goal.Bosses, goalValue = 2, only = new[] { EnemyKind.Wolf }, enemyCount = 0.6f, enemyHealth = 0.6f, xp = 0.8f, gifts = 3,
                    events = new[] { Boss(75, EnemyKind.WolfKing), Boss(200, EnemyKind.WolfKing) }
                }
            },
            new ChallengeDef
            {
                id = "short", name = "Коротка ніч", reward = 300, goalText = "Дожити до третіх півнів",
                description = "Уся ніч разом із Вієм удвічі швидше.",
                rules = () => new RunRules { goal = Goal.Dawn, pace = 2f, xp = 2.1f, gifts = 2 }
            },
            new ChallengeDef
            {
                id = "bosses", name = "Три голови", reward = 350, goalText = "Здолати Ватажка, Мару та Вія",
                description = "Боси один за одним. На початку — 9 карток.",
                rules = () => new RunRules
                {
                    goal = Goal.Bosses, goalValue = 3, gifts = 9, enemyCount = 0.7f,
                    events = new[] { Boss(10, EnemyKind.WolfKing), Boss(50, EnemyKind.Mara), Boss(110, EnemyKind.Viy) }
                }
            },
            new ChallengeDef
            {
                id = "mire", name = "Грузьке болото", reward = 200, goalText = "Протриматися 5:00",
                description = "Чорне болото від першої хвилини. Дивись під ноги.",
                rules = () => new RunRules { goal = Goal.Survive, goalValue = 300f, startBiome = BiomeId.Swamp }
            },
            new ChallengeDef
            {
                id = "frost", name = "Лютий мороз", reward = 200, goalText = "Протриматися 5:00",
                description = "Крижані Карпати не пробачають зупинок.",
                rules = () => new RunRules { goal = Goal.Survive, goalValue = 300f, startBiome = BiomeId.Frost }
            },
            new ChallengeDef
            {
                id = "dragon", name = "Зміїне лігво", reward = 250, goalText = "Здолати Шарканя",
                description = "Він прокидається на другій хвилині. На початку — 4 картки.",
                rules = () => new RunRules
                {
                    goal = Goal.Bosses, goalValue = 1, startBiome = BiomeId.Ashes, gifts = 4, enemyHealth = 1.7f, enemyCount = 0.8f,
                    events = new[] { new NightEvent(45, NightEventKind.Flock, EnemyKind.Imp, 8), Boss(100, EnemyKind.Zmii) }
                }
            },
            new ChallengeDef
            {
                id = "worlds", name = "Чотири світи", reward = 250, goalText = "Побувати в усіх світах за 3:30",
                description = "Кожна наступна брама вимагає на ліхтар більше.",
                rules = () => new RunRules { goal = Goal.Worlds, goalValue = 4, timeLimit = 210f, gates = true, enemyCount = 1.6f }
            }
        };

        public static int IndexOf(ChallengeDef def) => Array.IndexOf(All, def);
    }
}
