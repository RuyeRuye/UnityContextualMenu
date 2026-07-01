using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

using ContextualMenu.Internal;

namespace ContextualMenu
{

    public abstract class ItemViewBase : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler, IPointerExitHandler
    {
        [System.Serializable]
        protected struct ColorState
        {
            public Color background;
            public Color label;
            public Color arrow;

            public ColorState(Color background, Color label, Color arrow)
            {
                this.background = background;
                this.label = label;
                this.arrow = arrow;
            }
        }

        protected ContextMenuPopup Menu { get; private set; }
        protected ItemMetadata Metadata { get; private set; }
        protected ContextMenuPopup Submenu { get; private set; }

        [field: SerializeField] protected RectTransform RectTransform { get; private set; }
        [field: SerializeField] protected Image Background { get; private set; }
        [field: SerializeField] protected TextMeshProUGUI Label { get; private set; }
        [field: SerializeField] protected Image Arrow { get; private set; }
        [SerializeField] private Color hoverBackgroundColor = new Color32(87, 87, 87, 255);
        [SerializeField] private Color hoverLabelColor = Color.white;

        private ColorState normalColors;
        private ColorState disabledColors;
        private bool colorsInitialized;

        public bool IsOpen => Menu != null && Menu.IsOpen;

        internal void Link(ContextMenuPopup menu, ItemMetadata metadata)
        {
            Menu = menu;
            Metadata = metadata;
            CacheDefaultColors();
        }

        internal void SetSubmenu(ContextMenuPopup submenu)
        {
            Submenu = submenu;
        }

        internal virtual void NotifySubmenuClosed(ContextMenuPopup submenu)
        {
            if (Submenu == submenu)
                Submenu = null;
        }

        internal virtual void ResetState()
        {
            Menu = null;
            Metadata = null;
            Submenu = null;
            ApplyNormalState();
        }

        public abstract void Set(string label, ItemDataBase data);
        public abstract void OnPointerEnter(PointerEventData eventData);
        public abstract void OnPointerClick(PointerEventData eventData);
        public abstract void OnPointerExit(PointerEventData eventData);

        protected void ApplyEnabledState()
        {
            CacheDefaultColors();
            ApplyColorState(normalColors);
        }

        protected void ApplyDisabledState()
        {
            CacheDefaultColors();
            ApplyColorState(disabledColors);
        }

        protected void ApplyHoverState()
        {
            CacheDefaultColors();
            SetColor(Background, hoverBackgroundColor);
            SetColor(Label, hoverLabelColor);
            SetColor(Arrow, normalColors.arrow);
        }

        protected void ApplyNormalState()
        {
            CacheDefaultColors();
            ApplyColorState(normalColors);
        }

        protected virtual void OnValidate()
        {
            if (RectTransform == null)
                RectTransform = GetComponent<RectTransform>();

            RectTransform.SetAnchor(Anchor.TopLeft);
            RectTransform.SetPivot(Pivot.TopLeft);

            if (Background == null)
                Background = GetComponent<Image>();

            CacheDefaultColors();
        }

        private void CacheDefaultColors()
        {
            if (colorsInitialized)
                return;

            normalColors = new ColorState(
                GetColorOrDefault(Background, Color.clear),
                GetColorOrDefault(Label, Color.white),
                GetColorOrDefault(Arrow, Color.white));

            disabledColors = new ColorState(
                normalColors.background,
                Dim(normalColors.label),
                Dim(normalColors.arrow));

            colorsInitialized = true;
        }

        private void ApplyColorState(ColorState colors)
        {
            SetColor(Background, colors.background);
            SetColor(Label, colors.label);
            SetColor(Arrow, colors.arrow);
        }

        private static Color GetColorOrDefault(Graphic graphic, Color fallback)
        {
            return graphic != null ? graphic.color : fallback;
        }

        private static void SetColor(Graphic graphic, Color color)
        {
            if (graphic != null)
                graphic.color = color;
        }

        private static Color Dim(Color color)
        {
            return new Color(color.r * 0.55f, color.g * 0.55f, color.b * 0.55f, color.a);
        }
    }
}