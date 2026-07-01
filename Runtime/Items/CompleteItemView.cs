using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace ContextualMenu
{

    public class CompleteItemView : ItemView<CompleteItemData>
    {
        [field: SerializeField] protected Image Icon { get; private set; }
        [field: SerializeField] protected TextMeshProUGUI HotKey { get; private set; }

        public override void Set(string title, ItemDataBase data)
        {
            base.Set(title, data);
            if (Data == null)
                return;

            Icon.sprite = Data.Icon;
            Icon.gameObject.SetActive(Icon.sprite != null);

            HotKey.text = Data.HotKey;
            HotKey.gameObject.SetActive(!string.IsNullOrEmpty(HotKey.text) && Metadata.Submenu == null);
        }

        internal override void ResetState()
        {
            base.ResetState();

            if (Icon != null)
            {
                Icon.sprite = null;
                Icon.gameObject.SetActive(false);
            }

            if (HotKey != null)
            {
                HotKey.text = string.Empty;
                HotKey.gameObject.SetActive(false);
            }
        }
    }
}
