using System;
using UnityEngine;

namespace ContextualMenu
{

    public class CompleteItemData : ItemDataBase
    {
        public Sprite Icon { get; private set; }
        public string HotKey { get; private set; }

        public CompleteItemData(bool isActive, Action onClick) : base(isActive, onClick) { }

        public CompleteItemData(Sprite icon, bool isActive, Action onClick) : base(isActive, onClick)
        {
            Icon = icon;
        }

        public CompleteItemData(string hotkey, bool isActive, Action onClick) : base(isActive, onClick)
        {
            HotKey = hotkey;
        }

        public CompleteItemData(Sprite icon, string hotkey, bool isActive, Action onClick) : base(isActive, onClick)
        {
            Icon = icon;
            HotKey = hotkey;
        }
    }
}
