using UnityEngine;
using UnityEngine.Serialization;

namespace ContextualMenu.Examples
{

    public class Test : MonoBehaviour
    {
        [SerializeField] private Sprite open;
        [SerializeField] private Sprite save;
        [SerializeField] private Sprite render;
        [SerializeField] private Sprite layout;
        [SerializeField] private RectTransform startButtonRect;

        private void Start()
        {
            ContextMenuManager.OnRootMenuOpened += menu => Debug.Log($"Root menu opened: {menu.name}");
            ContextMenuManager.OnRootMenuClosed += menu => Debug.Log($"Root menu closed: {menu.name}");
            ContextMenuManager.OnAllMenusClosed += () => Debug.Log($"all closed");
        }

        private void LateUpdate()
        {

            if (Input.GetMouseButtonDown(1) && ContextMenuManager.TryGetPointerScreenPosition(out Vector2 pointerPosition))
                Show(pointerPosition);
        }

        public void ShowStart()
        {
            ContextMenuPopup menu = ContextMenuPopup.OpenAtTarget(startButtonRect, ContextMenuPopup.Position.Down);
            Fill(menu);
        }

        private void Show(Vector3 mousePosition)
        {
            ContextMenuPopup menu = ContextMenuPopup.OpenAtScreenPoint(mousePosition);
            Fill(menu);
        }

        private void Fill(ContextMenuPopup menu)
        {
            if (menu == null)
                return;

            CompleteItemView itemView = ContextMenuManager.GetItem<CompleteItemView>();
            if (itemView == null)
                return;

            menu.Add("Open", new CompleteItemData(open, "CTRL+O", true, () => { }), itemView);
            menu.Add("Save", new CompleteItemData(save, "CTRL+S", true, () => { }), itemView);
            menu.AddSeparator(string.Empty);
            menu.Add("Assign", new CompleteItemData(false, () => { }), itemView);
            menu.Add("Maximize", new CompleteItemData(true, () => { }), itemView);

            menu.Add("General", new CompleteItemData("CTRL+G", true, () => { }), itemView);
            menu.Add("General/Scene", new CompleteItemData(true, () => { }), itemView);
            menu.Add("General/Game", new CompleteItemData(true, () => { }), itemView);
            menu.AddSeparator("General");
            menu.Add("General/Inspector", new CompleteItemData(true, () => { }), itemView);
            menu.Add("General/Hierarchy", new CompleteItemData(true, () => { }), itemView);

            menu.Add("Rendering", new CompleteItemData(render, true, () => { }), itemView);
            menu.Add("Rendering/Lightning", new CompleteItemData("CTRL+L", true, () => { }), itemView);
            menu.Add("Rendering/Light Explorer", new CompleteItemData(true, () => { }), itemView);
            menu.AddSeparator("Rendering");
            menu.Add("Rendering/Ambient Occlusion", new CompleteItemData(true, () => { }), itemView);

            menu.Add("Layouts", new CompleteItemData(layout, true, () => { }), itemView);
            menu.Add("Layouts/2 by 3", new CompleteItemData(true, () => { }), itemView);
            menu.Add("Layouts/4 split", new CompleteItemData(true, () => { }), itemView);
            menu.Add("Layouts/Delete Layout/2 by 3", new CompleteItemData(true, () => { }), itemView);
            menu.Add("Layouts/Delete Layout/4 split", new CompleteItemData(true, () => { }), itemView);

            menu.Build();
        }
    }
}
