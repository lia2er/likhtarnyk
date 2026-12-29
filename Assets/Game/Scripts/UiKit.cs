using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Likhtarnyk
{
    /// <summary>Єдиний стиль інтерфейсу та короткі функції для його побудови.</summary>
    public sealed class UiKit
    {
        public static readonly Color Gold = new Color(1f, 0.80f, 0.42f);
        public static readonly Color Cream = new Color(0.97f, 0.93f, 0.84f);
        public static readonly Color Muted = new Color(0.72f, 0.70f, 0.78f);
        public static readonly Color Dark = new Color(0.055f, 0.06f, 0.11f, 0.93f);
        public static readonly Color ButtonColor = new Color(0.16f, 0.17f, 0.27f, 0.96f);
        public static readonly Color Red = new Color(0.86f, 0.24f, 0.24f);
        public static readonly Color Green = new Color(0.45f, 0.85f, 0.5f);

        public static readonly Vector2 Center = new Vector2(0.5f, 0.5f);
        public static readonly Vector2 Top = new Vector2(0.5f, 1f);
        public static readonly Vector2 TopLeft = new Vector2(0f, 1f);
        public static readonly Vector2 TopRight = new Vector2(1f, 1f);
        public static readonly Vector2 Bottom = new Vector2(0.5f, 0f);
        public static readonly Vector2 Left = new Vector2(0f, 0.5f);
        public static readonly Vector2 Right = new Vector2(1f, 0.5f);
        public static readonly Vector2 BottomRight = new Vector2(1f, 0f);
        public static readonly Vector2 BottomLeft = new Vector2(0f, 0f);

        public readonly Art art;
        public Action onClick = delegate { };

        float lockedUntil;

        public UiKit(Art art) => this.art = art;

        /// <summary>Коротко не приймає натискань, щоб щойно відкритий екран не закрили випадково.</summary>
        public void Lock(float seconds) => lockedUntil = Time.unscaledTime + seconds;

        public RectTransform Group(Transform parent, string name)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            Stretch(rect, parent);
            return rect;
        }

        public RectTransform Box(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            Place(rect, parent, anchor, position, size);
            return rect;
        }

        public Image Fill(Transform parent, string name, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            Stretch(image.rectTransform, parent);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public Image Panel(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Color color)
        {
            var image = Icon(parent, name, art.panel, anchor, position, size, color);
            image.type = Image.Type.Sliced;
            return image;
        }

        public Image Bar(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Color color)
        {
            var image = Icon(parent, name, null, anchor, position, size, color);
            return image;
        }

        public Image Icon(Transform parent, string name, Sprite sprite, Vector2 anchor, Vector2 position, Vector2 size, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            Place(image.rectTransform, parent, anchor, position, size);
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public Text Label(Transform parent, string name, string value, int size, TextAnchor align, Vector2 anchor, Vector2 position, Vector2 box, Color color, bool title = false)
        {
            var text = new GameObject(name, typeof(RectTransform)).AddComponent<Text>();
            Place(text.rectTransform, parent, anchor, position, box);
            text.font = title ? art.TitleFont : art.BodyFont;
            text.fontSize = size;
            text.alignment = align;
            text.color = color;
            text.text = L.T(value);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            // Переклади різної довжини: завеликий текст зменшується до розміру свого поля.
            text.resizeTextForBestFit = true;
            text.resizeTextMaxSize = size;
            text.resizeTextMinSize = Mathf.Max(12, Mathf.RoundToInt(size * 0.5f));
            text.raycastTarget = false;
            text.supportRichText = true;
            return text;
        }

        /// <summary>Тінь під текстом, який лежить прямо на сцені.</summary>
        public static Text Shadowed(Text text)
        {
            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.75f);
            shadow.effectDistance = new Vector2(2f, -2f);
            return text;
        }

        public Button Button(Transform parent, string label, Vector2 anchor, Vector2 position, Vector2 size, Action action, int fontSize = 34)
        {
            var image = Panel(parent, label, anchor, position, size, Color.white);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.colors = new ColorBlock
            {
                normalColor = ButtonColor,
                highlightedColor = new Color(0.30f, 0.29f, 0.42f, 1f),
                selectedColor = new Color(0.47f, 0.35f, 0.20f, 1f),
                pressedColor = new Color(0.62f, 0.45f, 0.22f, 1f),
                disabledColor = new Color(0.12f, 0.12f, 0.17f, 0.75f),
                colorMultiplier = 1f, fadeDuration = 0.08f
            };
            button.onClick.AddListener(() =>
            {
                if (Time.unscaledTime < lockedUntil) return;
                onClick();
                action();
            });
            image.gameObject.AddComponent<UiButton>();
            Label(image.transform, "Label", label, fontSize, TextAnchor.MiddleCenter, Center, Vector2.zero, size - new Vector2(16f, 8f), Cream, true);
            return button;
        }

        public static void SetLabel(Button button, string value) => button.transform.Find("Label").GetComponent<Text>().text = value;

        /// <summary>На сенсорному екрані виділення кнопки лише заважає.</summary>
        public static bool ShowFocus { get; set; } = true;
        static Selectable wantedFocus;

        public static void Focus(Selectable target)
        {
            wantedFocus = target;
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(ShowFocus && target ? target.gameObject : null);
        }

        /// <summary>Повертає виділення, якщо воно загубилося: інакше геймпад не має з чого почати.</summary>
        public static void KeepFocus()
        {
            var events = EventSystem.current;
            if (!events || !ShowFocus || !wantedFocus || !wantedFocus.isActiveAndEnabled) return;
            var selected = events.currentSelectedGameObject;
            if (!selected || !selected.activeInHierarchy) events.SetSelectedGameObject(wantedFocus.gameObject);
        }

        public static void SetFill(Image bar, float value) => bar.rectTransform.localScale = new Vector3(Mathf.Clamp01(value), 1f, 1f);

        public static void Place(RectTransform rect, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        static void Stretch(RectTransform rect, Transform parent)
        {
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        /// <summary>Коротке число: 950, 12,4к, 3,1м.</summary>
        public static string Short(float value)
        {
            if (value < 10000f) return value.ToString("0");
            var units = L.Current.units;
            int unit = 0;
            value /= 1000f;
            while (value >= 1000f && unit < units.Length - 1) { value /= 1000f; unit++; }
            return L.Number(value, value < 100f ? "0.0" : "0") + units[unit];
        }

        public static string Clock(float seconds)
        {
            int total = Mathf.Max(0, Mathf.FloorToInt(seconds));
            return $"{total / 60}:{total % 60:00}";
        }
    }
}
