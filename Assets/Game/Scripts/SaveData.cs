using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Likhtarnyk
{
    [Serializable]
    public sealed class SaveData
    {
        public int coins;
        public int[] meta = new int[Defs.Meta.Length];
        public bool[] heroes = { true, false, false };
        public int hero;
        public int nights, wins, bestKills;
        /// <summary>Обрана й найвища відкрита ступінь темряви.</summary>
        public int darkness, darknessOpen;
        public float bestTime;
        public float endlessTime;
        public int endlessKills, endlessLevel;
        /// <summary>Назви виконаних викликів (ChallengeDef.id).</summary>
        public List<string> challenges = new List<string>();
        /// <summary>Світи, де герой уже побував: звідти можна починати ніч.</summary>
        public bool[] worlds = new bool[Biomes.All.Length];
        public int startWorld;
        /// <summary>Скільки кого подолано за весь час (порядок EnemyKind).</summary>
        public int[] slain = new int[Defs.Enemies.Length];
        /// <summary>Страва, що чекає на наступну ніч.</summary>
        public int meal;
        /// <summary>Чиї жарини світанку вже в шинку (порядок BiomeId).</summary>
        public bool[] embers = new bool[Biomes.All.Length];
        /// <summary>Скільки людей урятовано за весь час.</summary>
        public int rescued;
        /// <summary>Сонце повернуто: історію пройдено.</summary>
        public bool finished;
        /// <summary>Фінал додивилися до кінця. Якщо гру закрили посеред нього, він чекатиме в шинку.</summary>
        public bool endingSeen;
        /// <summary>Скільки спогадів жарин уже показано.</summary>
        public int memories;
        /// <summary>Про скільки з них у шинку вже говорили.</summary>
        public int discussed;
        /// <summary>Скільки сюжетних розповідей уже почуто від кобзаря.</summary>
        public int kobzarStory;
        /// <summary>У шинку вже привітали сонце.</summary>
        public bool epilogue;
        /// <summary>Скільки баєк уже розповів кобзар.</summary>
        public int tales;
        /// <summary>
        /// Котрий це запис. Із двох копій береться довша історія, а не пізніша:
        /// щойно створене збереження на новому пристрої не переможе справжнього.
        /// </summary>
        public int revision;
        public Options options = new Options();

        /// <summary>save.json лежить поруч із грою (у редакторі — у корені проєкту).</summary>
        public static string FilePath { get; set; } =
            Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "save.json");

        public static SaveData Load()
        {
            try
            {
                string text = Read();
                if (!string.IsNullOrEmpty(text))
                {
                    var data = JsonUtility.FromJson<SaveData>(text);
                    if (data != null) return data.Repair();
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
            {
                Debug.LogWarning($"Збереження не прочитано, починаємо з нуля: {e.Message}");
            }
            return new SaveData { options = Options.Defaults() };
        }

        public void Save()
        {
            revision++;
            try
            {
                Write(JsonUtility.ToJson(this, true));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning($"Не вдалося зберегти гру: {e.Message}");
            }
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        // У браузері файлів поруч із грою немає: прогрес лежить у сховищі сторінки.
        // У Telegram є ще хмарна копія, спільна для всіх пристроїв гравця.
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern string PageCloudLoad();
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void PageCloudSave(string text);
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern string PageAccount();

        // Акаунти Telegram на одному телефоні не повинні ділити прогрес.
        static string Key => "save" + PageAccount();

        static string Read() => Pick(PlayerPrefs.GetString(Key, ""), PageCloudLoad());

        static void Write(string text)
        {
            PlayerPrefs.SetString(Key, text);
            PlayerPrefs.Save();
            PageCloudSave(text);
        }
#else
        static string Read() => File.Exists(FilePath) ? File.ReadAllText(FilePath) : "";

        static void Write(string text)
        {
            // Спершу тимчасовий файл, щоб збій під час запису не знищив прогрес.
            string temp = FilePath + ".tmp";
            File.WriteAllText(temp, text);
            if (File.Exists(FilePath)) File.Delete(FilePath);
            File.Move(temp, FilePath);
        }
#endif

        /// <summary>Довше з двох збережень; зіпсоване або порожнє програє.</summary>
        public static string Pick(string local, string cloud) => Length(cloud) > Length(local) ? cloud : local;

        static int Length(string text)
        {
            if (string.IsNullOrEmpty(text)) return -1;
            try { return JsonUtility.FromJson<SaveData>(text)?.revision ?? -1; }
            catch (ArgumentException) { return -1; }
        }

        /// <summary>Стирає прогрес, але лишає налаштування.</summary>
        public SaveData Wiped() => new SaveData { options = options, revision = revision };

        public bool IsDone(ChallengeDef challenge) => challenges.Contains(challenge.id);

        public int MetaLevel(MetaId id) => meta[(int)id];

        public bool TryBuy(MetaId id)
        {
            var def = Defs.Of(id);
            int level = MetaLevel(id);
            if (level >= def.maxLevel || coins < def.PriceFor(level)) return false;
            coins -= def.PriceFor(level);
            meta[(int)id]++;
            return true;
        }

        public bool TryUnlock(HeroId id)
        {
            if (heroes[(int)id] || coins < Defs.Of(id).price) return false;
            coins -= Defs.Of(id).price;
            heroes[(int)id] = true;
            return true;
        }

        public bool IsOpen(BiomeId world) => world == BiomeId.Forest || worlds[(int)world];

        /// <summary>Нова страва заміняє попередню.</summary>
        public bool TryOrder(MealId id)
        {
            if (meal == (int)id || coins < Defs.Of(id).price) return false;
            coins -= Defs.Of(id).price;
            meal = (int)id;
            return true;
        }

        /// <summary>Заносить пройдені світи й здоланих ворогів.</summary>
        public void Remember(Run run)
        {
            foreach (var world in run.visited) worlds[(int)world] = true;
            for (int i = 0; i < slain.Length; i++) slain[i] += run.slain[i];
            foreach (var world in run.Embers) embers[(int)world] = true;
            rescued += run.Rescued;
        }

        public int EmberCount
        {
            get
            {
                int count = 0;
                foreach (bool ember in embers) if (ember) count++;
                return count;
            }
        }

        public bool HasAllEmbers => EmberCount == embers.Length;

        /// <summary>
        /// Сонце повернуто, а фіналу ще не бачили. Так буває й зі старим збереженням:
        /// тоді історія кінчалася інакше, тож нову розв'язку варто показати.
        /// </summary>
        public bool EndingDue => finished && !endingSeen;

        /// <summary>Що робити далі — одним рядком для шинку.</summary>
        public string Quest => finished ? L.T("Сонце на місці. Ночі ще кличуть")
            : HasAllEmbers ? L.T("Жарини вдома. Виходь до Вія")
            : EmberCount > 0 ? L.F("Жарин удома: {0} з {1}", EmberCount, embers.Length)
            : L.T(nights == 0 ? "Вийди в ніч і засвіти ліхтарі" : "Повне сяйво підніме першу жарину");

        SaveData Repair()
        {
            if (worlds == null || worlds.Length != Biomes.All.Length) Array.Resize(ref worlds, Biomes.All.Length);
            if (slain == null || slain.Length != Defs.Enemies.Length) Array.Resize(ref slain, Defs.Enemies.Length);
            if (embers == null || embers.Length != Biomes.All.Length) Array.Resize(ref embers, Biomes.All.Length);
            rescued = Mathf.Max(0, rescued);
            memories = Mathf.Clamp(memories, 0, EmberCount);
            discussed = Mathf.Clamp(discussed, 0, memories);
            kobzarStory = Mathf.Clamp(kobzarStory, 0, Tales.KobzarStory.Length);
            worlds[0] = true;
            startWorld = Mathf.Clamp(startWorld, 0, Biomes.All.Length - 1);
            if (!worlds[startWorld]) startWorld = 0;
            meal = Mathf.Clamp(meal, 0, Defs.Meals.Length);
            tales = Mathf.Max(0, tales);
            if (meta == null || meta.Length != Defs.Meta.Length) Array.Resize(ref meta, Defs.Meta.Length);
            if (heroes == null || heroes.Length != Defs.Heroes.Length) Array.Resize(ref heroes, Defs.Heroes.Length);
            heroes[0] = true;
            for (int i = 0; i < meta.Length; i++) meta[i] = Mathf.Clamp(meta[i], 0, Defs.Meta[i].maxLevel);
            hero = Mathf.Clamp(hero, 0, Defs.Heroes.Length - 1);
            if (!heroes[hero]) hero = 0;
            coins = Mathf.Max(0, coins);
            challenges = challenges ?? new List<string>();
            options = options ?? new Options();
            options.Repair();
            darknessOpen = Mathf.Clamp(darknessOpen, 0, Defs.MaxDarkness);
            darkness = Mathf.Clamp(darkness, 0, darknessOpen);
            return this;
        }
    }
}
