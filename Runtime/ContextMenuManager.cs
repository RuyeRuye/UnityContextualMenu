using System;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace ContextualMenu
{

    /// <summary>
    /// 管理共享的上下文菜单资源、资源池以及根菜单的生命周期
    /// </summary>
    public sealed class ContextMenuManager : MonoBehaviour
    {
        /// <summary>
        /// 获取当前活动的菜单管理器实例。
        /// </summary>
        public static ContextMenuManager Instance { get; private set; }

        /// <summary>
        /// 获取用于菜单定位和射线检测的 UI 相机。
        /// </summary>
        public static Camera Camera { get; private set; }

        /// <summary>
        /// 获取菜单实例挂载和坐标换算使用的内容根节点。
        /// </summary>
        public static RectTransform Content { get; private set; }

        /// <summary>
        /// 获取当前是否允许同时存在多个根菜单。
        /// </summary>
        public static bool AllowMultipleRootMenus => Instance != null && Instance.allowMultipleRootMenus;

        /// <summary>
        /// 获取当前是否默认保持子菜单链的展开方向连贯。
        /// </summary>
        public static bool KeepSubmenuDirectionContinuous => Instance == null || Instance.keepSubmenuDirectionContinuous;

        /// <summary>
        /// 当根菜单被打开时触发。
        /// </summary>
        public static event Action<ContextMenuPopup> OnRootMenuOpened;

        /// <summary>
        /// 当根菜单被关闭时触发。
        /// </summary>
        public static event Action<ContextMenuPopup> OnRootMenuClosed;

        /// <summary>
        /// 当所有根菜单都已关闭时触发。
        /// </summary>
        public static event Action OnAllMenusClosed;

        [SerializeField] private Camera uiCamera;
        [SerializeField] private RectTransform content;
        [SerializeField, Space(10)] private ContextMenuPopup contextMenuPrefab;
        [SerializeField] private GameObject separatorPrefab;
        [SerializeField] private List<ItemViewBase> itemPrefabs = new List<ItemViewBase>();
        [SerializeField] private bool allowMultipleRootMenus;
        [SerializeField] private bool keepSubmenuDirectionContinuous = true;

        private readonly Stack<ContextMenuPopup> menuPool = new Stack<ContextMenuPopup>();
        private readonly Dictionary<ItemViewBase, Stack<ItemViewBase>> itemPools = new Dictionary<ItemViewBase, Stack<ItemViewBase>>();
        private readonly Dictionary<ItemViewBase, ItemViewBase> itemSources = new Dictionary<ItemViewBase, ItemViewBase>();
        private readonly Stack<GameObject> separatorPool = new Stack<GameObject>();
        private readonly List<ContextMenuPopup> rootMenus = new List<ContextMenuPopup>();
        private Transform poolRoot;

        private ContextMenuManager() { }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogError("Only one ContextualMenuManager can be active at a time.", this);
                enabled = false;
                return;
            }

            Instance = this;
            Camera = uiCamera;
            Content = content;
            EnsurePoolRoot();
        }

        private void OnDestroy()
        {
            DestroyPooledObjects();
        }

        public static ContextMenuPopup CreateRoot()
        {
            if (!TryGetInstance(out ContextMenuManager manager) || !manager.ValidateReferences())
                return null;

            return manager.CreateRootImpl();
        }

        /// <summary>
        /// 动态设置菜单定位和射线检测使用的 UI 相机。
        /// </summary>
        public static void SetCamera(Camera camera)
        {
            if (!TryGetInstance(out ContextMenuManager manager))
                return;

            manager.uiCamera = camera;
            Camera = camera;
        }

        /// <summary>
        /// 动态设置菜单实例挂载和坐标换算使用的内容根节点。
        /// </summary>
        public static void SetContent(RectTransform content)
        {
            if (!TryGetInstance(out ContextMenuManager manager))
                return;

            manager.content = content;
            Content = content;
        }

        public static ContextMenuPopup CreateSubmenu()
        {
            if (!TryGetInstance(out ContextMenuManager manager) || !manager.ValidateReferences())
                return null;

            return manager.RentMenu();
        }

        public static bool HasOpenMenu()
        {
            return TryGetInstance(out ContextMenuManager manager) && manager.rootMenus.Count > 0;
        }

        public static ContextMenuPopup GetCurrentRoot()
        {
            if (!TryGetInstance(out ContextMenuManager manager) || manager.rootMenus.Count == 0)
                return null;

            return manager.rootMenus[manager.rootMenus.Count - 1];
        }

        public static IReadOnlyList<ContextMenuPopup> GetOpenRoots()
        {
            if (!TryGetInstance(out ContextMenuManager manager))
                return Array.Empty<ContextMenuPopup>();

            return manager.rootMenus;
        }

        public static void CloseAll()
        {
            if (!TryGetInstance(out ContextMenuManager manager))
                return;

            manager.DismissRootMenus();
        }

        public static void Release(ContextMenuPopup menu)
        {
            if (menu == null)
                return;

            if (!TryGetInstance(out ContextMenuManager manager))
            {
                Debug.LogError("ContextualMenuManager is missing. The menu can't be returned to the pool.", menu);
                return;
            }

            manager.ReturnMenu(menu);
        }

        public static bool TryGetContent(out RectTransform content)
        {
            content = Content;
            if (!TryGetInstance(out ContextMenuManager manager))
                return false;

            if (manager.content != null)
            {
                content = manager.content;
                return true;
            }

            Debug.LogError("ContextualMenuManager content reference is missing.", manager);
            return false;
        }

        /// <summary>
        /// 尝试获取当前主指针的屏幕坐标，兼容旧输入系统与新输入系统。
        /// </summary>
        public static bool TryGetPointerScreenPosition(out Vector2 position)
        {
#if ENABLE_INPUT_SYSTEM
            if (Pointer.current != null)
            {
                position = Pointer.current.position.ReadValue();
                return true;
            }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            position = Input.mousePosition;
            return true;
#else
            position = default;
            return false;
#endif
        }

        public static T GetItem<T>() where T : ItemViewBase
        {
            if (!TryGetInstance(out ContextMenuManager manager) || !manager.ValidateItemPrefabs())
                return null;

            return manager.GetItemImpl<T>();
        }

        internal static ItemViewBase RentItem(ItemViewBase prefab, Transform parent)
        {
            if (prefab == null)
            {
                Debug.LogError("Can't rent a contextual menu item from a null prefab.");
                return null;
            }

            if (!TryGetInstance(out ContextMenuManager manager))
                return null;

            return manager.RentItemImpl(prefab, parent);
        }

        internal static void ReturnItem(ItemViewBase item)
        {
            if (item == null || !TryGetInstance(out ContextMenuManager manager))
                return;

            manager.ReturnItemImpl(item);
        }

        internal static GameObject RentSeparator(Transform parent)
        {
            if (!TryGetInstance(out ContextMenuManager manager) || !manager.ValidateSeparator())
                return null;

            return manager.RentSeparatorImpl(parent);
        }

        internal static void ReturnSeparator(GameObject separator)
        {
            if (separator == null || !TryGetInstance(out ContextMenuManager manager))
                return;

            manager.ReturnSeparatorImpl(separator);
        }

        private static bool TryGetInstance(out ContextMenuManager manager)
        {
            manager = Instance;
            if (manager != null)
                return true;

            Debug.LogError("ContextualMenuManager instance is missing. Add ContextualMenuManager to the scene before creating menus.");
            return false;
        }

        private ContextMenuPopup CreateRootImpl()
        {
            if (!allowMultipleRootMenus)
                DismissRootMenus();

            ContextMenuPopup menu = RentMenu();
            if (menu != null)
            {
                rootMenus.Add(menu);
                OnRootMenuOpened?.Invoke(menu);
            }

            return menu;
        }

        private ContextMenuPopup RentMenu()
        {
            ContextMenuPopup menu = menuPool.Count > 0 ? menuPool.Pop() : Instantiate(contextMenuPrefab, content);
            menu.PrepareForReuse();
            return menu;
        }

        private void ReturnMenu(ContextMenuPopup menu)
        {
            bool wasRoot = menu.Parent == null;

            menu.DetachFromParent();
            rootMenus.Remove(menu);

            if (menu.Child != null)
                ReturnMenu(menu.Child);

            menu.ResetState();
            menu.transform.SetParent(poolRoot, false);
            menu.gameObject.SetActive(false);
            menuPool.Push(menu);

            if (!wasRoot)
                return;

            OnRootMenuClosed?.Invoke(menu);
            if (rootMenus.Count == 0)
                OnAllMenusClosed?.Invoke();
        }

        private void DismissRootMenus()
        {
            for (int i = rootMenus.Count - 1; i >= 0; i--)
                ReturnMenu(rootMenus[i]);
            rootMenus.Clear();
        }

        private ItemViewBase RentItemImpl(ItemViewBase prefab, Transform parent)
        {
            if (!itemPools.TryGetValue(prefab, out Stack<ItemViewBase> pool))
            {
                pool = new Stack<ItemViewBase>();
                itemPools.Add(prefab, pool);
            }

            ItemViewBase item = pool.Count > 0 ? pool.Pop() : Instantiate(prefab);
            itemSources[item] = prefab;
            item.transform.SetParent(parent, false);
            item.transform.SetAsLastSibling();
            item.gameObject.SetActive(true);
            return item;
        }

        private void ReturnItemImpl(ItemViewBase item)
        {
            item.ResetState();
            item.transform.SetParent(poolRoot, false);
            item.gameObject.SetActive(false);

            if (!itemSources.TryGetValue(item, out ItemViewBase prefab))
            {
                Debug.LogError($"Contextual menu item '{item.name}' has no pool source.", item);
                return;
            }

            if (!itemPools.TryGetValue(prefab, out Stack<ItemViewBase> pool))
            {
                pool = new Stack<ItemViewBase>();
                itemPools.Add(prefab, pool);
            }

            pool.Push(item);
        }

        private GameObject RentSeparatorImpl(Transform parent)
        {
            GameObject separator = separatorPool.Count > 0 ? separatorPool.Pop() : Instantiate(separatorPrefab);
            separator.transform.SetParent(parent, false);
            separator.SetActive(true);
            return separator;
        }

        private void ReturnSeparatorImpl(GameObject separator)
        {
            separator.transform.SetParent(poolRoot, false);
            separator.SetActive(false);
            separatorPool.Push(separator);
        }

        private T GetItemImpl<T>() where T : ItemViewBase
        {
            for (int i = 0; i < itemPrefabs.Count; i++)
                if (itemPrefabs[i] is T item)
                    return item;

            Debug.LogError($"Class '{typeof(T)}' was not found in ContextualMenuManager item prefabs.", this);
            return null;
        }

        private bool ValidateReferences()
        {
            bool isValid = true;

            if (content == null)
            {
                Debug.LogError("ContextualMenuManager content reference is missing.", this);
                isValid = false;
            }

            if (contextMenuPrefab == null)
            {
                Debug.LogError("ContextualMenuManager contextual menu prefab is missing.", this);
                isValid = false;
            }

            if (!ValidateSeparator())
                isValid = false;

            if (!ValidateItemPrefabs())
                isValid = false;

            return isValid;
        }

        private bool ValidateSeparator()
        {
            if (separatorPrefab != null)
                return true;

            Debug.LogError("ContextualMenuManager separator prefab is missing.", this);
            return false;
        }

        private bool ValidateItemPrefabs()
        {
            if (itemPrefabs == null)
            {
                Debug.LogError("ContextualMenuManager item prefab list is missing.", this);
                return false;
            }

            bool isValid = true;
            for (int i = 0; i < itemPrefabs.Count; i++)
            {
                if (itemPrefabs[i] != null)
                    continue;

                Debug.LogError($"ContextualMenuManager item prefab at index {i} is missing.", this);
                isValid = false;
            }

            return isValid;
        }

        private void EnsurePoolRoot()
        {
            if (poolRoot != null)
                return;

            GameObject poolRootObject = new GameObject("ContextualMenu Pool");
            poolRootObject.SetActive(false);
            poolRoot = poolRootObject.transform;
            poolRoot.SetParent(transform, false);
        }

        private void DestroyPooledObjects()
        {
            for (int i = rootMenus.Count - 1; i >= 0; i--)
            {
                if (rootMenus[i] != null)
                    Destroy(rootMenus[i].gameObject);
            }
            rootMenus.Clear();

            while (menuPool.Count > 0)
            {
                ContextMenuPopup menu = menuPool.Pop();
                if (menu != null)
                    Destroy(menu.gameObject);
            }

            foreach (KeyValuePair<ItemViewBase, Stack<ItemViewBase>> pair in itemPools)
            {
                Stack<ItemViewBase> pool = pair.Value;
                while (pool.Count > 0)
                {
                    ItemViewBase item = pool.Pop();
                    if (item != null)
                        Destroy(item.gameObject);
                }
            }
            itemPools.Clear();
            itemSources.Clear();

            while (separatorPool.Count > 0)
            {
                GameObject separator = separatorPool.Pop();
                if (separator != null)
                    Destroy(separator);
            }

            if (poolRoot != null)
                Destroy(poolRoot.gameObject);

            if (Instance == this)
            {
                Instance = null;
                Camera = null;
                Content = null;
            }
        }
    }
}
