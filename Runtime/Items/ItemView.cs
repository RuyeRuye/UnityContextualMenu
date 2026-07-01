using UnityEngine;
using UnityEngine.EventSystems;

namespace ContextualMenu
{
    public abstract class ItemView<T> : ItemViewBase where T : ItemDataBase
    {
        protected T Data { get; private set; }
        private bool pendingClose;
        private bool pendingCloseChecked;

        public override void Set(string label, ItemDataBase data)
        {
            if (data is not T typedData)
            {
                Debug.LogError($"Item data type mismatch. View: {GetType().Name}, Data: {data?.GetType().Name ?? "null"}", this);
                gameObject.SetActive(false);
                return;
            }

            Data = typedData;
            Label.text = label;

            if (data.IsActive)
                ApplyEnabledState();
            else
                ApplyDisabledState();

            Arrow.gameObject.SetActive(Metadata.Submenu != null);
        }

        public override void OnPointerEnter(PointerEventData eventData)
        {
            if (Data == null || !Data.IsActive || !IsOpen)
                return;

            pendingClose = false;
            pendingCloseChecked = false;

            if (Menu.Child != null && Menu.Child != Submenu)
            {
                ContextMenuPopup oldChild = Menu.Child;
                Menu.CloseChild(Menu.Child);
                Menu.NotifySubmenuClosed(oldChild, this);
            }

            if (Metadata.Submenu != null && Submenu == null)
            {
                ContextMenuPopup.Position submenuPosition = GetSubmenuOpeningDirection();
                ContextMenuPopup submenu = ContextMenuPopup.CreateSubmenu(RectTransform, submenuPosition);
                if (submenu != null)
                {
                    SetSubmenu(submenu);
                    submenu.Set(Menu, Metadata.Submenu);
                    submenu.Build();
                }
            }

            ApplyHoverState();
        }

        public override void OnPointerClick(PointerEventData eventData)
        {
            if (Data == null || !Data.IsActive || !IsOpen)
                return;

            if (Metadata.Submenu != null)
                return;

            Data.OnClick?.Invoke();
            Menu.CloseRoot();
        }

        public override void OnPointerExit(PointerEventData eventData)
        {
            if (Data == null || !Data.IsActive || !IsOpen)
                return;

            pendingClose = true;
            pendingCloseChecked = false;

            ApplyNormalState();
        }

        internal override void ResetState()
        {
            pendingClose = false;
            pendingCloseChecked = false;
            Data = null;
            base.ResetState();
        }

        private void LateUpdate()
        {
            if (!pendingClose || Submenu == null || pendingCloseChecked || !IsOpen)
                return;

            pendingCloseChecked = true;
            pendingClose = false;

            if (!ContextMenuManager.TryGetPointerScreenPosition(out Vector2 currentPointer))
                return;
            if (IsPointerWithinAnyBounds(currentPointer))
                return;

            ContextMenuPopup submenu = Submenu;
            Menu.CloseChild(submenu);
            Menu.NotifySubmenuClosed(submenu, this);
            SetSubmenu(null);
        }

        private bool IsPointerWithinAnyBounds(Vector2 screenPosition)
        {
            return ContainsPointer(RectTransform, screenPosition)
                || ContainsPointer(Menu.ViewRectTransform, screenPosition)
                || ContainsPointer(Submenu.ViewRectTransform, screenPosition);
        }

        private bool ContainsPointer(RectTransform rectTransform, Vector2 screenPosition)
        {
            return rectTransform != null && RectTransformUtility.RectangleContainsScreenPoint(rectTransform, screenPosition, ContextMenuManager.Camera);
        }

        private ContextMenuPopup.Position GetSubmenuOpeningDirection()
        {
            if (!ContextMenuManager.KeepSubmenuDirectionContinuous || Menu == null || Menu.IsRoot)
                return ContextMenuPopup.Position.Right;

            return Menu.GetResolvedHorizontalDirection();
        }
    }
}
