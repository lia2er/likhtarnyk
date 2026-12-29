using System;
using UnityEngine;
using UnityEngine.UI;

namespace Likhtarnyk
{
    /// <summary>Оповідь сторінка за сторінкою: спогад однієї жарини або фінал, де горять усі чотири.</summary>
    public sealed class StoryScreen : Screen
    {
        readonly Text title, text, credits;
        readonly Button next;
        (string title, string text)[] pages;
        Action done;
        int page;

        public StoryScreen(Game game, UiKit ui, Transform canvas, string name, int embers, string lastWords) : base(game, ui, canvas, name)
        {
            ui.Fill(root, "Shade", new Color(0.04f, 0.022f, 0.02f, 0.84f));
            for (int i = 0; i < embers; i++)
                ui.Icon(root, "Ember", ui.art.emberIcon, UiKit.Center, new Vector2((i - (embers - 1) / 2f) * 130f, 400f), new Vector2(110f, 110f), Color.white);
            title = UiKit.Shadowed(ui.Label(root, "Title", "", 76, TextAnchor.MiddleCenter, UiKit.Center, new Vector2(0f, 285f), new Vector2(1500f, 100f), UiKit.Gold, true));
            text = UiKit.Shadowed(ui.Label(root, "Text", "", 34, TextAnchor.UpperCenter, UiKit.Center, new Vector2(0f, -25f), new Vector2(1100f, 500f), UiKit.Cream));
            text.lineSpacing = 1.2f;
            credits = UiKit.Shadowed(ui.Label(root, "Credits", lastWords, 26, TextAnchor.MiddleCenter, UiKit.Center, new Vector2(0f, -300f), new Vector2(1240f, 44f), UiKit.Muted));
            next = ui.Button(root, "Далі", UiKit.Center, new Vector2(0f, -400f), new Vector2(360f, 84f), TurnPage);
        }

        public void Show((string title, string text)[] story, Action then)
        {
            // Спогади йдуть один за одним: екран, який уже відкрито, не блимає.
            if (!Visible) Show();
            pages = story;
            done = then;
            page = 0;
            Open();
            ui.Lock(1f);
        }

        public override void Tick(float dt)
        {
            base.Tick(dt);
            // «Назад» теж гортає вперед, щоб нічого не проскочити.
            if (game.Input.Back) next.onClick.Invoke();
        }

        void TurnPage()
        {
            if (++page < pages.Length) Open();
            else done();
        }

        void Open()
        {
            title.text = L.T(pages[page].title);
            text.text = L.T(pages[page].text);
            credits.enabled = page == pages.Length - 1;
            foreach (var label in new[] { title, text })
            {
                label.canvasRenderer.SetAlpha(0f);
                label.CrossFadeAlpha(1f, 0.35f, true);
            }
            UiKit.Focus(next);
            ui.Lock(0.4f);
        }
    }
}
