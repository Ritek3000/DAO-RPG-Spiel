using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DAO.Game
{
    /// <summary>Kleine Helfer für uGUI.</summary>
    static class UiKit
    {
        public static RectTransform Node(string name, Transform parent)
        {
            var node = new GameObject(name, typeof(RectTransform));
            node.transform.SetParent(parent, false);
            return (RectTransform)node.transform;
        }

        public static RectTransform Box(string name, Transform parent, Color color, bool blocksClicks = true)
        {
            var node = Node(name, parent);
            var image = node.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = blocksClicks;
            return node;
        }

        /// <summary>Feste Größe, an einem Punkt des Elternelements verankert.</summary>
        public static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        public static void Fill(RectTransform rect, float inset = 0)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
        }

        public static void Size(Component target, float width, float height, float flexibleWidth = 0)
        {
            var element = target.gameObject.GetComponent<LayoutElement>();
            if (element == null) element = target.gameObject.AddComponent<LayoutElement>();
            element.minWidth = element.preferredWidth = width;
            element.minHeight = element.preferredHeight = height;
            element.flexibleWidth = flexibleWidth;
        }

        public static void Column(RectTransform rect, int padding, float spacing)
        {
            var layout = rect.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(padding, padding, padding, padding);
            layout.spacing = spacing;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            rect.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        public static HorizontalLayoutGroup Row(RectTransform rect, float spacing)
        {
            var layout = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = spacing;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            layout.childAlignment = TextAnchor.MiddleCenter;
            return layout;
        }

        public static TextMeshProUGUI Label(Transform parent, string text, float size, Color color,
            TextAlignmentOptions alignment = TextAlignmentOptions.TopLeft)
        {
            var label = Node("Text", parent).gameObject.AddComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.raycastTarget = false;
            return label;
        }

        public static Button MakeButton(Transform parent, string text, UnityAction onClick,
            float height = 46, float fontSize = 21)
        {
            var box = Box("Knopf", parent, Color.white);
            var button = box.gameObject.AddComponent<Button>();
            var colors = button.colors;
            colors.normalColor = colors.selectedColor = Palette.Button;
            colors.highlightedColor = Palette.ButtonHover;
            colors.pressedColor = Palette.Accent;
            colors.disabledColor = new Color(0.2f, 0.18f, 0.16f, 0.6f);
            button.colors = colors;
            button.targetGraphic = box.GetComponent<Image>();
            // Sonst wandert die Auswahl mit WASD, das die Kamera bewegt.
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(onClick);

            var element = box.gameObject.AddComponent<LayoutElement>();
            element.minHeight = element.preferredHeight = height;
            var label = Label(box, text, fontSize, Palette.Text, TextAlignmentOptions.Center);
            Fill(label.rectTransform);
            return button;
        }
    }
}
