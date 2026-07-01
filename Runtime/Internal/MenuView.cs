using UnityEngine;
using UnityEngine.UI;

namespace ContextualMenu.Internal
{

    [RequireComponent(typeof(Image))]
    [RequireComponent(typeof(VerticalLayoutGroup))]
    [RequireComponent(typeof(ContentSizeFitter))]
    public sealed class MenuView : MonoBehaviour
    {
        [field: SerializeField] public RectTransform RectTransform { get; private set; }
        [SerializeField] private Image background;
        [SerializeField] private VerticalLayoutGroup layoutGroup;
        [SerializeField] private ContentSizeFitter sizeFitter;

        public float PreferredWidth => LayoutUtility.GetPreferredWidth(RectTransform);
        public float PreferredHeight => LayoutUtility.GetPreferredHeight(RectTransform);
        public float Spacing => layoutGroup != null ? layoutGroup.spacing : 0f;
        public RectOffset Padding => layoutGroup != null ? layoutGroup.padding : new RectOffset();

        private MenuView() { }

        private void OnValidate()
        {
            if (RectTransform == null)
                RectTransform = GetComponent<RectTransform>();

            RectTransform.SetAnchor(Anchor.TopLeft);
            RectTransform.SetPivot(Pivot.TopLeft);

            if (background == null)
                background = GetComponent<Image>();

            if (layoutGroup == null)
                layoutGroup = GetComponent<VerticalLayoutGroup>();

            if (sizeFitter == null)
                sizeFitter = GetComponent<ContentSizeFitter>();

            sizeFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            sizeFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }
    }
}
