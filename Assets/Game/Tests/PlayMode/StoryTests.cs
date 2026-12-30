using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Likhtarnyk;
using Likhtarnyk.Autoplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;

/// <summary>Історія поза ніччю: спогади, фінал, розмови в шинку й те, що з цього пам'ятає збереження.</summary>
public class StoryTests : SceneTests
{
    [UnitySetUp]
    public IEnumerator SpeakUkrainian()
    {
        game.ChooseLanguage("uk");
        yield return Hold(2);
    }

    // ---------- Чим кінчається ніч ----------

    [UnityTest]
    public IEnumerator VictoryWithoutAllEmbersIsOnlyThirdCockcrow()
    {
        Embers(home: 3, remembered: 3);
        game.Save.nights = 1;
        game.StartRun();
        var heard = new HashSet<string>();
        yield return KillViy(heard);
        Assert.IsFalse(game.Run.SunComes);
        Assert.IsFalse(IsDawnMusic);
        CollectionAssert.Contains(heard, "Треті півні!");
        CollectionAssert.Contains(heard, "Вій пішов під землю. Сіріє, а сонця нема");
        CollectionAssert.DoesNotContain(heard, "Світанок!");
        Assert.IsFalse(IsOpen("Ending"));
        Assert.IsTrue(IsOpen("Results"));
        Assert.AreEqual("Треті півні!", Label("Results/Panel/Title"));
        Assert.AreEqual(1, game.Save.wins, "Перемога все одно зараховується");
        Assert.IsFalse(SaveData.Load().finished);
        game.OpenTavern();
        Assert.AreEqual("Треті півні! Вій пішов, а надворі сіро, як у діжі. Сонця нема.", Heard());
    }

    [UnityTest]
    public IEnumerator VictoryWithAllEmbersIsRealDawn()
    {
        Embers(home: 4, remembered: 4);
        game.StartRun();
        var heard = new HashSet<string>();
        yield return KillViy(heard);
        Assert.IsTrue(game.Run.SunComes);
        Assert.IsTrue(IsDawnMusic);
        CollectionAssert.Contains(heard, "Світанок!");
        CollectionAssert.Contains(heard, "Нечисть згоріла в перших променях");
        Assert.IsTrue(IsOpen("Ending"));
        game.CloseEnding();
        Assert.IsTrue(IsOpen("Results"), "Одразу до підсумків");
        Assert.AreEqual("Світанок!", Label("Results/Panel/Title"));

        game.StartRun();
        yield return KillViy();
        Assert.IsTrue(IsOpen("Results"), "Фінал показують раз");
        Assert.AreEqual("Світанок!", Label("Results/Panel/Title"));
    }

    [UnityTest]
    public IEnumerator ShortNightChallengeHasNoDawnAndNoEnding()
    {
        Embers(home: 4, remembered: 4);
        var challenge = Challenges.All.First(c => c.id == "short");
        game.StartChallenge(challenge);
        var heard = new HashSet<string>();
        yield return KillViy(heard);
        Assert.IsFalse(game.Run.SunComes);
        Assert.IsFalse(IsDawnMusic);
        CollectionAssert.Contains(heard, "Треті півні!", "Цей виклик теж кінчається Вієм");
        CollectionAssert.Contains(heard, "Вій пішов під землю. Сіріє, а сонця нема");
        CollectionAssert.DoesNotContain(heard, "Світанок!");
        Assert.IsTrue(IsOpen("Results"));
        Assert.AreEqual("Виклик здолано!", Label("Results/Panel/Title"));
        Assert.IsTrue(game.Save.IsDone(challenge));
        Assert.IsFalse(game.Save.finished);
    }

    [UnityTest]
    public IEnumerator OtherChallengesEndWithoutViyAndWithoutSun()
    {
        Embers(home: 4, remembered: 4);
        game.Save.nights = 1;
        foreach (var (id, retreat) in new[] { ("nodash", "Нечисть розчинилася в тінях поміж дерев"), ("frost", "Нечисть розвіяло вітром, як сніжний порох") })
        {
            game.StartChallenge(Challenges.All.First(c => c.id == id));
            game.Run.Finish(Outcome.Won);
            var heard = new HashSet<string>();
            yield return WaitForResults(heard);
            CollectionAssert.Contains(heard, "Виклик здолано!");
            CollectionAssert.Contains(heard, retreat, "У кожному світі нечисть тікає по-своєму");
            CollectionAssert.DoesNotContain(heard, "Нечисть згоріла в перших променях");
            CollectionAssert.DoesNotContain(heard, "Треті півні!");
            Assert.IsFalse(IsDawnMusic);
            Assert.IsFalse(IsOpen("Ending"));
        }
        game.OpenTavern();
        StringAssert.DoesNotContain("Вій", Heard(), "Вія там не було, то й шинкар про нього мовчить");
    }

    // ---------- Спогади й фінал ----------

    /// <summary>Шинкар мусить признатися, що впізнав ліхтарника, навіть коли все сталося за одну ніч.</summary>
    void HearsRecognitionThenSun()
    {
        foreach (var (who, text) in new[]
        {
            (Tales.Host, "А тебе я впізнав, щойно ти став на поріг. Не знав, як сказати."), (Tales.Bard, "Сто літ не знав. Наливай, Гнате."), (Tales.Host, "Я й забув, що воно ще й гріє.")
        })
        {
            Assert.AreEqual(text, Heard());
            Talk.Hurry(who);
            Talk.Hurry(who);
        }
        Assert.IsTrue(game.Tavern != null && GameObject.Find("Day"), "У вікнах день");
    }

    [UnityTest]
    public IEnumerator FourthEmberAndViyInOneNightRecallEverythingBeforeTheEnding()
    {
        Embers(home: 3, remembered: 1, missing: BiomeId.Forest);
        game.Save.rescued = 5;
        game.StartRun();
        game.Run.TakeEmber();
        yield return KillViy();
        for (int i = 1; i < 4; i++)
        {
            Assert.IsTrue(IsOpen("Memory"), $"Спогад {i + 1}");
            Assert.AreEqual(Tales.Memories[i].title, Label("Memory/Title"));
            Assert.AreEqual(i, SaveData.Load().memories, "Зараховано лише догорнуті");
            // І «Далі», і «Назад» ведуть уперед.
            yield return TurnPage(i == 2 ? Key.Escape : Key.Enter);
        }
        var pages = Tales.Ending(5);
        for (int i = 0; i < pages.Length; i++)
        {
            Assert.IsTrue(IsOpen("Ending"), $"Сторінка {i + 1}");
            Assert.AreEqual(pages[i].title, Label("Ending/Title"));
            Assert.AreEqual(pages[i].text, Label("Ending/Text"));
            Assert.AreEqual(i == 3, Find("Ending/Credits").GetComponent<Text>().enabled, "Титри лише наприкінці");
            Assert.AreEqual(4, Find("Ending").Cast<Transform>().Count(t => t.name == "Ember"));
            yield return TurnPage(i == 1 ? Key.Escape : Key.Enter);
        }
        StringAssert.Contains("5", pages[3].text);
        Assert.IsTrue(IsOpen("Results"));
        yield return new WaitForSecondsRealtime(0.6f);

        game.OpenTavern();
        Assert.AreEqual(GameState.Tavern, game.State);
        yield return Hold(2);
        HearsRecognitionThenSun();
        game.OpenMenu();
        game.OpenTavern();
        Assert.AreNotEqual("Я й забув, що воно ще й гріє.", Heard(), "Епілог один раз");
    }

    [UnityTest]
    public IEnumerator TwoEmbersInOneNightBringTwoMemoriesOnce()
    {
        game.StartRun();
        game.Run.TakeEmber();
        game.Run.EnterWorld(BiomeId.Swamp);
        game.Run.TakeEmber();
        game.GiveUp();
        Assert.IsTrue(IsOpen("Results"), "Після поразки спогади чекають у шинку");
        game.OpenTavern();
        for (int i = 0; i < 2; i++)
        {
            Assert.IsNull(game.Tavern);
            Assert.AreEqual(Tales.Memories[i].title, Label("Memory/Title"));
            Assert.AreEqual(1, Find("Memory").Cast<Transform>().Count(t => t.name == "Ember"));
            yield return TurnPage();
        }
        Assert.AreEqual(GameState.Tavern, game.State);
        Assert.AreEqual("Дід як дід. Мало їх попід горами ходить. Їж, бо вистигне.", Heard(), "Мова лише про останній спогад");
        game.OpenMenu();
        game.OpenTavern();
        Assert.IsFalse(IsOpen("Memory"));
        yield return Reload();
        game.OpenTavern();
        Assert.AreEqual(GameState.Tavern, game.State, "Після перезапуску теж не повторюються");
    }

    [UnityTest]
    public IEnumerator EmberThatIsAlreadyHomeBringsNoMemory()
    {
        Embers(home: 1, remembered: 1);
        game.StartRun();
        game.Run.TakeEmber();
        game.GiveUp();
        game.OpenTavern();
        Assert.AreEqual(GameState.Tavern, game.State);
        Assert.AreEqual(1, game.Save.EmberCount);
        yield return null;
    }

    [UnityTest]
    public IEnumerator EmberThatIsAlreadyHomeOnlyAnswers()
    {
        Embers(home: 1, remembered: 1);
        game.StartRun();
        var heard = new List<string>();
        game.Run.Announce = (title, text) => heard.Add(title);
        game.Run.TakeEmber();
        CollectionAssert.Contains(heard, "Жарина озвалася!");
        CollectionAssert.DoesNotContain(heard, "Жарина світанку!");
        yield return null;
    }

    [UnityTest]
    public IEnumerator NothingIsLostWhenGameClosesMidStory()
    {
        Embers(home: 4, remembered: 2);
        game.Save.finished = true;
        game.Save.nights = 9;
        game.Save.Save();
        game.OpenTavern();
        yield return TurnPage();
        Assert.AreEqual(Tales.Memories[3].title, Label("Memory/Title"));
        yield return Reload();
        game.OpenTavern();
        Assert.AreEqual(Tales.Memories[3].title, Label("Memory/Title"), "Недочитаний спогад повернувся");

        // Зміна мови будує екрани заново й веде в меню; спогад не вважається побаченим.
        game.ChooseLanguage("uk");
        Assert.IsTrue(IsOpen("Menu"));
        Assert.AreEqual(3, game.Save.memories);
        game.OpenTavern();
        yield return TurnPage();
        yield return TurnPage();
        Assert.AreEqual("Вила", Label("Ending/Title"));
        yield return Reload();
        game.OpenTavern();
        Assert.AreEqual("Вій", Label("Ending/Title"), "Фінал чекає, доки його додивляться");
        game.CloseEnding();
        Assert.AreEqual(GameState.Tavern, game.State, "Звідки прийшли, туди й далі");
        yield return Reload();
        game.OpenTavern();
        Assert.AreEqual(GameState.Tavern, game.State);
    }

    /// <summary>Гру пройдено ще зі старою історією: спогади й нову розв'язку показують у шинку, а не після поразки.</summary>
    [UnityTest]
    public IEnumerator FinishedOldSaveGetsNewStoryInTavern()
    {
        File.WriteAllText(SaveData.FilePath, "{\"nights\":20,\"wins\":2,\"embers\":[true,true,true,true],\"rescued\":3,\"finished\":true,\"options\":{\"language\":\"uk\"}}");
        yield return Reload();
        game.StartRun();
        game.GiveUp();
        Assert.IsTrue(IsOpen("Results"));
        game.OpenTavern();
        for (int i = 0; i < 4; i++) { Assert.AreEqual(Tales.Memories[i].title, Label("Memory/Title")); yield return TurnPage(); }
        Assert.IsTrue(IsOpen("Ending"));
        game.CloseEnding();
        Assert.AreEqual(GameState.Tavern, game.State);
        HearsRecognitionThenSun();
        var save = SaveData.Load();
        Assert.IsTrue(save.epilogue && save.endingSeen);
        Assert.AreEqual(4, save.memories);
    }

    [UnityTest]
    public IEnumerator PagesTurnByGamepadAndTouch()
    {
        Embers(home: 2, remembered: 0);
        game.Save.nights = 3;
        InputSystem.RemoveDevice(keyboard);
        var pad = InputSystem.AddDevice<Gamepad>();
        try
        {
            yield return Pad(pad, 2);
            game.OpenTavern();
            yield return Pad(pad, 2, default, GamepadButton.East);
            yield return Pad(pad, 2);
            Assert.AreEqual(0, game.Save.memories, "Випадкове натискання не гортає");
            yield return new WaitForSecondsRealtime(PageLock);
            yield return Pad(pad, 2, default, GamepadButton.East);
            yield return Pad(pad, 2);
            Assert.AreEqual(1, game.Save.memories, "B гортає вперед, і лише на одну");
            Assert.IsTrue(IsOpen("Memory"));
            yield return new WaitForSecondsRealtime(PageLock);
            yield return Pad(pad, 2, default, GamepadButton.South);
            yield return Pad(pad, 2);
            Assert.AreEqual(GameState.Tavern, game.State, "A — «Далі»");
            Assert.IsTrue(Talk.Visible, "Те саме натискання нічого в шинку не відкрило");
        }
        finally
        {
            InputSystem.RemoveDevice(pad);
            keyboard = InputSystem.AddDevice<Keyboard>();
        }

        game.OpenMenu();
        game.Save.memories = 1;
        var screen = InputSystem.AddDevice<Touchscreen>();
        try
        {
            game.OpenTavern();
            yield return new WaitForSecondsRealtime(PageLock);
            yield return null;
            var button = (RectTransform)Find("Memory/Далі");
            var at = RectTransformUtility.WorldToScreenPoint(null, button.TransformPoint(button.rect.center));
            Finger(screen, 1, UnityEngine.InputSystem.TouchPhase.Began, at);
            yield return null;
            yield return null;
            Finger(screen, 1, UnityEngine.InputSystem.TouchPhase.Ended, at);
            yield return null;
            yield return null;
            Assert.AreEqual(GameState.Tavern, game.State);
        }
        finally { InputSystem.RemoveDevice(screen); }
    }

    // ---------- Розмови ----------

    [UnityTest]
    public IEnumerator TalkWaitsForActionButton()
    {
        var lines = Tales.Welcome(game.Save, null, HeroId.Lamplighter);
        Assert.AreEqual(3, lines.Length);
        game.OpenTavern();
        yield return Hold(3);
        Assert.Less(Shown().Length, lines[0].text.Length, "Ще друкується");
        yield return Hold(1, Key.E);
        yield return Hold(2);
        Assert.AreEqual(lines[0].text, Shown(), "Кнопка додруковує, навіть якщо поруч нікого");
        yield return new WaitForSecondsRealtime(3f);
        Assert.AreEqual(lines[0].text, Heard(), "Сама розмова не йде далі");
        Assert.IsTrue(Find("Safe Area/Tavern/Talk/Further").GetComponent<Text>().enabled, "Є підказка");

        // Біля дверей кнопка спершу дослухає шинкаря й лише потім відчиняє.
        game.Tavern.GoTo(Tavern.Stations[(int)StationId.Door]);
        for (int i = 1; i < 3; i++)
        {
            yield return Hold(1, Key.E);
            yield return Hold(2);
            Assert.AreEqual(lines[i].text, Heard());
            yield return Hold(1, Key.E);
            yield return Hold(2);
            Assert.AreEqual(lines[i].text, Shown());
            Assert.IsFalse(IsOpen("Expedition"));
        }
        Assert.IsFalse(Talk.Unfinished);
        yield return Hold(1, Key.E);
        yield return Hold(2);
        Assert.IsTrue(IsOpen("Expedition"), "Договорено — двері відчиняються");
        game.CloseScreen();
        yield return Hold(2);

        // Нова розмова чистить чергу.
        game.OpenMenu();
        game.OpenTavern();
        game.Visit(Tavern.Stations[(int)StationId.Kobzar]);
        Assert.AreEqual("Кобзар", Speaker);
        Silence();
        Assert.AreEqual(Tales.KobzarStory[0][1], Heard(), "Кобзар веде далі, а шинкар до свого не повертається");
    }

    [UnityTest]
    public IEnumerator KobzarTellsHisStoryInOrderAndOnce()
    {
        game.Save.nights = 2;
        game.OpenTavern();
        Assert.AreEqual(Tales.KobzarStory[0][0], Ask());
        Assert.AreEqual(Tales.KobzarStory[0][1], Ask());
        Assert.AreEqual(Tales.Kobzar[0], Ask(), "Поки нових жарин нема, лишаються байки");
        Assert.AreEqual(Tales.Kobzar[1], Ask());

        // Дві жарини одразу: обидві розповіді, по черзі.
        Embers(home: 2, remembered: 2);
        Assert.AreEqual(Tales.KobzarStory[1][0], Ask());
        yield return Reload();
        Embers(home: 2, remembered: 2);
        game.OpenTavern();
        Assert.AreEqual(Tales.KobzarStory[2][0], Ask(), "Сказане пам'ятає збереження");
        StringAssert.DoesNotContain(Tales.KobzarStory[2][0], Ask());

        // Після фіналу сонце вже не під землею: недоказане про це пропускає.
        Embers(home: 4, remembered: 4);
        game.Save.finished = true;
        Assert.AreEqual(Tales.KobzarStory[5][0], Ask());
        CollectionAssert.Contains(Tales.Kobzar, Ask());
        CollectionAssert.Contains(Tales.Kobzar, Ask());
        Assert.AreEqual(6, game.Save.kobzarStory);
    }

    [UnityTest]
    public IEnumerator GuestsSpeakOncePerVisitAndNeverInterrupt()
    {
        game.Save.nights = 3;
        game.Save.rescued = 7;
        game.Save.coins = 1000;
        game.OpenTavern();
        yield return StandByVillager(0);
        yield return Hold(20);
        Assert.AreEqual("Шинкар", Speaker, "Чекає, доки шинкар договорить");
        for (int i = 0; i < 7; i++)
        {
            yield return StandByVillager(i);
            Silence();
            yield return Hold(2);
            var (who, text) = Tales.Villager(i, game.Save);
            Assert.AreEqual(who, Speaker);
            Assert.AreEqual(text, Heard());
        }

        // Товариство: по черзі, кожен по разу; кобзаря ніхто не перебиває.
        game.Visit(Tavern.Stations[(int)StationId.Kobzar]);
        game.Tavern.GoTo(Tavern.Stations[(int)StationId.Heroes]);
        yield return Hold(20);
        Assert.AreEqual("Кобзар", Speaker);
        Silence();
        yield return Hold(2);
        Assert.AreEqual("Козак", Speaker);
        yield return Hold(20);
        Assert.AreEqual("Козак", Speaker, "Мольфар чекає своєї черги");
        Silence();
        yield return Hold(2);
        Assert.AreEqual("Мольфар", Speaker);

        // Новий герой — той самий вечір: сказане не повторюють, а ліхтарник сів за стіл і ще мовчав.
        game.PickHero(HeroId.Cossack);
        Silence();
        yield return Hold(2);
        Assert.AreEqual("Ліхтарник", Speaker);
        Silence();
        yield return Hold(5);
        Assert.AreEqual("Ліхтарник", Speaker);
        yield return StandByVillager(0);
        yield return Hold(5);
        Assert.AreEqual("Ліхтарник", Speaker, "Одарка цього вечора вже говорила");
        game.Visit(Tavern.Stations[(int)StationId.Heroes]);
        Assert.IsTrue(IsOpen("Heroes"), "Натискання, як і раніше, відкриває вибір героя");

        game.OpenMenu();
        game.OpenTavern();
        yield return StandByVillager(0);
        Silence();
        yield return Hold(2);
        Assert.AreEqual("Одарка", Speaker, "Наступного разу озветься знову");
    }

    /// <summary>Завеликий текст зменшується сам, тож надто довгий переклад видно лише за кеглем.</summary>
    [UnityTest]
    public IEnumerator EveryLineAndPageIsReadableInEveryLanguage()
    {
        var small = new List<string>();
        void Check(Text field, string text, int least)
        {
            var settings = field.GetGenerationSettings(field.rectTransform.rect.size);
            settings.scaleFactor = 1f;
            var generator = new TextGenerator();
            generator.Populate(L.T(text), settings);
            int size = generator.fontSizeUsedForBestFit;
            if (size < least || generator.characterCountVisible < L.T(text).Length) small.Add($"{L.Current.code} {size}: {L.T(text)}");
        }
        foreach (var language in L.All)
        {
            game.ChooseLanguage(language.code);
            yield return null;
            foreach (var line in EveryLine()) Check(Private<Text>(Talk, "speech"), line.text, 27);
            foreach (var page in Tales.Memories.Concat(Tales.Ending(0)).Concat(Tales.Ending(5)))
            {
                Check(Find("Memory/Title").GetComponent<Text>(), page.title, 64);
                Check(Find("Memory/Text").GetComponent<Text>(), page.text, 32);
            }
        }
        Assert.IsEmpty(small, string.Join("\n", small));
    }

    // ---------- Знімки ----------

    /// <summary>Спогади, фінал, сірий ранок і розмови. Запускати окремо за назвою.</summary>
    [UnityTest, Explicit, Timeout(3600000)]
    public IEnumerator GalleryStory()
    {
        const string folder = "Logs/Shots/story/";
        IEnumerator Shot(string name)
        {
            yield return Settle();
            yield return Settle();
            Snapshot.Take(game, folder + name + ".jpg");
        }

        game.OpenTavern();
        for (int i = 0; i < 5; i++) Talk.Hurry(Tales.Host);
        yield return Shot("01-first-visit");

        // Перемога без четвертої жарини: сірий ранок.
        Embers(home: 3, remembered: 3);
        game.StartRun();
        yield return Hold(60);
        var viy = game.Run.enemies.Spawn(EnemyKind.Viy, game.Run.hero.Position + new Vector3(1f, 0f, 6f));
        yield return Hold(30);
        game.Run.enemies.HurtAround(viy.position, 3f, 1000000f, 0f);
        yield return Hold(200);
        Snapshot.Take(game, folder + "02-cockcrow.jpg");
        yield return WaitForResults();
        yield return Shot("03-cockcrow-results");
        game.OpenTavern();
        yield return new WaitForSecondsRealtime(2f);
        yield return Shot("04-cockcrow-tavern");

        // Четверта жарина й Вій тієї самої ночі.
        game.OpenMenu();
        game.Save.embers[(int)BiomeId.Forest] = false;
        Embers(home: 3, remembered: 0, missing: BiomeId.Forest);
        game.Save.rescued = 6;
        game.StartRun();
        game.Run.TakeEmber();
        yield return KillViy();
        for (int i = 1; i <= 4; i++) { yield return Shot("1" + i + "-memory"); yield return TurnPage(); }
        for (int i = 1; i <= 4; i++) { yield return Shot("2" + i + "-ending"); yield return TurnPage(); }
        yield return Shot("25-results");
        game.OpenTavern();
        yield return new WaitForSecondsRealtime(1f);
        yield return Shot("26-epilogue");

        // Нікого не врятовано: інші дві останні сторінки.
        game.OpenMenu();
        game.Save.rescued = 0;
        game.Save.endingSeen = false;
        game.OpenTavern();
        yield return TurnPage();
        yield return TurnPage();
        yield return Shot("27-ending-alone");
        yield return TurnPage();
        yield return Shot("28-ending-alone");
        game.CloseEnding();

        game.OpenMenu();
        game.Save.embers[(int)BiomeId.Ashes] = false;
        game.Save.finished = false;
        game.Save.rescued = 7;
        game.Save.kobzarStory = 3;
        game.OpenTavern();
        game.Visit(Tavern.Stations[(int)StationId.Kobzar]);
        yield return new WaitForSecondsRealtime(2f);
        yield return Shot("31-kobzar");
        for (int i = 0; i < 7; i++)
        {
            yield return StandByVillager(i);
            Silence();
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Shot("32-villager" + i);
        }
        game.Tavern.GoTo(Tavern.Stations[(int)StationId.Heroes]);
        Silence();
        yield return new WaitForSecondsRealtime(1.5f);
        yield return Shot("33-friend");
        game.Save.memories = 2;
        game.OpenMenu();
        game.OpenTavern();
        yield return Settle();
        yield return Settle();
        Snapshot.Take(game, folder + "34-memory-narrow.jpg", 1000, 860);
        Snapshot.Take(game, folder + "35-memory-phone.jpg", 2000, 900);
    }

    // ---------- Помічники ----------

    /// <summary>Перші home жарин уже вдома (missing — остання в черзі), а remembered спогадів показано.</summary>
    void Embers(int home, int remembered, BiomeId missing = BiomeId.Ashes)
    {
        foreach (var biome in Biomes.All.OrderBy(b => b.id == missing).Take(home)) game.Save.embers[(int)biome.id] = true;
        game.Save.memories = game.Save.discussed = remembered;
    }

    /// <summary>Питає кобзаря й дослуховує до кінця фрази.</summary>
    string Ask()
    {
        var kobzar = Tavern.Stations[(int)StationId.Kobzar];
        game.Visit(kobzar);
        string said = Heard();
        game.Visit(kobzar);
        return said;
    }

    /// <summary>Усе сказано, і минуло досить часу, щоб озвався хтось інший.</summary>
    void Silence()
    {
        while (Talk.Hurry(Private<string>(Talk, "speaking"))) { }
        typeof(TavernScreen).GetField("silence", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(Talk, 10f);
    }

    /// <summary>Ставить героя поруч із місцем урятованого. Чи можна туди дійти, залежить лише від меблів.</summary>
    IEnumerator StandByVillager(int place)
    {
        var at = Private<List<Rig>>(game.Tavern, "villagers")[place].root.position;
        var spot = Enumerable.Range(0, 36).Select(i => at + Quaternion.Euler(0f, i * 10f, 0f) * Vector3.forward * 0.75f)
            .First(p => Vector3.Distance(p, Tavern.Resolve(p)) < 0.01f);
        typeof(Tavern).GetProperty("Position").SetValue(game.Tavern, spot);
        yield return null;
        Assert.AreEqual(place, game.Tavern.NearVillager);
    }

    /// <summary>Убиває Вія й чекає підсумків, збираючи оголошення.</summary>
    IEnumerator KillViy(HashSet<string> heard = null)
    {
        var run = game.Run;
        while (game.State == GameState.Choosing) game.ChooseOffer(0);
        run.Tick(default, Dt);
        var viy = run.enemies.Spawn(EnemyKind.Viy, new Vector3(0f, 0f, 8f));
        run.Tick(default, Dt);
        run.enemies.HurtAround(viy.position, 3f, 1000000f, 0f);
        Assert.AreEqual(Outcome.Won, run.Outcome);
        yield return WaitForResults(heard);
    }

    IEnumerator WaitForResults(HashSet<string> heard = null)
    {
        var said = game.Canvas.GetComponentsInChildren<Text>(true).Where(t => t.name == "Headline" || t.name == "Subline").ToList();
        for (int i = 0; i < 60 * 7 && game.State == GameState.Playing; i++)
        {
            yield return null;
            foreach (var text in said) heard?.Add(text.text);
        }
        Assert.AreEqual(GameState.Results, game.State);
    }

    Transform Find(string path) => game.Canvas.transform.Find(path);
    string Label(string path) => Find(path).GetComponent<Text>().text;

    string Speaker => Private<Text>(Talk, "speaker").text;
    /// <summary>Уся репліка, навіть якщо ще друкується.</summary>
    string Heard() => Private<string>(Talk, "fullSpeech");
    string Shown() => Private<Text>(Talk, "speech").text;
    bool IsDawnMusic => Private<float[]>(game.audioHub, "targets").Last() > 0f;
}
