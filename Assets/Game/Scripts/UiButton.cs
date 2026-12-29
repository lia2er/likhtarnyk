using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Likhtarnyk
{
    /// <summary>Миша й геймпад користуються одним виділенням; вибрана кнопка трохи більша.</summary>
    public sealed class UiButton : MonoBehaviour, IPointerEnterHandler, ISelectHandler, IDeselectHandler
    {
        public float selectedScale = 1.04f;
        /// <summary>Розмір без виділення: для підписів, що ростуть, коли герой поруч.</summary>
        public float baseScale = 1f;
        bool selected;

        public void OnPointerEnter(PointerEventData eventData)
        {
            var selectable = GetComponent<Selectable>();
            if (selectable.interactable) selectable.Select();
        }

        public void OnSelect(BaseEventData eventData) => selected = true;
        public void OnDeselect(BaseEventData eventData) => selected = false;

        void OnDisable()
        {
            selected = false;
            transform.localScale = Vector3.one;
        }

        void Update()
        {
            var target = Vector3.one * (baseScale * (selected ? selectedScale : 1f));
            transform.localScale = Vector3.Lerp(transform.localScale, target, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
        }
    }
}
