using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Likhtarnyk;
using Likhtarnyk.Autoplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

/// <summary>Погода: де яка буває, що вона нічого не змінює в грі й не лишає по собі сміття.</summary>
public class WeatherTests
{
    const float Dt = 1f / 60f;

    Game game;
    string realSave;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        realSave = SaveData.FilePath;
        SaveData.FilePath = Path.Combine(Path.GetFullPath("Temp"), "save-weather-test.json");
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
    public IEnumerator EveryWorldSeesAllItsWeatherAndNoOther()
    {
        foreach (var biome in Biomes.All)
        {
            var seen = new HashSet<WeatherKind>();
            for (int seed = 1; seed <= 40; seed++) seen.Add(Night(biome.id, seed).weather.Kind);
            CollectionAssert.AreEquivalent(biome.weather.Select(w => w.kind), seen, biome.id.ToString());
            yield return null;
        }
        foreach (var biome in Biomes.All.Where(b => b.weather.Length > 1))
            Assert.That(biome.weather[0].weight / (float)biome.weather.Sum(w => w.weight), Is.InRange(0.33f, 0.4f), "Частка спокійних ночей: " + biome.id);
        CollectionAssert.AreEqual(new[] { WeatherKind.Ash }, Biomes.Of(BiomeId.Ashes).weather.Select(w => w.kind), "На згарищі самий попіл");
    }

    [UnityTest]
    public IEnumerator SameSeedBringsSameWeatherOnAnyQuality()
    {
        var journeys = new List<string>();
        foreach (int quality in new[] { 2, 2, 0 })
        {
            game.Save.options.quality = quality;
            var journey = "";
            for (int seed = 1; seed <= 6; seed++)
            {
                var run = Night(BiomeId.Forest, seed);
                run.Tick(default, Dt);
                journey += run.weather.Kind;
                foreach (var world in new[] { BiomeId.Swamp, BiomeId.Frost, BiomeId.Forest })
                {
                    run.EnterWorld(world);
                    run.Tick(default, Dt);
                    journey += " " + run.weather.Kind;
                }
                journey += "; ";
            }
            journeys.Add(journey);
            yield return null;
        }
        Assert.AreEqual(journeys[0], journeys[1]);
        Assert.AreEqual(journeys[0], journeys[2], "Погода не залежить від якості графіки");
    }

    [UnityTest]
    public IEnumerator WeatherNeverChangesTheNight()
    {
        foreach (var world in new[] { BiomeId.Forest, BiomeId.Frost })
        {
            string expected = null;
            foreach (var chance in Biomes.Of(world).weather)
            {
                var run = Night(world, 7);
                run.weather.Become(chance.kind);
                var bot = new Bot(3, 0.12f, true) { Travels = false };
                while (run.Time < 60f && run.Outcome == Outcome.None)
                {
                    if (game.State == GameState.Choosing) game.ChooseOffer(bot.Pick(run, game.Offers));
                    else game.Step(bot.Think(run, Dt), Dt);
                }
                Assert.Greater(run.Kills, 0);
                string course = $"{run.Kills} {run.hero.Hp:R} {Exact(run.hero.Position)} {run.random.Next()} | " + string.Join(" ", run.enemies.Alive.Select(e => e.kind + Exact(e.position)));
                expected = expected ?? course;
                Assert.AreEqual(expected, course, $"{world}: {chance.kind}");
                yield return null;
            }
        }
    }

    [UnityTest]
    public IEnumerator ChallengesAreCalmAndMenuHasNoWeather()
    {
        foreach (var challenge in Challenges.All)
            for (int seed = 1; seed <= 3; seed++)
            {
                game.NextSeed = seed;
                game.StartChallenge(challenge);
                var run = game.Run;
                Assert.AreEqual(run.Biome.weather[0].kind, run.weather.Kind, challenge.id);
                if (!run.rules.gates) continue;
                foreach (var world in new[] { BiomeId.Swamp, BiomeId.Frost, BiomeId.Ashes })
                {
                    run.EnterWorld(world);
                    Assert.AreEqual(Biomes.Of(world).weather[0].kind, run.weather.Kind, "За брамою виклику теж спокійно");
                }
            }

        foreach (var world in Biomes.All)
        {
            Night(world.id, 7);
            for (int i = 0; i < 5; i++) yield return null;
            game.OpenMenu();
            for (int i = 0; i < 30; i++) yield return null;
            Assert.AreEqual(GameState.Menu, game.State);
            Assert.AreEqual(0f, game.Run.weather.Power);
            Assert.IsEmpty(Systems(game.Run), "У меню лише звичне повітря світу");
        }
    }

    [UnityTest]
    public IEnumerator GateBringsNewWeatherAndLeavesNothingOld()
    {
        for (int seed = 1; seed <= 3; seed++)
        {
            var run = Night(BiomeId.Forest, seed);
            foreach (var world in new[] { BiomeId.Swamp, BiomeId.Frost, BiomeId.Ashes, BiomeId.Forest, BiomeId.Swamp })
            {
                yield return null;
                var before = run.weather.Kind;
                run.EnterWorld(world);
                Assert.AreNotEqual(before, run.weather.Kind);
                CollectionAssert.Contains(run.Biome.weather.Select(w => w.kind), run.weather.Kind);
                yield return null;
                yield return null;
                int expected = run.weather.Kind == WeatherKind.Rain ? 2 : run.weather.Kind == WeatherKind.Fog || run.weather.Kind == WeatherKind.Ash ? 1 : 0;
                Assert.AreEqual(expected, Systems(run).Length, run.weather.Kind.ToString());
                Assert.AreEqual(1, run.root.GetComponentsInChildren<ParticleSystem>().Count(s => s.name == "Ambient"));
            }
        }
    }

    [UnityTest]
    public IEnumerator DestroyedRunTakesItsWeatherAway()
    {
        game.OpenMenu();
        yield return null;
        int before = Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include).Length;
        foreach (var biome in Biomes.All)
            foreach (var chance in biome.weather)
            {
                var run = new Run(game.art, game.audioHub, game.cameraRig, HeroId.Lamplighter, game.Save.meta, RunRules.Night(0, biome.id), 7, game.transform);
                run.weather.Become(chance.kind);
                for (int i = 0; i < 10; i++) run.Tick(default, Dt);
                run.Destroy();
                yield return null;
                Assert.AreEqual(before, Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include).Length, $"{biome.id}: {chance.kind}");
            }
    }

    [UnityTest]
    public IEnumerator ParticlesStayWithinQualityLimits()
    {
        foreach (var biome in Biomes.All)
            foreach (var chance in biome.weather)
            {
                game.Save.options.quality = 2;
                var run = Night(biome.id, 7);
                run.weather.Become(chance.kind);
                game.Pilot = _ => default;
                // Якість міняємо тієї самої ночі, як це робить гравець у налаштуваннях.
                foreach (var (quality, limit) in new[] { (2, 700), (1, 470), (0, 235) })
                {
                    game.Save.options.quality = quality;
                    string name = $"{biome.id}: {chance.kind}, якість {quality}";
                    for (int i = 0; i < 100; i++)
                    {
                        run.hero.Heal(100f);
                        if (game.State == GameState.Choosing) game.ChooseOffer(0);
                        yield return null;
                    }
                    var systems = Systems(run).ToList();
                    if (biome.id == BiomeId.Frost) systems.Add(run.fx.Ambient);
                    Assert.LessOrEqual(systems.Sum(s => s.main.maxParticles), limit, name);
                    foreach (var system in systems)
                    {
                        Assert.Greater(system.particleCount, 0, $"{name}: {system.name} порожня");
                        Assert.IsFalse(system.collision.enabled);
                        Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, system.GetComponent<ParticleSystemRenderer>().shadowCastingMode);
                    }
                }
            }
    }

    [UnityTest]
    public IEnumerator WeatherCalmsAfterVictoryAndAllocatesNothing()
    {
        foreach (var biome in Biomes.All)
            foreach (var chance in biome.weather)
            {
                var run = Night(biome.id, 7);
                var weather = run.weather;
                weather.Become(chance.kind);
                for (int i = 0; i < 180; i++) weather.Tick(Vector3.zero, false, Dt);
                Assert.AreEqual(1f, weather.Power);
                Assert.That(() => weather.Tick(Vector3.zero, false, Dt), Is.Not.AllocatingGCMemory(), chance.kind.ToString());

                weather.Tick(Vector3.zero, true, Dt);
                Assert.That(weather.Power, Is.InRange(0.9f, 0.999f), "Вщухає поступово");
                for (int i = 0; i < 360; i++) weather.Tick(Vector3.zero, true, Dt);
                Assert.AreEqual(0f, weather.Power);
                Assert.AreEqual(1f, weather.Now.sky);
                Assert.AreEqual(0f, weather.Now.far);
                foreach (var system in Systems(run)) Assert.IsTrue(!system.emission.enabled || system.emission.rateOverTime.constant == 0f, system.name);
                yield return null;
            }
    }

    Run Night(BiomeId world, int seed)
    {
        game.NextSeed = seed;
        game.Save.worlds[(int)world] = true;
        game.Save.startWorld = (int)world;
        game.StartRun();
        return game.Run;
    }

    static ParticleSystem[] Systems(Run run) => run.root.Find("Weather").GetComponentsInChildren<ParticleSystem>(true);
    static string Exact(Vector3 v) => $"({v.x:R},{v.z:R})";
}
