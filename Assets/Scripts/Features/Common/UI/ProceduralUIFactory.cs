using FarmBeware.Core.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace FeaturesCommon.UI
{
    public readonly struct WoodenBoardModalRefs
    {
        public readonly GameObject Root;
        public readonly GameObject Card;
        public readonly Button BackdropButton;
        public readonly GameObject HeaderBar;
        public readonly Button CloseXButton;
        public readonly TextMeshProUGUI PlaqueTitle;

        public WoodenBoardModalRefs(
            GameObject root, GameObject card, Button backdropButton,
            GameObject headerBar, Button closeXButton, TextMeshProUGUI plaqueTitle)
        {
            Root = root;
            Card = card;
            BackdropButton = backdropButton;
            HeaderBar = headerBar;
            CloseXButton = closeXButton;
            PlaqueTitle = plaqueTitle;
        }
    }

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
            Image bgImage, Color fillColor, Color borderColor, float borderThickness = 1.6f, bool addShadow = true,
            Color? shadowColor = null, Vector2? shadowDistance = null)
        {
            if (bgImage == null) return;
            bgImage.sprite = ProceduralUIAssetCache.GetBeveledPanelSprite();
            bgImage.type = Image.Type.Sliced;
            bgImage.color = fillColor;

            Outline outline = RuntimeUnityHelpers.EnsureComponent<Outline>(bgImage.gameObject);
            outline.effectColor = borderColor;
            outline.effectDistance = new Vector2(borderThickness, -borderThickness);

            if (addShadow)
            {
                Shadow shadow = RuntimeUnityHelpers.EnsureComponent<Shadow>(bgImage.gameObject);
                shadow.effectColor = shadowColor.HasValue ? shadowColor.Value : new Color(0f, 0f, 0f, 0.45f);
                shadow.effectDistance = shadowDistance.HasValue ? shadowDistance.Value : new Vector2(2f, -3f);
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
            TMP_Text tmp, string text, float fontSize, Color color,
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

        public static T FindChildComponent<T>(Transform root, string relativePath) where T : Component
        {
            if (root == null) return null;
            Transform child = root.Find(relativePath);
            return child != null ? child.GetComponent<T>() : null;
        }

        public static T EnsureComponent<T>(GameObject go) where T : Component =>
            RuntimeUnityHelpers.EnsureComponent<T>(go);

        public static T EnsureChild<T>(Transform parent, string name) where T : Component
        {
            if (parent == null) return null;
            Transform existing = parent.Find(name);
            GameObject go = existing != null
                ? existing.gameObject
                : (typeof(T) == typeof(RectTransform)
                    ? new GameObject(name, typeof(RectTransform))
                    : new GameObject(name, typeof(RectTransform), typeof(T)));
            if (existing == null) go.transform.SetParent(parent, false);
            return EnsureComponent<T>(go);
        }

        public static CanvasGroup EnsureCanvasGroup(GameObject go) =>
            RuntimeUnityHelpers.EnsureComponent<CanvasGroup>(go);

        public static Canvas EnsureCanvasOverlay(GameObject go, int sortingOrder)
        {
            if (go == null) return null;
            Canvas canvas = EnsureComponent<Canvas>(go);
            canvas.overrideSorting = true;
            canvas.sortingOrder = sortingOrder;
            EnsureComponent<GraphicRaycaster>(go);
            return canvas;
        }

        public static void ClearChildren(Transform parent) =>
            RuntimeUnityHelpers.ClearChildren(parent);

        public static Image CreateRoundedPanel(string name, Transform parent, Color bgColor, bool raycastTarget = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            ApplyRoundedBar(img, bgColor);
            img.raycastTarget = raycastTarget;
            return img;
        }

        public static Image CreateAnchoredBar(
            string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            float left, float bottom, float right, float top, Color bgColor, bool rounded = true, bool raycastTarget = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            var img = go.GetComponent<Image>();
            if (rounded) ApplyRoundedBar(img, bgColor);
            else img.color = bgColor;
            img.raycastTarget = raycastTarget;
            return img;
        }

        public static TextMeshProUGUI CreateLabelOffset(
            string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            float left, float bottom, float right, float top,
            string text, float fontSize, Color color, TextAlignmentOptions alignment,
            FontStyles fontStyle = FontStyles.Normal, bool richText = true,
            TextOverflowModes overflowMode = TextOverflowModes.Overflow, bool wordWrap = true, bool raycastTarget = false)
        {
            TextMeshProUGUI tmp = CreateLabel(name, parent, anchorMin, anchorMax, text, fontSize, color, alignment, fontStyle, raycastTarget, wordWrap);
            RectTransform rt = tmp.rectTransform;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            tmp.richText = richText;
            tmp.overflowMode = overflowMode;
            if (!wordWrap) tmp.textWrappingMode = TextWrappingModes.NoWrap;
            return tmp;
        }

        public static void ApplyButtonColors(Button button, Color normal, Color highlighted, Color pressed, Color disabled)
        {
            if (button == null) return;
            ColorBlock cb = button.colors;
            cb.normalColor = normal;
            cb.highlightedColor = highlighted;
            cb.pressedColor = pressed;
            cb.selectedColor = highlighted;
            cb.disabledColor = disabled;
            button.colors = cb;
        }

        public static Button CreateRoundedButton(
            string name, Transform parent, string labelText, Color bgColor, float fontSize,
            out TextMeshProUGUI label, Color? textColor = null, Vector2? sizeDelta = null,
            FontStyles fontStyle = FontStyles.Bold, bool autoSize = false, UnityAction onClick = null)
        {
            CreateButton(name, parent, Vector2.zero, Vector2.one, labelText, bgColor, fontSize, Vector2.zero, Vector2.zero, out Button btn, out label);
            var img = btn.GetComponent<Image>();
            ApplyRoundedBar(img, bgColor);
            label.fontStyle = fontStyle;
            label.color = textColor.HasValue ? textColor.Value : Color.white;
            if (autoSize)
            {
                label.enableAutoSizing = true;
                label.fontSizeMin = Mathf.Max(8f, fontSize * 0.6f);
                label.fontSizeMax = fontSize;
            }
            if (sizeDelta.HasValue)
            {
                btn.GetComponent<RectTransform>().sizeDelta = sizeDelta.Value;
            }
            if (onClick != null)
            {
                btn.onClick.RemoveListener(onClick);
                btn.onClick.AddListener(onClick);
            }
            return btn;
        }

        public static Image CreateProgressBar(
            string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            Color trackColor, Color fillColor, out Image fillImage, bool useFilledImage = false, string fillName = "Fill")
        {
            Image track = CreateRoundedPanel(name, parent, trackColor, false);
            SetAnchors(track.rectTransform, anchorMin, anchorMax);
            fillImage = CreateRoundedPanel(fillName, track.transform, fillColor, false);
            StretchFull(fillImage.rectTransform);
            if (useFilledImage)
            {
                fillImage.type = Image.Type.Filled;
                fillImage.fillMethod = Image.FillMethod.Horizontal;
                fillImage.fillOrigin = 0;
            }
            return track;
        }

        public static ScrollRect CreateRectMaskScrollView(
            string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            float left, float bottom, float right, float top,
            Color bgColor, out RectTransform contentRoot, string contentName = "Content",
            int padH = 8, int padV = 8, float spacing = 8f, float scrollSensitivity = 28f,
            bool childControlHeight = false, bool childForceExpandHeight = false)
        {
            var scrollGO = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            scrollGO.transform.SetParent(parent, false);
            var scrollRT = scrollGO.GetComponent<RectTransform>();
            scrollRT.anchorMin = anchorMin;
            scrollRT.anchorMax = anchorMax;
            scrollRT.offsetMin = new Vector2(left, bottom);
            scrollRT.offsetMax = new Vector2(-right, -top);
            var scrollImg = scrollGO.GetComponent<Image>();
            ApplyRoundedBar(scrollImg, bgColor);
            scrollImg.raycastTarget = true;

            var viewportGO = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            viewportGO.transform.SetParent(scrollGO.transform, false);
            var viewportRT = viewportGO.GetComponent<RectTransform>();
            StretchFull(viewportRT);
            var vpImg = viewportGO.GetComponent<Image>();
            vpImg.color = Color.clear;
            vpImg.raycastTarget = true;

            contentRoot = CreateScrollContent(contentName, viewportGO.transform, padH, padV, spacing);
            var vlg = contentRoot.GetComponent<VerticalLayoutGroup>();
            vlg.childControlHeight = childControlHeight;
            vlg.childForceExpandHeight = childForceExpandHeight;

            var scrollRect = scrollGO.GetComponent<ScrollRect>();
            scrollRect.viewport = viewportRT;
            scrollRect.content = contentRoot;
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = scrollSensitivity;
            return scrollRect;
        }

        public static WoodenBoardModalRefs CreateWoodenBoardModalShell(
            string rootName, Transform parent, string cardName, Vector2 cardSize, string plaqueTitle, float plaqueFontSize,
            UnityAction onClose = null, bool addOverrideCanvas = false, int sortingOrder = 0,
            bool createHeaderBar = false, string backdropName = "Backdrop", string closeButtonName = "Btn_XClose",
            string closeButtonText = "X", float closeButtonSize = 36f)
        {
            GameObject root = CreateContainer(rootName, parent, Vector2.zero, Vector2.one);
            if (addOverrideCanvas) EnsureCanvasOverlay(root, sortingOrder);

            GameObject backdrop = CreatePanel(backdropName, root.transform, Vector2.zero, Vector2.one, WoodenBoardStyle.DimBackdrop, true);
            Button backdropBtn = backdrop.AddComponent<Button>();
            backdropBtn.transition = Selectable.Transition.None;
            if (onClose != null)
            {
                backdropBtn.onClick.RemoveListener(onClose);
                backdropBtn.onClick.AddListener(onClose);
            }

            var card = new GameObject(cardName, typeof(RectTransform), typeof(Image));
            card.transform.SetParent(root.transform, false);
            SetAnchoredRect(card.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, cardSize);
            var cardImg = card.GetComponent<Image>();
            WoodenBoardStyle.ApplyBoardBackground(cardImg);
            cardImg.raycastTarget = true;

            TextMeshProUGUI titleTmp = EnsureWoodenPlaqueTitle(card.transform, plaqueTitle, plaqueFontSize);

            GameObject headerBar = null;
            Transform closeParent = card.transform;
            if (createHeaderBar)
            {
                headerBar = CreateContainer("HeaderBar", card.transform, Vector2.zero, Vector2.one);
                closeParent = headerBar.transform;
            }

            Button closeBtn = CreateRoundedButton(
                closeButtonName, closeParent, closeButtonText, WoodenBoardStyle.BtnDanger, 18f,
                out _, WoodenBoardStyle.TextCream, new Vector2(closeButtonSize, closeButtonSize), FontStyles.Bold, false, onClose);
            SetAnchoredRect(
                closeBtn.GetComponent<RectTransform>(),
                WoodenBoardStyle.CloseButtonAnchor, WoodenBoardStyle.CloseButtonAnchor,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(closeButtonSize, closeButtonSize));

            return new WoodenBoardModalRefs(root, card, backdropBtn, headerBar, closeBtn, titleTmp);
        }
    }
}
