using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Likhtarnyk;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>Чим кінчається ніч: світанком чи третіми півнями, і що про це каже режисер.</summary>
public class DawnTests
{
    const float Dt = 1f / 60f;

    static readonly EnemyKind[] Bosses = { EnemyKind.WolfKing, EnemyKind.Mara, EnemyKind.Vodianyk, EnemyKind.Khuha, EnemyKind.Zmii, EnemyKind.Viy };

    readonly List<(string title, string text)> said = new List<(string, string)>();
    Game game;
    string realSave;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        realSave = SaveData.FilePath;
        SaveData.FilePath = Path.Combine(Path.GetFullPath("Temp"), "save-dawn-test.json");
        File.Delete(SaveData.FilePath);
        Time.captureDeltaTime = Dt;
        yield return SceneManager.LoadSceneAsync("Main");
        game = GameObject.Find("Game").GetComponent<Game>();
        game.NextSeed = 7;
        yield return null;
        game.ChooseLanguage("uk");
    }

    [TearDown]
    public void TearDown()
    {
        Time.captureDeltaTime = 0f;
        Time.timeScale = 1f;
        File.Delete(SaveData.FilePath);
        SaveData.FilePath = realSave;
    }

    [UnityTest]
    public IEnumerator SunComesOnlyWithEveryEmber()
    {
        var run = Night(null);
        Assert.IsFalse(run.SunComes, "У викликах сонце не сходить");
        run.rules.embersHome = Home(BiomeId.Swamp, BiomeId.Frost, BiomeId.Ashes);
        Assert.IsFalse(run.SunComes, "Трьох замало");
        run.TakeEmber();
        Assert.IsTrue(run.SunComes, "Четверту здобуто цієї ж ночі");
        Assert.IsTrue(Night(Home(All)).SunComes);
        yield return null;
    }

    [UnityTest]
    public IEnumerator VictoryIsDawnOnlyWhenSunComes()
    {
        foreach (bool sun in new[] { false, true })
        {
            var run = Night(sun ? Home(All) : Home(BiomeId.Swamp, BiomeId.Frost, BiomeId.Ashes));
            Assert.AreEqual(sun ? "до світанку" : "до третіх півнів", run.director.GoalText);
            var viy = run.enemies.Spawn(EnemyKind.Viy, new Vector3(0f, 0f, 8f));
            run.Tick(default, Dt);
            Assert.AreEqual(("Засвіти ліхтарі", "Повне сяйво підніме жарину з-під землі"), said.Single());
            run.enemies.HurtAround(viy.position, 3f, 1000000f, 0f);
            Assert.AreEqual(Outcome.Won, run.Outcome);
            Assert.AreEqual(sun ? Mood.Dawn : Mood.Cockcrow, run.director.Mood);
            Assert.AreEqual(sun ? "Світанок" : "Треті півні", run.director.ClockText);
            yield return null;
        }
    }

    [UnityTest]
    public IEnumerator ChallengeVictoryHasNoSun()
    {
        game.StartChallenge(Challenges.All.First(c => c.id == "nodash"));
        game.Run.Finish(Outcome.Won);
        Assert.AreEqual(Mood.Cockcrow, game.Run.director.Mood);
        Assert.AreEqual("Виконано!", game.Run.director.ClockText);
        yield return null;
    }

    [UnityTest]
    public IEnumerator EmberIsAnnouncedByWorldAndAnswersWhenKnown()
    {
        var tales = new Dictionary<BiomeId, string>
        {
            [BiomeId.Forest] = "Лежала під корінням, тепла, як хліб",
            [BiomeId.Swamp] = "Спливла сама. Потопельники дивляться їй услід",
            [BiomeId.Frost] = "Крига тріснула, і в тріщині засвітилося",
            [BiomeId.Ashes] = "Серед вугілля одна не пекла, а гріла"
        };
        var answer = ("Жарина озвалася!", "Та, що вдома в печі, гріє тебе й тут");
        var weaker = ("Вій слабшає", "А ліхтарі в цих краях уже не згаснуть");
        foreach (var world in All)
        {
            game.Save.worlds[(int)world] = true;
            game.Save.startWorld = (int)world;
            var run = Night(Home());
            Assert.AreEqual(world, run.world.Biome);
            run.TakeEmber();
            CollectionAssert.AreEqual(new[] { ("Жарина світанку!", tales[world]), weaker }, said, world.ToString());
            said.Clear();
            run.TakeEmber();
            CollectionAssert.AreEqual(new[] { answer, weaker }, said, "Удруге за ніч та сама жарина не нова");

            run = Night(Home(world));
            run.TakeEmber();
            CollectionAssert.AreEqual(new[] { answer, weaker }, said, world + " уже вдома");
            yield return null;
        }
    }

    [UnityTest]
    public IEnumerator EveryBossLeavesInItsOwnWay()
    {
        game.StartEndless();
        Listen();
        foreach (var kind in Bosses) game.Run.director.OnBossKilled(kind);
        CollectionAssert.AreEqual(new[]
        {
            "Глянув по-людськи й пішов у хащу",
            "Сонце, яке вона показувала, погасло. Воно й не гріло",
            "Бурчить, пірнає й відпускає браму",
            "Завія стихла. Десь під кригою крапнуло",
            "Почув людський голос. У попелі шурхнула мала ящірка",
            "Опустив повіки й пішов під землю"
        }, said.Select(s => s.text));
        CollectionAssert.AreEqual(Bosses.Select(kind => $"{Defs.Of(kind).name}: подолано"), said.Select(s => s.title));
        Assert.AreEqual(Outcome.None, game.Run.Outcome, "У безкінечній ночі Вій нічого не завершує");
        yield return null;
    }

    [UnityTest]
    public IEnumerator ViySpeaksOfTheSunWhenEmbersAreHome()
    {
        var early = new ChallengeDef
        {
            id = "test", name = "", goalText = "",
            rules = () => new RunRules { goal = Goal.Dawn, events = new[] { new NightEvent(0f, NightEventKind.Boss, EnemyKind.Viy) } }
        };
        foreach (bool sun in new[] { false, true })
        {
            game.StartChallenge(early);
            game.Run.rules.embersHome = sun ? Home(All) : null;
            Listen();
            game.Run.Tick(default, Dt);
            Assert.AreEqual((Defs.Of(EnemyKind.Viy).name, sun ? "«Кажуть, воно грає. Підніміть мені повіки...»" : "«Підніміть мені повіки...»"), said.Last());
            yield return null;
        }
    }

    static BiomeId[] All => Biomes.All.Select(b => b.id).ToArray();
    static bool[] Home(params BiomeId[] worlds) => All.Select(worlds.Contains).ToArray();

    Run Night(bool[] embersHome)
    {
        game.StartRun();
        game.Run.rules.embersHome = embersHome;
        Listen();
        return game.Run;
    }

    /// <summary>Записує оголошення замість HUD і, як він, забуває їх під час спалаху.</summary>
    void Listen()
    {
        said.Clear();
        game.Run.Announce = (title, text) => said.Add((title, text));
        game.Run.Flash = _ => said.Clear();
    }
}
