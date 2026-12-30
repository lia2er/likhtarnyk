using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Likhtarnyk
{
    /// <summary>
    /// Сенсорне керування: стік ліворуч унизу, ривок і пауза — кнопками праворуч.
    /// За бажанням стік з'являється там, де торкнулися лівої половини екрана (Options.fixedStick).
    /// </summary>
    public sealed class TouchControls
    {
        const float StickRadius = 125f;
        static readonly Vector2 StickHome = new Vector2(270f, 250f);

        readonly GameObject root;
        readonly TouchStick stick;
        readonly RectTransform stickBase, knob;
        readonly CanvasGroup stickGroup;
        readonly Image dashRing, dashIcon;
        readonly GameObject dashButton;
        readonly Art art;
        bool dash, pause;

        /// <summary>Напрямок стіка: довжина до 1, уже з мертвою зоною.</summary>
        public Vector2 Move => root.activeInHierarchy ? stick.Value : Vector2.zero;

        public TouchControls(UiKit ui, Transform parent)
        {
            art = ui.art;
            var group = ui.Group(parent, "Touch");
            root = group.gameObject;

            // Прозоре поле, що ловить пальці на лівій половині.
            var field = ui.Fill(group, "Field", Color.clear);
            field.raycastTarget = true;
            field.rectTransform.anchorMax = new Vector2(0.55f, 0.86f);

            stickBase = ui.Icon(group, "Stick", art.circle, UiKit.BottomLeft, Vector2.zero, Vector2.one * StickRadius * 2f, new Color(1f, 1f, 1f, 0.13f)).rectTransform;
            stickBase.pivot = UiKit.Center;
            stickBase.anchoredPosition = StickHome;
            stickGroup = stickBase.gameObject.AddComponent<CanvasGroup>();
            stickGroup.blocksRaycasts = false;
            knob = ui.Icon(stickBase, "Knob", art.circle, UiKit.Center, Vector2.zero, Vector2.one * 112f, new Color(1f, 0.85f, 0.55f, 0.75f)).rectTransform;

            stick = field.gameObject.AddComponent<TouchStick>();
            stick.Init(stickBase, knob, stickGroup, StickHome, StickRadius);

            var dashBack = ui.Icon(group, "Dash", art.circle, UiKit.BottomRight, new Vector2(-90f, 90f), Vector2.one * 220f, new Color(0f, 0f, 0f, 0.38f));
            dashButton = dashBack.gameObject;
            dashRing = ui.Icon(dashBack.transform, "Charge", art.circle, UiKit.Center, Vector2.zero, Vector2.one * 204f, Color.white);
            dashRing.type = Image.Type.Filled;
            dashRing.fillMethod = Image.FillMethod.Radial360;
            dashRing.fillOrigin = (int)Image.Origin360.Top;
            dashIcon = ui.Icon(dashBack.transform, "Icon", art.passiveIcons[(int)PassiveId.Boots], UiKit.Center, Vector2.zero, Vector2.one * 116f, Color.white);
            OnPress(dashBack, () => dash = true);

            var pauseBack = ui.Icon(group, "Pause", art.circle, UiKit.TopRight, new Vector2(-30f, -280f), Vector2.one * 104f, new Color(0f, 0f, 0f, 0.42f));
            foreach (float x in new[] { -14f, 14f }) ui.Bar(pauseBack.transform, "Bar", UiKit.Center, new Vector2(x, 0f), new Vector2(12f, 40f), UiKit.Cream);
            OnPress(pauseBack, () => pause = true);
        }

        public void SetVisible(bool visible)
        {
            if (root.activeSelf == visible) return;
            root.SetActive(visible);
            stick.Release();
            dash = pause = false;
        }

        public void Refresh(Run run)
        {
            dashButton.SetActive(!run.rules.noDash);
            dashIcon.sprite = art.passiveIcons[(int)PassiveId.Boots];
            ShowCharge(run.hero.DashCharge);
        }

        /// <summary>У шинку та сама кнопка — «заговорити» й «далі», а паузу заміняє меню.</summary>
        public void Refresh(Tavern tavern, bool talking)
        {
            dashButton.SetActive(true);
            dashIcon.sprite = art.metaIcons[(int)MetaId.Magnet];
            ShowCharge(talking || tavern.Near != null ? 1f : 0f);
        }

        void ShowCharge(float charge)
        {
            dashRing.fillAmount = charge;
            dashRing.color = charge >= 1f ? new Color(1f, 0.78f, 0.4f, 0.42f) : new Color(1f, 1f, 1f, 0.16f);
            dashIcon.color = new Color(1f, 1f, 1f, charge >= 1f ? 1f : 0.45f);
        }

        /// <summary>Натискання зберігається до першого читання, щоб не загубитися між кадрами.</summary>
        public bool TakeDash()
        {
            bool taken = dash;
            dash = false;
            return taken;
        }

        public bool TakePause()
        {
            bool taken = pause;
            pause = false;
            return taken;
        }

        static void OnPress(Image image, Action action)
        {
            image.raycastTarget = true;
            image.gameObject.AddComponent<TouchButton>().onPress = action;
        }
    }

    /// <summary>Спрацьовує на дотик, а не на відпускання: для ривка важлива мить.</summary>
    public sealed class TouchButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public Action onPress = delegate { };

        public void OnPointerDown(PointerEventData eventData)
        {
            transform.localScale = Vector3.one * 0.92f;
            onPress();
        }

        public void OnPointerUp(PointerEventData eventData) => transform.localScale = Vector3.one;
        void OnDisable() => transform.localScale = Vector3.one;
    }

    public sealed class TouchStick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler, IInitializePotentialDragHandler
    {
        const float DeadZone = 0.16f;
        /// <summary>У скільки разів ширше за сам стік його можна схопити: наосліп палець рідко влучає точно.</summary>
        const float Grip = 2f;

        RectTransform area, stick, knob;
        CanvasGroup group;
        Vector2 home, center;
        float radius;
        int? finger;

        public Vector2 Value { get; private set; }

        public void Init(RectTransform stickBase, RectTransform stickKnob, CanvasGroup stickGroup, Vector2 homePosition, float stickRadius)
        {
            area = (RectTransform)stickBase.parent;
            stick = stickBase;
            knob = stickKnob;
            group = stickGroup;
            home = homePosition;
            radius = stickRadius;
            Release();
        }

        public void OnInitializePotentialDrag(PointerEventData eventData) => eventData.useDragThreshold = false;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (finger.HasValue) return;
            bool still = Options.Active.fixedStick;
            // Рахується місце, де палець торкнувся екрана: далі він може заїхати куди завгодно.
            if (still && (Local(eventData, eventData.pressPosition) - home).magnitude > radius * Grip) return;
            finger = eventData.pointerId;
            var point = Local(eventData, eventData.position);
            center = still ? home : point;
            group.alpha = 1f;
            Place(point);
        }

        public void OnDrag(PointerEventData eventData)
        {
            // Палець міг лишитися на екрані, поки гравець обирав картку: підхоплюємо його знову.
            if (!finger.HasValue) OnPointerDown(eventData);
            if (finger != eventData.pointerId) return;
            var point = Local(eventData, eventData.position);
            // Якщо палець пішов далеко, рухомий стік тягнеться за ним — напрямок легко змінити.
            var offset = point - center;
            if (!Options.Active.fixedStick && offset.magnitude > radius) center = point - offset.normalized * radius;
            Place(point);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (finger == eventData.pointerId) Release();
        }

        public void Release()
        {
            finger = null;
            Value = Vector2.zero;
            stick.anchoredPosition = home;
            knob.anchoredPosition = Vector2.zero;
            group.alpha = 0.6f;
        }

        void Place(Vector2 point)
        {
            var offset = Vector2.ClampMagnitude(point - center, radius);
            stick.anchoredPosition = center;
            knob.anchoredPosition = offset;
            float strength = offset.magnitude / radius;
            // Повна швидкість уже на двох третинах ходу стіка.
            Value = strength < DeadZone ? Vector2.zero : offset.normalized * Mathf.Clamp01((strength - DeadZone) / 0.5f);
        }

        Vector2 Local(PointerEventData eventData, Vector2 position)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, position, eventData.pressEventCamera, out var point);
            return point - area.rect.min;
        }
    }
}
