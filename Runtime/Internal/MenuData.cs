using System.Collections.Generic;

namespace ContextualMenu.Internal
{

    public class MenuData
    {
        public List<ItemMetadata> Children { get; private set; }
        public List<int> Separators { get; private set; }

        public MenuData()
        {
            Children = new List<ItemMetadata>();
            Separators = new List<int>();
        }
    }
}
