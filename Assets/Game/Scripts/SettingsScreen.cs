using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Likhtarnyk
{
    /// <summary>Налаштування: звук, графіка, гра, керування. Діють одразу.</summary>
    public sealed class SettingsScreen : Screen
    {
        const float RowHeight = 74f, FirstRow = -186f;

        sealed class Tab { public Button button; public GameObject page; public int rows; public float step; }

        readonly Transform panel;
        readonly List<Tab> tabs = new List<Tab>();
        readonly List<Action> refreshers = new List<Action>();
        readonly Button back, wipe, languageNext;
        int current;
        bool wipeArmed, shownFullscreen;
        KeySlot? listening;
        float listenedAt = -1f;

        public Action onClose = delegate { };

        Options Options => game.Save.options;

        public SettingsScreen(Game game, UiKit ui, Transform canvas) : base(game, ui, canvas, "Settings")
        {
            ui.Fill(root, "Shade", new Color(0.02f, 0.02f, 0.05f, 0.6f));
            panel = ui.Panel(root, "Panel", UiKit.Center, Vector2.zero, new Vector2(1160f, 960f), UiKit.Dark).transform;
            ui.Label(panel, "Title", "Налаштування", 54, TextAnchor.UpperCenter, UiKit.Top, new Vector2(0f, -22f), new Vector2(1000f, 66f), UiKit.Gold, true);

            var sound = AddTab("Звук");
            Percent(sound, "Загальна гучність", () => Options.master, v => Options.master = v, 0f, 1f);
            Percent(sound, "Музика", () => Options.music, v => Options.music = v, 0f, 1f);
            Percent(sound, "Звуки", () => Options.sound, v => Options.sound = v, 0f, 1f);

            var graphics = AddTab("Графіка");
            // У браузері з повного екрана виходять і клавішею Esc, тому питаємо сам браузер.
            if (GraphicsOptions.IsWeb) Toggle(graphics, "Повний екран", () => UnityEngine.Screen.fullScreen, v => UnityEngine.Screen.fullScreen = v);
            else Toggle(graphics, "Повний екран", () => Options.fullscreen, v => Options.fullscreen = v);
            if (!GraphicsOptions.IsWeb) Row(graphics, "Роздільність", SizeName, StepSize);
            Row(graphics, "Якість", () => L.T(new[] { "Низька", "Середня", "Висока" }[Options.quality]), d => Options.quality = Mathf.Clamp(Options.quality + d, 0, 2));
            if (!GraphicsOptions.IsWeb)
            {
                Toggle(graphics, "Вертикальна синхронізація", () => Options.vsync, v => Options.vsync = v);
                Row(graphics, "Межа кадрів", () => Options.vsync ? L.T("За монітором") : Options.fpsLimit == 0 ? L.T("Без межі") : Options.fpsLimit.ToString(), StepFps);
            }
            Row(graphics, "Яскравість", () => Options.brightness > 0 ? "+" + Options.brightness : Options.brightness.ToString().Replace('-', '–'), d => Options.brightness = Mathf.Clamp(Options.brightness + d, -5, 5));
            Toggle(graphics, "Лічильник кадрів", () => Options.showFps, v => Options.showFps = v);

            var play = AddTab("Гра");
            languageNext = Row(play, "Мова", () => L.Current.name, game.StepLanguage);
            Percent(play, "Трясіння екрана", () => Options.shake, v => Options.shake = v, 0f, 1.5f);
            Percent(play, "Розмір панелей у грі", () => Options.hudScale, v => Options.hudScale = v, 0.7f, 1.4f);
            Toggle(play, "Цифри шкоди", () => Options.numbers, v => Options.numbers = v);
            Toggle(play, "Спалахи від ударів", () => Options.flashes, v => Options.flashes = v);
            Toggle(play, "Стрілки до ліхтарів і босів", () => Options.pointers, v => Options.pointers = v);
            Toggle(play, "Пауза, коли гра у фоні", () => Options.pauseInBackground, v => Options.pauseInBackground = v);
            Toggle(play, "Автовибір карток (безкінечна ніч)", () => Options.autoPick, v => Options.autoPick = v);
            wipe = WideButton(play, "", Wipe);

            // Рядків тут найбільше, тож вони трохи тісніші.
            var keys = AddTab("Керування", 66f);
            string[] names = { "Вгору", "Вниз", "Вліво", "Вправо", "Ривок", "Пауза", "Інші картки" };
            foreach (KeySlot slot in Enum.GetValues(typeof(KeySlot))) KeyRow(keys, names[(int)slot], slot);
            Toggle(keys, "Нерухомий джойстик на екрані", () => Options.fixedStick, v => Options.fixedStick = v);
            Toggle(keys, "Вібрація геймпада", () => Options.rumble, v => Options.rumble = v);
            WideButton(keys, "Повернути типові клавіші", () =>
            {
                Options.keys = new string[Options.keys.Length];
                Apply();
            });

            for (int i = 0; i < tabs.Count; i++)
            {
                int index = i;
                tabs[i].button = ui.Button(panel, tabs[i].page.name, UiKit.Top, new Vector2((i - 1.5f) * 262f, -98f), new Vector2(250f, 64f), () => Open(index), 30);
            }
            ui.Button(panel, "Типові налаштування", UiKit.Bottom, new Vector2(-210f, 28f), new Vector2(400f, 72f), ResetAll, 30);
            back = ui.Button(panel, "Готово", UiKit.Bottom, new Vector2(210f, 28f), new Vector2(400f, 72f), () => onClose(), 34);
        }

        // ---------- Побудова рядків ----------

        Tab AddTab(string name, float step = RowHeight)
        {
            var page = ui.Group(panel, name).gameObject;
            var tab = new Tab { page = page, step = step };
            tabs.Add(tab);
            return tab;
        }

        float NextY(Tab tab) => FirstRow - tab.step * tab.rows++;

        Button Row(Tab tab, string label, Func<string> value, Action<int> change)
        {
            float y = NextY(tab);
            var page = tab.page.transform;
            ui.Label(page, label, label, 31, TextAnchor.MiddleLeft, UiKit.TopLeft, new Vector2(70f, y), new Vector2(560f, 64f), UiKit.Cream);
            ui.Button(page, "‹", UiKit.TopRight, new Vector2(-420f, y), new Vector2(84f, 64f), () => { change(-1); Apply(); }, 42);
            var next = ui.Button(page, "›", UiKit.TopRight, new Vector2(-70f, y), new Vector2(84f, 64f), () => { change(1); Apply(); }, 42);
            var text = ui.Label(page, label + " Value", "", 31, TextAnchor.MiddleCenter, UiKit.TopRight, new Vector2(-160f, y), new Vector2(254f, 60f), UiKit.Gold, true);
            refreshers.Add(() => text.text = value());
            return next;
        }

        void Percent(Tab tab, string label, Func<float> get, Action<float> set, float min, float max) =>
            Row(tab, label, () => Mathf.RoundToInt(get() * 100f) + "%", d => set(Mathf.Clamp(Mathf.Round(get() * 10f + d) / 10f, min, max)));

        void Toggle(Tab tab, string label, Func<bool> get, Action<bool> set) =>
            Row(tab, label, () => L.T(get() ? "Так" : "Ні"), _ => set(!get()));

        void KeyRow(Tab tab, string label, KeySlot slot)
        {
            float y = NextY(tab);
            var page = tab.page.transform;
            ui.Label(page, label, label, 31, TextAnchor.MiddleLeft, UiKit.TopLeft, new Vector2(70f, y), new Vector2(560f, 64f), UiKit.Cream);
            var button = ui.Button(page, "", UiKit.TopRight, new Vector2(-70f, y), new Vector2(434f, 60f), () => Listen(slot), 30);
            refreshers.Add(() => UiKit.SetLabel(button, listening == slot ? L.T("Натисни клавішу...") : GameInput.KeyName(game.Input.PathOf(slot))));
        }

        Button WideButton(Tab tab, string label, Action action)
        {
            float y = NextY(tab) - 8f;
            return ui.Button(tab.page.transform, label, UiKit.Top, new Vector2(0f, y), new Vector2(560f, 62f), action, 28);
        }

        // ---------- Дії ----------

        string SizeName() => Options.width == 0 ? L.T("Типова") : $"{Options.width}×{Options.height}";

        void StepSize(int step)
        {
            int index = Array.FindIndex(GraphicsOptions.Sizes, s => s.x == Options.width);
            index = Mathf.Clamp(index + step, -1, GraphicsOptions.Sizes.Length - 1);
            Options.width = index < 0 ? 0 : GraphicsOptions.Sizes[index].x;
            Options.height = index < 0 ? 0 : GraphicsOptions.Sizes[index].y;
        }

        void StepFps(int step)
        {
            int[] limits = { 30, 60, 90, 120, 144, 240, 0 };
            Options.vsync = false;
            Options.fpsLimit = limits[Mathf.Clamp(Array.IndexOf(limits, Options.fpsLimit) + step, 0, limits.Length - 1)];
        }

        void Listen(KeySlot slot)
        {
            // Щойно обрана клавіша (наприклад, Enter) не повинна одразу натиснути кнопку знову.
            if (game.Input.IsRebinding || Time.unscaledTime - listenedAt < 0.3f) return;
            listening = slot;
            game.Input.Rebind(slot, Options.keys, () =>
            {
                listening = null;
                listenedAt = Time.unscaledTime;
                Apply();
            });
            Refresh();
        }

        void Wipe()
        {
            if (!wipeArmed) wipeArmed = true;
            else
            {
                wipeArmed = false;
                game.WipeProgress();
            }
            Refresh();
        }

        void ResetAll()
        {
            game.Save.options = Options.Defaults(game.Save.options.language);
            Apply();
        }

        void Apply()
        {
            wipeArmed = false;
            game.ApplySettings();
            Refresh();
        }

        public override void Tick(float dt)
        {
            base.Tick(dt);
            if (!GraphicsOptions.IsWeb || shownFullscreen == UnityEngine.Screen.fullScreen) return;
            shownFullscreen = UnityEngine.Screen.fullScreen;
            Refresh();
        }

        public int CurrentTab => current;
        public void FocusLanguage() => UiKit.Focus(languageNext);

        public void StepTab(int step)
        {
            Open((current + step + tabs.Count) % tabs.Count);
            UiKit.Focus(tabs[current].button);
        }

        public void Open(int tab)
        {
            current = tab;
            wipeArmed = false;
            Refresh();
        }

        public override void Show()
        {
            base.Show();
            Open(current);
            UiKit.Focus(tabs[current].button);
        }

        void Refresh()
        {
            for (int i = 0; i < tabs.Count; i++)
            {
                tabs[i].page.SetActive(i == current);
                tabs[i].button.transform.Find("Label").GetComponent<Text>().color = i == current ? UiKit.Gold : UiKit.Muted;
            }
            foreach (var refresh in refreshers) refresh();
            UiKit.SetLabel(wipe, L.T(wipeArmed ? "Точно стерти? Натисни ще раз" : "Стерти весь прогрес"));
            wipe.interactable = game.State == GameState.Menu;
        }
    }
}
