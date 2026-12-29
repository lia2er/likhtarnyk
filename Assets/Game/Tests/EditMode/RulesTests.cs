using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Likhtarnyk;
using NUnit.Framework;

public class RulesTests
{
    [Test]
    public void DefinitionsMatchEnumOrder()
    {
        for (int i = 0; i < Defs.Weapons.Length; i++) Assert.AreEqual(i, (int)Defs.Weapons[i].id);
        for (int i = 0; i < Defs.Passives.Length; i++) Assert.AreEqual(i, (int)Defs.Passives[i].id);
        for (int i = 0; i < Defs.Enemies.Length; i++) Assert.AreEqual(i, (int)Defs.Enemies[i].kind);
        for (int i = 0; i < Defs.Heroes.Length; i++) Assert.AreEqual(i, (int)Defs.Heroes[i].id);
        for (int i = 0; i < Defs.Meta.Length; i++) Assert.AreEqual(i, (int)Defs.Meta[i].id);
        Assert.AreEqual(Defs.Weapons.Length, Defs.Weapons.Select(w => w.evolvesWith).Distinct().Count(), "Кожна зброя має власну пару");
        Assert.IsTrue(Defs.Weapons.All(w => w.levels.Length == Defs.MaxWeaponLevel + 1));
    }

    [Test]
    public void EveryWeaponUpgradeIsDescribed()
    {
        foreach (var weapon in Defs.Weapons)
            for (int level = 1; level <= Defs.MaxWeaponLevel; level++)
                Assert.IsNotEmpty(Loadout.DescribeUpgrade(weapon.id, level), $"{weapon.name} {level}");
    }

    [Test]
    public void OffersAreUniqueAndRespectSlots()
    {
        for (int seed = 0; seed < 60; seed++)
        {
            var random = new System.Random(seed);
            var loadout = new Loadout();
            loadout.AddWeapon(WeaponId.Saber);
            for (int step = 0; step < 70; step++)
            {
                var offers = loadout.MakeOffers(random, 3);
                Assert.IsNotEmpty(offers);
                Assert.AreEqual(offers.Count, offers.Select(o => (o.type, o.id)).Distinct().Count());
                loadout.Apply(offers[random.Next(offers.Count)]);
                Assert.LessOrEqual(loadout.WeaponOrder.Count, Defs.WeaponSlots);
                Assert.LessOrEqual(loadout.PassiveOrder.Count, Defs.PassiveSlots);
                Assert.IsTrue(loadout.WeaponOrder.All(w => loadout.Weapon(w) <= Defs.MaxWeaponLevel));
                Assert.IsTrue(loadout.PassiveOrder.All(p => loadout.Passive(p) <= Defs.MaxPassiveLevel));
            }
        }
    }

    [Test]
    public void EndlessHasNoLimitsOnSkillsOrLevels()
    {
        var random = new System.Random(3);
        var loadout = new Loadout(RunRules.Endless(0));
        for (int step = 0; step < 1000; step++)
        {
            var offers = loadout.MakeOffers(random, 3);
            Assert.AreEqual(3, offers.Count);
            Assert.IsTrue(offers.All(o => o.type != OfferType.Heal && o.type != OfferType.Gold), "Завжди є що покращити");
            loadout.Apply(offers[random.Next(3)]);
        }
        Assert.AreEqual(Defs.Weapons.Length, loadout.WeaponOrder.Count);
        Assert.AreEqual(Defs.Passives.Length, loadout.PassiveOrder.Count);
        foreach (var weapon in Defs.Weapons)
        {
            Assert.Greater(loadout.Weapon(weapon.id), 20, weapon.name);
            Assert.IsTrue(loadout.IsEvolved(weapon.id), weapon.name);
        }
    }

    [Test]
    public void WeaponsKeepGrowingWithEveryLevel()
    {
        foreach (var weapon in Defs.Weapons)
            foreach (bool evolved in new[] { false, true })
                for (int level = 6; level < 200; level++)
                {
                    Assert.Greater(Defs.WeaponAt(weapon.id, level, evolved).damage, Defs.WeaponAt(weapon.id, level - 1, evolved).damage, $"{weapon.name} {level}");
                    Assert.IsNotEmpty(Loadout.DescribeUpgrade(weapon.id, level, evolved));
                }
    }

    const string Cyrillic = "[А-Яа-яІіЇїЄєҐґ]";

    [Test]
    public void EveryTextIsTranslatedToEveryLanguage()
    {
        var lines = File.ReadAllLines("Assets/Game/Localization/strings.txt");
        CollectionAssert.AreEqual(L.All.Select(l => l.code), lines[0].Split('\t'));
        var rows = lines.Skip(1).Where(l => l != "").Select(l => l.Split('\t')).ToList();
        foreach (var row in rows)
        {
            Assert.AreEqual(L.All.Length, row.Length, row[0]);
            var slots = Slots(row[0]);
            for (int i = 1; i < row.Length; i++)
            {
                Assert.IsNotEmpty(row[i], $"{row[0]} — {L.All[i].code}");
                Assert.IsFalse(Regex.IsMatch(row[i], Cyrillic), row[i]);
                Assert.IsFalse(Regex.IsMatch(row[i], "unclean|impur|nieczyst|unrein", RegexOptions.IgnoreCase), "«Нечисть» перекладено буквально: " + row[i]);
                CollectionAssert.AreEqual(slots, Slots(row[i]), $"Підстановки: {row[i]}");
            }
        }
        Assert.AreEqual(rows.Count, rows.Select(r => r[0]).Distinct().Count(), "Повторів немає");

        // Кожен український рядок із коду має бути в таблиці.
        var known = new HashSet<string>(rows.Select(r => r[0]));
        foreach (var file in Directory.GetFiles("Assets/Game/Scripts", "*.cs").Where(f => !f.EndsWith("/L.cs")))
            foreach (var line in File.ReadAllLines(file))
            {
                if (Regex.IsMatch(line, @"^\s*//|Debug\.Log|\[Header|\[Tooltip")) continue;
                foreach (Match match in Regex.Matches(Regex.Replace(line, @"\s//.*$", ""), "\"((?:[^\"\\\\]|\\\\.)*)\""))
                    if (Regex.IsMatch(match.Groups[1].Value, Cyrillic)) Assert.IsTrue(known.Contains(match.Groups[1].Value), $"{Path.GetFileName(file)}: {match.Groups[1].Value}");
            }
    }

    static List<string> Slots(string text) => Regex.Matches(text, @"\{\d[^}]*\}").Cast<Match>().Select(m => m.Value).OrderBy(v => v).ToList();

    [Test]
    public void LanguageChangesTextsAndNumbers()
    {
        L.Load(File.ReadAllText("Assets/Game/Localization/strings.txt"));
        try
        {
            L.Use("en");
            Assert.AreEqual("Sabre", Defs.Of(WeaponId.Saber).name);
            Assert.AreEqual("12.5K", UiKit.Short(12500f));
            L.Use("de");
            Assert.AreEqual("12,5k", UiKit.Short(12500f));
            L.Use("uk");
            Assert.AreEqual("Шабля", Defs.Of(WeaponId.Saber).name);
        }
        finally { L.Use("uk"); }
    }

    [Test]
    public void ChallengesAreUniqueAndWellFormed()
    {
        Assert.AreEqual(Challenges.All.Length, Challenges.All.Select(c => c.id).Distinct().Count());
        foreach (var challenge in Challenges.All)
        {
            var rules = challenge.CreateRules();
            Assert.AreEqual(GameMode.Challenge, rules.mode);
            Assert.IsTrue(rules.ignoreHut);
            Assert.Greater(challenge.reward, 0);
            Assert.IsTrue(rules.goal == Goal.Dawn || rules.goalValue > 0f, challenge.name);
        }
    }

    [Test]
    public void EvolutionNeedsMaxLevelAndPair()
    {
        var loadout = new Loadout();
        for (int i = 0; i < Defs.MaxWeaponLevel; i++) loadout.AddWeapon(WeaponId.Bell);
        Assert.IsFalse(loadout.CanEvolve(WeaponId.Bell));
        loadout.AddPassive(Defs.Of(WeaponId.Bell).evolvesWith);
        Assert.IsTrue(loadout.CanEvolve(WeaponId.Bell));
        loadout.Evolve(WeaponId.Bell);
        Assert.IsTrue(loadout.IsEvolved(WeaponId.Bell));
        Assert.IsFalse(loadout.CanEvolve(WeaponId.Bell));
    }

    [Test]
    public void ShopChargesOnceAndStopsAtMaximum()
    {
        var save = new SaveData { coins = 10000 };
        var def = Defs.Of(MetaId.Speed);
        int spent = 0;
        for (int i = 0; i < def.maxLevel; i++) { spent += def.PriceFor(i); Assert.IsTrue(save.TryBuy(def.id)); }
        Assert.IsFalse(save.TryBuy(def.id));
        Assert.AreEqual(10000 - spent, save.coins);
        Assert.IsFalse(new SaveData().TryUnlock(HeroId.Cossack), "Без монет героя не купити");
    }

    [Test]
    public void LongerOfTwoSavesWins()
    {
        const string old = "{\"coins\":1,\"revision\":10}", fresh = "{\"coins\":2,\"revision\":20}";
        Assert.AreEqual(fresh, SaveData.Pick(old, fresh));
        Assert.AreEqual(fresh, SaveData.Pick(fresh, old));
        Assert.AreEqual(old, SaveData.Pick(old, ""));
        Assert.AreEqual(old, SaveData.Pick(old, "{ зіпсовано"));
        Assert.AreEqual(old, SaveData.Pick("", old));
        Assert.AreEqual(20, new SaveData { revision = 20 }.Wiped().revision, "Стертий прогрес не повертається з хмари");
    }

    /// <summary>Збереження, зроблене до появи світів і шинку, не губить прогресу.</summary>
    [Test]
    public void SaveFromOlderVersionIsUpgraded()
    {
        string original = SaveData.FilePath;
        SaveData.FilePath = Path.Combine(Path.GetFullPath("Temp"), "save-old-test.json");
        try
        {
            File.WriteAllText(SaveData.FilePath, "{\"coins\":130,\"meta\":[2,0,0,0,0,0,1],\"heroes\":[true,true,false],\"hero\":1,\"nights\":3,\"bestTime\":144.6}");
            var save = SaveData.Load();
            Assert.AreEqual(130, save.coins);
            Assert.AreEqual(1, save.hero);
            Assert.AreEqual(2, save.MetaLevel(MetaId.Health));
            Assert.AreEqual(1, save.MetaLevel(MetaId.Revive));
            Assert.AreEqual(0, save.MetaLevel(MetaId.Wormwood));
            Assert.AreEqual(Defs.Enemies.Length, save.slain.Length);
            Assert.IsTrue(save.IsOpen(BiomeId.Forest));
            Assert.IsFalse(save.IsOpen(BiomeId.Ashes));
            Assert.AreEqual(0, save.memories + save.kobzarStory);
            Assert.IsFalse(save.finished || save.epilogue || save.EndingDue);

            // Жарини здобуто ще до появи спогадів: вони чекають на перший вхід у шинок.
            File.WriteAllText(SaveData.FilePath, "{\"nights\":9,\"embers\":[true,false,true,true]}");
            save = SaveData.Load();
            Assert.AreEqual(3, save.EmberCount);
            Assert.AreEqual(0, save.memories);

            File.WriteAllText(SaveData.FilePath, "{\"embers\":[true,false,true,false],\"memories\":9,\"kobzarStory\":99}");
            save = SaveData.Load();
            Assert.AreEqual(2, save.memories, "Спогадів не більше, ніж жарин");
            Assert.AreEqual(6, save.kobzarStory);
        }
        finally
        {
            File.Delete(SaveData.FilePath);
            SaveData.FilePath = original;
        }
    }

    [Test]
    public void GuestsTalkChangesWithEmbersAndEnding()
    {
        SaveData Save(int home, bool finished = false) => new SaveData { embers = Biomes.All.Select((_, i) => i < home).ToArray(), finished = finished };
        int[] Stages(System.Func<SaveData, string> talk)
        {
            var seen = new List<string>();
            var saves = new[] { Save(0), Save(1), Save(2), Save(3), Save(4), Save(4, true) };
            return saves.Select(talk).Select(text => { if (!seen.Contains(text)) seen.Add(text); return seen.IndexOf(text); }).ToArray();
        }
        for (int i = 0; i < 7; i++) CollectionAssert.AreEqual(new[] { 0, 0, 0, 1, 1, 2 }, Stages(save => Tales.Villager(i, save).text));
        foreach (var hero in Defs.Heroes) CollectionAssert.AreEqual(new[] { 0, 0, 1, 1, 2, 3 }, Stages(save => Tales.Friend(hero.id, save).text), hero.name);
    }

    [Test]
    public void SaveSurvivesReloadAndCorruption()
    {
        string original = SaveData.FilePath;
        SaveData.FilePath = Path.Combine(Path.GetFullPath("Temp"), "save-test.json");
        try
        {
            var save = new SaveData { coins = 123, hero = 1 };
            save.heroes[1] = true;
            save.meta[(int)MetaId.Power] = 99;
            save.options.brightness = 3;
            save.options.keys[(int)KeySlot.Dash] = "<Keyboard>/f";
            save.challenges.Add("glass");
            save.Save();
            var loaded = SaveData.Load();
            Assert.AreEqual(123, loaded.coins);
            Assert.AreEqual(1, loaded.hero);
            Assert.AreEqual(3, loaded.options.brightness);
            Assert.AreEqual("<Keyboard>/f", loaded.options.keys[(int)KeySlot.Dash]);
            CollectionAssert.AreEqual(new[] { "glass" }, loaded.challenges);
            Assert.AreEqual(Defs.Of(MetaId.Power).maxLevel, loaded.MetaLevel(MetaId.Power), "Неможливий рівень обрізано");

            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            File.WriteAllText(SaveData.FilePath, "{ зіпсовано");
            Assert.AreEqual(0, SaveData.Load().coins);
        }
        finally
        {
            File.Delete(SaveData.FilePath);
            SaveData.FilePath = original;
        }
    }
}
