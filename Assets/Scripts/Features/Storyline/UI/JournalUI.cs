using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using FeaturesStoryline.Data;
using FarmBeware.Core.Runtime;
using FeaturesCommon.UI;

namespace FeaturesStoryline.UI
{
    /// <summary>
    /// Collectible Lore Journal Browser UI.
    /// Allows the player to review unlocked lore entries, grandfather notes, and historical documents.
    /// Toggled via 'J' key or pause menu.
    /// </summary>
    [DisallowMultipleComponent]
    public class JournalUI : MonoBehaviour, IModalWindow
    {
        private static JournalUI _instance;
        public static bool HasInstance => _instance != null;
        private static bool _isQuitting = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
            _isQuitting = false;
        }

        public static JournalUI Instance
        {
            get
            {
                if (!Application.isPlaying) _isQuitting = false;
                else if (_isQuitting) return null;
                if (_instance == null)
                {
                    _instance = FindFirstObjectByType<JournalUI>(FindObjectsInactive.Include);
                }
                return _instance;
            }
            private set => _instance = value;
        }

        void IModalWindow.OpenModal() => OpenJournal();
        void IModalWindow.CloseModal() => CloseJournal();

        [Header("Root Panel")]
        [SerializeField] private GameObject journalRoot;
        [SerializeField] private Canvas targetCanvas;

        [Header("Entry List (Left Pane)")]
        [SerializeField] private Transform entryListContainer;
        [SerializeField] private GameObject entryListItemPrefab;

        [Header("Page View (Right Pane)")]
        [SerializeField] private TextMeshProUGUI pageTitleText;
        [SerializeField] private TextMeshProUGUI pageAuthorText;
        [SerializeField] private TextMeshProUGUI pageBodyText;
        [SerializeField] private TextMeshProUGUI pageNumberText;
        [SerializeField] private Image pageIllustrationImage;

        [Header("Navigation Buttons")]
        [SerializeField] private Button prevPageButton;
        [SerializeField] private Button nextPageButton;
        [SerializeField] private Button closeButton;

        private readonly List<JournalEntryData> _unlockedEntries = new List<JournalEntryData>();
        private readonly List<Image> _entryButtonBackgrounds = new List<Image>();
        private readonly List<TextMeshProUGUI> _entryLabelTexts = new List<TextMeshProUGUI>();
        private int _currentIndex = 0;

        public bool IsOpen => journalRoot != null && journalRoot.activeSelf;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            EnsureUIHierarchy();
        }

        private void OnApplicationQuit()
        {
            _isQuitting = true;
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void Update()
        {
            if (UnityEngine.InputSystem.Keyboard.current == null) return;

            if (UnityEngine.InputSystem.Keyboard.current.jKey.wasPressedThisFrame)
            {
                if (!IsOpen)
                {
                    var player = ServiceLocator.Resolve<IPlayerContext>();
                    if (player != null && player.IsInputLocked) return;

                    var modalStack = ServiceLocator.Resolve<IModalStackService>();
                    if (modalStack != null && modalStack.HasActiveModal) return;

                    OpenJournal();
                }
                else
                {
                    CloseJournal();
                }
            }
            else if (IsOpen && UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                CloseJournal();
            }
        }

        public void ToggleJournal()
        {
            if (IsOpen)
                CloseJournal();
            else
                OpenJournal();
        }

        public void OpenJournal()
        {
            EnsureUIHierarchy();
            RefreshUnlockedEntries();

            if (journalRoot != null)
            {
                journalRoot.SetActive(true);
                DisplayCurrentEntry();

                var modal = ServiceLocator.Resolve<IModalStackService>();
                modal?.Push(this);
            }
        }

        public void CloseJournal()
        {
            if (journalRoot == null || !journalRoot.activeSelf) return;

            journalRoot.SetActive(false);
            var modal = ServiceLocator.Resolve<IModalStackService>();
            modal?.PopSpecific(this);
        }

        public void SetEntries(IEnumerable<JournalEntryData> entries, IEnumerable<string> unlockedIds)
        {
            _unlockedEntries.Clear();
            var set = new HashSet<string>(unlockedIds ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);

            if (entries != null)
            {
                foreach (var e in entries)
                {
                    if (e != null && set.Contains(e.entryId))
                    {
                        _unlockedEntries.Add(e);
                    }
                }
            }

            _unlockedEntries.Sort((a, b) => a.sortOrder.CompareTo(b.sortOrder));
            if (_currentIndex >= _unlockedEntries.Count)
                _currentIndex = Math.Max(0, _unlockedEntries.Count - 1);

            if (IsOpen) DisplayCurrentEntry();
        }

        private void RefreshUnlockedEntries()
        {
            var service = ServiceLocator.Resolve<IStorylineService>();
            var manager = StorylineManager.Instance;

            if (manager != null)
            {
                SetEntries(manager.AllJournalEntries, manager.UnlockedJournalIds);
            }
            RebuildEntrySidebarList();
        }

        private void RebuildEntrySidebarList()
        {
            if (entryListContainer == null) return;
            RuntimeUnityHelpers.ClearChildren(entryListContainer);
            _entryButtonBackgrounds.Clear();
            _entryLabelTexts.Clear();

            if (_unlockedEntries.Count == 0)
            {
                var emptyTxt = ProceduralUIFactory.CreateLabel("EmptySidebarHint", entryListContainer, Vector2.zero, Vector2.one,
                    "<i>No entries unlocked yet.</i>", 13f, WoodenBoardStyle.TextMutedWarm, TextAlignmentOptions.Center, raycastTarget: false);
                emptyTxt.gameObject.AddComponent<LayoutElement>().preferredHeight = 60f;
                return;
            }

            for (int i = 0; i < _unlockedEntries.Count; i++)
            {
                int capturedIdx = i;
                var entry = _unlockedEntries[i];
                var btn = ProceduralUIFactory.CreateRoundedButton(
                    $"EntryBtn_{i}", entryListContainer, FormatEntrySidebarLabel(i, entry),
                    (i == _currentIndex) ? WoodenBoardStyle.TabActive : WoodenBoardStyle.TabInactive,
                    13f, out var tmp, WoodenBoardStyle.TextCream, onClick: () => SelectEntry(capturedIdx));
                ProceduralUIFactory.EnsureLayoutHeight(btn.transform, minHeight: 44f, preferredHeight: 44f);
                tmp.alignment = TextAlignmentOptions.MidlineLeft;
                tmp.overflowMode = TextOverflowModes.Ellipsis;
                tmp.rectTransform.offsetMin = new Vector2(10f, 4f);
                tmp.rectTransform.offsetMax = new Vector2(-10f, -4f);
                _entryButtonBackgrounds.Add(btn.GetComponent<Image>());
                _entryLabelTexts.Add(tmp);
            }
        }

        private static string FormatEntrySidebarLabel(int index, JournalEntryData entry)
        {
            if (entry == null) return string.Empty;
            bool isUnread = StorylineManager.Instance != null &&
                            StorylineManager.Instance.Engine != null &&
                            !StorylineManager.Instance.Engine.IsJournalRead(entry.entryId);
            string prefix = isUnread ? "<color=#F5D166>[NEW]</color> " : string.Empty;
            return $"{prefix}<b>{index + 1}.</b> {entry.title}";
        }

        private void SelectEntry(int index)
        {
            if (index < 0 || index >= _unlockedEntries.Count) return;
            _currentIndex = index;
            DisplayCurrentEntry();
        }

        private void DisplayCurrentEntry()
        {
            if (_unlockedEntries.Count == 0)
            {
                if (pageTitleText != null) pageTitleText.text = "No Story Documents Unlocked";
                if (pageAuthorText != null) pageAuthorText.text = string.Empty;
                if (pageBodyText != null) pageBodyText.text = "Explore Greenhollow, tend the terraces, and survive the night sieges to recover Grandfather's ledger notes and Heartroot records.";
                if (pageNumberText != null) pageNumberText.text = "0 / 0";
                if (prevPageButton != null) prevPageButton.interactable = false;
                if (nextPageButton != null) nextPageButton.interactable = false;
                return;
            }

            _currentIndex = Mathf.Clamp(_currentIndex, 0, _unlockedEntries.Count - 1);
            var entry = _unlockedEntries[_currentIndex];

            ServiceLocator.Resolve<IStorylineService>()?.MarkJournalRead(entry.entryId);
            if (_currentIndex < _entryLabelTexts.Count && _entryLabelTexts[_currentIndex] != null)
            {
                _entryLabelTexts[_currentIndex].text = FormatEntrySidebarLabel(_currentIndex, entry);
            }

            if (pageTitleText != null) pageTitleText.text = entry.title;
            if (pageAuthorText != null) pageAuthorText.text = $"Written by: {entry.author} (Chapter {entry.chapter})";
            if (pageBodyText != null) pageBodyText.text = entry.content;
            if (pageNumberText != null) pageNumberText.text = $"{_currentIndex + 1} / {_unlockedEntries.Count}";

            for (int i = 0; i < _entryButtonBackgrounds.Count; i++)
            {
                if (_entryButtonBackgrounds[i] != null)
                {
                    _entryButtonBackgrounds[i].color = (i == _currentIndex) ? WoodenBoardStyle.TabActive : WoodenBoardStyle.TabInactive;
                }
            }

            if (pageIllustrationImage != null)
            {
                if (entry.pageIllustration != null)
                {
                    pageIllustrationImage.gameObject.SetActive(true);
                    pageIllustrationImage.sprite = entry.pageIllustration;
                }
                else
                {
                    pageIllustrationImage.gameObject.SetActive(false);
                }
            }

            if (prevPageButton != null) prevPageButton.interactable = _currentIndex > 0;
            if (nextPageButton != null) nextPageButton.interactable = _currentIndex < _unlockedEntries.Count - 1;
        }

        public void NextPage()
        {
            if (_currentIndex < _unlockedEntries.Count - 1)
            {
                _currentIndex++;
                DisplayCurrentEntry();
            }
        }

        public void PrevPage()
        {
            if (_currentIndex > 0)
            {
                _currentIndex--;
                DisplayCurrentEntry();
            }
        }

        public void EnsureUIHierarchy()
        {
            if (targetCanvas == null) targetCanvas = CanvasHelper.ResolveMainUICanvas();

            if (journalRoot == null && targetCanvas != null)
            {
                var existing = targetCanvas.transform.Find("JournalPanel");
                if (existing != null)
                {
                    journalRoot = existing.gameObject;
                    var existingRt = journalRoot.GetComponent<RectTransform>();
                    if (existingRt != null && existingRt.sizeDelta.x < 1200f)
                        existingRt.sizeDelta = new Vector2(1280f, 715f);
                }
                else
                {
                    journalRoot = new GameObject("JournalPanel", typeof(RectTransform), typeof(Image));
                    journalRoot.transform.SetParent(targetCanvas.transform, false);
                    ProceduralUIFactory.SetAnchoredRect(journalRoot.GetComponent<RectTransform>(),
                        new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1280f, 715f));
                    var img = journalRoot.GetComponent<Image>();
                    WoodenBoardStyle.ApplyBoardBackground(img);
                    img.raycastTarget = true;
                    ProceduralUIFactory.EnsureWoodenPlaqueTitle(journalRoot.transform, "FARM JOURNAL [J]", 21f);

                    var leftPaneImg = ProceduralUIFactory.CreateRoundedPanel("EntryListPane", journalRoot.transform, WoodenBoardStyle.DarkOakOverlay);
                    WoodenBoardStyle.SetAnchorRegion(leftPaneImg.rectTransform, WoodenBoardStyle.LeftPaneMin, WoodenBoardStyle.LeftPaneMax, 8f, 8f, 8f, 8f);
                    ProceduralUIFactory.CreateLabelOffset("LeftHeader", leftPaneImg.transform,
                        new Vector2(0f, 0.90f), new Vector2(1f, 0.98f), 8f, 0f, 8f, 0f,
                        "RECOVERED DOSSIERS", 13f, WoodenBoardStyle.TextGoldAccent, TextAlignmentOptions.Center, FontStyles.Bold);

                    ProceduralUIFactory.CreateRectMaskScrollView("EntryScrollView", leftPaneImg.transform,
                        new Vector2(0f, 0f), new Vector2(1f, 0.89f), 6f, 6f, 6f, 4f,
                        Color.clear, out var contentRt, "EntryListContent", 4, 4, 6f, 25f);
                    entryListContainer = contentRt;

                    var rightPaneImg = ProceduralUIFactory.CreateRoundedPanel("PageViewPane", journalRoot.transform, WoodenBoardStyle.DarkOakOverlay);
                    WoodenBoardStyle.SetAnchorRegion(rightPaneImg.rectTransform, WoodenBoardStyle.RightPaneMin, WoodenBoardStyle.RightPaneMax, 10f, 8f, 10f, 8f);

                    pageTitleText = ProceduralUIFactory.CreateLabel("PageTitle", rightPaneImg.transform,
                        new Vector2(0.04f, 0.87f), new Vector2(0.96f, 0.96f), string.Empty, 21f, WoodenBoardStyle.TextGoldAccent, TextAlignmentOptions.Left, FontStyles.Bold);
                    pageAuthorText = ProceduralUIFactory.CreateLabel("PageAuthor", rightPaneImg.transform,
                        new Vector2(0.04f, 0.80f), new Vector2(0.96f, 0.87f), string.Empty, 14f, WoodenBoardStyle.TextMutedWarm, TextAlignmentOptions.Left, FontStyles.Italic);
                    pageBodyText = ProceduralUIFactory.CreateLabel("PageBody", rightPaneImg.transform,
                        new Vector2(0.04f, 0.14f), new Vector2(0.96f, 0.78f), string.Empty, 16f, WoodenBoardStyle.TextCream, TextAlignmentOptions.TopLeft);
                    pageNumberText = ProceduralUIFactory.CreateLabel("PageNumber", rightPaneImg.transform,
                        new Vector2(0.38f, 0.03f), new Vector2(0.62f, 0.11f), string.Empty, 15f, WoodenBoardStyle.TextMutedWarm, TextAlignmentOptions.Center);

                    prevPageButton = ProceduralUIFactory.CreateRoundedButton("PrevButton", rightPaneImg.transform,
                        "< Previous", WoodenBoardStyle.BtnSecondary, 14f, out _, WoodenBoardStyle.TextCream, new Vector2(115f, 36f), FontStyles.Bold, false, PrevPage);
                    ProceduralUIFactory.SetAnchoredRect(prevPageButton.GetComponent<RectTransform>(), new Vector2(0.04f, 0.03f), new Vector2(0.04f, 0.03f), Vector2.zero, Vector2.zero, new Vector2(115f, 36f));

                    nextPageButton = ProceduralUIFactory.CreateRoundedButton("NextButton", rightPaneImg.transform,
                        "Next >", WoodenBoardStyle.BtnSecondary, 14f, out _, WoodenBoardStyle.TextCream, new Vector2(115f, 36f), FontStyles.Bold, false, NextPage);
                    ProceduralUIFactory.SetAnchoredRect(nextPageButton.GetComponent<RectTransform>(), new Vector2(0.96f, 0.03f), new Vector2(0.96f, 0.03f), new Vector2(1f, 0f), Vector2.zero, new Vector2(115f, 36f));

                    closeButton = ProceduralUIFactory.CreateRoundedButton("CloseButton", journalRoot.transform,
                        "X", WoodenBoardStyle.BtnDanger, 18f, out _, WoodenBoardStyle.TextCream, new Vector2(36f, 36f), FontStyles.Bold, false, CloseJournal);
                    ProceduralUIFactory.SetAnchoredRect(closeButton.GetComponent<RectTransform>(),
                        WoodenBoardStyle.CloseButtonAnchor, WoodenBoardStyle.CloseButtonAnchor, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(36f, 36f));

                    journalRoot.SetActive(false);
                }
            }

            if (journalRoot != null)
            {
                Transform pagePane = journalRoot.transform.Find("PageViewPane") ?? journalRoot.transform;
                if (pageTitleText == null) pageTitleText = ProceduralUIFactory.FindChildComponent<TextMeshProUGUI>(pagePane, "PageTitle") ?? ProceduralUIFactory.FindChildComponent<TextMeshProUGUI>(journalRoot.transform, "PageTitle");
                if (pageAuthorText == null) pageAuthorText = ProceduralUIFactory.FindChildComponent<TextMeshProUGUI>(pagePane, "PageAuthor") ?? ProceduralUIFactory.FindChildComponent<TextMeshProUGUI>(journalRoot.transform, "PageAuthor");
                if (pageBodyText == null) pageBodyText = ProceduralUIFactory.FindChildComponent<TextMeshProUGUI>(pagePane, "PageBody") ?? ProceduralUIFactory.FindChildComponent<TextMeshProUGUI>(journalRoot.transform, "PageBody");
                if (pageNumberText == null) pageNumberText = ProceduralUIFactory.FindChildComponent<TextMeshProUGUI>(pagePane, "PageNumber") ?? ProceduralUIFactory.FindChildComponent<TextMeshProUGUI>(journalRoot.transform, "PageNumber");
                if (entryListContainer == null) entryListContainer = journalRoot.transform.Find("EntryListPane/EntryScrollView/Viewport/EntryListContent");
                BindNavButton(ref prevPageButton, pagePane, journalRoot.transform, "PrevButton", PrevPage);
                BindNavButton(ref nextPageButton, pagePane, journalRoot.transform, "NextButton", NextPage);
                BindNavButton(ref closeButton, journalRoot.transform, journalRoot.transform, "CloseButton", CloseJournal);

                ProceduralUIFactory.EnsureCanvasOverlay(journalRoot, 700);
            }

            if (targetCanvas != null)
            {
                var existingBtn = targetCanvas.transform.Find("HUD_DocsButton");
                if (existingBtn != null) RuntimeUnityHelpers.SafeDestroy(existingBtn.gameObject);
            }
        }

        private static void BindNavButton(ref Button btn, Transform primary, Transform fallback, string name, UnityEngine.Events.UnityAction handler)
        {
            if (btn != null) return;
            btn = ProceduralUIFactory.FindChildComponent<Button>(primary, name) ?? ProceduralUIFactory.FindChildComponent<Button>(fallback, name);
            if (btn == null) return;
            btn.onClick.RemoveListener(handler);
            btn.onClick.AddListener(handler);
        }
    }
}
