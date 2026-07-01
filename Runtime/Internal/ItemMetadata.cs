
namespace ContextualMenu.Internal
{

    public class ItemMetadata
    {
        public string Title { get; private set; }
        public ItemDataBase Data { get; private set; }
        public ItemViewBase View { get; private set; }
        public MenuData Parent { get; private set; }
        public MenuData Submenu;

        public ItemMetadata(string title, ItemDataBase data, ItemViewBase view, MenuData parent)
        {
            Title = title;
            Data = data;
            View = view;
            Parent = parent;
        }
    }
}
