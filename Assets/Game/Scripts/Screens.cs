using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Likhtarnyk
{
    /// <summary>Екран, що плавно з'являється навіть під час паузи.</summary>
    public abstract class Screen
    {
        protected readonly UiKit ui;
        protected readonly Game game;
        protected readonly RectTransform root;
        readonly CanvasGroup group;

        protected Screen(Game game, UiKit ui, Transform canvas, string name)
        {
            this.game = game;
            this.ui = ui;
            root = ui.Group(canvas, name);
            group = root.gameObject.AddComponent<CanvasGroup>();
            root.gameObject.SetActive(false);
        }

        public bool Visible => root.gameObject.activeSelf;

        public virtual void Show()
        {
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            group.alpha = 0f;
        }

        public void Hide() => root.gameObject.SetActive(false);

        /// <summary>Пристрій змінився: оновити підписи клавіш.</summary>
        public virtual void RefreshPrompts() { }

        public virtual void Tick(float dt) => group.alpha = Mathf.MoveTowards(group.alpha, 1f, dt * 6f);
    }

    public sealed class MenuScreen : Screen
    {
        readonly Button play, quick, unlock, language;
        readonly Text heroName, heroText, weaponName, record, coins;
        readonly Image weaponIcon;

        public MenuScreen(Game game, UiKit ui, Transform canvas) : base(game, ui, canvas, "Menu")
        {
            UiKit.Shadowed(ui.Label(root, "Title", "ЛІХТАРНИК", 132, TextAnchor.UpperLeft, UiKit.TopLeft, new Vector2(110f, -120f), new Vector2(1100f, 150f), UiKit.Gold, true));
            UiKit.Shadowed(ui.Label(root, "Subtitle", "Ніч довга. Не дай вогню згаснути.", 38, TextAnchor.UpperLeft, UiKit.TopLeft, new Vector2(118f, -268f), new Vector2(900f, 50f), UiKit.Cream));

            play = MenuButton("До шинку", 0, game.OpenTavern);
            quick = MenuButton("Одразу в ніч", 1, game.StartRun);
            MenuButton("Налаштування", 2, game.OpenSettings);
            if (!GraphicsOptions.IsWeb) MenuButton("Вийти", 3, game.Quit);
            record = UiKit.Shadowed(ui.Label(root, "Record", "", 26, TextAnchor.LowerLeft, UiKit.BottomLeft, new Vector2(118f, 60f), new Vector2(1000f, 36f), UiKit.Muted));

            UiKit.Shadowed(ui.Label(root, "AI", Game.MadeWithAi, 22, TextAnchor.LowerLeft, UiKit.BottomLeft, new Vector2(118f, 26f), new Vector2(900f, 30f), UiKit.Muted));
            ui.Icon(root, "Coin", ui.art.coinIcon, UiKit.TopRight, new Vector2(-60f, -50f), new Vector2(48f, 48f), Color.white);
            coins = UiKit.Shadowed(ui.Label(root, "Coins", "", 42, TextAnchor.MiddleRight, UiKit.TopRight, new Vector2(-122f, -50f), new Vector2(300f, 48f), UiKit.Cream, true));

            language = ui.Button(root, L.Current.name, UiKit.TopRight, new Vector2(-60f, -122f), new Vector2(250f, 62f), game.OpenLanguages, 28);

            var card = ui.Panel(root, "Hero", UiKit.BottomRight, new Vector2(-90f, 70f), new Vector2(640f, 270f), UiKit.Dark).transform;
            heroName = ui.Label(card, "Name", "", 46, TextAnchor.UpperCenter, UiKit.Top, new Vector2(0f, -20f), new Vector2(440f, 56f), UiKit.Gold, true);
            heroText = ui.Label(card, "Text", "", 26, TextAnchor.UpperCenter, UiKit.Top, new Vector2(0f, -84f), new Vector2(580f, 70f), UiKit.Cream);
            weaponIcon = ui.Icon(card, "Weapon", null, UiKit.BottomLeft, new Vector2(40f, 28f), new Vector2(64f, 64f), Color.white);
            weaponName = ui.Label(card, "Weapon Name", "", 28, TextAnchor.MiddleLeft, UiKit.BottomLeft, new Vector2(118f, 28f), new Vector2(240f, 64f), UiKit.Muted);
            ui.Button(card, "‹", UiKit.TopLeft, new Vector2(20f, -18f), new Vector2(64f, 60f), () => game.CycleHero(-1), 44);
            ui.Button(card, "›", UiKit.TopRight, new Vector2(-20f, -18f), new Vector2(64f, 60f), () => game.CycleHero(1), 44);
            unlock = ui.Button(card, "", UiKit.BottomRight, new Vector2(-28f, 28f), new Vector2(250f, 64f), game.UnlockHero, 28);
        }

        Button MenuButton(string label, int row, Action action)
        {
            var button = ui.Button(root, label, UiKit.TopLeft, new Vector2(110f, -370f - row * 98f), new Vector2(430f, 84f), action, 36);
            return button;
        }

        public override void Show()
        {
            base.Show();
            Refresh();
            UiKit.Focus(play);
        }

        public void FocusLanguage() => UiKit.Focus(language);

        public void Refresh()
        {
            var save = game.Save;
            var hero = Defs.Of(game.SelectedHero);
            bool owned = save.heroes[(int)hero.id];
            heroName.text = hero.name;
            heroText.text = hero.description;
            weaponIcon.sprite = ui.art.weaponIcons[(int)hero.weapon];
            weaponName.text = Defs.Of(hero.weapon).name;
            coins.text = save.coins.ToString();
            play.interactable = quick.interactable = owned;
            unlock.gameObject.SetActive(!owned);
            unlock.interactable = save.coins >= hero.price;
            UiKit.SetLabel(unlock, L.F("Покликати: {0}", hero.price));
            record.text = save.nights == 0
                ? L.T("Перша ніч попереду")
                : L.F("Ночей: {0}   Перемог: {1}   Викликів: {2}/{3}", save.nights, save.wins, save.challenges.Count, Challenges.All.Length)
                  + (save.endlessTime > 0f ? "   " + L.F("Безкінечна: {0}", UiKit.Clock(save.endlessTime)) : "");
        }
    }

    public sealed class ShopScreen : Screen
    {
        sealed class Row { public MetaDef def; public Text level; public Button buy; public Image[] pips; }

        readonly List<Row> rows = new List<Row>();
        readonly Text coins;
        readonly Button back;

        public ShopScreen(Game game, UiKit ui, Transform canvas) : base(game, ui, canvas, "Shop")
        {
            ui.Fill(root, "Shade", new Color(0.02f, 0.02f, 0.05f, 0.6f));
            var panel = ui.Panel(root, "Panel", UiKit.Center, Vector2.zero, new Vector2(1240f, 920f), UiKit.Dark).transform;
            ui.Label(panel, "Title", "Крамниця шинкаря", 60, TextAnchor.UpperLeft, UiKit.TopLeft, new Vector2(50f, -28f), new Vector2(760f, 80f), UiKit.Gold, true);
            ui.Label(panel, "Text", "Те, що здобуто вночі, лишається назавжди", 26, TextAnchor.UpperLeft, UiKit.TopLeft, new Vector2(52f, -104f), new Vector2(800f, 40f), UiKit.Muted);
            ui.Icon(panel, "Coin", ui.art.coinIcon, UiKit.TopRight, new Vector2(-50f, -44f), new Vector2(48f, 48f), Color.white);
            coins = ui.Label(panel, "Coins", "", 42, TextAnchor.MiddleRight, UiKit.TopRight, new Vector2(-112f, -44f), new Vector2(300f, 48f), UiKit.Cream, true);

            for (int i = 0; i < Defs.Meta.Length; i++)
            {
                var def = Defs.Meta[i];
                var line = ui.Panel(panel, def.name, UiKit.Top, new Vector2(0f, -152f - i * 80f), new Vector2(1140f, 72f), new Color(1f, 1f, 1f, 0.05f)).transform;
                ui.Icon(line, "Icon", ui.art.metaIcons[i], UiKit.Left, new Vector2(16f, 0f), new Vector2(56f, 56f), Color.white);
                ui.Label(line, "Name", def.name, 32, TextAnchor.MiddleLeft, UiKit.Left, new Vector2(92f, 0f), new Vector2(290f, 60f), UiKit.Cream, true);
                ui.Label(line, "Text", def.description, 26, TextAnchor.MiddleLeft, UiKit.Left, new Vector2(390f, 0f), new Vector2(330f, 60f), UiKit.Muted);
                var row = new Row { def = def, pips = new Image[def.maxLevel] };
                for (int p = 0; p < def.maxLevel; p++)
                    row.pips[p] = ui.Icon(line, "Pip", ui.art.circle, UiKit.Left, new Vector2(735f + p * 28f, 0f), new Vector2(20f, 20f), Color.white);
                row.buy = ui.Button(line, "", UiKit.Right, new Vector2(-14f, 0f), new Vector2(210f, 56f), () => game.Buy(def.id), 28);
                rows.Add(row);
            }
            back = ui.Button(panel, "Назад", UiKit.Bottom, new Vector2(0f, 26f), new Vector2(320f, 70f), game.CloseScreen);
        }

        public override void Show()
        {
            base.Show();
            Refresh();
            UiKit.Focus(rows.FirstOrDefault(r => r.buy.interactable)?.buy ?? back);
        }

        public void Refresh()
        {
            coins.text = game.Save.coins.ToString();
            foreach (var row in rows)
            {
                int level = game.Save.MetaLevel(row.def.id);
                bool full = level >= row.def.maxLevel;
                for (int p = 0; p < row.pips.Length; p++) row.pips[p].color = p < level ? UiKit.Gold : new Color(1f, 1f, 1f, 0.15f);
                row.buy.interactable = !full && game.Save.coins >= row.def.PriceFor(level);
                UiKit.SetLabel(row.buy, full ? L.T("Досить") : L.F("{0} монет", row.def.PriceFor(level)));
            }
        }
    }

    public sealed class ChallengeScreen : Screen
    {
        sealed class Card { public ChallengeDef def; public Button button; public Text reward; public Image done; }

        readonly List<Card> cards = new List<Card>();
        readonly Text progress;

        public ChallengeScreen(Game game, UiKit ui, Transform canvas) : base(game, ui, canvas, "Challenges")
        {
            var art = ui.art;
            var icons = new Dictionary<string, Sprite>
            {
                ["unarmed"] = art.metaIcons[(int)MetaId.Magnet], ["lanterns"] = art.lantern, ["nodash"] = art.passiveIcons[(int)PassiveId.Boots],
                ["single"] = art.weaponIcons[(int)WeaponId.Saber], ["glass"] = art.heart, ["horde"] = art.skull, ["gold"] = art.metaIcons[(int)MetaId.Greed],
                ["blind"] = art.passiveIcons[(int)PassiveId.Candle], ["wings"] = art.weaponIcons[(int)WeaponId.Fireflies], ["wolves"] = art.weaponIcons[(int)WeaponId.Axe],
                ["short"] = art.passiveIcons[(int)PassiveId.Hourglass], ["bosses"] = art.metaIcons[(int)MetaId.Power],
                ["mire"] = art.biomes[(int)BiomeId.Swamp].icon, ["frost"] = art.biomes[(int)BiomeId.Frost].icon, ["dragon"] = art.biomes[(int)BiomeId.Ashes].icon,
                ["worlds"] = art.gateIcon
            };
            ui.Fill(root, "Shade", new Color(0.02f, 0.02f, 0.05f, 0.6f));
            var panel = ui.Panel(root, "Panel", UiKit.Center, Vector2.zero, new Vector2(1640f, 1000f), UiKit.Dark).transform;
            ui.Label(panel, "Title", "Виклики", 60, TextAnchor.UpperLeft, UiKit.TopLeft, new Vector2(50f, -24f), new Vector2(600f, 74f), UiKit.Gold, true);
            ui.Label(panel, "Text", "Куплене в шинку тут не діє. Нагорода — за перше виконання.", 26, TextAnchor.UpperLeft, UiKit.TopLeft, new Vector2(52f, -98f), new Vector2(1000f, 36f), UiKit.Muted);
            progress = ui.Label(panel, "Progress", "", 42, TextAnchor.UpperRight, UiKit.TopRight, new Vector2(-50f, -40f), new Vector2(400f, 56f), UiKit.Cream, true);

            const int columns = 4;
            const float width = 385f, height = 178f;
            for (int i = 0; i < Challenges.All.Length; i++)
            {
                var def = Challenges.All[i];
                var position = new Vector2((i % columns - (columns - 1) / 2f) * (width + 14f), -148f - i / columns * (height + 12f));
                var button = ui.Button(panel, def.id, UiKit.Top, position, new Vector2(width, height), () => game.StartChallenge(def));
                button.GetComponent<UiButton>().selectedScale = 1.02f;
                UiKit.SetLabel(button, "");
                var t = button.transform;
                ui.Icon(t, "Icon", icons[def.id], UiKit.TopLeft, new Vector2(16f, -16f), new Vector2(64f, 64f), Color.white);
                ui.Label(t, "Name", def.name, 30, TextAnchor.UpperLeft, UiKit.TopLeft, new Vector2(90f, -12f), new Vector2(240f, 38f), UiKit.Cream, true);
                ui.Label(t, "Goal", def.goalText, 24, TextAnchor.UpperLeft, UiKit.TopLeft, new Vector2(90f, -50f), new Vector2(282f, 32f), UiKit.Gold);
                ui.Label(t, "Text", def.description, 22, TextAnchor.UpperLeft, UiKit.TopLeft, new Vector2(18f, -90f), new Vector2(350f, 52f), UiKit.Muted);
                cards.Add(new Card
                {
                    def = def, button = button,
                    reward = ui.Label(t, "Reward", "", 26, TextAnchor.LowerRight, UiKit.BottomRight, new Vector2(-16f, 6f), new Vector2(180f, 32f), UiKit.Gold, true),
                    done = ui.Icon(t, "Done", ui.art.lantern, UiKit.TopRight, new Vector2(-12f, -10f), new Vector2(40f, 40f), Color.white)
                });
            }
            ui.Button(panel, "Назад", UiKit.Bottom, new Vector2(0f, 20f), new Vector2(320f, 66f), game.CloseScreen, 32);
        }

        public override void Show()
        {
            base.Show();
            progress.text = L.F("{0} з {1}", game.Save.challenges.Count, cards.Count);
            Card first = null;
            foreach (var card in cards)
            {
                bool done = game.Save.IsDone(card.def);
                card.done.enabled = done;
                card.reward.text = done ? L.T("Здолано") : "+" + card.def.reward;
                card.reward.color = done ? UiKit.Green : UiKit.Gold;
                if (!done && first == null) first = card;
            }
            UiKit.Focus((first ?? cards[0]).button);
        }
    }

    public sealed class LevelUpScreen : Screen
    {
        sealed class Card { public Button button; public Image icon, frame; public Text name, tag, text, pair, key; }

        readonly Text title;
        readonly Card[] cards = new Card[3];
        readonly Button reroll, auto;
        int rerolls;

        public LevelUpScreen(Game game, UiKit ui, Transform canvas) : base(game, ui, canvas, "Level Up")
        {
            ui.Fill(root, "Shade", new Color(0.02f, 0.02f, 0.05f, 0.62f));
            title = UiKit.Shadowed(ui.Label(root, "Title", "", 72, TextAnchor.UpperCenter, UiKit.Center, new Vector2(0f, 340f), new Vector2(1400f, 90f), UiKit.Gold, true));
            for (int i = 0; i < cards.Length; i++)
            {
                int index = i;
                var button = ui.Button(root, "Card " + (i + 1), UiKit.Center, new Vector2((i - 1) * 440f, 0f), new Vector2(410f, 520f), () => game.ChooseOffer(index));
                UiKit.SetLabel(button, "");
                var t = button.transform;
                cards[i] = new Card
                {
                    button = button,
                    tag = ui.Label(t, "Tag", "", 26, TextAnchor.UpperCenter, UiKit.Top, new Vector2(0f, -22f), new Vector2(380f, 34f), UiKit.Muted, true),
                    frame = ui.Icon(t, "Frame", ui.art.glow, UiKit.Top, new Vector2(0f, -40f), new Vector2(230f, 230f), new Color(1f, 0.75f, 0.35f, 0.25f)),
                    icon = ui.Icon(t, "Icon", null, UiKit.Top, new Vector2(0f, -78f), new Vector2(150f, 150f), Color.white),
                    name = ui.Label(t, "Name", "", 38, TextAnchor.UpperCenter, UiKit.Top, new Vector2(0f, -250f), new Vector2(380f, 48f), UiKit.Cream, true),
                    text = ui.Label(t, "Text", "", 27, TextAnchor.UpperCenter, UiKit.Top, new Vector2(0f, -308f), new Vector2(350f, 130f), UiKit.Cream),
                    pair = ui.Label(t, "Pair", "", 22, TextAnchor.LowerCenter, UiKit.Bottom, new Vector2(0f, 54f), new Vector2(380f, 30f), UiKit.Gold)
                };
                cards[i].key = ui.Label(t, "Key", (i + 1).ToString(), 26, TextAnchor.LowerCenter, UiKit.Bottom, new Vector2(0f, 16f), new Vector2(60f, 32f), UiKit.Muted, true);
            }
            reroll = ui.Button(root, "", UiKit.Center, new Vector2(0f, -330f), new Vector2(400f, 70f), game.Reroll, 30);
            auto = ui.Button(root, "Обирати за мене надалі", UiKit.Center, new Vector2(0f, -412f), new Vector2(400f, 62f), game.EnableAutoPick, 26);
        }

        public void Show(Run run, List<Offer> offers, bool chest)
        {
            Show();
            title.text = run.PendingGifts > 0 ? (run.PendingGifts > 1 ? L.F("Дарунки: {0}", run.PendingGifts) : L.T("Останній дарунок"))
                : chest ? L.T("Скриня") : L.F("Рівень {0}", run.Level - run.PendingLevels + 1);
            auto.gameObject.SetActive(run.rules.IsEndless);
            for (int i = 0; i < cards.Length; i++)
            {
                cards[i].button.gameObject.SetActive(i < offers.Count);
                if (i < offers.Count) Fill(cards[i], offers[i], run.loadout);
            }
            reroll.interactable = run.RerollsLeft > 0;
            rerolls = run.RerollsLeft;
            RefreshPrompts();
            UiKit.Focus(cards[0].button);
            // Палець чи кнопка ривка в мить появи карток не повинні вибрати випадкову.
            ui.Lock(0.35f);
        }

        public override void RefreshPrompts()
        {
            string prompt = game.Input.Prompt(KeySlot.Reroll);
            UiKit.SetLabel(reroll, L.F("Інші картки: {0}", rerolls) + (prompt == "" ? "" : $"   ({prompt})"));
            foreach (var card in cards) card.key.enabled = game.Input.Scheme == ControlScheme.Keyboard;
        }

        void Fill(Card card, Offer offer, Loadout loadout)
        {
            card.pair.text = "";
            card.frame.color = new Color(1f, 0.75f, 0.35f, offer.type == OfferType.Evolve ? 0.9f : 0.2f);
            card.tag.color = offer.level == 1 ? UiKit.Green : UiKit.Muted;
            switch (offer.type)
            {
                case OfferType.Weapon:
                    var weapon = Defs.Weapons[offer.id];
                    card.icon.sprite = ui.art.weaponIcons[offer.id];
                    bool awake = loadout.IsEvolved(weapon.id);
                    card.name.text = loadout.NameOf(weapon.id);
                    card.tag.text = offer.level == 1 ? L.T("Нова зброя") : L.F("Рівень {0}", offer.level);
                    card.text.text = Loadout.DescribeUpgrade(weapon.id, offer.level, awake);
                    if (!awake) card.pair.text = L.F("Пара: {0}", Defs.Of(weapon.evolvesWith).name);
                    break;
                case OfferType.Evolve:
                    var evolved = Defs.Weapons[offer.id];
                    card.icon.sprite = ui.art.weaponIcons[offer.id];
                    card.name.text = evolved.evolvedName;
                    card.tag.text = L.T("Пробудження");
                    card.tag.color = UiKit.Gold;
                    card.text.text = evolved.evolvedDescription;
                    break;
                case OfferType.Passive:
                    var passive = Defs.Passives[offer.id];
                    card.icon.sprite = ui.art.passiveIcons[offer.id];
                    card.name.text = passive.name;
                    card.tag.text = offer.level == 1 ? L.T("Нова річ") : L.F("Рівень {0}", offer.level);
                    card.text.text = Loadout.DescribePassive(passive.id, offer.level);
                    foreach (var id in loadout.WeaponOrder)
                        if (Defs.Of(id).evolvesWith == passive.id && !loadout.IsEvolved(id)) card.pair.text = L.F("Пара: {0}", Defs.Of(id).name);
                    break;
                case OfferType.Gold:
                    card.icon.sprite = ui.art.coinIcon;
                    card.name.text = L.T("Монети");
                    card.tag.text = "";
                    card.text.text = L.T("+25 монет");
                    break;
                default:
                    card.icon.sprite = ui.art.heart;
                    card.name.text = L.T("Перепочинок");
                    card.tag.text = "";
                    card.text.text = L.T("+40 здоров'я");
                    break;
            }
        }
    }

    public sealed class PauseScreen : Screen
    {
        readonly Button resume;
        readonly Text build, keys, heading;

        public PauseScreen(Game game, UiKit ui, Transform canvas) : base(game, ui, canvas, "Pause")
        {
            ui.Fill(root, "Shade", new Color(0.02f, 0.02f, 0.05f, 0.65f));
            var panel = ui.Panel(root, "Panel", UiKit.Center, Vector2.zero, new Vector2(980f, 760f), UiKit.Dark).transform;
            heading = ui.Label(panel, "Title", "Перепочинок", 58, TextAnchor.UpperCenter, UiKit.Top, new Vector2(0f, -32f), new Vector2(900f, 72f), UiKit.Gold, true);
            resume = ui.Button(panel, "Далі", UiKit.TopLeft, new Vector2(50f, -150f), new Vector2(380f, 78f), game.Resume);
            ui.Button(panel, "Налаштування", UiKit.TopLeft, new Vector2(50f, -245f), new Vector2(380f, 78f), game.OpenSettings);
            ui.Button(panel, "Закінчити ніч", UiKit.TopLeft, new Vector2(50f, -340f), new Vector2(380f, 78f), game.GiveUp);
            keys = ui.Label(panel, "Keys", "", 24, TextAnchor.UpperLeft, UiKit.TopLeft, new Vector2(56f, -445f), new Vector2(380f, 120f), UiKit.Muted);
            build = ui.Label(panel, "Build", "", 28, TextAnchor.UpperLeft, UiKit.TopLeft, new Vector2(490f, -152f), new Vector2(450f, 580f), UiKit.Cream);
            build.lineSpacing = 1.12f;
        }

        public override void RefreshPrompts()
        {
            var input = game.Input;
            var lines = new List<string> { L.F("{0} — рух", input.MovePrompt) };
            if (input.Scheme == ControlScheme.Touch) lines.Add(L.T("Кнопка праворуч — ривок"));
            else lines.Add(L.F("{0} — ривок", input.Prompt(KeySlot.Dash)));
            if (input.Scheme == ControlScheme.Keyboard) lines.Add(L.T("1, 2, 3 — картки"));
            keys.text = string.Join("\n", lines);
        }

        public void Show(Run run)
        {
            Show();
            heading.text = run.rules.challenge != null ? run.rules.challenge.name : L.T(run.rules.IsEndless ? "Безкінечна ніч" : "Перепочинок");
            RefreshPrompts();
            var lines = run.loadout.WeaponOrder.Select(id => run.loadout.IsEvolved(id)
                    ? $"<color=#FFCC6B>{Defs.Of(id).evolvedName}</color>" + (run.rules.IsEndless ? $"  <color=#B8B3C7>{run.loadout.Weapon(id)}</color>" : "")
                    : $"{Defs.Of(id).name}  <color=#B8B3C7>{run.loadout.Weapon(id)}</color>")
                .Concat(run.loadout.PassiveOrder.Select(id => $"<color=#B8B3C7>{Defs.Of(id).name}  {run.loadout.Passive(id)}</color>"));
            build.text = string.Join("\n", lines);
            UiKit.Focus(resume);
        }
    }

    public sealed class ResultScreen : Screen
    {
        readonly Text title, text, coins, damage;
        readonly Button again;

        public ResultScreen(Game game, UiKit ui, Transform canvas) : base(game, ui, canvas, "Results")
        {
            ui.Fill(root, "Shade", new Color(0.02f, 0.02f, 0.05f, 0.55f));
            var panel = ui.Panel(root, "Panel", UiKit.Center, Vector2.zero, new Vector2(1120f, 800f), UiKit.Dark).transform;
            title = ui.Label(panel, "Title", "", 74, TextAnchor.UpperCenter, UiKit.Top, new Vector2(0f, -36f), new Vector2(1060f, 90f), UiKit.Gold, true);
            text = ui.Label(panel, "Text", "", 32, TextAnchor.UpperLeft, UiKit.TopLeft, new Vector2(70f, -156f), new Vector2(460f, 400f), UiKit.Cream);
            text.lineSpacing = 1.15f;
            damage = ui.Label(panel, "Damage", "", 28, TextAnchor.UpperLeft, UiKit.TopLeft, new Vector2(570f, -172f), new Vector2(490f, 380f), UiKit.Cream);
            damage.lineSpacing = 1.2f;
            ui.Icon(panel, "Coin", ui.art.coinIcon, UiKit.Bottom, new Vector2(-90f, 160f), new Vector2(56f, 56f), Color.white);
            coins = ui.Label(panel, "Coins", "", 48, TextAnchor.MiddleLeft, UiKit.Bottom, new Vector2(100f, 160f), new Vector2(300f, 56f), UiKit.Gold, true);
            again = ui.Button(panel, "Ще одна ніч", UiKit.Bottom, new Vector2(-190f, 44f), new Vector2(350f, 82f), game.Restart);
            ui.Button(panel, "До шинку", UiKit.Bottom, new Vector2(190f, 44f), new Vector2(350f, 82f), game.OpenTavern);
        }

        public void Show(Run run, bool record)
        {
            Show();
            bool won = run.Outcome == Outcome.Won;
            var challenge = run.rules.challenge;
            title.text = L.T(challenge != null ? (won ? "Виклик здолано!" : run.TimedOut ? "Час вийшов" : "Ще не цього разу")
                : won ? (run.SunComes ? "Світанок!" : "Треті півні!") : record ? (run.rules.IsEndless ? "Новий рекорд" : "Найдовша ніч") : "Вогонь згас");
            var lines = new List<string>();
            if (challenge != null) lines.Add($"<color=#FFCC6B>{challenge.name}</color>");
            lines.Add(L.F("Вистояно: {0}", UiKit.Clock(run.Time)));
            lines.Add(L.F("Рівень: {0}", run.Level));
            lines.Add(L.F("Нечисті подолано: {0}", run.Kills));
            if (run.BossesKilled > 0) lines.Add(L.F("Босів: {0}", run.BossesKilled));
            lines.Add(L.F("Ліхтарів засвічено: {0}", run.TotalLit));
            // Жарина, що лише озвалася, вже вдома.
            int embers = run.Embers.Distinct().Count(world => run.rules.embersHome == null || !run.rules.embersHome[(int)world]);
            if (embers > 0) lines.Add(L.F("Жарин здобуто: {0}", embers));
            if (run.Rescued > 0) lines.Add(L.F("Людей врятовано: {0}", run.Rescued));
            if (run.Crossings > 0) lines.Add(L.F("Світів пройдено: {0}", run.WorldsSeen));
            if (game.FoundWorlds != "") lines.Add($"<color=#FFCC6B>{L.F("Знайдено дорогу: {0}", game.FoundWorlds)}</color>");
            if (run.rules.darkness > 0) lines.Add(L.F("Темрява: {0}", run.rules.darkness));
            if (game.OpenedDarkness) lines.Add($"<color=#FFCC6B>{L.T("Відкрито темнішу ніч")}</color>");
            if (game.ChallengeReward > 0) lines.Add($"<color=#FFCC6B>{L.F("Нагорода: {0} монет", game.ChallengeReward)}</color>");
            text.text = string.Join("\n", lines);
            float total = Mathf.Max(1f, run.damageBy.Sum());
            damage.text = $"<color=#B8B3C7>{L.T("Хто скільки накоїв")}</color>\n" + string.Join("\n", run.loadout.WeaponOrder
                .OrderByDescending(id => run.damageBy[(int)id])
                .Select(id => $"{run.loadout.NameOf(id)}  <color=#FFCC6B>{run.damageBy[(int)id] / total * 100f:0}%</color>"));
            coins.text = "+" + (run.Coins + game.ChallengeReward);
            UiKit.SetLabel(again, L.T(challenge != null ? "Ще спроба" : "Ще одна ніч"));
            UiKit.Focus(again);
            ui.Lock(0.5f);
        }
    }
}
