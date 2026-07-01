using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

using ContextualMenu.Internal;

namespace ContextualMenu
{

    /// <summary>
    /// 运行时构建的上下文菜单，支持嵌套子菜单
    /// </summary>
    public sealed class ContextMenuPopup : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [field: SerializeField] public RectTransform RectTransform { get; private set; }
        [field: SerializeField] public Image Background { get; private set; }

        [SerializeField] private GameObject lockObject;
        [SerializeField] private MenuView view;
        private MenuData data;
        private readonly List<ItemViewBase> items = new List<ItemViewBase>();
        private readonly List<GameObject> separators = new List<GameObject>();
        private RectTransform referenceRect;
        private Position position;
        private bool positionTowardReference;
        private Vector2 estimatedSize;
        private bool isPooled;
        private bool isBuilt;

        /// <summary>
        /// 获取当此菜单作为子菜单打开时的父菜单。
        /// </summary>
        public ContextMenuPopup Parent { get; private set; }

        /// <summary>
        /// 获取当前已打开的子菜单。
        /// </summary>
        public ContextMenuPopup Child { get; private set; }

        /// <summary>
        /// 获取此菜单是否为根菜单。
        /// </summary>
        public bool IsRoot => Parent == null;

        /// <summary>
        /// 获取此菜单实例当前是否已打开且可操作。
        /// </summary>
        public bool IsOpen => !isPooled && gameObject.activeSelf;

        /// <summary>
        /// 获取此菜单是否当前拥有已打开的子菜单。
        /// </summary>
        public bool HasChild => Child != null;

        /// <summary>
        /// 获取此菜单是否已构建为可见的条目视图。
        /// </summary>
        public bool IsBuilt => isBuilt;

        /// <summary>
        /// 获取最新已知的菜单尺寸，用于定位和边界限制。
        /// </summary>
        public Vector2 Size => estimatedSize.sqrMagnitude > 0f ? estimatedSize : GetMenuSize();
        internal RectTransform ViewRectTransform => view.RectTransform;

        private ContextMenuPopup() { }

        /// <summary>
        /// 获取当前是否至少存在一个已打开的根菜单。
        /// </summary>
        public static bool HasOpenMenu => ContextMenuManager.HasOpenMenu();

        /// <summary>
        /// 获取最近一次打开的根菜单；如果没有已打开菜单则返回 null。
        /// </summary>
        public static ContextMenuPopup CurrentRoot => ContextMenuManager.GetCurrentRoot();

        /// <summary>
        /// 获取当前所有已打开的根菜单。
        /// </summary>
        public static IReadOnlyList<ContextMenuPopup> OpenRoots => ContextMenuManager.GetOpenRoots();

        /// <summary>
        /// 获取当前管理器是否允许同时存在多个根菜单。
        /// </summary>
        public static bool AllowMultipleRootMenus => ContextMenuManager.AllowMultipleRootMenus;

        /// <summary>
        /// 在屏幕坐标处打开一个根菜单。
        /// </summary>
        public static ContextMenuPopup OpenAtScreenPoint(Vector3 mousePosition)
        {
            if (!ContextMenuManager.TryGetContent(out RectTransform content))
                return null;

            RectTransformUtility.ScreenPointToLocalPointInRectangle(content, mousePosition, ContextMenuManager.Camera, out Vector2 value);
            ContextMenuPopup menu = ContextMenuManager.CreateRoot();
            if (menu == null)
                return null;

            menu.positionTowardReference = false;
            menu.view.RectTransform.SetAnchor(Anchor.TopLeft);
            menu.view.RectTransform.SetPivot(Pivot.TopLeft);
            menu.view.RectTransform.localPosition = new Vector3(value.x, value.y, 0);
            return menu;
        }

        /// <summary>
        /// 相对于目标 RectTransform 打开一个根菜单。
        /// </summary>
        public static ContextMenuPopup OpenAtTarget(RectTransform target, Position position)
        {
            ContextMenuPopup menu = ContextMenuManager.CreateRoot();
            if (menu == null)
                return null;

            menu.SetPosition(target, position);
            return menu;
        }

        /// <summary>
        /// 关闭当前所有已打开的根菜单。
        /// </summary>
        public static void CloseAll()
        {
            ContextMenuManager.CloseAll();
        }

        internal static ContextMenuPopup CreateSubmenu(RectTransform referenceRect, Position position)
        {
            ContextMenuPopup menu = ContextMenuManager.CreateSubmenu();
            if (menu == null)
                return null;

            menu.SetPosition(referenceRect, position);
            return menu;
        }

        internal Position GetResolvedHorizontalDirection()
        {
            if (position == Position.Left || position == Position.Right)
                return position;

            return Position.Right;
        }

        private void SetPosition(RectTransform referenceRect, Position position)
        {
            this.referenceRect = referenceRect;
            this.position = position;
            positionTowardReference = true;
            view.RectTransform.SetAnchor(Anchor.TopLeft);
            view.RectTransform.SetPivot(Pivot.TopLeft);

            if (estimatedSize.sqrMagnitude > 0f)
            {
                Vector3 localPosition = CalculatePositionWithSize(referenceRect, position, estimatedSize);
                view.RectTransform.localPosition = localPosition;
            }
            else
            {
                Vector3 worldPosition = referenceRect.TransformPoint(referenceRect.rect.center);
                Vector3 localPosition = ContextMenuManager.Content.InverseTransformPoint(worldPosition);
                localPosition.z = 0;
                view.RectTransform.localPosition = localPosition;
            }
        }

        public void Set(ContextMenuPopup parent, MenuData data)
        {
            if (!IsOperational())
                return;

            this.data = data;
            Parent = parent;
            parent.Child = this;

            transform.SetParent(parent.RectTransform, false);
            RectTransform.SetAsLastSibling();
            Background.raycastTarget = false;
            lockObject.SetActive(false);
        }

        /// <summary>
        /// 沿给定路径添加一个菜单项，并在缺失时自动创建中间子菜单节点。
        /// </summary>
        public void Add<T1, T2>(string path, T1 data, T2 view)
            where T1 : ItemDataBase
            where T2 : ItemViewBase
        {
            if (!IsOperational())
                return;

            if (this.data == null)
                this.data = new MenuData();

            if (string.IsNullOrEmpty(path))
                throw new Exception("Path can't be null or empty.");

            if (view == null)
                throw new Exception($"Item view for path '{path}' can't be null.");

            if (data == null)
                throw new Exception($"Item data for path '{path}' can't be null.");

            if (path.Contains('/'))
            {
                string[] nodes = path.Split('/');
                for (int i = 0; i < nodes.Length; i++)
                    if (string.IsNullOrEmpty(nodes[i]))
                        throw new Exception("Path can't have a null or empty node.");

                AddPath(this.data, nodes, 0, data, view);
            }
            else
            {
                AddPath(this.data, new[] { path }, 0, data, view);
            }
        }

        private void AddPath<T1, T2>(MenuData parent, string[] nodes, int index, T1 data, T2 view)
            where T1 : ItemDataBase
            where T2 : ItemViewBase
        {
            string nodeName = nodes[index];

            for (int j = 0; j < parent.Children.Count; j++)
            {
                ItemMetadata existing = parent.Children[j];
                if (existing.Title != nodeName)
                    continue;

                int next = index + 1;
                if (next == nodes.Length)
                    throw new Exception(string.Join('/', nodes) + " already exists.");

                MenuData submenu = GetOrCreateMenu(existing);
                AddPath(submenu, nodes, next, data, view);
                return;
            }

            ItemMetadata metadata = new ItemMetadata(nodeName, data, view, parent);
            parent.Children.Add(metadata);

            int afterCreate = index + 1;
            if (afterCreate == nodes.Length)
                return;

            MenuData newSubmenu = GetOrCreateMenu(metadata);
            AddPath(newSubmenu, nodes, afterCreate, data, view);
        }

        /// <summary>
        /// 尝试添加一个菜单项；当路径或参数非法时不会抛出异常。
        /// </summary>
        public bool TryAdd<T1, T2>(string path, T1 data, T2 view)
            where T1 : ItemDataBase
            where T2 : ItemViewBase
        {
            if (!IsOperational())
                return false;

            try
            {
                Add(path, data, view);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"Failed to add menu path '{path}': {ex.Message}", this);
                return false;
            }
        }

        /// <summary>
        /// 在根层级添加一个分隔线。
        /// </summary>
        public void AddSeparatorRoot()
        {
            AddSeparator(string.Empty);
        }

        /// <summary>
        /// 检查指定路径的菜单项或子菜单是否已存在。
        /// </summary>
        public bool ContainsPath(string path)
        {
            if (data == null || string.IsNullOrEmpty(path))
                return false;

            string[] nodes = path.Contains('/') ? path.Split('/') : new[] { path };
            for (int i = 0; i < nodes.Length; i++)
            {
                if (!string.IsNullOrEmpty(nodes[i]))
                    continue;

                return false;
            }

            return ContainsPath(data, 0, nodes);
        }

        private bool ContainsPath(MenuData menu, int index, string[] nodes)
        {
            if (menu == null)
                return false;

            for (int i = 0; i < menu.Children.Count; i++)
            {
                if (menu.Children[i].Title != nodes[index])
                    continue;

                if (index == nodes.Length - 1)
                    return true;

                if (ContainsPath(menu.Children[i].Submenu, index + 1, nodes))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// 将已配置的菜单数据构建为可见的条目视图，并解析最终位置。
        /// </summary>
        public void Build()
        {
            if (!IsOperational())
                return;

            if (data == null)
            {
                Debug.LogError("Can't build contextual menu without data.", this);
                return;
            }

            Build(data);

            RectTransform content = null;
            if (positionTowardReference && referenceRect != null)
            {
                if (!ContextMenuManager.TryGetContent(out content))
                    return;
            }

            Canvas.ForceUpdateCanvases();
            CacheEstimatedSize();

            if (positionTowardReference && referenceRect != null)
                ResolveBounds(content);

            ClampToContentBounds();
            isBuilt = true;
        }

        /// <summary>
        /// 关闭当前菜单实例。
        /// </summary>
        public void CloseSelf()
        {
            if (!IsOperational())
                return;

            ContextMenuManager.Release(this);
        }

        /// <summary>
        /// 关闭包含此菜单的根菜单。
        /// </summary>
        public void CloseRoot()
        {
            if (!IsOperational())
                return;

            ContextMenuPopup root = GetRoot();
            ContextMenuManager.Release(root);
        }

        /// <summary>
        /// 获取当前父链上的根菜单。
        /// </summary>
        public ContextMenuPopup GetRoot()
        {
            ContextMenuPopup root = this;
            while (root.Parent != null)
                root = root.Parent;

            return root;
        }

        public void OnPointerEnter(PointerEventData eventData) { }
        public void OnPointerExit(PointerEventData eventData) { }

        internal void CloseChild(ContextMenuPopup child)
        {
            if (!IsOperational() || Child != child)
                return;

            Child = null;
            ContextMenuManager.Release(child);
        }

        internal void NotifySubmenuClosed(ContextMenuPopup submenu, ItemViewBase owner)
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] == owner)
                    continue;

                items[i].NotifySubmenuClosed(submenu);
            }
        }

        internal void DetachFromParent()
        {
            if (Parent != null && Parent.Child == this)
                Parent.Child = null;
        }

        internal void PrepareForReuse()
        {
            gameObject.SetActive(true);
            RectTransform.SetParent(ContextMenuManager.Content, false);
            RectTransform.SetAsLastSibling();
            Background.raycastTarget = true;
            lockObject.SetActive(true);
            estimatedSize = Vector2.zero;
            isPooled = false;
            isBuilt = false;
        }

        internal void ResetState()
        {
            ClearView();
            data = null;
            Parent = null;
            Child = null;
            referenceRect = null;
            positionTowardReference = false;
            estimatedSize = Vector2.zero;
            Background.raycastTarget = true;
            lockObject.SetActive(true);
            isPooled = true;
            isBuilt = false;
        }

        private MenuData GetOrCreateMenu(ItemMetadata menuItemData)
        {
            if (menuItemData.Submenu == null)
                menuItemData.Submenu = new MenuData();
            return menuItemData.Submenu;
        }

        /// <summary>
        /// 在指定子菜单路径处添加分隔线；当路径为空时添加到根层级。
        /// </summary>
        public void AddSeparator(string path)
        {
            if (!IsOperational())
                return;

            if (data == null)
            {
                Debug.LogError("Can't add separator before adding menu items.", this);
                return;
            }

            if (string.IsNullOrEmpty(path))
            {
                data.Separators.Add(data.Children.Count);
                return;
            }

            if (!TryGetMenuItem(path, out ItemMetadata menuItemData))
                return;

            if (menuItemData.Submenu == null)
            {
                Debug.LogError($"Can't add separator to '{path}' because it has no submenu.", this);
                return;
            }

            menuItemData.Submenu.Separators.Add(menuItemData.Submenu.Children.Count);
        }

        private bool TryGetMenuItem(string path, out ItemMetadata menuItemData)
        {
            menuItemData = null;
            if (string.IsNullOrEmpty(path))
            {
                Debug.LogError("Path can't be null or empty.", this);
                return false;
            }

            string[] pathItems = path.Contains('/') ? path.Split('/') : new[] { path };
            for (int i = 0; i < pathItems.Length; i++)
            {
                if (!string.IsNullOrEmpty(pathItems[i]))
                    continue;

                Debug.LogError($"Path '{path}' can't have a null or empty node.", this);
                return false;
            }

            return TryGetMenuItem(data, 0, pathItems, out menuItemData, path);
        }

        private bool TryGetMenuItem(MenuData menu, int index, string[] pathItems, out ItemMetadata menuItemData, string path)
        {
            menuItemData = null;
            if (menu == null)
            {
                Debug.LogError($"Path '{path}' wasn't found.", this);
                return false;
            }

            for (int i = 0; i < menu.Children.Count; i++)
            {
                if (menu.Children[i].Title != pathItems[index])
                    continue;

                if (index == pathItems.Length - 1)
                {
                    menuItemData = menu.Children[i];
                    return true;
                }

                return TryGetMenuItem(menu.Children[i].Submenu, index + 1, pathItems, out menuItemData, path);
            }

            Debug.LogError($"Path '{path}' wasn't found.", this);
            return false;
        }

        private void Build(MenuData menuData)
        {
            ClearView();

            for (int i = 0; i < menuData.Children.Count; i++)
            {
                ItemMetadata metadata = menuData.Children[i];
                ItemViewBase itemView = ContextMenuManager.RentItem(metadata.View, view.transform);
                if (itemView == null)
                    continue;

                items.Add(itemView);
                itemView.Link(this, metadata);
                itemView.Set(metadata.Title, metadata.Data);
            }

            for (int i = menuData.Separators.Count - 1; i >= 0; i--)
            {
                GameObject separator = ContextMenuManager.RentSeparator(view.transform);
                if (separator == null)
                    continue;

                separators.Add(separator);
                separator.transform.SetSiblingIndex(menuData.Separators[i]);
            }
        }

        private void ResolveBounds(RectTransform content)
        {
            Vector2 size = GetMenuSize();
            Position resolvedPosition = position;
            Vector3 currentPosition = view.RectTransform.localPosition;

            if (position == Position.Right || position == Position.Left)
            {
                Vector3 preferredPosition = CalculatePositionWithSize(referenceRect, position, size);
                float preferredOverflow = GetHorizontalOverflow(content, preferredPosition, size);
                if (preferredOverflow > 0f)
                {
                    Position opposite = GetOpposite(position);
                    Vector3 oppositePosition = CalculatePositionWithSize(referenceRect, opposite, size);
                    float oppositeOverflow = GetHorizontalOverflow(content, oppositePosition, size);

                    if (ContextMenuManager.KeepSubmenuDirectionContinuous && Parent != null && oppositeOverflow <= preferredOverflow)
                        resolvedPosition = opposite;
                    else if (oppositeOverflow < preferredOverflow)
                        resolvedPosition = opposite;
                }
            }
            else if (position == Position.Top || position == Position.Down)
            {
                Vector3 preferredPosition = CalculatePositionWithSize(referenceRect, position, size);
                if (HasVerticalOverflow(content, preferredPosition, size))
                {
                    Position opposite = GetOpposite(position);
                    Vector3 oppositePosition = CalculatePositionWithSize(referenceRect, opposite, size);
                    if (GetVerticalOverflow(content, oppositePosition, size) < GetVerticalOverflow(content, preferredPosition, size))
                        resolvedPosition = opposite;
                }
            }

            if (resolvedPosition != position)
                currentPosition = CalculatePositionWithSize(referenceRect, resolvedPosition, size);
            else if (referenceRect != null)
                currentPosition = CalculatePositionWithSize(referenceRect, position, size);

            currentPosition.z = 0;
            view.RectTransform.localPosition = currentPosition;
            position = resolvedPosition;
        }

        private bool HasVerticalOverflow(RectTransform content, Vector3 localPosition, Vector2 size)
        {
            return GetVerticalOverflow(content, localPosition, size) > 0f;
        }

        private float GetHorizontalOverflow(RectTransform content, Vector3 localPosition, Vector2 size)
        {
            Rect contentRect = content.rect;
            float leftOverflow = Mathf.Max(0f, contentRect.xMin - localPosition.x);
            float rightOverflow = Mathf.Max(0f, localPosition.x + size.x - contentRect.xMax);
            return leftOverflow + rightOverflow;
        }

        private float GetVerticalOverflow(RectTransform content, Vector3 localPosition, Vector2 size)
        {
            Rect contentRect = content.rect;
            float topOverflow = Mathf.Max(0f, localPosition.y - contentRect.yMax);
            float bottomOverflow = Mathf.Max(0f, contentRect.yMin - (localPosition.y - size.y));
            return topOverflow + bottomOverflow;
        }

        private Vector2 GetMenuSize()
        {
            float width = view.PreferredWidth > 0f ? view.PreferredWidth : view.RectTransform.rect.width;
            float height = view.PreferredHeight > 0f ? view.PreferredHeight : view.RectTransform.rect.height;

            if (width <= 0f || float.IsNaN(width))
                width = estimatedSize.x > 0f ? estimatedSize.x : 250f;
            if (height <= 0f || float.IsNaN(height))
                height = estimatedSize.y > 0f ? estimatedSize.y : 200f;

            return new Vector2(width, height);
        }

        private void CacheEstimatedSize()
        {
            estimatedSize = new Vector2(
                Mathf.Max(view.PreferredWidth, view.RectTransform.rect.width, estimatedSize.x),
                Mathf.Max(view.PreferredHeight, view.RectTransform.rect.height, estimatedSize.y));
        }

        private void ClampToContentBounds()
        {
            if (!ContextMenuManager.TryGetContent(out RectTransform content))
                return;

            Rect contentRect = content.rect;
            Vector2 size = GetMenuSize();
            Vector3 localPosition = view.RectTransform.localPosition;

            float minX = contentRect.xMin;
            float maxX = contentRect.xMax - size.x;
            float minY = contentRect.yMin + size.y;
            float maxY = contentRect.yMax;

            localPosition.x = maxX < minX ? contentRect.xMin : Mathf.Clamp(localPosition.x, minX, maxX);
            localPosition.y = maxY < minY ? contentRect.yMax : Mathf.Clamp(localPosition.y, minY, maxY);
            localPosition.z = 0;
            view.RectTransform.localPosition = localPosition;
        }

        private Vector3 CalculatePositionWithSize(RectTransform referenceRect, Position position, Vector2 size)
        {
            float offset = GetMenuSpacing();
            return CalculatePositionWithSize(referenceRect, position, size, offset);
        }

        private Vector3 CalculatePositionWithSize(RectTransform referenceRect, Position position, Vector2 size, float offset)
        {
            Vector3[] worldCorners = new Vector3[4];
            referenceRect.GetWorldCorners(worldCorners);

            Vector3 bottomLeft = ContextMenuManager.Content.InverseTransformPoint(worldCorners[0]);
            Vector3 topLeft = ContextMenuManager.Content.InverseTransformPoint(worldCorners[1]);
            Vector3 topRight = ContextMenuManager.Content.InverseTransformPoint(worldCorners[2]);
            Vector3 bottomRight = ContextMenuManager.Content.InverseTransformPoint(worldCorners[3]);

            float left = Mathf.Min(topLeft.x, bottomLeft.x);
            float right = Mathf.Max(topRight.x, bottomRight.x);
            float top = Mathf.Max(topLeft.y, topRight.y);
            float bottom = Mathf.Min(bottomLeft.y, bottomRight.y);

            Vector3 localPosition = new Vector3(left, top, 0f);

            switch (position)
            {
                case Position.Right:
                    localPosition.x = right + offset;
                    localPosition.y = top + offset / 2f;
                    break;

                case Position.Left:
                    localPosition.x = left - offset - size.x;
                    localPosition.y = top + offset / 2f;
                    break;

                case Position.Top:
                    localPosition.x = left - offset / 2f;
                    localPosition.y = top + offset + size.y;
                    break;

                case Position.Down:
                    localPosition.x = left - offset / 2f;
                    localPosition.y = bottom - offset;
                    break;
            }

            localPosition.z = 0f;
            return localPosition;
        }

        private float GetMenuSpacing()
        {
            return view.Spacing > 0f ? view.Spacing : 2f;
        }

        private Position GetOpposite(Position position)
        {
            switch (position)
            {
                case Position.Left:
                    return Position.Right;
                case Position.Right:
                    return Position.Left;
                case Position.Top:
                    return Position.Down;
                case Position.Down:
                    return Position.Top;
                default:
                    return position;
            }
        }

        private bool IsOperational()
        {
            if (!IsOpen)
            {
                Debug.LogWarning($"Contextual menu '{name}' is not open and can't be operated.", this);
                return false;
            }

            return true;
        }

        private void ClearView()
        {
            for (int i = items.Count - 1; i >= 0; i--)
                ContextMenuManager.ReturnItem(items[i]);
            items.Clear();

            for (int i = separators.Count - 1; i >= 0; i--)
                ContextMenuManager.ReturnSeparator(separators[i]);
            separators.Clear();
        }

        private void OnValidate()
        {
            if (RectTransform == null)
                RectTransform = GetComponent<RectTransform>();

            if (Background == null)
                Background = GetComponent<Image>();
        }

        /// <summary>
        /// 表示相对于目标打开菜单时优先使用的方向。
        /// </summary>
        public enum Position
        {
            Left,
            Right,
            Top,
            Down
        }
    }
}