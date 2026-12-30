using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Likhtarnyk;
using Likhtarnyk.Autoplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>Справжня сцена, віртуальна клавіатура й чисте збереження для кожного тесту.</summary>
public abstract class SceneTests
{
    protected const float Dt = 1f / 60f;

    protected Keyboard keyboard;
    protected Game game;
    string realSave;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        realSave = SaveData.FilePath;
        SaveData.FilePath = Path.Combine(Path.GetFullPath("Temp"), "save-test.json");
        File.Delete(SaveData.FilePath);
        Time.captureDeltaTime = Dt;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        keyboard = InputSystem.AddDevice<Keyboard>();
        yield return SceneManager.LoadSceneAsync("Main");
        game = GameObject.Find("Game").GetComponent<Game>();
        game.NextSeed = 7;
        yield return null;
        // Більшість тестів починає з меню, а перший запуск питає мову.
        if (IsOpen("Languages")) game.ChooseLanguage(L.Current.code);
        yield return null;
    }

    [TearDown]
    public void TearDown()
    {
        InputSystem.RemoveDevice(keyboard);
        Time.captureDeltaTime = 0f;
        Time.timeScale = 1f;
        File.Delete(SaveData.FilePath);
        SaveData.FilePath = realSave;
    }

    /// <summary>Та сама гра після перезапуску: сцена нова, збереження те саме.</summary>
    protected IEnumerator Reload()
    {
        yield return SceneManager.LoadSceneAsync("Main");
        game = GameObject.Find("Game").GetComponent<Game>();
        game.NextSeed = 7;
        yield return Hold(2);
    }

    protected bool IsOpen(string screen) => game.Canvas.transform.Find(screen).gameObject.activeSelf;

    /// <summary>Щойно відкрита сторінка оповіді якийсь час не приймає натискань.</summary>
    protected const float PageLock = 1.05f;

    protected IEnumerator TurnPage(Key key = Key.Enter)
    {
        yield return new WaitForSecondsRealtime(PageLock);
        yield return Hold(2, key);
        yield return Hold(2);
    }

    protected static T Private<T>(object from, string field) => (T)from.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(from);

    /// <summary>Поле розмови в шинку.</summary>
    protected TavernScreen Talk => Private<TavernScreen>(game, "tavernScreen");

    /// <summary>Збереження, в якому вдома вже стільки жарин; п'ять — історію пройдено.</summary>
    protected static SaveData Stage(int stage) => new SaveData
    {
        nights = 4, embers = Biomes.All.Select((_, i) => i < stage).ToArray(), memories = Mathf.Min(4, stage), finished = stage > 4, endingSeen = stage > 4
    };

    /// <summary>Усе, що будь-коли кажуть у шинку, крім привітань за підсумками ночі.</summary>
    protected static IEnumerable<(string who, string text)> EveryLine()
    {
        var lines = new List<(string who, string text)>(Tales.Welcome(new SaveData(), null, HeroId.Lamplighter));
        for (int stage = 0; stage <= 5; stage++)
        {
            var save = Stage(stage);
            foreach (var hero in Defs.Heroes)
            {
                lines.Add(Tales.Friend(hero.id, save));
                lines.AddRange(Tales.Welcome(save, null, hero.id));
            }
            for (int i = 0; i < 7; i++) lines.Add(Tales.Villager(i, save));
            lines.AddRange(Tales.KobzarStory[stage].Select(text => (Tales.Bard, text)));
        }
        lines.AddRange(Tales.Kobzar.Select(text => (Tales.Bard, text)));
        return lines.Distinct();
    }

    /// <summary>Чекає, доки екран повністю проявиться (він живе за справжнім часом).</summary>
    protected IEnumerator Settle()
    {
        float until = Time.realtimeSinceStartup + 0.5f;
        while (Time.realtimeSinceStartup < until) yield return Hold(1);
    }

    protected IEnumerator Hold(int frames, params Key[] keys)
    {
        for (int i = 0; i < frames; i++)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
            yield return null;
        }
    }

    protected static void Finger(Touchscreen screen, int id, UnityEngine.InputSystem.TouchPhase phase, Vector2 position) =>
        InputSystem.QueueStateEvent(screen, new TouchState { touchId = id, phase = phase, position = position, pressure = 1f });

    protected static IEnumerator Pad(Gamepad pad, int frames, Vector2 stick = default, params GamepadButton[] buttons)
    {
        for (int i = 0; i < frames; i++)
        {
            var state = new GamepadState { leftStick = stick };
            foreach (var button in buttons) state = state.WithButton(button);
            InputSystem.QueueStateEvent(pad, state);
            yield return null;
        }
    }
}

/// <summary>Грає у справжній сцені: віртуальною клавіатурою або ботом.</summary>
public class NightTests : SceneTests
{
    [UnityTest]
    public IEnumerator FirstLaunchAsksForLanguageOnce()
    {
        File.Delete(SaveData.FilePath);
        yield return SceneManager.LoadSceneAsync("Main");
        game = GameObject.Find("Game").GetComponent<Game>();
        yield return Hold(3);
        Assert.IsTrue(IsOpen("Languages"));
        Assert.IsFalse(IsOpen("Menu"));
        string first = L.Current.code;
        // Стрілкою до сусідньої мови й Enter.
        yield return Hold(2, L.IndexOf(first) % 3 == 2 ? Key.LeftArrow : Key.RightArrow);
        yield return Hold(2);
        yield return Hold(2, Key.Enter);
        yield return Hold(3);
        Assert.IsTrue(IsOpen("Menu"));
        Assert.AreEqual(GameState.Menu, game.State, "Те саме натискання не відкрило шинок");
        Assert.AreNotEqual(first, L.Current.code);
        string chosen = L.Current.code;
        Assert.AreEqual(chosen, SaveData.Load().options.language);

        yield return SceneManager.LoadSceneAsync("Main");
        game = GameObject.Find("Game").GetComponent<Game>();
        yield return Hold(3);
        Assert.IsFalse(IsOpen("Languages"), "Вдруге не питає");
        Assert.AreEqual(chosen, L.Current.code);
        game.OpenLanguages();
        yield return Settle();
        Snapshot.Take(game, "Logs/Shots/lang/choose.jpg");
        Snapshot.Take(game, "Logs/Shots/lang/choose-narrow.jpg", 1000, 860);
        yield return Hold(1, Key.Escape);
        yield return Hold(2);
        Assert.IsTrue(IsOpen("Menu"));
    }

    [UnityTest]
    public IEnumerator HeroWalksFromTavernIntoNightDashesAndPauses()
    {
        Assert.AreEqual(GameState.Menu, game.State);
        yield return Hold(5);
        yield return Hold(2, Key.Enter);
        yield return Hold(3);
        Assert.AreEqual(GameState.Tavern, game.State, "Enter натискає «До шинку»");

        // Шинкар зустрічає словом: гортаємо тією самою кнопкою, хоч і стоїмо посеред кімнати.
        Assert.IsNull(game.Tavern.Near);
        for (int i = 0; i < 8 && Talk.Unfinished; i++) { yield return Hold(1, Key.E); yield return Hold(1); }
        Assert.IsFalse(Talk.Unfinished);

        // Пішки до дверей праворуч.
        for (int i = 0; i < 60 * 8 && game.Tavern.Near?.id != StationId.Door; i++)
        {
            var to = Tavern.Stations[(int)StationId.Door].spot - new Vector2(game.Tavern.Position.x, game.Tavern.Position.z);
            var keys = new List<Key>();
            if (Mathf.Abs(to.x) > 0.3f) keys.Add(to.x > 0f ? Key.D : Key.A);
            if (Mathf.Abs(to.y) > 0.3f) keys.Add(to.y > 0f ? Key.W : Key.S);
            yield return Hold(1, keys.ToArray());
        }
        Assert.AreEqual(StationId.Door, game.Tavern.Near?.id, "Герой дійшов до дверей");
        yield return Hold(1);
        yield return Hold(1, Key.E);
        yield return Hold(2);
        Assert.IsTrue(IsOpen("Expedition"), "E відчиняє двері");
        yield return Hold(1, Key.Escape);
        yield return Hold(3);
        Assert.AreEqual(GameState.Tavern, game.State, "Esc закриває екран, а не шинок");
        Assert.IsFalse(IsOpen("Expedition"));
        yield return Hold(1, Key.E);
        yield return new WaitForSecondsRealtime(0.3f);
        yield return Hold(2, Key.Enter);
        yield return Hold(2);
        Assert.AreEqual(GameState.Playing, game.State, "Enter натискає «Вирушити в ніч»");
        Assert.IsNull(game.Tavern);

        float x = game.Run.hero.Position.x;
        yield return Hold(30, Key.D);
        Assert.Greater(game.Run.hero.Position.x, x + 1.5f);
        yield return Hold(1, Key.D, Key.Space);
        yield return Hold(1, Key.D);
        Assert.Less(game.Run.hero.DashCharge, 1f);

        yield return Hold(1, Key.Escape);
        yield return Hold(1);
        Assert.AreEqual(GameState.Paused, game.State);
        float time = game.Run.Time;
        yield return Hold(20, Key.D);
        Assert.AreEqual(time, game.Run.Time);
        yield return Hold(1, Key.Escape);
        yield return Hold(1);
        Assert.AreEqual(GameState.Playing, game.State);
    }

    [UnityTest]
    public IEnumerator LevelUpOffersCardsAndNumberKeyPicksOne()
    {
        game.StartRun();
        game.Run.GainXp(game.Run.XpNeeded);
        yield return Hold(2);
        Assert.AreEqual(GameState.Choosing, game.State);
        Assert.AreEqual(3, game.Offers.Count);
        var offer = game.Offers[1];
        yield return Hold(1, Key.Digit2);
        yield return Hold(2);
        Assert.AreEqual(GameState.Playing, game.State);
        int level = offer.type == OfferType.Passive ? game.Run.loadout.Passive((PassiveId)offer.id) : game.Run.loadout.Weapon((WeaponId)offer.id);
        Assert.AreEqual(offer.level, level);
    }

    [UnityTest]
    public IEnumerator EveryWeaponKillsOnAllLevels()
    {
        foreach (var def in Defs.Weapons)
            foreach (bool evolved in new[] { false, true })
            {
                game.StartRun();
                var run = game.Run;
                // Лишаємо тільки потрібну зброю: стартова шкоди не завдасть, бо рахуємо окремо.
                int levels = evolved ? Defs.MaxWeaponLevel : 1;
                while (run.loadout.Weapon(def.id) < levels) run.loadout.AddWeapon(def.id);
                if (evolved) run.loadout.Evolve(def.id);
                run.weapons.OnLoadoutChanged();
                for (int i = 0; i < 24; i++) run.enemies.Spawn(EnemyKind.Upyr, run.OnCircle(run.hero.Position, 3f));
                for (int i = 0; i < 60 * 8 && run.damageBy[(int)def.id] <= 0f; i++)
                {
                    run.hero.Protect(1f);
                    run.Tick(default, Dt);
                }
                Assert.Greater(run.damageBy[(int)def.id], 0f, $"{def.name}, пробуджена: {evolved}");
                yield return null;
            }
    }

    [UnityTest]
    public IEnumerator BeaconLightsWhenHeroStaysNear()
    {
        game.StartRun();
        var run = game.Run;
        var beacon = run.beacons.All.OrderBy(b => b.position.magnitude).First();
        for (int i = 0; i < 60 * 30 && !beacon.lit; i++)
        {
            run.hero.Protect(1f);
            var to = beacon.position - run.hero.Position;
            run.Tick(new HeroCommand { move = to.magnitude > 1.5f ? new Vector2(to.x, to.z).normalized : Vector2.zero }, Dt);
        }
        Assert.IsTrue(beacon.lit);
        Assert.AreEqual(1, run.beacons.LitCount);
        yield return null;
    }

    [UnityTest]
    public IEnumerator DeathShowsResultsAndBanksCoinsOnce()
    {
        game.StartRun();
        var run = game.Run;
        run.GainCoins(40);
        for (int i = 0; i < 400 && run.Outcome == Outcome.None; i++) { run.hero.Hurt(50f); run.Tick(default, Dt); }
        Assert.AreEqual(Outcome.Dead, run.Outcome);
        yield return Hold(60 * 3);
        Assert.AreEqual(GameState.Results, game.State);
        var overlay = game.Canvas.GetComponentsInChildren<UnityEngine.UI.Image>(true).First(i => i.name == "Hurt");
        Assert.Less(overlay.color.a, 0.01f, "Червоний спалах згас");
        Assert.AreEqual(run.Coins, game.Save.coins);
        Assert.AreEqual(1, game.Save.nights);
        Assert.AreEqual(run.Coins, SaveData.Load().coins, "Збережено на диск");
        game.OpenMenu();
        yield return Hold(3);
        Assert.AreEqual(run.Coins, game.Save.coins);
    }

    [UnityTest]
    public IEnumerator KillingViyBringsDawn()
    {
        game.StartRun();
        var run = game.Run;
        var viy = run.enemies.Spawn(EnemyKind.Viy, new Vector3(0f, 0f, 8f));
        run.Tick(default, Dt);
        run.enemies.HurtAround(viy.position, 3f, 100000f, 0f);
        Assert.AreEqual(Outcome.Won, run.Outcome);
        yield return Hold(60 * 7);
        Assert.AreEqual(GameState.Results, game.State);
        Assert.AreEqual(1, game.Save.wins);
        Assert.AreEqual(1, game.Save.darknessOpen, "Перемога відкриває темнішу ніч");
    }

    [UnityTest]
    public IEnumerator EndlessNightGoesPastDawnWithEverySkill()
    {
        game.Save.options.autoPick = true;
        game.ApplySettings();
        game.StartEndless();
        var run = game.Run;
        run.GainXp(400000);
        float reached = 0f;
        for (int i = 0; i < 30 * 700 && run.Time < 660f; i++)
        {
            run.hero.Protect(1f);
            game.Step(default, 1f / 30f);
            reached = run.Time;
            if (i % 3000 == 0) yield return null;
        }
        Assert.GreaterOrEqual(reached, 660f, "Світанку немає, ніч триває");
        Assert.AreEqual(Outcome.None, run.Outcome);
        Assert.AreEqual(Defs.Weapons.Length, run.loadout.WeaponOrder.Count);
        Assert.IsTrue(run.loadout.WeaponOrder.Any(w => run.loadout.Weapon(w) > Defs.MaxWeaponLevel));
        Assert.Greater(run.BossesKilled, 3);
        run.hero.Protect(0f);
        game.GiveUp();
        Assert.Greater(game.Save.endlessTime, 600f);
        Assert.AreEqual(0, game.Save.wins);
        yield return null;
    }

    [UnityTest]
    public IEnumerator ChallengeRewardsOnlyFirstVictory()
    {
        var challenge = Challenges.All.First(c => c.id == "nodash");
        game.Save.meta[(int)MetaId.Health] = 5;
        for (int attempt = 0; attempt < 2; attempt++)
        {
            int before = game.Save.coins;
            game.StartChallenge(challenge);
            var run = game.Run;
            Assert.AreEqual(100f, run.Stats.maxHp, "Хата не допомагає");
            float x = run.hero.Position.x;
            run.Tick(new HeroCommand { dash = true }, Dt);
            Assert.IsFalse(run.hero.IsDashing, "Ривок вимкнено");
            for (int i = 0; i < 30 * 320 && run.Outcome == Outcome.None; i++)
            {
                run.hero.Protect(1f);
                if (game.State == GameState.Choosing) game.ChooseOffer(0);
                else game.Step(default, 1f / 30f);
            }
            Assert.AreEqual(Outcome.Won, run.Outcome);
            Assert.AreEqual(attempt == 0 ? challenge.reward : 0, game.ChallengeReward);
            Assert.AreEqual(before + run.Coins + game.ChallengeReward, game.Save.coins);
            yield return null;
        }
        Assert.AreEqual(1, game.Save.challenges.Count);
        Assert.AreEqual(0, game.Save.wins, "Виклик не рахується за світанок");
    }

    [UnityTest]
    public IEnumerator TimedChallengeFailsWhenTimeRunsOut()
    {
        game.StartChallenge(Challenges.All.First(c => c.id == "lanterns"));
        var run = game.Run;
        for (int i = 0; i < 30 * 200 && run.Outcome == Outcome.None; i++)
        {
            run.hero.Protect(1f);
            if (game.State == GameState.Choosing) game.ChooseOffer(0);
            else game.Step(default, 1f / 30f);
        }
        Assert.AreEqual(Outcome.Dead, run.Outcome);
        Assert.IsTrue(run.TimedOut);
        yield return null;
    }

    [UnityTest]
    public IEnumerator NoUkrainianLeftInEnglishGame()
    {
        game.Save.darknessOpen = 2;
        game.Save.nights = 3;
        game.Save.endlessTime = 90f;
        while (L.Current.code != "en") { game.NextLanguage(); yield return Hold(1); }
        yield return Hold(2);
        CheckEnglish("меню");
        for (int i = 0; i < 3; i++) { game.CycleHero(1); game.ChangeDarkness(1); CheckEnglish("герой " + i); }
        game.OpenSettings(); CheckEnglish("налаштування", true);
        game.OpenMenu();
        for (int i = 0; i < Defs.Enemies.Length; i += 2) game.Save.slain[i] = 5;
        game.Save.worlds[1] = true;
        game.Save.coins = 1000;
        game.OpenTavern();
        foreach (var station in Tavern.Stations)
        {
            game.Visit(station);
            // Шинкар спершу договорює, що почав, а вже потім торгує.
            for (int i = 0; i < 9 && station.id == StationId.Barkeep && !IsOpen("Shop"); i++) game.Visit(station);
            yield return Hold(3);
            CheckEnglish(station.id.ToString());
            if (station.id == StationId.Stove) { game.OrderMeal(MealId.Honey); CheckEnglish("страва"); }
            game.CloseScreen();
            yield return Hold(2);
        }
        for (int i = 0; i < Tales.Kobzar.Length * 2; i++) { game.Visit(Tavern.Stations[(int)StationId.Kobzar]); yield return Hold(2); CheckEnglish("байка " + i); }

        // Уся оповідь: репліки до останньої літери, спогади й обидва фінали.
        foreach (var (who, text) in EveryLine())
        {
            Talk.Say((who, text));
            Talk.Hurry(who);
            yield return Hold(1);
            CheckEnglish(who);
        }
        foreach (int rescued in new[] { 0, 5 })
        {
            game.OpenMenu();
            for (int i = 0; i < 4; i++) game.Save.embers[i] = true;
            game.Save.memories = rescued == 0 ? 0 : 4;
            game.Save.rescued = rescued;
            game.Save.finished = true;
            game.Save.endingSeen = false;
            game.OpenTavern();
            for (int i = 0; i < 8 && game.State != GameState.Tavern; i++) { CheckEnglish("сторінка " + i); yield return TurnPage(); }
            Assert.AreEqual(GameState.Tavern, game.State);
        }
        foreach (int viy in new[] { 3, 4 })
        {
            game.OpenMenu();
            for (int i = 0; i < 4; i++) game.Save.embers[i] = i < viy;
            game.StartRun();
            game.Run.Finish(Outcome.Won);
            for (int i = 0; i < 60 * 7 && game.State == GameState.Playing; i++) { yield return null; if (i % 30 == 0) CheckEnglish("ранок"); }
            CheckEnglish("підсумки ранку");
            game.OpenTavern();
            Talk.Hurry(Tales.Host);
            yield return Hold(1);
            CheckEnglish("привітання");
        }

        foreach (var challenge in Challenges.All)
        {
            game.StartChallenge(challenge);
            var run = game.Run;
            for (int i = 0; i < 30 * 200 && run.Outcome == Outcome.None; i++)
            {
                run.hero.Protect(1f);
                if (game.State == GameState.Choosing)
                {
                    CheckEnglish("картки");
                    game.ChooseOffer(i % 3);
                }
                else game.Step(default, 1f / 30f);
                if (i % 200 == 0) { yield return Hold(1); if (game.State != GameState.Choosing) CheckEnglish(challenge.id); }
            }
            game.GiveUp();
            yield return Hold(1);
            CheckEnglish("підсумки");
        }
        game.StartEndless();
        yield return Hold(3);
        game.Pause();
        CheckEnglish("пауза");
    }

    [UnityTest]
    public IEnumerator GateOpensByLanternsAndLeadsToAnotherWorld()
    {
        game.StartRun();
        var run = game.Run;
        var from = run.world.Biome;
        Assert.IsFalse(run.gate.IsOpen);
        foreach (var beacon in run.beacons.All.Take(run.rules.gateLanterns).ToList())
        {
            run.hero.Arrive(beacon.position + (Vector3.zero - beacon.position).normalized);
            for (int i = 0; i < 60 * 4 && !beacon.lit; i++) { run.hero.Protect(1f); run.Tick(default, Dt); }
            Assert.IsTrue(beacon.lit);
        }
        for (int i = 0; i < 5; i++) run.Tick(default, Dt);
        Assert.IsTrue(run.gate.IsUsable, "Три ліхтарі відчиняють браму");

        var to = run.gate.Destination;
        int level = run.Level, chests = run.PendingChests;
        run.hero.Arrive(run.gate.Position);
        for (int i = 0; i < 120 && run.Crossings == 0; i++) { run.hero.Protect(1f); run.Tick(default, Dt); }
        Assert.AreEqual(1, run.Crossings);
        Assert.AreEqual(to, run.world.Biome);
        Assert.AreNotEqual(from, to);
        Assert.IsFalse(run.gate.IsOpen, "Нова брама ще спить");
        Assert.AreEqual(0, run.beacons.LitCount);
        Assert.AreEqual(run.rules.gateLanterns, run.TotalLit);
        run.hero.Arrive(new Vector3(2.4f, 0f, -1.4f));
        for (int i = 0; i < 60; i++) { run.hero.Protect(1f); run.Tick(default, Dt); }
        Assert.Greater(run.PendingChests, chests, "За перехід — скриня біля вогнища");
        Assert.GreaterOrEqual(run.Level, level);
        Assert.IsFalse(run.visited.Contains(run.gate.Destination), "Спершу ведуть туди, де ще не були");
        yield return Hold(3);
        game.GiveUp();
        Assert.IsTrue(game.Save.IsOpen(to), "Світ відкрито для наступних ночей");
        Assert.IsNotEmpty(game.FoundWorlds);
        Assert.IsTrue(SaveData.Load().IsOpen(to));
        game.OpenTavern();
        game.ChooseWorld(to);
        game.StartRun();
        Assert.AreEqual(to, game.Run.world.Biome);
    }

    [UnityTest]
    public IEnumerator BossHoldsGateShutAndItsDeathOpensIt()
    {
        game.StartRun();
        var run = game.Run;
        var boss = run.enemies.Spawn(EnemyKind.Zmii, new Vector3(0f, 0f, 9f));
        run.Tick(default, Dt);
        Assert.IsFalse(run.gate.IsUsable);
        run.enemies.HurtAround(boss.position, 3f, 1000000f, 0f);
        for (int i = 0; i < 5; i++) { run.hero.Protect(1f); run.Tick(default, Dt); }
        Assert.IsTrue(run.gate.IsUsable);
        yield return null;
    }

    /// <summary>Навіть у люті вогонь іде лише туди, куди дивляться три голови: за спиною безпечно.</summary>
    [UnityTest]
    public IEnumerator SharkanBreathesOnlyWhereItsHeadsLook()
    {
        game.StartRun();
        var run = game.Run;
        var boss = run.enemies.Spawn(EnemyKind.Zmii, new Vector3(0f, 0f, 6f));
        boss.hp = boss.maxHp * 0.4f;
        for (int i = 0; i < 60 * 5 && boss.state != 3; i++) { run.hero.Protect(1f); run.Tick(default, Dt); }
        Assert.AreEqual(3, boss.state, "Набирає вогню");
        foreach (float angle in new[] { 0f, -52f, 52f })
            Assert.IsTrue(run.enemies.WillStrike(boss.position + Quaternion.Euler(0f, angle, 0f) * boss.dir * 6f), angle.ToString());
        Assert.IsFalse(run.enemies.WillStrike(boss.position - boss.dir * 6f), "Позаду вогню немає");
        yield return null;
    }

    [UnityTest]
    public IEnumerator DebuffsHurtFreezeAndFadeInLight()
    {
        game.StartRun();
        var run = game.Run;
        var debuffs = run.hero.debuffs;
        // Якнайдалі від ліхтарів, бо поруч вони засвітяться самі.
        var dark = Enumerable.Range(0, 36).Select(i => run.world.Resolve(Quaternion.Euler(0f, i * 10f, 0f) * Vector3.forward * 11f, Hero.Radius))
            .OrderByDescending(p => run.world.BeaconSpots.Min(b => Vector3.Distance(b, p))).First();
        void Dark() { run.hero.Arrive(dark); run.enemies.VanishAll(); }

        Dark();
        float hp = run.hero.Hp;
        for (int i = 0; i < 4; i++) debuffs.Apply(DebuffId.Poison);
        for (int i = 0; i < 60; i++) { run.enemies.VanishAll(); run.Tick(default, Dt); }
        Assert.Less(run.hero.Hp, hp - 2f, "Отрута відбирає здоров'я");
        for (int i = 0; i < 60 * 120; i++) { debuffs.Apply(DebuffId.Poison); run.enemies.VanishAll(); run.hero.debuffs.Tick(Dt); }
        Assert.Greater(run.hero.Hp, 0f, "Сама отрута не вбиває");
        Assert.AreEqual(Outcome.None, run.Outcome);
        run.hero.Heal(1000f);

        Dark();
        debuffs.Apply(DebuffId.Chill, 4);
        Assert.IsFalse(debuffs.IsFrozen);
        debuffs.Apply(DebuffId.Chill);
        Assert.IsTrue(debuffs.IsFrozen, "П'ятий доторк заморожує");
        var stuck = run.hero.Position;
        for (int i = 0; i < 20; i++) { run.enemies.VanishAll(); run.Tick(new HeroCommand { move = Vector2.right, dash = true }, Dt); }
        Assert.AreEqual(0f, Vector3.Distance(stuck, run.hero.Position), 0.3f);
        for (int i = 0; i < 60; i++) { run.enemies.VanishAll(); run.Tick(default, Dt); }
        Assert.IsFalse(debuffs.IsFrozen);

        Dark();
        debuffs.Apply(DebuffId.Burn);
        run.Tick(new HeroCommand { move = Vector2.right, dash = true }, Dt);
        Assert.IsFalse(debuffs.Has(DebuffId.Burn), "Ривок збиває полум'я");

        Dark();
        debuffs.Apply(DebuffId.Curse);
        for (int i = 0; i < 90; i++) { run.enemies.VanishAll(); run.Tick(default, Dt); }
        Assert.IsTrue(debuffs.Has(DebuffId.Curse));
        run.hero.Arrive(new Vector3(0f, 0f, -2f));
        debuffs.Apply(DebuffId.Curse);
        for (int i = 0; i < 90; i++) { run.enemies.VanishAll(); run.Tick(default, Dt); }
        Assert.IsFalse(debuffs.Has(DebuffId.Curse), "Біля вогнища чари минають швидко");
        yield return null;
    }

    /// <summary>Світить ліхтар, стоячи поруч, без ворогів.</summary>
    static void Light(Run run, Beacons.Beacon beacon)
    {
        run.hero.Arrive(beacon.position - beacon.position.normalized * 1.2f);
        for (int i = 0; i < 60 * 4 && !beacon.lit; i++) { run.enemies.VanishAll(); run.Tick(default, Dt); }
        Assert.IsTrue(beacon.lit);
    }

    [UnityTest]
    public IEnumerator LanternsBurnOutRefillAndAttractMoths()
    {
        game.StartRun();
        var run = game.Run;
        var beacon = run.beacons.All[0];
        Light(run, beacon);
        run.hero.Arrive(Vector3.back * 2f);
        for (int i = 0; i < 60 * 30; i++) { run.enemies.VanishAll(); run.Tick(default, Dt); }
        Assert.Less(beacon.fuel, 0.75f, "Олія вигоряє");
        run.hero.Arrive(beacon.position - beacon.position.normalized * 1.2f);
        for (int i = 0; i < 60 * 2; i++) { run.enemies.VanishAll(); run.Tick(default, Dt); }
        Assert.Greater(beacon.fuel, 0.95f, "Поруч із героєм олія доливається");

        // Одна нетля гасить набагато швидше, ніж ліхтар догоряє сам.
        run.enemies.VanishAll();
        run.hero.Arrive(-beacon.position * 0.6f);
        var moth = run.enemies.Spawn(EnemyKind.Moth, beacon.position + Vector3.right * 4f);
        Assert.AreSame(beacon, moth.prey);
        for (int i = 0; i < 60 * 25 && beacon.lit; i++) { run.hero.Protect(1f); beacon.Drain(0f); run.Tick(default, Dt); }
        Assert.IsFalse(beacon.lit, "Нетля загасила");
        Assert.AreEqual(0, run.beacons.LitCount);

        int total = run.TotalLit;
        Light(run, beacon);
        Assert.AreEqual(total, run.TotalLit, "Повторне засвічення не дає нагороди");
        yield return null;
    }

    [UnityTest]
    public IEnumerator FullGlowGivesEmberAndKeepsLanternsBurning()
    {
        game.StartRun();
        var run = game.Run;
        foreach (var beacon in run.beacons.All) Light(run, beacon);
        for (int i = 0; i < 60 * 90 && !run.beacons.Kindled; i++)
        {
            foreach (var beacon in run.beacons.All) if (beacon.lit) beacon.fuel = 1f;
            run.enemies.VanishAll();
            run.Tick(default, Dt);
        }
        Assert.IsTrue(run.beacons.Kindled);
        CollectionAssert.AreEqual(new[] { BiomeId.Forest }, run.Embers);
        int lit = run.beacons.LitCount;
        for (int i = 0; i < 60 * 100; i++) { run.enemies.VanishAll(); run.Tick(default, Dt); }
        Assert.AreEqual(lit, run.beacons.LitCount, "Після жарини ліхтарі не гаснуть");
        game.GiveUp();
        Assert.IsTrue(SaveData.Load().embers[0], "Жарина лишається й після поразки");
        yield return null;
    }

    [UnityTest]
    public IEnumerator StrayFollowsHeroToLightAndMovesToTavern()
    {
        game.StartRun();
        var run = game.Run;
        for (int i = 0; i < 60 * 60 && !run.strays.Position.HasValue; i++) { run.enemies.VanishAll(); run.Tick(default, Dt); }
        Assert.IsTrue(run.strays.Position.HasValue, "Хтось заблукав");
        run.hero.Arrive(run.strays.Position.Value + Vector3.forward);
        for (int i = 0; i < 60 * 30 && run.Rescued == 0; i++)
        {
            run.enemies.VanishAll();
            var to = -run.hero.Position;
            run.Tick(new HeroCommand { move = to.magnitude > 1f ? new Vector2(to.x, to.z).normalized : Vector2.zero }, Dt);
        }
        Assert.AreEqual(1, run.Rescued, "Доведено до вогнища");
        Assert.IsFalse(run.strays.Position.HasValue);
        game.GiveUp();
        Assert.AreEqual(1, game.Save.rescued);
        game.OpenTavern();
        yield return Hold(3);
        Assert.AreEqual(GameState.Tavern, game.State);
    }

    [UnityTest]
    public IEnumerator AllEmbersAndViyBringTheEnding()
    {
        for (int i = 1; i < 4; i++) game.Save.embers[i] = true;
        // Спогади перед фіналом перевіряє StoryTests, тут вони вже показані.
        game.Save.memories = 4;
        for (int attempt = 0; attempt < 2; attempt++)
        {
            game.StartRun();
            var run = game.Run;
            if (attempt == 0) run.TakeEmber();
            var viy = run.enemies.Spawn(EnemyKind.Viy, new Vector3(0f, 0f, 8f));
            run.Tick(default, Dt);
            run.enemies.HurtAround(viy.position, 3f, 1000000f, 0f);
            Assert.AreEqual(Outcome.Won, run.Outcome);
            yield return Hold(60 * 7);
            Assert.AreEqual(GameState.Results, game.State);
            Assert.AreEqual(attempt == 0, IsOpen("Ending"), "Фінал показано рівно раз");
            if (attempt == 0) { game.CloseEnding(); Assert.IsTrue(IsOpen("Results")); }
        }
        Assert.IsTrue(SaveData.Load().finished);
    }

    [UnityTest]
    public IEnumerator ChallengeLanternsNeverBurnOut()
    {
        game.StartChallenge(Challenges.All.First(c => c.id == "nodash"));
        var run = game.Run;
        Light(run, run.beacons.All[0]);
        for (int i = 0; i < 60 * 120; i++) { run.enemies.VanishAll(); run.Tick(default, Dt); }
        Assert.AreEqual(1, run.beacons.LitCount);
        Assert.AreEqual(0f, run.beacons.Glow);
        Assert.IsFalse(run.strays.Position.HasValue);
        yield return null;
    }

    /// <summary>Кожен світ по дві хвилини, з усіма мешканцями й босами разом.</summary>
    [UnityTest]
    public IEnumerator EveryWorldAndCreatureWorks()
    {
        foreach (var biome in Biomes.All)
        {
            game.Save.worlds[(int)biome.id] = true;
            game.Save.startWorld = (int)biome.id;
            game.StartRun();
            var run = game.Run;
            Assert.AreEqual(biome.id, run.world.Biome);
            Assert.AreEqual(6, run.beacons.All.Count);
            Assert.Greater(run.world.GateSpot.magnitude, 20f, "Для брами знайшлося місце");
            foreach (var spot in run.world.BeaconSpots.Append(run.world.GateSpot).Append(Vector3.zero)) Assert.AreEqual(HazardKind.None, run.world.HazardAt(spot));
            foreach (var kind in biome.spawns.Select(s => s.kind).Append(biome.firstBoss).Append(biome.secondBoss).Distinct())
                run.enemies.Spawn(kind, run.OnCircle(run.hero.Position, 9f));
            var bot = new Bot(4, 0.2f, true) { Travels = false };
            var seen = new HashSet<DebuffId>();
            for (int i = 0; i < 30 * 120 && run.Outcome == Outcome.None; i++)
            {
                run.hero.Heal(100f);
                if (game.State == GameState.Choosing) { game.ChooseOffer(0); continue; }
                game.Step(bot.Think(run, 1f / 30f), 1f / 30f);
                foreach (var debuff in Debuffs.All) if (run.hero.debuffs.Has(debuff.id)) seen.Add(debuff.id);
                if (i % 120 == 0) yield return null;
            }
            Assert.Greater(run.Kills, 20, biome.id.ToString());
            if (biome.id != BiomeId.Forest) Assert.IsNotEmpty(seen, $"{biome.id}: місцеві накладають чари");
        }
    }

    [UnityTest]
    public IEnumerator MealWorksForOneNightAndNotInChallenges()
    {
        game.Save.coins = 200;
        game.OpenTavern();
        game.OrderMeal(MealId.Borshch);
        Assert.AreEqual(200 - Defs.Of(MealId.Borshch).price, game.Save.coins);
        game.StartChallenge(Challenges.All.First(c => c.id == "nodash"));
        Assert.AreEqual(100f, game.Run.Stats.maxHp);
        Assert.AreEqual((int)MealId.Borshch, game.Save.meal, "Виклик страви не з'їдає");
        game.StartRun();
        Assert.AreEqual(125f, game.Run.Stats.maxHp, 0.01f);
        Assert.AreEqual((int)MealId.None, game.Save.meal);
        game.StartRun();
        Assert.AreEqual(100f, game.Run.Stats.maxHp, 0.01f);
        yield return null;
    }

    [UnityTest]
    public IEnumerator TavernStationsAreReachableAndHeroesSwap()
    {
        game.Save.coins = 5000;
        game.OpenTavern();
        yield return Hold(2);
        foreach (var station in Tavern.Stations)
        {
            var spot = new Vector3(station.spot.x, 0f, station.spot.y);
            Assert.AreEqual(0f, Vector3.Distance(spot, Tavern.Resolve(spot)), 0.01f, station.id.ToString());
            game.Tavern.GoTo(station);
            Assert.AreEqual(station, game.Tavern.Near, station.id.ToString());
        }
        game.PickHero(HeroId.Molfar);
        Assert.AreEqual(HeroId.Molfar, game.SelectedHero);
        Assert.IsTrue(game.Save.heroes[(int)HeroId.Molfar]);
        game.OpenMenu();
        yield return Hold(3);
        Assert.IsNull(game.Tavern);
        Assert.AreEqual(1, Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude).Count(l => l.type == LightType.Directional));
        Assert.IsEmpty(Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).Where(t => t.name.StartsWith("Tavern(")), "Шинок прибрано");
    }

    void CheckEnglish(string where, bool hidden = false)
    {
        foreach (var text in game.Canvas.GetComponentsInChildren<UnityEngine.UI.Text>(hidden))
            if (text.text != "Українська") Assert.IsFalse(Regex.IsMatch(text.text, "[А-Яа-яІіЇїЄєҐґ]"), $"{where}: {text.name} = {text.text}");
    }

    [UnityTest]
    public IEnumerator LanguageSwitchKeepsNightRunning()
    {
        game.StartRun();
        yield return Hold(30);
        var run = game.Run;
        game.Pause();
        game.OpenSettings();
        string before = L.Current.code;
        game.StepLanguage(1);
        yield return Hold(2);
        Assert.AreNotEqual(before, L.Current.code);
        Assert.AreSame(run, game.Run);
        Assert.AreEqual(GameState.Paused, game.State);
        Assert.AreEqual(1, UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include).Count(c => c.name == "Canvas"));
        yield return Hold(1, Key.Escape);
        yield return Hold(1);
        yield return Hold(1, Key.Escape);
        yield return Hold(1);
        Assert.AreEqual(GameState.Playing, game.State);
        Assert.AreEqual(L.Current.code, SaveData.Load().options.language);
    }

    [UnityTest]
    public IEnumerator GamepadPlaysWholeLoopWithoutKeyboard()
    {
        InputSystem.RemoveDevice(keyboard);
        var pad = InputSystem.AddDevice<Gamepad>();
        try
        {
            yield return Pad(pad, 3);
            // Шинок: бічними кнопками до дошки викликів, назад кнопкою B.
            yield return Pad(pad, 2, default, GamepadButton.South);
            Assert.AreEqual(ControlScheme.Gamepad, game.Input.Scheme);
            yield return Pad(pad, 3);
            Assert.AreEqual(GameState.Tavern, game.State);
            for (int i = 0; i < 8 && Talk.Unfinished; i++) { yield return Pad(pad, 1, default, GamepadButton.South); yield return Pad(pad, 2); }
            Assert.IsFalse(Talk.Unfinished, "A гортає розмову");
            for (int i = 0; i < Tavern.Stations.Length && game.Tavern.Near?.id != StationId.Board; i++)
            {
                yield return Pad(pad, 1, default, GamepadButton.RightShoulder);
                yield return Pad(pad, 2);
            }
            Assert.AreEqual(StationId.Board, game.Tavern.Near?.id);
            yield return Pad(pad, 2, default, GamepadButton.South);
            yield return Pad(pad, 2);
            Assert.IsTrue(IsOpen("Challenges"), "Відкрито виклики");
            Assert.AreEqual(GameState.Tavern, game.State, "Те саме натискання нічого не запустило");
            yield return Pad(pad, 2, default, GamepadButton.East);
            yield return Pad(pad, 3);
            Assert.IsFalse(IsOpen("Challenges"), "B повертає в шинок");
            Assert.AreEqual(GameState.Tavern, game.State);
            game.Tavern.GoTo(Tavern.Stations[(int)StationId.Door]);
            yield return Pad(pad, 2, default, GamepadButton.South);
            yield return Pad(pad, 2);
            Assert.IsTrue(IsOpen("Expedition"));
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Pad(pad, 2, default, GamepadButton.South);
            yield return Pad(pad, 3);
            Assert.AreEqual(GameState.Playing, game.State);
            Assert.AreEqual(1f, game.Run.hero.DashCharge, "Старт кнопкою A не робить ривка");
            Assert.AreEqual("A", game.Input.Prompt(KeySlot.Dash));
            float x = game.Run.hero.Position.x;
            yield return Pad(pad, 30, Vector2.right);
            Assert.Greater(game.Run.hero.Position.x, x + 1.5f);
            yield return Pad(pad, 2, Vector2.right, GamepadButton.South);
            Assert.Less(game.Run.hero.DashCharge, 1f, "A — ривок");

            // Картка: перша мить захищена від випадкового натискання.
            game.Run.GainXp(game.Run.XpNeeded);
            yield return Pad(pad, 2);
            Assert.AreEqual(GameState.Choosing, game.State);
            yield return Pad(pad, 1, default, GamepadButton.South);
            yield return Pad(pad, 1);
            Assert.AreEqual(GameState.Choosing, game.State, "Випадкове A не обирає картку");
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Pad(pad, 2, default, GamepadButton.DpadRight);
            yield return Pad(pad, 2);
            yield return Pad(pad, 2, default, GamepadButton.South);
            yield return Pad(pad, 2);
            Assert.AreEqual(GameState.Playing, game.State);

            yield return Pad(pad, 2, default, GamepadButton.Start);
            yield return Pad(pad, 2);
            Assert.AreEqual(GameState.Paused, game.State);
            yield return Pad(pad, 2, default, GamepadButton.East);
            yield return Pad(pad, 2);
            Assert.AreEqual(GameState.Playing, game.State);
        }
        finally
        {
            InputSystem.RemoveDevice(pad);
            keyboard = InputSystem.AddDevice<Keyboard>();
        }
    }

    [UnityTest]
    public IEnumerator TouchMovesDashesAndPauses()
    {
        var screen = InputSystem.AddDevice<Touchscreen>();
        try
        {
            game.StartRun();
            yield return null;
            Vector2 size = new Vector2(UnityEngine.Screen.width, UnityEngine.Screen.height);
            var start = size * new Vector2(0.2f, 0.3f);
            Finger(screen, 1, UnityEngine.InputSystem.TouchPhase.Began, start);
            yield return null;
            yield return null;
            Assert.AreEqual(ControlScheme.Touch, game.Input.Scheme);
            // Перший дотик лише вмикає сенсорні кнопки, далі граємо.
            Finger(screen, 1, UnityEngine.InputSystem.TouchPhase.Ended, start);
            yield return null;
            yield return null;
            Finger(screen, 2, UnityEngine.InputSystem.TouchPhase.Began, start);
            yield return null;
            float x = game.Run.hero.Position.x;
            for (int i = 1; i <= 30; i++)
            {
                Finger(screen, 2, UnityEngine.InputSystem.TouchPhase.Moved, start + new Vector2(size.x * 0.1f * Mathf.Min(1f, i / 5f), 0.1f * i));
                yield return null;
            }
            Assert.Greater(game.Run.hero.Position.x, x + 1.2f, "Стік рухає героя");

            // Другий палець на ривку, поки перший тримає стік.
            var dash = Center("Safe Area/Touch/Dash");
            Finger(screen, 3, UnityEngine.InputSystem.TouchPhase.Began, dash);
            yield return null;
            yield return null;
            Assert.Less(game.Run.hero.DashCharge, 1f, "Ривок другим пальцем");
            Finger(screen, 3, UnityEngine.InputSystem.TouchPhase.Ended, dash);
            Finger(screen, 2, UnityEngine.InputSystem.TouchPhase.Ended, start);
            yield return null;
            yield return null;
            yield return Hold(45);
            float still = game.Run.hero.Position.x;
            yield return Hold(10);
            Assert.AreEqual(still, game.Run.hero.Position.x, 0.05f, "Відпустив — зупинився");

            var pause = Center("Safe Area/Touch/Pause");
            Finger(screen, 4, UnityEngine.InputSystem.TouchPhase.Began, pause);
            yield return null;
            yield return null;
            Finger(screen, 4, UnityEngine.InputSystem.TouchPhase.Ended, pause);
            yield return null;
            Assert.AreEqual(GameState.Paused, game.State);
        }
        finally { InputSystem.RemoveDevice(screen); }
    }

    [UnityTest]
    public IEnumerator StickStandsStillByDefaultAndFloatsByChoice()
    {
        var screen = InputSystem.AddDevice<Touchscreen>();
        int id = 20;
        try
        {
            Assert.IsTrue(game.Save.options.fixedStick, "Типово нерухомий");
            game.StartRun();
            yield return null;
            // Перший дотик лише вмикає сенсорні кнопки.
            var aside = new Vector2(UnityEngine.Screen.width * 0.7f, UnityEngine.Screen.height * 0.5f);
            Finger(screen, id, UnityEngine.InputSystem.TouchPhase.Began, aside);
            yield return Hold(2);
            Finger(screen, id, UnityEngine.InputSystem.TouchPhase.Ended, aside);
            yield return Hold(2);
            var home = Center("Safe Area/Touch/Stick");
            var far = home + Vector2.up * UnityEngine.Screen.height * 0.4f;
            var right = Vector2.right * UnityEngine.Screen.width * 0.06f;

            foreach (var (still, at, stick, moves) in new[] { (true, far, home, false), (true, home, home, true), (false, far, far, true) })
            {
                string where = $"нерухомий: {still}, дотик {(at == far ? "далеко" : "на стіку")}";
                game.Save.options.fixedStick = still;
                id++;
                Finger(screen, id, UnityEngine.InputSystem.TouchPhase.Began, at);
                yield return Hold(3);
                Assert.Less(Vector2.Distance(stick, Center("Safe Area/Touch/Stick")), 2f, where);
                float x = game.Run.hero.Position.x;
                for (int i = 1; i <= 20; i++)
                {
                    Finger(screen, id, UnityEngine.InputSystem.TouchPhase.Moved, at + right * Mathf.Min(1f, i / 4f));
                    game.Run.hero.Protect(1f);
                    yield return null;
                }
                float moved = game.Run.hero.Position.x - x;
                if (moves) Assert.Greater(moved, 0.6f, where); else Assert.AreEqual(0f, moved, 0.05f, where);
                Finger(screen, id, UnityEngine.InputSystem.TouchPhase.Ended, at + right);
                yield return Hold(30);
                Assert.Less(Vector2.Distance(home, Center("Safe Area/Touch/Stick")), 2f, "Відпущений повертається на місце");
            }
        }
        finally { InputSystem.RemoveDevice(screen); }
    }

    [UnityTest]
    public IEnumerator TouchWorksInTavern()
    {
        var screen = InputSystem.AddDevice<Touchscreen>();
        int id = 10;
        IEnumerator Tap(Vector2 at)
        {
            id++;
            Finger(screen, id, UnityEngine.InputSystem.TouchPhase.Began, at);
            yield return null;
            yield return null;
            Finger(screen, id, UnityEngine.InputSystem.TouchPhase.Ended, at);
            yield return null;
            yield return null;
        }
        try
        {
            game.OpenTavern();
            yield return Hold(3);
            yield return Tap(new Vector2(UnityEngine.Screen.width * 0.5f, 4f));
            Assert.AreEqual(ControlScheme.Touch, game.Input.Scheme);

            // Розмову гортають і кнопкою праворуч унизу, і дотиком до самих слів.
            for (int i = 0; i < 8 && Talk.Unfinished; i++) yield return Tap(Center(i % 2 == 0 ? "Safe Area/Touch/Dash" : "Safe Area/Tavern/Talk"));
            Assert.IsFalse(Talk.Unfinished);

            // Кнопка праворуч унизу біля дошки викликів.
            game.Tavern.GoTo(Tavern.Stations[(int)StationId.Board]);
            yield return Hold(2);
            yield return Tap(Center("Safe Area/Touch/Dash"));
            Assert.IsTrue(IsOpen("Challenges"));
            game.CloseScreen();
            yield return Hold(3);

            // Перші 0,2 с після відкриття екрана дотики навмисно не зараховуються.
            yield return new WaitForSecondsRealtime(0.3f);
            // Дотик до підпису замість прогулянки.
            var sign = game.Canvas.GetComponentsInChildren<UnityEngine.UI.Button>().First(b => b.name == Tavern.Stations[(int)StationId.Stove].name);
            yield return Tap(RectTransformUtility.WorldToScreenPoint(null, ((RectTransform)sign.transform).TransformPoint(((RectTransform)sign.transform).rect.center)));
            Assert.IsTrue(IsOpen("Meals"));
            Assert.AreEqual(StationId.Stove, game.Tavern.Near.id);
        }
        finally { InputSystem.RemoveDevice(screen); }
    }

    Vector2 Center(string path)
    {
        foreach (Transform area in game.Canvas.transform)
        {
            var found = area.name == "Safe Area" ? area.Find(path.Substring("Safe Area/".Length)) : null;
            if (found) return RectTransformUtility.WorldToScreenPoint(null, ((RectTransform)found).TransformPoint(((RectTransform)found).rect.center));
        }
        Assert.Fail("Немає " + path);
        return default;
    }

    [UnityTest]
    public IEnumerator ReboundKeysMoveHeroAndOldOnesDoNot()
    {
        game.Save.options.keys[(int)KeySlot.Right] = "<Keyboard>/l";
        game.ApplySettings();
        game.StartRun();
        yield return Hold(5);
        float x = game.Run.hero.Position.x;
        yield return Hold(20, Key.D);
        Assert.AreEqual(x, game.Run.hero.Position.x, 0.05f);
        yield return Hold(20, Key.L);
        Assert.Greater(game.Run.hero.Position.x, x + 1f);
        Assert.AreEqual("L", GameInput.KeyName(game.Input.PathOf(KeySlot.Right)));
    }

    [UnityTest]
    public IEnumerator PressingKeyInSettingsRebindsAndSwapsConflicts()
    {
        bool done = false;
        var keys = game.Save.options.keys;
        game.Input.Rebind(KeySlot.Dash, keys, () => done = true);
        yield return Hold(2);
        yield return Hold(3, Key.W);
        for (int i = 0; i < 120 && !done; i++) yield return Hold(1);
        Assert.IsTrue(done);
        Assert.AreEqual("<Keyboard>/w", game.Input.PathOf(KeySlot.Dash).ToLowerInvariant().Replace("<keyboard>", "<Keyboard>"));
        Assert.AreEqual("<Keyboard>/space", game.Input.PathOf(KeySlot.Up), "Зайнята клавіша помінялася місцями");
    }

    /// <summary>Грає одну ніч ботом до кінця без малювання.</summary>
    static void Play(Game game, Run run, Bot bot, float limit)
    {
        float final = 0f;
        while (run.Outcome == Outcome.None && final < 240f && run.Time < limit)
        {
            if (game.State == GameState.Choosing) { game.ChooseOffer(bot.Pick(run, game.Offers)); continue; }
            game.Step(bot.Think(run, 1f / 30f), 1f / 30f);
            if (run.director.FinalBattle) final += 1f / 30f;
        }
    }

    [UnityTest, Explicit, Timeout(3600000)]
    public IEnumerator ChallengeReport()
    {
        foreach (var challenge in Challenges.All)
        {
            var results = new List<string>();
            foreach (var (label, reaction, clever) in new[] { ("Н", 0.3f, false), ("С", 0.22f, true), ("В", 0.14f, true) })
            {
                int wins = 0;
                var times = new List<string>();
                for (int seed = 1; seed <= 6; seed++)
                {
                    game.NextSeed = seed * 17;
                    game.StartChallenge(challenge);
                    var run = game.Run;
                    Play(game, run, new Bot(seed, reaction, clever), 1200f);
                    if (run.Outcome == Outcome.Won) wins++;
                    times.Add(UiKit.Clock(run.Time) + (run.TimedOut ? "!" : ""));
                    yield return null;
                }
                results.Add($"{label} {wins}/6 [{string.Join(" ", times)}]");
            }
            Debug.Log($"[Баланс] {challenge.name}: {string.Join("  ", results)}");
        }
    }

    [UnityTest, Explicit, Timeout(3600000)]
    public IEnumerator EndlessReport()
    {
        foreach (var (label, meta, reaction, clever) in new[] { ("новачок", 0f, 0.3f, false), ("середній", 0f, 0.22f, true), ("вправний, повна хата", 1f, 0.14f, true) })
        {
            var runs = new List<string>();
            for (int seed = 1; seed <= 5; seed++)
            {
                for (int i = 0; i < Defs.Meta.Length; i++) game.Save.meta[i] = Mathf.RoundToInt(Defs.Meta[i].maxLevel * meta);
                game.NextSeed = seed * 13;
                game.StartEndless();
                var run = game.Run;
                var watch = System.Diagnostics.Stopwatch.StartNew();
                Play(game, run, new Bot(seed, reaction, clever), 3600f);
                float ms = (float)watch.Elapsed.TotalMilliseconds / Mathf.Max(1f, run.Time * 30f);
                int top = run.loadout.WeaponOrder.Max(w => run.loadout.Weapon(w));
                runs.Add($"{UiKit.Clock(run.Time)} р{run.Level} вб{run.Kills} зб{run.loadout.WeaponOrder.Count}/{top} бос{run.BossesKilled} м{run.Coins} б{run.Crossings} {ms:0.00}мс");
                yield return null;
            }
            Debug.Log($"[Баланс] безкінечна, {label}: {string.Join(" ; ", runs)}");
        }
    }

    /// <summary>Вимірює баланс: скільки живуть боти з різною хатою. Запускати окремо за назвою.</summary>
    [UnityTest, Explicit, Timeout(3600000)]
    public IEnumerator BalanceReport()
    {
        var lines = new List<string>();
        var dealt = new float[Defs.Weapons.Length, 2];
        var owned = new float[Defs.Weapons.Length, 2];
        foreach (var (label, meta, reaction, clever) in new[] { ("новачок", 0f, 0.3f, false), ("середній", 0f, 0.22f, true), ("середній, пів хати", 0.5f, 0.22f, true), ("середній, повна хата", 1f, 0.22f, true) })
            foreach (var hero in new[] { HeroId.Lamplighter, HeroId.Cossack, HeroId.Molfar })
            {
                var runs = new List<string>();
                for (int seed = 1; seed <= 4; seed++)
                {
                    for (int i = 0; i < Defs.Meta.Length; i++) game.Save.meta[i] = Mathf.RoundToInt(Defs.Meta[i].maxLevel * meta);
                    game.Save.heroes[(int)hero] = true;
                    while (game.SelectedHero != hero) game.CycleHero(1);
                    game.NextSeed = seed * 31;
                    game.StartRun();
                    var run = game.Run;
                    var bot = new Bot(seed, reaction, clever);
                    float final = 0f;
                    while (run.Outcome == Outcome.None && final < 240f)
                    {
                        if (game.State == GameState.Choosing) { game.ChooseOffer(bot.Pick(run, game.Offers)); continue; }
                        var before = (float[])run.damageBy.Clone();
                        game.Step(bot.Think(run, 1f / 30f), 1f / 30f);
                        // Відносна сила: частка зброї, поділена на чесну частку 1/кількість.
                        float total = 0.001f;
                        for (int w = 0; w < before.Length; w++) total += run.damageBy[w] - before[w];
                        foreach (var id in run.loadout.WeaponOrder)
                        {
                            int form = run.loadout.IsEvolved(id) ? 1 : 0;
                            dealt[(int)id, form] += run.damageBy[(int)id] - before[(int)id];
                            owned[(int)id, form] += total / run.loadout.WeaponOrder.Count;
                        }
                        if (run.director.FinalBattle) final += 1f / 30f;
                    }
                    int evolved = run.loadout.WeaponOrder.Count(w => run.loadout.IsEvolved(w));
                    runs.Add($"{(run.Outcome == Outcome.Won ? "СВІТАНОК" : UiKit.Clock(run.Time))}{(final > 0f ? $"+{final:0}с" : "")} р{run.Level} вб{run.Kills} м{run.Coins} л{run.TotalLit} п{evolved} б{run.Crossings} ж{run.Embers.Count} лю{run.Rescued}{(run.Outcome == Outcome.Won ? "" : " у " + run.world.Biome)}");
                    yield return null;
                }
                lines.Add($"[Баланс] {label} | {Defs.Of(hero).name}: {string.Join(" ; ", runs)}");
            }
        foreach (var line in lines) Debug.Log(line);
        for (int w = 0; w < Defs.Weapons.Length; w++)
            Debug.Log($"[Баланс] ~ {Defs.Weapons[w].name}: звичайна {dealt[w, 0] / Mathf.Max(1f, owned[w, 0]):0.00}, пробуджена {dealt[w, 1] / Mathf.Max(1f, owned[w, 1]):0.00}");
    }

    /// <summary>Знімки всіх екранів і моментів ночі. Запускати окремо за назвою.</summary>
    [UnityTest, Explicit, Timeout(3600000)]
    public IEnumerator Gallery()
    {
        const string folder = "Logs/Shots/";
        game.Save.coins = 180;
        game.Save.darknessOpen = 2;
        game.Save.darkness = 1;
        game.OpenMenu();
        yield return Hold(150);
        Snapshot.Take(game, folder + "01-menu.jpg");
        game.CycleHero(1);
        yield return Settle();
        Snapshot.Take(game, folder + "02-cossack.jpg");
        game.CycleHero(1);
        yield return Settle();
        Snapshot.Take(game, folder + "03-molfar.jpg");
        game.CycleHero(1);
        game.OpenShop();
        yield return Settle();
        Snapshot.Take(game, folder + "04-shop.jpg");
        game.OpenSettings();
        yield return Settle();
        Snapshot.Take(game, folder + "05-settings.jpg");

        game.ChangeDarkness(-1);
        for (int i = 0; i < Defs.Meta.Length; i++) game.Save.meta[i] = Defs.Meta[i].maxLevel;
        game.StartRun();
        var run = game.Run;
        var bot = new Bot(3, 0.12f, true);
        var announce = run.Announce;
        var shots = new Queue<(float time, string name)>(new[] { (3f, "10-start"), (40f, "11-early"), (118f, "12-circle"), (154f, "13-wolfking"), (240f, "14-mid"), (304f, "15-mara"), (400f, "16-late"), (474f, "17-verylate") });
        bool card = false;
        while (run.Outcome == Outcome.None && run.Time < 479.9f)
        {
            if (game.State == GameState.Choosing)
            {
                if (!card && run.Time > 30f)
                {
                    card = true;
                    yield return Settle();
                    Snapshot.Take(game, folder + "20-levelup.jpg");
                }
                game.ChooseOffer(bot.Pick(run, game.Offers));
                continue;
            }
            run.hero.Heal(100f);
            // Перед знімком кадри йдуть по-справжньому, щоб частинки й камера встигли.
            bool real = shots.Count > 0 && run.Time > shots.Peek().time - 1.5f;
            run.Announce = real ? announce : delegate { };
            if (!real) { game.Step(bot.Think(run, Dt * 2f), Dt * 2f); continue; }
            game.Pilot = r => bot.Think(r, Dt);
            yield return null;
            game.Pilot = null;
            if (run.Time >= shots.Peek().time) Snapshot.Take(game, folder + shots.Dequeue().name + ".jpg");
        }
        game.Pilot = r => bot.Think(r, Dt);
        run.Announce = announce;
        int gaze = 0;
        for (int i = 0; i < 60 * 12 && run.Outcome == Outcome.None && gaze < 3; i++)
        {
            // Лікуємо, а не захищаємо: захищений герой блимає.
            run.hero.Heal(100f);
            if (game.State == GameState.Choosing) game.ChooseOffer(0);
            yield return null;
            var boss = run.enemies.Boss;
            if (i == 100) Snapshot.Take(game, folder + "30-viy.jpg");
            if (gaze == 0 && boss != null && boss.state == 1 && boss.stateTime < 0.9f) { gaze = 1; Snapshot.Take(game, folder + "31-viy-gaze.jpg"); }
            if (gaze == 1 && boss != null && boss.state == 1 && boss.stateTime < 0.42f) { gaze = 3; Snapshot.Take(game, folder + "32-viy-beam.jpg"); }
        }
        game.Pause();
        yield return Settle();
        Snapshot.Take(game, folder + "33-pause.jpg");
        game.Resume();
        run.enemies.HurtAround(run.hero.Position, 60f, 1000000f, 0f);
        for (int i = 0; i < 200; i++) { if (game.State == GameState.Choosing) game.ChooseOffer(0); yield return null; }
        Snapshot.Take(game, folder + "40-dawn.jpg");
        for (int i = 0; i < 400 && game.State != GameState.Results; i++) { if (game.State == GameState.Choosing) game.ChooseOffer(0); yield return null; }
        yield return Settle();
        Snapshot.Take(game, folder + "41-results.jpg");
    }

    /// <summary>Знімки шинку, світів, брами, чарів і нових босів.</summary>
    [UnityTest, Explicit, Timeout(3600000)]
    public IEnumerator GalleryWorlds()
    {
        const string folder = "Logs/Shots/worlds/";
        game.Save.coins = 640;
        game.Save.nights = 12;
        game.Save.darknessOpen = 2;
        game.Save.meal = (int)MealId.Uzvar;
        for (int i = 0; i < 13; i++) game.Save.slain[i] = 7 + i * i * 31;
        game.Save.worlds[1] = game.Save.worlds[2] = true;
        game.OpenMenu();
        yield return Settle();
        Snapshot.Take(game, folder + "00-menu.jpg");
        game.OpenTavern();
        yield return Hold(40);
        yield return Settle();
        Snapshot.Take(game, folder + "01-tavern.jpg");
        game.Visit(Tavern.Stations[(int)StationId.Kobzar]);
        yield return Settle();
        yield return Settle();
        yield return Settle();
        Snapshot.Take(game, folder + "02-kobzar.jpg");
        int n = 3;
        foreach (var id in new[] { StationId.Door, StationId.Barkeep, StationId.Stove, StationId.Board, StationId.Book, StationId.Heroes })
        {
            game.Visit(Tavern.Stations[(int)id]);
            yield return Settle();
            Snapshot.Take(game, $"{folder}{n++:00}-{id}.jpg");
            game.CloseScreen();
            yield return Hold(2);
        }

        foreach (var biome in Biomes.All)
        {
            game.Save.worlds[(int)biome.id] = true;
            game.Save.startWorld = (int)biome.id;
            game.StartRun();
            var run = game.Run;
            var bot = new Bot(3, 0.12f, true) { Travels = false };
            string name = folder + (1 + (int)biome.id) + "0-" + biome.id;
            yield return Play(bot, 3f);
            Snapshot.Take(game, name + "-1start.jpg");
            for (float until = 95f; run.Time < until && run.Outcome == Outcome.None;)
            {
                run.hero.Heal(100f);
                if (game.State == GameState.Choosing) game.ChooseOffer(bot.Pick(run, game.Offers));
                else game.Step(bot.Think(run, Dt * 2f), Dt * 2f);
            }
            yield return Play(bot, 2f);
            Snapshot.Take(game, name + "-2fight.jpg");
            if (biome.id != BiomeId.Forest)
            {
                run.enemies.VanishAll();
                var boss = run.enemies.Spawn(biome.firstBoss, run.hero.Position + Vector3.forward * 6f);
                boss.hp = boss.maxHp *= 40f;
                for (int shot = 0; shot < 4; shot++)
                {
                    yield return Play(bot, shot == 0 ? 2.6f : 2.3f);
                    Snapshot.Take(game, $"{name}-3boss{shot}.jpg");
                }
                boss.hp = 1f;
                run.enemies.HurtAround(boss.position, 2f, 1000f, 0f);
            }
            else foreach (var beacon in run.beacons.All.Take(3)) { run.hero.Arrive(beacon.position + Vector3.back); yield return Play(null, 2.6f); }
            run.enemies.VanishAll();
            run.hero.Arrive(run.gate.Position + new Vector3(-2.6f, 0f, -2.4f));
            run.camera.Snap(run.hero.Position);
            yield return Play(null, 1.6f);
            Snapshot.Take(game, name + "-4gate.jpg");
        }
        // Нетлі, заблукала людина, врятовані в шинку та фінал.
        game.Save.startWorld = 0;
        game.StartRun();
        var story = game.Run;
        for (int i = 0; i < 2; i++) { story.hero.Arrive(story.beacons.All[i].position + Vector3.back); yield return Play(null, 2.6f); }
        story.beacons.All[0].fuel = 0.25f;
        for (int i = 0; i < 5; i++) story.enemies.Spawn(EnemyKind.Moth, story.beacons.All[1].position + story.OnCircle(Vector3.zero, 2f)).prey = story.beacons.All[1];
        yield return Play(null, 1.2f);
        Snapshot.Take(game, folder + "60-moths.jpg");
        while (!story.strays.Position.HasValue && story.Time < 120f) { story.hero.Heal(100f); if (game.State == GameState.Choosing) game.ChooseOffer(0); else game.Step(default, Dt * 2f); }
        story.enemies.VanishAll();
        story.hero.Arrive(story.strays.Position.Value + new Vector3(-4f, 0f, -1f));
        story.camera.Snap(story.hero.Position);
        yield return Play(null, 1f);
        Snapshot.Take(game, folder + "61-stray.jpg");
        story.TakeEmber();
        yield return Play(null, 0.7f);
        Snapshot.Take(game, folder + "62-ember.jpg");
        game.Save.rescued = 7;
        game.Save.embers[0] = game.Save.embers[2] = true;
        game.Save.memories = 2; // спогади, фінал і сірий ранок знімає StoryTests.GalleryStory
        game.OpenTavern();
        yield return Settle();
        yield return Settle();
        yield return Settle();
        Snapshot.Take(game, folder + "63-tavern-full.jpg");
        for (int i = 0; i < 4; i++) game.Save.embers[i] = true;
        game.Save.memories = 4;
        game.StartRun();
        game.Run.enemies.Spawn(EnemyKind.Viy, new Vector3(0f, 0f, 8f));
        yield return Play(null, 0.2f);
        game.Run.enemies.HurtAround(new Vector3(0f, 0f, 8f), 5f, 1000000f, 0f);
        yield return Hold(60 * 7);
        yield return Settle();
        Snapshot.Take(game, folder + "64-ending.jpg");
        game.CloseEnding();
        game.Save.startWorld = (int)BiomeId.Ashes;
        game.StartRun();
        foreach (var beacon in game.Run.beacons.All.Take(3)) { game.Run.hero.Arrive(beacon.position + Vector3.back); yield return Play(null, 2.6f); }
        // Усі чари разом і мить переходу.
        foreach (var debuff in Debuffs.All) game.Run.hero.debuffs.Apply(debuff.id, 3);
        yield return Play(null, 0.4f);
        Snapshot.Take(game, folder + "50-debuffs.jpg");
        var last = game.Run;
        last.hero.Arrive(last.gate.Position);
        for (int i = 0; i < 200 && last.Crossings == 0; i++) yield return null;
        yield return null;
        Snapshot.Take(game, folder + "51-crossing.jpg");
        yield return Settle();
        Snapshot.Take(game, folder + "52-chest.jpg");
        game.GiveUp();
        yield return Settle();
        Snapshot.Take(game, folder + "53-results.jpg");
    }

    /// <summary>Справжні кадри з ботом (або на місці), щоб частинки й камера встигали.</summary>
    IEnumerator Play(Bot bot, float seconds)
    {
        var run = game.Run;
        for (float left = seconds; left > 0f && run.Outcome == Outcome.None; left -= Dt)
        {
            run.hero.Heal(100f);
            if (game.State == GameState.Choosing) { game.ChooseOffer(0); continue; }
            game.Pilot = r => bot?.Think(r, Dt) ?? default;
            yield return null;
            game.Pilot = null;
        }
    }

    /// <summary>Знімки налаштувань, викликів і пізньої безкінечної ночі.</summary>
    [UnityTest, Explicit, Timeout(3600000)]
    public IEnumerator GalleryModes()
    {
        const string folder = "Logs/Shots/";
        game.Save.coins = 640;
        game.Save.nights = 12;
        game.Save.wins = 3;
        game.Save.darknessOpen = 3;
        game.Save.endlessTime = 1234f;
        game.Save.challenges.AddRange(new[] { "unarmed", "nodash", "gold" });
        game.OpenMenu();
        yield return Settle();
        Snapshot.Take(game, folder + "50-menu.jpg");
        game.OpenChallenges();
        yield return Settle();
        Snapshot.Take(game, folder + "51-challenges.jpg");
        game.OpenSettings();
        var settings = (SettingsScreen)typeof(Game).GetField("settings", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(game);
        for (int tab = 0; tab < 4; tab++)
        {
            settings.Open(tab);
            yield return Settle();
            Snapshot.Take(game, $"{folder}52-settings{tab}.jpg");
        }
        for (int i = 0; i < Defs.Meta.Length; i++) game.Save.meta[i] = Defs.Meta[i].maxLevel;

        foreach (var (mode, until, name) in new[] { ("endless", 1300f, "60-endless"), ("blind", 150f, "61-blind"), ("bosses", 130f, "62-bosses") })
        {
            game.Save.options.autoPick = false;
            if (mode == "endless") game.StartEndless(); else game.StartChallenge(Challenges.All.First(c => c.id == mode));
            var run = game.Run;
            var announce = run.Announce;
            if (mode == "bosses") { yield return Settle(); Snapshot.Take(game, folder + "63-gifts.jpg"); }
            run.Announce = delegate { };
            var bot = new Bot(5, 0.12f, true);
            while (run.Outcome == Outcome.None && run.Time < until)
            {
                run.hero.Heal(1000f);
                if (game.State == GameState.Choosing)
                {
                    if (mode == "endless" && run.Time > 700f && !File.Exists(folder + "64-endless-cards.jpg")) { yield return Settle(); Snapshot.Take(game, folder + "64-endless-cards.jpg"); }
                    game.ChooseOffer(bot.Pick(run, game.Offers));
                    continue;
                }
                if (run.Time < until - (mode == "blind" ? 6f : 1.5f)) { game.Step(bot.Think(run, Dt * 2f), Dt * 2f); continue; }
                run.Announce = announce;
                game.Pilot = r => bot.Think(r, Dt);
                yield return null;
                game.Pilot = null;
            }
            Snapshot.Take(game, folder + name + ".jpg");
            game.Pause();
            yield return Settle();
            if (mode == "endless") Snapshot.Take(game, folder + "65-endless-pause.jpg");
            game.GiveUp();
            yield return Settle();
            Snapshot.Take(game, folder + name + "-result.jpg");
        }
    }

    /// <summary>Усі екрани всіма мовами та сенсорні кнопки: чи вміщаються тексти.</summary>
    [UnityTest, Explicit, Timeout(3600000)]
    public IEnumerator GalleryLanguages()
    {
        game.Save.darknessOpen = 3;
        game.Save.darkness = 1;
        game.Save.nights = 12;
        game.Save.wins = 3;
        game.Save.endlessTime = 1234f;
        game.Save.challenges.Add("unarmed");
        foreach (var language in L.All)
        {
            string folder = $"Logs/Shots/lang/{language.code}-";
            while (L.Current.code != language.code) { game.NextLanguage(); yield return null; }
            yield return Settle();
            Snapshot.Take(game, folder + "1-menu.jpg");
            game.OpenChallenges();
            yield return Settle();
            Snapshot.Take(game, folder + "2-challenges.jpg");
            game.OpenSettings();
            for (int i = 0; i < 2; i++) yield return Hold(1, Key.PageDown);
            yield return Hold(1);
            yield return Hold(1, Key.PageDown);
            yield return Settle();
            Snapshot.Take(game, folder + "3-settings.jpg");
            game.OpenMenu();
            game.OpenShop();
            yield return Settle();
            Snapshot.Take(game, folder + "4-shop.jpg");
            for (int i = 0; i < Defs.Enemies.Length; i++) game.Save.slain[i] = 40;
            game.Save.meal = (int)MealId.Honey;
            game.OpenTavern();
            yield return Settle();
            yield return Settle();
            yield return Settle();
            Snapshot.Take(game, folder + "8-tavern.jpg");
            foreach (var id in new[] { StationId.Door, StationId.Stove, StationId.Book, StationId.Heroes })
            {
                game.Visit(Tavern.Stations[(int)id]);
                yield return Settle();
                if (id == StationId.Book) { UiKit.Focus(game.Canvas.transform.Find("Bestiary/Panel/Khuha").GetComponent<UnityEngine.UI.Button>()); yield return Settle(); }
                Snapshot.Take(game, folder + "9-" + id + ".jpg");
                game.CloseScreen();
                yield return Hold(2);
            }
            // Найдовше, що кажуть цією мовою, і найдовший спогад.
            var longest = EveryLine().OrderByDescending(line => L.T(line.text).Length).Take(3).ToList();
            for (int i = 0; i < longest.Count; i++)
            {
                Talk.Say(longest[i]);
                Talk.Hurry(longest[i].who);
                yield return Settle();
                Snapshot.Take(game, $"{folder}10-talk{i}.jpg");
            }
            for (int i = 0; i < 4; i++) game.Save.embers[i] = i < 3;
            game.Save.memories = 2;
            game.OpenMenu();
            game.OpenTavern();
            yield return Settle();
            Snapshot.Take(game, folder + "11-memory.jpg");
            game.Save.memories = 3;
            game.NextSeed = 11;
            game.StartRun();
            yield return Hold(40);
            game.Run.GainXp(game.Run.XpNeeded);
            yield return Hold(2);
            yield return Settle();
            Snapshot.Take(game, folder + "5-cards.jpg");
            game.ChooseOffer(0);
            game.Pause();
            yield return Settle();
            Snapshot.Take(game, folder + "6-pause.jpg");
            game.GiveUp();
            yield return Settle();
            Snapshot.Take(game, folder + "7-results.jpg");
            game.OpenMenu();
        }
        var screen = InputSystem.AddDevice<Touchscreen>();
        game.StartRun();
        Finger(screen, 1, UnityEngine.InputSystem.TouchPhase.Began, new Vector2(200f, 150f));
        for (int i = 0; i < 90; i++) yield return null;
        Finger(screen, 1, UnityEngine.InputSystem.TouchPhase.Moved, new Vector2(230f, 170f));
        for (int i = 0; i < 40; i++) yield return null;
        // Співвідношення сторін телефона.
        Snapshot.Take(game, "Logs/Shots/lang/touch.jpg", 2000, 900);
        InputSystem.RemoveDevice(screen);
    }
}
