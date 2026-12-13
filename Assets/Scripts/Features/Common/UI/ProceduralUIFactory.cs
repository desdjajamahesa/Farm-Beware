using FarmBeware.Core.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FeaturesCommon.UI
{
    /// <summary>
    /// Stateless, Zero-GC factory for common uGUI, RectTransform, LayoutGroup, ScrollView, and TextMeshProUGUI primitives.
    /// </summary>
    public static class ProceduralUIFactory
    {
        public static void StretchFull(RectTransform rt) => StretchFull(rt, Vector2.zero, Vector2.zero);

        public static void StretchFull(RectTransform rt, Vector2 offsetMin, Vector2 offsetMax)
        {
            if (rt == null) return;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
        }

        public static void SetAnchors(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax)
        {
            if (rt == null) return;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        public static void SetAnchoredRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPosition, Vector2 sizeDelta)
        {
            if (rt == null) return;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = sizeDelta;
        }

        public static GameObject CreateContainer(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            SetAnchors(go.GetComponent<RectTransform>(), anchorMin, anchorMax);
            return go;
        }

        public static GameObject CreatePanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Color bgColor, bool raycastTarget = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            SetAnchors(go.GetComponent<RectTransform>(), anchorMin, anchorMax);
            var img = go.GetComponent<Image>();
            img.color = bgColor;
            img.raycastTarget = raycastTarget;
            return go;
        }

        public static GameObject CreateBorderedCard(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Color borderColor, Color bgColor, float borderThickness = 1f)
        {
            var border = CreatePanel(name + "_Border", parent, anchorMin, anchorMax, borderColor);
            var inner = CreatePanel(name, border.transform, Vector2.zero, Vector2.one, bgColor);
            var rt = inner.GetComponent<RectTransform>();
            rt.offsetMin = new Vector2(borderThickness, borderThickness);
            rt.offsetMax = new Vector2(-borderThickness, -borderThickness);
            return inner;
        }

        public static void ApplyRoundedBorderedCardStyle(
            Image bgImage, Color fillColor, Color borderColor, float borderThickness = 1.6f, bool addShadow = true)
        {
            if (bgImage == null) return;
            bgImage.sprite = ProceduralUIAssetCache.GetBeveledPanelSprite();
            bgImage.type = Image.Type.Sliced;
            bgImage.color = fillColor;

            if (!bgImage.TryGetComponent<Outline>(out var outline))
            {
                outline = bgImage.gameObject.AddComponent<Outline>();
            }
            outline.effectColor = borderColor;
            outline.effectDistance = new Vector2(borderThickness, -borderThickness);

            if (addShadow)
            {
                if (!bgImage.TryGetComponent<Shadow>(out var shadow))
                {
                    shadow = bgImage.gameObject.AddComponent<Shadow>();
                }
                shadow.effectColor = new Color(0f, 0f, 0f, 0.45f);
                shadow.effectDistance = new Vector2(2f, -3f);
            }
        }

        public static Image EnsureHairlineDivider(
            Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax,
            Color color, float height = 1f, float padLeft = 12f, float padRight = 12f)
        {
            if (parent == null) return null;
            Transform existing = parent.Find(name);
            GameObject go;
            if (existing != null)
            {
                go = existing.gameObject;
            }
            else
            {
                go = new GameObject(name, typeof(RectTransform), typeof(Image));
                go.transform.SetParent(parent, false);
            }

            if (!go.TryGetComponent<RectTransform>(out var rt))
            {
                rt = go.AddComponent<RectTransform>();
            }
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(0f, height);
            rt.offsetMin = new Vector2(padLeft, rt.offsetMin.y);
            rt.offsetMax = new Vector2(-padRight, rt.offsetMax.y);

            if (!go.TryGetComponent<Image>(out var img))
            {
                img = go.AddComponent<Image>();
            }
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static Image CreateImage(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, bool preserveAspect = true, bool raycastTarget = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            SetAnchors(go.GetComponent<RectTransform>(), anchorMin, anchorMax);
            var img = go.GetComponent<Image>();
            img.preserveAspect = preserveAspect;
            img.raycastTarget = raycastTarget;
            return img;
        }

        public static void ApplyRoundedBar(Image img, Color color)
        {
            if (img == null) return;
            img.sprite = ProceduralUIAssetCache.GetRoundedBarSprite();
            img.type = Image.Type.Sliced;
            img.color = color;
        }

        public static TextMeshProUGUI CreateLabel(
            string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            string text, float fontSize, Color color, TextAlignmentOptions alignment,
            FontStyles fontStyle = FontStyles.Normal, bool raycastTarget = false, bool wordWrap = true)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            SetAnchors(go.GetComponent<RectTransform>(), anchorMin, anchorMax);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            ConfigureLabel(tmp, text, fontSize, color, alignment, fontStyle, raycastTarget);
            if (wordWrap) tmp.textWrappingMode = TextWrappingModes.Normal;
            return tmp;
        }

        public static void ConfigureLabel(
            TextMeshProUGUI tmp, string text, float fontSize, Color color,
            TextAlignmentOptions alignment, FontStyles fontStyle = FontStyles.Normal, bool raycastTarget = false)
        {
            if (tmp == null) return;
            if (text != null) tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = fontStyle;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.raycastTarget = raycastTarget;
        }

        public static TextMeshProUGUI EnsureWoodenPlaqueTitle(Transform boardRoot, string title, float fontSize)
        {
            var plaqueTmp = WoodenBoardStyle.EnsurePlaqueTitle<TextMeshProUGUI>(boardRoot);
            if (plaqueTmp != null)
            {
                ConfigureLabel(plaqueTmp, title, fontSize, plaqueTmp.color, TextAlignmentOptions.Center, FontStyles.Bold);
            }
            return plaqueTmp;
        }

        public static GameObject CreateButton(
            string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            string labelText, Color bgColor, float fontSize, Vector2 labelPadMin, Vector2 labelPadMax,
            out Button button, out TextMeshProUGUI label)
        {
            var btnObj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(parent, false);
            SetAnchors(btnObj.GetComponent<RectTransform>(), anchorMin, anchorMax);

            var img = btnObj.GetComponent<Image>();
            img.color = bgColor;
            img.raycastTarget = true;

            button = btnObj.GetComponent<Button>();
            button.targetGraphic = img;

            var textObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            textObj.transform.SetParent(btnObj.transform, false);
            StretchFull(textObj.GetComponent<RectTransform>(), labelPadMin, labelPadMax);

            label = textObj.GetComponent<TextMeshProUGUI>();
            ConfigureLabel(label, labelText, fontSize, Color.white, TextAlignmentOptions.Center);
            return btnObj;
        }

        public static void ConfigureVerticalLayout(
            VerticalLayoutGroup vlg, int padH, int padV, float spacing,
            bool controlWidth, bool controlHeight, bool forceExpandWidth, bool forceExpandHeight)
        {
            if (vlg == null) return;
            vlg.padding = new RectOffset(padH, padH, padV, padV);
            vlg.spacing = spacing;
            vlg.childControlWidth = controlWidth;
            vlg.childControlHeight = controlHeight;
            vlg.childForceExpandWidth = forceExpandWidth;
            vlg.childForceExpandHeight = forceExpandHeight;
        }

        public static void ConfigureHorizontalLayout(
            HorizontalLayoutGroup hlg, int padH, int padV, float spacing, TextAnchor alignment,
            bool controlWidth, bool controlHeight, bool forceExpandWidth, bool forceExpandHeight)
        {
            if (hlg == null) return;
            hlg.padding = new RectOffset(padH, padH, padV, padV);
            hlg.spacing = spacing;
            hlg.childAlignment = alignment;
            hlg.childControlWidth = controlWidth;
            hlg.childControlHeight = controlHeight;
            hlg.childForceExpandWidth = forceExpandWidth;
            hlg.childForceExpandHeight = forceExpandHeight;
        }

        public static LayoutElement EnsureLayoutHeight(Transform target, float minHeight = -1f, float preferredHeight = -1f, float flexibleHeight = -1f) =>
            EnsureLayoutSize(target, minHeight: minHeight, preferredHeight: preferredHeight, flexibleHeight: flexibleHeight);

        public static LayoutElement EnsureLayoutSize(
            Transform target, float minWidth = -1f, float preferredWidth = -1f, float flexibleWidth = -1f,
            float minHeight = -1f, float preferredHeight = -1f, float flexibleHeight = -1f)
        {
            if (target == null) return null;
            if (!target.TryGetComponent(out LayoutElement le)) le = target.gameObject.AddComponent<LayoutElement>();
            if (minWidth >= 0f) le.minWidth = minWidth;
            if (preferredWidth >= 0f) le.preferredWidth = preferredWidth;
            if (flexibleWidth >= 0f) le.flexibleWidth = flexibleWidth;
            if (minHeight >= 0f) le.minHeight = minHeight;
            if (preferredHeight >= 0f) le.preferredHeight = preferredHeight;
            if (flexibleHeight >= 0f) le.flexibleHeight = flexibleHeight;
            return le;
        }

        public static RectTransform CreateScrollContent(string name, Transform parent, int padH = 8, int padV = 8, float spacing = 8f)
        {
            var contentGO = new GameObject(name, typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGO.transform.SetParent(parent, false);
            var contentRoot = contentGO.GetComponent<RectTransform>();
            SetAnchoredRect(contentRoot, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
            ConfigureVerticalLayout(contentGO.GetComponent<VerticalLayoutGroup>(), padH, padV, spacing, true, false, true, false);
            contentGO.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return contentRoot;
        }

        public static ScrollRect CreateVerticalScrollView(
            string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, out RectTransform contentRoot,
            float spacing = 10f, int padH = 6, int padV = 6, float scrollSensitivity = 24f)
        {
            var scrollGO = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Mask), typeof(ScrollRect));
            scrollGO.transform.SetParent(parent, false);
            var scrollRT = scrollGO.GetComponent<RectTransform>();
            SetAnchors(scrollRT, anchorMin, anchorMax);
            scrollGO.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.01f);
            scrollGO.GetComponent<Mask>().showMaskGraphic = false;

            contentRoot = CreateScrollContent("Content", scrollGO.transform, padH, padV, spacing);

            var scrollRect = scrollGO.GetComponent<ScrollRect>();
            scrollRect.viewport = scrollRT;
            scrollRect.content = contentRoot;
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.scrollSensitivity = scrollSensitivity;
            return scrollRect;
        }
    }
}
