using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using FarmBeware.Logic;
using FeaturesWardrobe;

namespace FeaturesWardrobe
{
    /// <summary>
    /// Main Wardrobe UI controller with modular layout:
    /// - Center: Item Grid (ScrollView with GridLayoutGroup)
    /// - Right: Save/Cancel/ToggleHat Buttons
    /// </summary>
    public class WardrobeUI : MonoBehaviour
    {
        [Header("Canvas & Panel")]
        [SerializeField] private Canvas wardrobeCanvas;
        [SerializeField] private GameObject wardrobePanel;

        [Header("Item Grid")]
        [SerializeField] private ScrollRect itemGridScrollRect;
        [SerializeField] private Transform itemGridContent;
        [SerializeField] private GameObject itemSlotPrefab;
        [SerializeField] private Vector2 gridCellSize = new Vector2(160f, 240f);
        [SerializeField] private int gridColumns = 3;

        [Header("Action Buttons")]
        [SerializeField] private Button saveButton;
        [SerializeField] private Button cancelButton;
        [SerializeField] private Button toggleHatButton;

        [Header("Hat Toggle Visuals")]
        [SerializeField] private Color hatEquippedColor = new Color(0.24f, 0.50f, 0.28f, 1f);
        [SerializeField] private Color hatUnequippedColor = new Color(0.20f, 0.20f, 0.25f, 1f);

        private List<ItemSlot> itemSlots = new List<ItemSlot>();
        private OutfitData initialOutfit;
        private bool initialHatEquipped = true;
        private OutfitData previewOutfit;
        private bool previewHatEquipped = true;
        private bool isSaved = false;

        public bool PreviewHatEquipped => previewHatEquipped;
        public System.Action OnWardrobeClosed;

        private void Awake()
        {
            InitializeReferences();
            RefreshItemGrid();
        }

        private void Start()
        {
            WireActionButtons();
            CreateToggleHatButtonIfMissing();
            UpdateToggleHatButtonVisual();
        }

        private void CreateToggleHatButtonIfMissing()
        {
            if (toggleHatButton != null)
            {
                UpdateToggleHatButtonVisual();
                return;
            }
            var toggleHatBtnTransform = transform.Find("ToggleHatButton");
            if (toggleHatBtnTransform == null)
            {
                var cancelBtnTransform = transform.Find("CancelButton");
                if (cancelBtnTransform != null)
                {
                    var toggleHatBtnGO = Instantiate(cancelBtnTransform.gameObject, cancelBtnTransform.parent);
                    toggleHatBtnGO.name = "ToggleHatButton";
                    var cancelBtnRect = cancelBtnTransform.GetComponent<RectTransform>();
                    var toggleHatBtnRect = toggleHatBtnGO.GetComponent<RectTransform>();
                    if (cancelBtnRect != null && toggleHatBtnRect != null)
                    {
                        toggleHatBtnRect.anchorMin = cancelBtnRect.anchorMin;
                        toggleHatBtnRect.anchorMax = cancelBtnRect.anchorMax;
                        toggleHatBtnRect.pivot = cancelBtnRect.pivot;
                        toggleHatBtnRect.anchoredPosition = cancelBtnRect.anchoredPosition + new Vector2(0, -60);
                        toggleHatBtnRect.sizeDelta = cancelBtnRect.sizeDelta;
                    }
                    var tmp = toggleHatBtnGO.GetComponentInChildren<TMPro.TextMeshProUGUI>();
                    if (tmp != null) tmp.text = "Straw Hat: Equipped";
                    var txt = toggleHatBtnGO.GetComponentInChildren<Text>();
                    if (txt != null) txt.text = "Straw Hat: Equipped";
                    var btn = toggleHatBtnGO.GetComponent<Button>();
                    if (btn != null)
                    {
                        btn.onClick.RemoveAllListeners();
                        btn.onClick.AddListener(OnToggleHatClicked);
                        toggleHatButton = btn;
                    }
                }
            }
            UpdateToggleHatButtonVisual();
        }

        private void OnEnable()
        {
            CaptureInitialState();
            WireActionButtons();
            UpdateToggleHatButtonVisual();
            RefreshItemGrid();
        }

        private void OnDisable()
        {
            if (!isSaved)
            {
                RevertToInitialState();
            }
        }

        private PlayerOutfit ResolvePlayerOutfit()
        {
            if (WardrobeManager.Instance != null && WardrobeManager.Instance.PlayerOutfitProp != null)
                return WardrobeManager.Instance.PlayerOutfitProp;
            if (PlayerOutfit.Instance != null)
                return PlayerOutfit.Instance;
            return FindFirstObjectByType<PlayerOutfit>(FindObjectsInactive.Include);
        }

        private void CaptureInitialState()
        {
            isSaved = false;
            var po = ResolvePlayerOutfit();
            if (po != null)
            {
                initialOutfit = po.CurrentOutfit;
                initialHatEquipped = po.isHatEquipped;
                previewOutfit = initialOutfit;
                previewHatEquipped = initialHatEquipped;
            }
        }

        private void RevertToInitialState()
        {
            var po = ResolvePlayerOutfit();
            if (po != null)
            {
                po.currentOutfit = initialOutfit;
                if (initialOutfit != null)
                {
                    po.ApplyOutfit(initialOutfit);
                }
                po.SetHatEquipped(initialHatEquipped, save: false);
                previewHatEquipped = initialHatEquipped;
            }
            UpdateToggleHatButtonVisual();
        }

        private void InitializeReferences()
        {
            if (wardrobePanel == null)
            {
                Transform panelTransform = transform.Find("WardrobePanel");
                if (panelTransform != null)
                {
                    wardrobePanel = panelTransform.gameObject;
                }
            }
            if (itemGridContent == null)
                itemGridContent = transform.Find("ItemGrid/Content");
        }

        private void WireActionButtons()
        {
            var saveBtnTransform = transform.Find("SaveButton");
            if (saveButton == null && saveBtnTransform != null)
            {
                saveButton = saveBtnTransform.GetComponent<Button>();
            }
            if (saveButton != null)
            {
                saveButton.onClick.RemoveAllListeners();
                saveButton.onClick.AddListener(OnSaveClicked);
            }

            var cancelBtnTransform = transform.Find("CancelButton");
            if (cancelButton == null && cancelBtnTransform != null)
            {
                cancelButton = cancelBtnTransform.GetComponent<Button>();
            }
            if (cancelButton != null)
            {
                cancelButton.onClick.RemoveAllListeners();
                cancelButton.onClick.AddListener(OnCancelClicked);
            }

            var toggleHatBtnTransform = transform.Find("ToggleHatButton");
            if (toggleHatButton == null && toggleHatBtnTransform != null)
            {
                toggleHatButton = toggleHatBtnTransform.GetComponent<Button>();
            }
            if (toggleHatButton != null)
            {
                toggleHatButton.onClick.RemoveAllListeners();
                toggleHatButton.onClick.AddListener(OnToggleHatClicked);
            }
        }

        private void OnSaveClicked()
        {
            var po = ResolvePlayerOutfit();
            if (po != null)
            {
                po.currentOutfit = previewOutfit != null ? previewOutfit : initialOutfit;
                po.ApplyOutfit(po.currentOutfit);
                po.SetHatEquipped(previewHatEquipped, save: false);
                po.SaveWardrobe();
            }
            isSaved = true;
            if (WardrobeManager.Instance != null)
            {
                WardrobeManager.Instance.ExitWardrobeMode();
            }
        }

        private void OnCancelClicked()
        {
            RevertToInitialState();
            if (WardrobeManager.Instance != null)
            {
                WardrobeManager.Instance.ExitWardrobeMode();
            }
        }

        public void RefreshItemGrid()
        {
            PlayerOutfit playerOutfit = ResolvePlayerOutfit();

            if (itemGridContent == null)
            {
                InitializeReferences();
            }

            if (itemGridContent == null || itemSlotPrefab == null || playerOutfit == null) return;

            List<OutfitData> outfits = playerOutfit.unlockedOutfits;
            if (outfits == null || outfits.Count == 0)
            {
                playerOutfit.LoadWardrobe();
                outfits = playerOutfit.unlockedOutfits;
            }
            if (outfits == null || outfits.Count == 0) return;

            // Clear ALL existing children safely and immediately
            for (int i = itemGridContent.childCount - 1; i >= 0; i--)
            {
                var child = itemGridContent.GetChild(i);
                if (child != null)
                {
                    child.gameObject.SetActive(false);
                    if (Application.isPlaying)
                        Destroy(child.gameObject);
                    else
                        DestroyImmediate(child.gameObject);
                }
            }
            itemSlots.Clear();

            GridLayoutGroup gridLayout = itemGridContent.GetComponent<GridLayoutGroup>();
            if (gridLayout == null)
            {
                gridLayout = itemGridContent.gameObject.AddComponent<GridLayoutGroup>();
                gridLayout.cellSize = gridCellSize;
                gridLayout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                gridLayout.constraintCount = gridColumns;
                gridLayout.startAxis = GridLayoutGroup.Axis.Vertical;
                gridLayout.childAlignment = TextAnchor.UpperCenter;
            }

            for (int i = 0; i < outfits.Count; i++)
            {
                var outfit = outfits[i];
                if (outfit == null) continue;

                var slotGO = Instantiate(itemSlotPrefab, itemGridContent);
                slotGO.name = $"ItemSlot_{outfit.name}";
                slotGO.SetActive(true);

                // Set clean human readable title
                string displayName = !string.IsNullOrEmpty(outfit.outfitName)
                    ? outfit.outfitName
                    : outfit.name.Replace("Outfit_", "").Replace("Set_", "Set ");

                var tmp = slotGO.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
                var txt = slotGO.GetComponentInChildren<Text>(true);
                if (tmp != null) tmp.text = displayName;
                else if (txt != null) txt.text = displayName;

                // Configure Icon image
                Image iconImage = FindChildImage(slotGO.transform, "IconImage", "Icon", "ItemIcon");
                if (iconImage == null)
                {
                    var images = slotGO.GetComponentsInChildren<Image>(true);
                    foreach (var img in images)
                    {
                        if (img.gameObject != slotGO) { iconImage = img; break; }
                    }
                }
                if (iconImage != null)
                {
                    if (outfit.icon != null)
                    {
                        iconImage.sprite = outfit.icon;
                        iconImage.enabled = true;
                        iconImage.color = Color.white;
                    }
                    else
                    {
                        iconImage.sprite = null;
                        iconImage.color = new Color(1, 1, 1, 0.2f);
                    }
                }

                // Setup selection highlight
                var slotComp = slotGO.GetComponent<ItemSlot>();
                if (slotComp != null)
                {
                    slotComp.SetSelected(previewOutfit == outfit || (previewOutfit == null && initialOutfit == outfit));
                    itemSlots.Add(slotComp);
                }

                var btn = slotGO.GetComponent<Button>();
                if (btn != null)
                {
                    btn.interactable = true;
                    OutfitData capturedOutfit = outfit;
                    btn.onClick.RemoveAllListeners();
                    btn.onClick.AddListener(() =>
                    {
                        var po = ResolvePlayerOutfit();
                        if (po != null)
                        {
                            previewOutfit = capturedOutfit;
                            po.ApplyOutfit(previewOutfit);
                            po.SetHatActive(previewHatEquipped);
                        }

                        // Update selection visuals across all slots
                        foreach (var s in itemSlots)
                        {
                            if (s != null)
                            {
                                s.SetSelected(s.gameObject == slotGO);
                            }
                        }
                    });
                }
            }

            if (itemGridScrollRect != null)
            {
                var rectTransform = itemGridContent.GetComponent<RectTransform>();
                if (rectTransform != null)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(rectTransform);
                    itemGridScrollRect.content = rectTransform;
                }
            }
        }

        private WardrobeItemData CreateWardrobeItemDataFromOutfit(OutfitData outfit)
        {
            var itemData = ScriptableObject.CreateInstance<WardrobeItemData>();
            itemData.itemId = $"outfit_{outfit.name}";
            itemData.displayName = outfit.outfitName;
            itemData.icon = outfit.icon;
            itemData.previewPrefab = outfit.fullBodyPrefab;
            itemData.category = OutfitPartResolver.Category.Top;
            itemData.description = outfit.description;
            return itemData;
        }

        private static Image FindChildImage(Transform root, params string[] names)
        {
            if (root == null || names == null) return null;
            for (int i = 0; i < names.Length; i++)
            {
                Transform child = root.Find(names[i]);
                if (child != null && child.TryGetComponent<Image>(out Image img))
                {
                    return img;
                }
            }
            return null;
        }

        private void OnToggleHatClicked()
        {
            previewHatEquipped = !previewHatEquipped;
            var po = ResolvePlayerOutfit();
            if (po != null)
            {
                po.SetHatActive(previewHatEquipped);
            }
            UpdateToggleHatButtonVisual();
        }

        private void UpdateToggleHatButtonVisual()
        {
            if (toggleHatButton == null) return;

            string label = previewHatEquipped ? "Straw Hat: Equipped" : "Straw Hat: Unequipped";
            var tmp = toggleHatButton.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
            if (tmp != null)
            {
                tmp.text = label;
            }
            else
            {
                var txt = toggleHatButton.GetComponentInChildren<Text>(true);
                if (txt != null)
                {
                    txt.text = label;
                }
            }

            if (toggleHatButton.gameObject.TryGetComponent<Image>(out Image btnImg))
            {
                btnImg.color = previewHatEquipped ? hatEquippedColor : hatUnequippedColor;
            }
        }

        private void OnDestroy()
        {
            if (saveButton != null)
                saveButton.onClick.RemoveAllListeners();
            if (cancelButton != null)
                cancelButton.onClick.RemoveAllListeners();
            if (toggleHatButton != null)
                toggleHatButton.onClick.RemoveAllListeners();
        }
    }
}
