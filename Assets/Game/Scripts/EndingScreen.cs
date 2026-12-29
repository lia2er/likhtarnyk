using UnityEngine;
using UnityEngine.UI;

namespace Likhtarnyk
{
    /// <summary>Фінал: усі жарини зібрано й Вія здолано.</summary>
    public sealed class EndingScreen : Screen
    {
        readonly Text text;
        readonly Button next;

        public EndingScreen(Game game, UiKit ui, Transform canvas) : base(game, ui, canvas, "Ending")
        {
            ui.Fill(root, "Shade", new Color(0.05f, 0.025f, 0.02f, 0.62f));
            for (int i = 0; i < Biomes.All.Length; i++)
                ui.Icon(root, "Ember", ui.art.emberIcon, UiKit.Center, new Vector2((i - 1.5f) * 130f, 320f), new Vector2(110f, 110f), Color.white);
            UiKit.Shadowed(ui.Label(root, "Title", "Сонце повернулося", 84, TextAnchor.MiddleCenter, UiKit.Center, new Vector2(0f, 190f), new Vector2(1500f, 110f), UiKit.Gold, true));
            text = UiKit.Shadowed(ui.Label(root, "Text", "", 34, TextAnchor.UpperCenter, UiKit.Center, new Vector2(0f, -20f), new Vector2(1240f, 270f), UiKit.Cream));
            text.lineSpacing = 1.2f;
            UiKit.Shadowed(ui.Label(root, "Credits", Game.MadeWithAi, 26, TextAnchor.MiddleCenter, UiKit.Center, new Vector2(0f, -215f), new Vector2(1240f, 44f), UiKit.Muted));
            next = ui.Button(root, "Далі", UiKit.Center, new Vector2(0f, -320f), new Vector2(360f, 84f), game.CloseEnding);
        }

        public override void Show()
        {
            base.Show();
            text.text = L.T("Чотири жарини спалахнули разом, і над лісом зійшло сонце, якого тут не бачили сто років.")
                + "\n\n" + L.F("Людей виведено з темряви: {0}. Ніхто з них не забуде ліхтарника.", game.Save.rescued);
            UiKit.Focus(next);
            ui.Lock(1f);
        }
    }
}
