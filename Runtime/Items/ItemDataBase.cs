using System;

namespace ContextualMenu
{

    public abstract class ItemDataBase
    {
        public bool IsActive { get; protected set; }
        public Action OnClick { get; protected set; }

        public ItemDataBase(bool isActive, Action onClick)
        {
            IsActive = isActive;
            OnClick = onClick;
        }
    }
}
