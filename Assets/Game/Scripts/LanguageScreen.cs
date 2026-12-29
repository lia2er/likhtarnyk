using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Likhtarnyk
{
    /// <summary>Сітка мов: сама з'являється під час першого запуску, далі відкривається кнопкою в меню.</summary>
    public sealed class LanguageScreen : Screen
    {
        const int Columns = 3;

        readonly List<Button> buttons = new List<Button>();
        readonly Text title;

        public LanguageScreen(Game game, UiKit ui, Transform canvas) : base(game, ui, canvas, "Languages")
        {
            ui.Fill(root, "Shade", new Color(0.02f, 0.02f, 0.05f, 0.6f));
            var panel = ui.Panel(root, "Panel", UiKit.Center, Vector2.zero, new Vector2(1320f, 700f), UiKit.Dark).transform;
            title = ui.Label(panel, "Title", "Обери мову", 64, TextAnchor.MiddleCenter, UiKit.Top, new Vector2(0f, -40f), new Vector2(1200f, 90f), UiKit.Gold, true);
            for (int i = 0; i < L.All.Length; i++)
            {
                var language = L.All[i];
                int row = i / Columns, inRow = Mathf.Min(Columns, L.All.Length - row * Columns);
                var position = new Vector2((i % Columns - (inRow - 1) / 2f) * 410f, -170f - row * 160f);
                buttons.Add(ui.Button(panel, language.name, UiKit.Top, position, new Vector2(390f, 136f), () => game.ChooseLanguage(language.code), 42));
            }
        }

        public override void Show()
        {
            base.Show();
            title.text = L.T("Обери мову");
            UiKit.Focus(buttons[L.IndexOf(L.Current.code)]);
        }

        public override void Tick(float dt)
        {
            base.Tick(dt);
            // Заголовок одразу говорить виділеною мовою.
            var selected = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            for (int i = 0; i < buttons.Count; i++)
                if (selected == buttons[i].gameObject) title.text = L.In(i, "Обери мову");
        }
    }
}
