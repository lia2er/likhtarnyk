using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Likhtarnyk
{
    /// <summary>Підписи над столами, підказка дії та розмова. Кнопок у фокусі тут немає: герой ходить сам.</summary>
    public sealed class TavernScreen : Screen
    {
        /// <summary>Скільки тиші після сказаного чекають гості, перш ніж озватися.</summary>
        const float Breath = 2f;
        const float TalkFade = 5f;

        readonly RectTransform[] signs = new RectTransform[Tavern.Stations.Length];
        readonly UiButton[] signScales = new UiButton[Tavern.Stations.Length];
        readonly Text[] signTexts = new Text[Tavern.Stations.Length];
        readonly Text coins, prompt, speaker, speech, further, meal;
        readonly GameObject promptBox, mealBox;
        readonly Text quest;
        readonly RectTransform questBox;
        readonly Image[] embers = new Image[Biomes.All.Length];
        readonly Image mealIcon;
        readonly CanvasGroup talk;
        readonly Queue<(string who, string text)> lines = new Queue<(string who, string text)>();
        string speaking = "", fullSpeech = "";
        bool conversation;
        /// <summary>Скільки літер уже видно та скільки секунд минуло, відколи видно всі.</summary>
        float spoken, silence;

        public TavernScreen(Game game, UiKit ui, Transform canvas) : base(game, ui, canvas, "Tavern")
        {
            for (int i = 0; i < signs.Length; i++)
            {
                var station = Tavern.Stations[i];
                // Підпис можна натиснути мишкою чи пальцем, щоб не йти пішки.
                var button = ui.Button(root, station.name, UiKit.BottomLeft, Vector2.zero, new Vector2(230f, 50f), () => game.Visit(station), 25);
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.colors = Quiet(button.colors);
                signs[i] = (RectTransform)button.transform;
                signs[i].pivot = UiKit.Bottom;
                signScales[i] = button.GetComponent<UiButton>();
                signTexts[i] = button.transform.Find("Label").GetComponent<Text>();
            }

            ui.Icon(root, "Coin", ui.art.coinIcon, UiKit.TopRight, new Vector2(-50f, -40f), new Vector2(48f, 48f), Color.white);
            coins = UiKit.Shadowed(ui.Label(root, "Coins", "", 42, TextAnchor.MiddleRight, UiKit.TopRight, new Vector2(-112f, -40f), new Vector2(300f, 48f), UiKit.Cream, true));
            mealBox = ui.Box(root, "Meal", UiKit.TopRight, new Vector2(-50f, -106f), new Vector2(420f, 48f)).gameObject;
            mealIcon = ui.Icon(mealBox.transform, "Icon", null, UiKit.Right, Vector2.zero, new Vector2(48f, 48f), Color.white);
            meal = UiKit.Shadowed(ui.Label(mealBox.transform, "Text", "", 26, TextAnchor.MiddleRight, UiKit.Right, new Vector2(-62f, 0f), new Vector2(350f, 48f), UiKit.Muted));

            var title = UiKit.Shadowed(ui.Label(root, "Title", "Шинок «Під ліхтарем»", 44, TextAnchor.UpperLeft, UiKit.TopLeft, new Vector2(250f, -40f), new Vector2(700f, 60f), UiKit.Gold, true));
            title.alignment = TextAnchor.MiddleLeft;
            // Без підкладки напис губиться на світлій стіні.
            questBox = ui.Panel(root, "Quest Box", UiKit.TopLeft, new Vector2(238f, -94f), new Vector2(240f, 54f), new Color(0.055f, 0.06f, 0.11f, 0.72f)).rectTransform;
            for (int i = 0; i < embers.Length; i++) embers[i] = ui.Icon(root, "Ember", ui.art.emberIcon, UiKit.TopLeft, new Vector2(250f + i * 50f, -98f), new Vector2(46f, 46f), Color.white);
            quest = UiKit.Shadowed(ui.Label(root, "Quest", "", 28, TextAnchor.MiddleLeft, UiKit.TopLeft, new Vector2(464f, -98f), new Vector2(760f, 46f), UiKit.Cream));
            var menu = ui.Button(root, "Меню", UiKit.TopLeft, new Vector2(40f, -36f), new Vector2(180f, 62f), game.OpenMenu, 28);
            menu.navigation = new Navigation { mode = Navigation.Mode.None };

            var box = ui.Panel(root, "Prompt", UiKit.Bottom, new Vector2(0f, 44f), new Vector2(560f, 66f), UiKit.Dark);
            promptBox = box.gameObject;
            prompt = ui.Label(box.transform, "Text", "", 30, TextAnchor.MiddleCenter, UiKit.Center, Vector2.zero, new Vector2(530f, 60f), UiKit.Gold, true);

            var talkBox = ui.Panel(root, "Talk", UiKit.Bottom, new Vector2(0f, 122f), new Vector2(1100f, 158f), UiKit.Dark);
            talk = talkBox.gameObject.AddComponent<CanvasGroup>();
            talk.blocksRaycasts = false;
            talk.alpha = 0f;
            speaker = ui.Label(talkBox.transform, "Speaker", "", 32, TextAnchor.UpperLeft, UiKit.TopLeft, new Vector2(34f, -14f), new Vector2(700f, 38f), UiKit.Gold, true);
            speech = ui.Label(talkBox.transform, "Speech", "", 29, TextAnchor.UpperLeft, UiKit.TopLeft, new Vector2(34f, -58f), new Vector2(1032f, 88f), UiKit.Cream);
            further = ui.Label(talkBox.transform, "Further", "", 26, TextAnchor.UpperRight, UiKit.TopRight, new Vector2(-34f, -17f), new Vector2(320f, 34f), UiKit.Gold, true);
            // Мишкою й пальцем гортають, натиснувши на саму розмову.
            talkBox.raycastTarget = true;
            var press = talkBox.gameObject.AddComponent<Button>();
            press.transition = Selectable.Transition.None;
            press.navigation = new Navigation { mode = Navigation.Mode.None };
            press.onClick.AddListener(Continue);
        }

        static ColorBlock Quiet(ColorBlock colors)
        {
            colors.normalColor = colors.selectedColor = new Color(0.055f, 0.06f, 0.11f, 0.72f);
            return colors;
        }

        /// <summary>Хтось говорить або щойно договорив: іншим ще зарано озиватися.</summary>
        public bool IsBusy => IsTyping || lines.Count > 0 || silence < Breath;
        bool IsTyping => spoken < fullSpeech.Length;
        /// <summary>Розмову з кількох реплік ще не дослухали. Доти кнопка дії гортає її, а не відкриває столи.</summary>
        public bool Unfinished => conversation && (IsTyping || lines.Count > 0);

        /// <summary>Нова розмова: недоказане з попередньої вже ні до чого.</summary>
        public void Say(params (string who, string text)[] talk)
        {
            lines.Clear();
            foreach (var line in talk) lines.Enqueue(line);
            conversation = talk.Length > 1;
            NextLine();
        }

        void NextLine()
        {
            string text;
            (speaking, text) = lines.Dequeue();
            speaker.text = L.T(speaking);
            fullSpeech = L.T(text);
            spoken = silence = 0f;
        }

        /// <summary>Далі: спершу додруковує сказане, потім гортає. Сама розмова не йде, щоб кожен читав у своєму темпі.</summary>
        public void Continue()
        {
            if (IsTyping) spoken = fullSpeech.Length;
            else if (lines.Count > 0) NextLine();
        }

        /// <summary>Натиснули біля людини: якщо вона ще не договорила, то веде далі. Інакше false.</summary>
        public bool Hurry(string who)
        {
            if (speaking != who || !IsTyping && lines.Count == 0) return false;
            Continue();
            return true;
        }

        public override void Show()
        {
            base.Show();
            UiKit.Focus(null);
            coins.text = game.Save.coins.ToString();
            quest.text = game.Save.Quest;
            questBox.sizeDelta = new Vector2(250f + Mathf.Min(quest.preferredWidth, quest.rectTransform.sizeDelta.x), questBox.sizeDelta.y);
            for (int i = 0; i < embers.Length; i++) embers[i].color = game.Save.embers[i] ? Color.white : new Color(0.25f, 0.25f, 0.35f, 0.6f);
            bool fed = game.Save.meal != (int)MealId.None;
            mealBox.SetActive(fed);
            if (!fed) return;
            mealIcon.sprite = ui.art.mealIcons[game.Save.meal - 1];
            meal.text = L.F("На дорогу: {0}", Defs.Of((MealId)game.Save.meal).name);
        }

        public override void Tick(float dt)
        {
            base.Tick(dt);
            var tavern = game.Tavern;
            if (tavern == null) return;
            var view = game.View;
            var size = root.rect.size;
            for (int i = 0; i < signs.Length; i++)
            {
                var station = Tavern.Stations[i];
                var point = view.WorldToViewportPoint(station.label);
                signs[i].anchoredPosition = new Vector2(Mathf.Clamp(point.x * size.x, 130f, size.x - 130f), Mathf.Min(point.y * size.y, size.y - 170f));
                bool near = tavern.Near == station;
                signTexts[i].color = near ? UiKit.Gold : UiKit.Cream;
                signScales[i].baseScale = near ? 1.14f : 0.94f;
            }
            // Виділення лишається після натискання мишкою й заважало б Enter.
            if (EventSystem.current && EventSystem.current.currentSelectedGameObject) EventSystem.current.SetSelectedGameObject(null);

            bool touch = game.Input.Scheme == ControlScheme.Touch;
            promptBox.SetActive(tavern.Near != null && !touch && !Unfinished);
            if (tavern.Near != null) prompt.text = $"{game.Input.UsePrompt} — {tavern.Near.action}";

            if (!IsTyping) silence += dt;
            spoken = Mathf.Min(fullSpeech.Length, spoken + dt * 55f);
            speech.text = fullSpeech.Substring(0, Mathf.FloorToInt(spoken));
            further.enabled = Unfinished && !IsTyping;
            if (further.enabled) further.text = touch ? L.T("Далі") : $"{game.Input.UsePrompt} — {L.T("Далі")}";
            talk.blocksRaycasts = Unfinished;
            talk.alpha = Mathf.MoveTowards(talk.alpha, Unfinished || silence < TalkFade + fullSpeech.Length * 0.04f ? 1f : 0f, dt * 5f);
        }
    }

    /// <summary>Двері: куди, у яку темряву й чи надовго.</summary>
    public sealed class ExpeditionScreen : Screen
    {
        sealed class Card { public BiomeDef def; public Button button; public Image icon, chosen, ember; public Text name, text; }

        readonly List<Card> cards = new List<Card>();
        readonly Text darkness, note;
        readonly Button start, endless, darker, lighter;

        public ExpeditionScreen(Game game, UiKit ui, Transform canvas) : base(game, ui, canvas, "Expedition")
        {
            ui.Fill(root, "Shade", new Color(0.02f, 0.02f, 0.05f, 0.6f));
            var panel = ui.Panel(root, "Panel", UiKit.Center, Vector2.zero, new Vector2(1640f, 900f), UiKit.Dark).transform;
            ui.Label(panel, "Title", "Куди цієї ночі?", 60, TextAnchor.UpperLeft, UiKit.TopLeft, new Vector2(50f, -26f), new Vector2(900f, 76f), UiKit.Gold, true);
            note = ui.Label(panel, "Note", "Нові світи відкриваються, коли пройдеш крізь браму", 26, TextAnchor.UpperLeft, UiKit.TopLeft, new Vector2(52f, -104f), new Vector2(1100f, 38f), UiKit.Muted);

            for (int i = 0; i < Biomes.All.Length; i++)
            {
                var def = Biomes.All[i];
                var button = ui.Button(panel, def.id.ToString(), UiKit.Top, new Vector2((i - 1.5f) * 392f, -166f), new Vector2(372f, 420f), () => game.ChooseWorld(def.id));
                button.GetComponent<UiButton>().selectedScale = 1.03f;
                UiKit.SetLabel(button, "");
                var t = button.transform;
                cards.Add(new Card
                {
                    def = def, button = button,
                    icon = ui.Icon(t, "Icon", ui.art.biomes[i].icon, UiKit.Top, new Vector2(0f, -28f), new Vector2(150f, 150f), Color.white),
                    chosen = ui.Icon(t, "Chosen", ui.art.lantern, UiKit.TopRight, new Vector2(-14f, -12f), new Vector2(50f, 50f), Color.white),
                    ember = ui.Icon(t, "Ember", ui.art.emberIcon, UiKit.TopLeft, new Vector2(14f, -12f), new Vector2(50f, 50f), Color.white),
                    name = ui.Label(t, "Name", def.name, 34, TextAnchor.UpperCenter, UiKit.Top, new Vector2(0f, -196f), new Vector2(340f, 46f), UiKit.Cream, true),
                    text = ui.Label(t, "Text", "", 26, TextAnchor.UpperCenter, UiKit.Top, new Vector2(0f, -250f), new Vector2(330f, 150f), UiKit.Muted)
                });
            }

            var row = ui.Panel(panel, "Darkness", UiKit.Bottom, new Vector2(0f, 206f), new Vector2(560f, 70f), new Color(1f, 1f, 1f, 0.06f)).transform;
            lighter = ui.Button(row, "‹", UiKit.Left, new Vector2(8f, 0f), new Vector2(60f, 56f), () => game.ChangeDarkness(-1), 38);
            darker = ui.Button(row, "›", UiKit.Right, new Vector2(-8f, 0f), new Vector2(60f, 56f), () => game.ChangeDarkness(1), 38);
            darkness = ui.Label(row, "Text", "", 28, TextAnchor.MiddleCenter, UiKit.Center, Vector2.zero, new Vector2(410f, 60f), UiKit.Cream);
            start = ui.Button(panel, "Вирушити в ніч", UiKit.Bottom, new Vector2(-290f, 104f), new Vector2(560f, 84f), game.StartRun, 36);
            endless = ui.Button(panel, "Безкінечна ніч", UiKit.Bottom, new Vector2(290f, 104f), new Vector2(560f, 84f), game.StartEndless, 36);
            ui.Button(panel, "Назад", UiKit.Bottom, new Vector2(0f, 24f), new Vector2(320f, 62f), game.CloseScreen, 30);
        }

        public override void Show()
        {
            base.Show();
            Refresh();
            UiKit.Focus(start);
        }

        public void Refresh()
        {
            var save = game.Save;
            bool all = true;
            foreach (var card in cards)
            {
                bool open = save.IsOpen(card.def.id);
                all &= open;
                card.button.interactable = open;
                card.icon.color = open ? Color.white : new Color(0f, 0f, 0f, 0.55f);
                card.name.color = open ? UiKit.Cream : UiKit.Muted;
                card.text.text = open ? card.def.description : L.T("Дорогу ще не знайдено");
                card.ember.enabled = save.embers[(int)card.def.id];
                card.chosen.enabled = open && save.startWorld == (int)card.def.id;
            }
            note.enabled = !all;
            darkness.text = save.darknessOpen == 0 ? L.T("Темніші ночі — після перемоги над Вієм")
                : save.darkness == 0 ? L.T("Звичайна ніч") : L.F("Темрява {0}: +{1:0}% монет", save.darkness, (Defs.DarknessGold(save.darkness) - 1f) * 100f);
            lighter.interactable = save.darkness > 0;
            darker.interactable = save.darkness < save.darknessOpen;
        }
    }

    /// <summary>Піч: одна страва на наступну ніч.</summary>
    public sealed class MealScreen : Screen
    {
        sealed class Row { public MealDef def; public Button button; }

        readonly List<Row> rows = new List<Row>();
        readonly Text coins;
        readonly Button back;

        public MealScreen(Game game, UiKit ui, Transform canvas) : base(game, ui, canvas, "Meals")
        {
            ui.Fill(root, "Shade", new Color(0.02f, 0.02f, 0.05f, 0.55f));
            var panel = ui.Panel(root, "Panel", UiKit.Center, Vector2.zero, new Vector2(1180f, 720f), UiKit.Dark).transform;
            ui.Label(panel, "Title", "Що на печі", 60, TextAnchor.UpperLeft, UiKit.TopLeft, new Vector2(50f, -26f), new Vector2(700f, 76f), UiKit.Gold, true);
            ui.Label(panel, "Text", "Одна страва на одну ніч. У викликах не діє.", 26, TextAnchor.UpperLeft, UiKit.TopLeft, new Vector2(52f, -104f), new Vector2(900f, 38f), UiKit.Muted);
            ui.Icon(panel, "Coin", ui.art.coinIcon, UiKit.TopRight, new Vector2(-50f, -44f), new Vector2(48f, 48f), Color.white);
            coins = ui.Label(panel, "Coins", "", 42, TextAnchor.MiddleRight, UiKit.TopRight, new Vector2(-112f, -44f), new Vector2(300f, 48f), UiKit.Cream, true);
            for (int i = 0; i < Defs.Meals.Length; i++)
            {
                var def = Defs.Meals[i];
                var line = ui.Panel(panel, def.name, UiKit.Top, new Vector2(0f, -164f - i * 108f), new Vector2(1080f, 96f), new Color(1f, 1f, 1f, 0.05f)).transform;
                ui.Icon(line, "Icon", ui.art.mealIcons[i], UiKit.Left, new Vector2(18f, 0f), new Vector2(74f, 74f), Color.white);
                ui.Label(line, "Name", def.name, 34, TextAnchor.MiddleLeft, UiKit.Left, new Vector2(114f, 0f), new Vector2(210f, 70f), UiKit.Cream, true);
                ui.Label(line, "Text", def.description, 26, TextAnchor.MiddleLeft, UiKit.Left, new Vector2(334f, 0f), new Vector2(480f, 80f), UiKit.Muted);
                rows.Add(new Row { def = def, button = ui.Button(line, "", UiKit.Right, new Vector2(-14f, 0f), new Vector2(230f, 66f), () => game.OrderMeal(def.id), 28) });
            }
            back = ui.Button(panel, "Назад", UiKit.Bottom, new Vector2(0f, 26f), new Vector2(320f, 70f), game.CloseScreen);
        }

        public override void Show()
        {
            base.Show();
            Refresh();
            foreach (var row in rows)
                if (row.button.interactable) { UiKit.Focus(row.button); return; }
            UiKit.Focus(back);
        }

        public void Refresh()
        {
            coins.text = game.Save.coins.ToString();
            foreach (var row in rows)
            {
                bool ordered = game.Save.meal == (int)row.def.id;
                row.button.interactable = !ordered && game.Save.coins >= row.def.price;
                UiKit.SetLabel(row.button, ordered ? L.T("Замовлено") : L.F("{0} монет", row.def.price));
            }
            if (UiKit.ShowFocus && EventSystem.current && EventSystem.current.currentSelectedGameObject is { } selected
                && selected.TryGetComponent<Button>(out var button) && !button.interactable) UiKit.Focus(back);
        }
    }

    /// <summary>Товариство за столом: обрати або покликати героя.</summary>
    public sealed class HeroScreen : Screen
    {
        sealed class Card { public HeroDef def; public Button button; public Image portrait; }

        readonly List<Card> cards = new List<Card>();
        readonly Text coins;

        public HeroScreen(Game game, UiKit ui, Transform canvas) : base(game, ui, canvas, "Heroes")
        {
            ui.Fill(root, "Shade", new Color(0.02f, 0.02f, 0.05f, 0.55f));
            var panel = ui.Panel(root, "Panel", UiKit.Center, Vector2.zero, new Vector2(1420f, 860f), UiKit.Dark).transform;
            ui.Label(panel, "Title", "Хто йде в ніч", 60, TextAnchor.UpperLeft, UiKit.TopLeft, new Vector2(50f, -26f), new Vector2(800f, 76f), UiKit.Gold, true);
            ui.Icon(panel, "Coin", ui.art.coinIcon, UiKit.TopRight, new Vector2(-50f, -44f), new Vector2(48f, 48f), Color.white);
            coins = ui.Label(panel, "Coins", "", 42, TextAnchor.MiddleRight, UiKit.TopRight, new Vector2(-112f, -44f), new Vector2(300f, 48f), UiKit.Cream, true);
            for (int i = 0; i < Defs.Heroes.Length; i++)
            {
                var def = Defs.Heroes[i];
                var t = ui.Panel(panel, def.id.ToString(), UiKit.Top, new Vector2((i - 1) * 448f, -130f), new Vector2(424f, 600f), new Color(1f, 1f, 1f, 0.05f)).transform;
                var portrait = ui.Icon(t, "Portrait", ui.art.heroPortraits[i], UiKit.Top, new Vector2(0f, -20f), new Vector2(250f, 250f), Color.white);
                ui.Label(t, "Name", def.name, 40, TextAnchor.UpperCenter, UiKit.Top, new Vector2(0f, -282f), new Vector2(390f, 50f), UiKit.Gold, true);
                ui.Label(t, "Text", def.description, 26, TextAnchor.UpperCenter, UiKit.Top, new Vector2(0f, -338f), new Vector2(380f, 104f), UiKit.Cream);
                ui.Icon(t, "Weapon", ui.art.weaponIcons[(int)def.weapon], UiKit.BottomLeft, new Vector2(60f, 102f), new Vector2(54f, 54f), Color.white);
                ui.Label(t, "Weapon Name", Defs.Of(def.weapon).name, 27, TextAnchor.MiddleLeft, UiKit.BottomLeft, new Vector2(126f, 102f), new Vector2(270f, 54f), UiKit.Muted);
                cards.Add(new Card { def = def, portrait = portrait, button = ui.Button(t, "", UiKit.Bottom, new Vector2(0f, 20f), new Vector2(380f, 70f), () => game.PickHero(def.id), 30) });
            }
            ui.Button(panel, "Назад", UiKit.Bottom, new Vector2(0f, 26f), new Vector2(320f, 70f), game.CloseScreen);
        }

        public override void Show()
        {
            base.Show();
            Refresh();
            UiKit.Focus(cards[(int)game.SelectedHero].button);
        }

        public void Refresh()
        {
            coins.text = game.Save.coins.ToString();
            foreach (var card in cards)
            {
                bool owned = game.Save.heroes[(int)card.def.id], current = game.SelectedHero == card.def.id;
                card.portrait.color = owned ? Color.white : new Color(0.45f, 0.45f, 0.55f, 1f);
                card.button.interactable = owned || game.Save.coins >= card.def.price;
                UiKit.SetLabel(card.button, current && owned ? L.T("Готовий іти") : owned ? L.T("Покликати з собою") : L.F("Покликати: {0}", card.def.price));
            }
        }
    }

    /// <summary>Книга нечисті: кого здолано, як б'ється і які чари накладає.</summary>
    public sealed class BestiaryScreen : Screen
    {
        sealed class Cell { public EnemyDef def; public Button button; public Image portrait; public Text count, unknown; }

        readonly List<Cell> cells = new List<Cell>();
        readonly Text progress, name, facts, about, debuffName, debuffText;
        readonly Image portrait, debuffIcon;
        GameObject shown;

        public BestiaryScreen(Game game, UiKit ui, Transform canvas) : base(game, ui, canvas, "Bestiary")
        {
            const int columns = 5;
            ui.Fill(root, "Shade", new Color(0.02f, 0.02f, 0.05f, 0.55f));
            var panel = ui.Panel(root, "Panel", UiKit.Center, Vector2.zero, new Vector2(1560f, 920f), UiKit.Dark).transform;
            ui.Label(panel, "Title", "Книга нечисті", 60, TextAnchor.UpperLeft, UiKit.TopLeft, new Vector2(50f, -26f), new Vector2(800f, 76f), UiKit.Gold, true);
            progress = ui.Label(panel, "Progress", "", 38, TextAnchor.UpperRight, UiKit.TopRight, new Vector2(-50f, -42f), new Vector2(400f, 50f), UiKit.Cream, true);
            for (int i = 0; i < Order.Length; i++)
            {
                var def = Defs.Of(Order[i]);
                var button = ui.Button(panel, def.kind.ToString(), UiKit.TopLeft, new Vector2(50f + i % columns * 176f, -124f - i / columns * 172f), new Vector2(166f, 162f), delegate { });
                button.GetComponent<UiButton>().selectedScale = 1.04f;
                UiKit.SetLabel(button, "");
                cells.Add(new Cell
                {
                    def = def, button = button,
                    portrait = ui.Icon(button.transform, "Portrait", ui.art.enemyPortraits[(int)def.kind], UiKit.Center, Vector2.zero, new Vector2(146f, 142f), Color.white),
                    count = UiKit.Shadowed(ui.Label(button.transform, "Count", "", 24, TextAnchor.LowerRight, UiKit.BottomRight, new Vector2(-14f, 10f), new Vector2(130f, 30f), UiKit.Gold, true)),
                    unknown = ui.Label(button.transform, "Unknown", "?", 72, TextAnchor.MiddleCenter, UiKit.Center, Vector2.zero, new Vector2(120f, 120f), UiKit.Muted, true)
                });
            }

            var page = ui.Panel(panel, "Page", UiKit.TopRight, new Vector2(-50f, -124f), new Vector2(530f, 678f), new Color(1f, 1f, 1f, 0.05f)).transform;
            portrait = ui.Icon(page, "Portrait", null, UiKit.Top, new Vector2(0f, -20f), new Vector2(230f, 230f), Color.white);
            name = ui.Label(page, "Name", "", 42, TextAnchor.UpperCenter, UiKit.Top, new Vector2(0f, -262f), new Vector2(490f, 54f), UiKit.Gold, true);
            facts = ui.Label(page, "Facts", "", 26, TextAnchor.UpperCenter, UiKit.Top, new Vector2(0f, -318f), new Vector2(490f, 34f), UiKit.Muted);
            about = ui.Label(page, "About", "", 29, TextAnchor.UpperCenter, UiKit.Top, new Vector2(0f, -364f), new Vector2(480f, 150f), UiKit.Cream);
            debuffIcon = ui.Icon(page, "Debuff", null, UiKit.BottomLeft, new Vector2(24f, 34f), new Vector2(84f, 84f), Color.white);
            debuffName = ui.Label(page, "Debuff Name", "", 28, TextAnchor.UpperLeft, UiKit.BottomLeft, new Vector2(124f, 88f), new Vector2(380f, 36f), UiKit.Gold, true);
            debuffText = ui.Label(page, "Debuff Text", "", 24, TextAnchor.UpperLeft, UiKit.BottomLeft, new Vector2(124f, 18f), new Vector2(380f, 68f), UiKit.Muted);
            ui.Button(panel, "Назад", UiKit.Bottom, new Vector2(0f, 26f), new Vector2(320f, 70f), game.CloseScreen);
        }

        /// <summary>За світами: ліс, болото, гори, згарище, наостанок Вій.</summary>
        static readonly EnemyKind[] Order =
        {
            EnemyKind.Moth, EnemyKind.Shadow, EnemyKind.Bat, EnemyKind.Upyr, EnemyKind.Swamp, EnemyKind.Wolf, EnemyKind.WolfKing, EnemyKind.Mara,
            EnemyKind.Leech, EnemyKind.Drowned, EnemyKind.Vodianyk, EnemyKind.SnowWisp, EnemyKind.Frostling, EnemyKind.Khuha,
            EnemyKind.Ashling, EnemyKind.Imp, EnemyKind.Witch, EnemyKind.Zmii, EnemyKind.Viy
        };

        public override void Show()
        {
            base.Show();
            int known = 0;
            foreach (var cell in cells)
            {
                int slain = game.Save.slain[(int)cell.def.kind];
                if (slain > 0) known++;
                cell.portrait.enabled = slain > 0;
                cell.unknown.enabled = slain == 0;
                cell.count.text = slain > 0 ? UiKit.Short(slain) : "";
            }
            progress.text = L.F("{0} з {1}", known, cells.Count);
            shown = null;
            Open(cells[0]);
            UiKit.Focus(cells[0].button);
        }

        public override void Tick(float dt)
        {
            base.Tick(dt);
            var selected = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            if (!selected || selected == shown) return;
            foreach (var cell in cells)
                if (cell.button.gameObject == selected) { Open(cell); return; }
        }

        void Open(Cell cell)
        {
            shown = cell.button.gameObject;
            var def = cell.def;
            int slain = game.Save.slain[(int)def.kind];
            bool known = slain > 0;
            portrait.sprite = ui.art.enemyPortraits[(int)def.kind];
            portrait.enabled = known;
            name.text = known ? def.name : "???";
            facts.text = known ? L.F("Подолано: {0}", UiKit.Short(slain)) : "";
            about.text = known ? def.about : L.T("Здолай, щоб дізнатися більше");
            var debuff = Enemies.DebuffOf(def.kind);
            bool cursed = known && debuff.HasValue;
            debuffIcon.enabled = debuffName.enabled = debuffText.enabled = cursed;
            if (!cursed) return;
            var spell = Debuffs.Of(debuff.Value);
            debuffIcon.sprite = ui.art.debuffIcons[(int)spell.id];
            debuffName.text = spell.name;
            debuffText.text = spell.description;
        }
    }
}
