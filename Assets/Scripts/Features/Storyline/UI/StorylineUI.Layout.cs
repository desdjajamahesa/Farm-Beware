using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using FarmBeware.Core.Runtime;
using FeaturesCommon.UI;

namespace FeaturesStoryline.UI
{
    public partial class StorylineUI
    {
        public void EnsureUIHierarchy()
        {
            if (targetCanvas == null)
            {
                targetCanvas = GetComponentInParent<Canvas>(true);
                if (targetCanvas == null)
                {
                    var canvasObj = GameObject.Find("UI_Canvas");
                    if (canvasObj != null) targetCanvas = canvasObj.GetComponent<Canvas>();
                }
                if (targetCanvas == null) targetCanvas = FindFirstObjectByType<Canvas>();
            }

            if (targetCanvas == null)
            {
                var canvasGO = new GameObject("Storyline_Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                targetCanvas = canvasGO.GetComponent<Canvas>();
                targetCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                targetCanvas.sortingOrder = 80;
                var scaler = canvasGO.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
            }

            EnsureBannerPanel();
            EnsureDialoguePanel();
            EnsureOverlayPanel();
            EnsureDreamPanel();
            EnsureCombatBarkPanel();
            EnsureTypewriterAudio();
        }

        private void EnsureBannerPanel()
        {
            if (bannerPanel == null)
            {
                var existingBanner = targetCanvas.transform.Find("StoryBannerPanel");
                if (existingBanner != null)
                {
                    bannerPanel = existingBanner.gameObject;
                    bannerCanvasGroup = bannerPanel.GetComponent<CanvasGroup>();
                    bannerTitleText = FindChildComponent<TextMeshProUGUI>(bannerPanel.transform, "BannerTitle");
                    bannerBodyText = FindChildComponent<TextMeshProUGUI>(bannerPanel.transform, "BannerBody");
                }
                else
                {
                    bannerPanel = ProceduralUIFactory.CreatePanel("StoryBannerPanel", targetCanvas.transform,
                        Vector2.zero, Vector2.one, new Color(0.08f, 0.10f, 0.12f, 0.92f), true);
                    ProceduralUIFactory.SetAnchoredRect(bannerPanel.GetComponent<RectTransform>(),
                        new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -85f), new Vector2(700f, 100f));
                    bannerCanvasGroup = bannerPanel.AddComponent<CanvasGroup>();
                    bannerCanvasGroup.blocksRaycasts = false;

                    bannerTitleText = CreateOffsetLabel("BannerTitle", bannerPanel.transform,
                        new Vector2(0f, 0.6f), Vector2.one, new Vector2(16f, 0f), new Vector2(-16f, -6f),
                        22f, new Color(1f, 0.85f, 0.4f), TextAlignmentOptions.Center, FontStyles.Bold);
                    bannerBodyText = CreateOffsetLabel("BannerBody", bannerPanel.transform,
                        Vector2.zero, new Vector2(1f, 0.6f), new Vector2(16f, 6f), new Vector2(-16f, 0f),
                        18f, Color.white, TextAlignmentOptions.Center);
                }
            }

            if (bannerPanel == null) return;
            if (bannerTitleText == null) bannerTitleText = FindChildComponent<TextMeshProUGUI>(bannerPanel.transform, "BannerTitle");
            if (bannerBodyText == null) bannerBodyText = FindChildComponent<TextMeshProUGUI>(bannerPanel.transform, "BannerBody");
            if (bannerTitleText == null || bannerBodyText == null)
            {
                var tmps = bannerPanel.GetComponentsInChildren<TextMeshProUGUI>(true);
                for (int i = 0; i < tmps.Length; i++)
                {
                    var t = tmps[i];
                    if (bannerTitleText == null && t.name.IndexOf("Title", StringComparison.OrdinalIgnoreCase) >= 0) bannerTitleText = t;
                    else if (bannerBodyText == null && t.name.IndexOf("Body", StringComparison.OrdinalIgnoreCase) >= 0) bannerBodyText = t;
                }
                if (bannerTitleText == null && tmps.Length > 0) bannerTitleText = tmps[0];
                if (bannerBodyText == null && tmps.Length > 1) bannerBodyText = tmps[1];
            }
            if (bannerCanvasGroup == null) bannerCanvasGroup = EnsureCanvasGroup(bannerPanel);

            bannerPanel.SetActive(false);
            if (bannerCanvasGroup != null) bannerCanvasGroup.alpha = 0f;
            if (bannerTitleText != null) { bannerTitleText.fontSize = 22f; bannerTitleText.text = ""; }
            if (bannerBodyText != null) { bannerBodyText.fontSize = 18f; bannerBodyText.text = ""; }
        }

        private void EnsureDialoguePanel()
        {
            if (dialoguePanel == null)
            {
                var existingDlg = targetCanvas.transform.Find("StoryDialoguePanel");
                if (existingDlg != null)
                {
                    dialoguePanel = existingDlg.gameObject;
                }
                else
                {
                    dialoguePanel = ProceduralUIFactory.CreatePanel("StoryDialoguePanel", targetCanvas.transform,
                        Vector2.zero, Vector2.one, new Color(0.06f, 0.08f, 0.10f, 0.95f), true);
                    ProceduralUIFactory.SetAnchoredRect(dialoguePanel.GetComponent<RectTransform>(),
                        new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 115f), new Vector2(920f, 200f));

                    dialogueSpeakerText = CreateOffsetLabel("DialogueSpeaker", dialoguePanel.transform,
                        new Vector2(0f, 0.7f), Vector2.one, new Vector2(24f, 0f), new Vector2(-24f, -10f),
                        24f, new Color(0.95f, 0.75f, 0.35f), TextAlignmentOptions.TopLeft, FontStyles.Bold);
                    dialogueBodyText = CreateOffsetLabel("DialogueBody", dialoguePanel.transform,
                        Vector2.zero, new Vector2(1f, 0.7f), new Vector2(24f, 16f), new Vector2(-120f, 0f),
                        21f, Color.white, TextAlignmentOptions.TopLeft);

                    var btnGO = ProceduralUIFactory.CreateButton("DialogueButton", dialoguePanel.transform,
                        Vector2.zero, Vector2.one, "Continue [SPACE] >", new Color(0.2f, 0.45f, 0.3f), 12f,
                        Vector2.zero, Vector2.zero, out dialogueContinueButton, out _);
                    ProceduralUIFactory.SetAnchoredRect(btnGO.GetComponent<RectTransform>(),
                        new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-20f, 20f), new Vector2(140f, 36f));
                    dialogueContinueButton.onClick.AddListener(HandleContinueClicked);
                }
            }

            if (dialoguePanel == null) return;
            if (dialoguePanel.TryGetComponent<RectTransform>(out var rt))
            {
                rt.anchoredPosition = new Vector2(0f, 115f);
                rt.sizeDelta = new Vector2(920f, 200f);
            }

            if (dialogueSpeakerText == null) dialogueSpeakerText = FindChildComponent<TextMeshProUGUI>(dialoguePanel.transform, "DialogueSpeaker");
            if (dialogueBodyText == null) dialogueBodyText = FindChildComponent<TextMeshProUGUI>(dialoguePanel.transform, "DialogueBody");
            if (dialogueSpeakerText != null) dialogueSpeakerText.fontSize = 24f;
            if (dialogueBodyText != null) dialogueBodyText.fontSize = 21f;

            if (dialogueContinueButton == null) dialogueContinueButton = FindChildComponent<Button>(dialoguePanel.transform, "DialogueButton");
            if (dialogueContinueButton != null)
            {
                dialogueContinueButton.onClick.RemoveListener(DismissDialogue);
                dialogueContinueButton.onClick.RemoveListener(HandleContinueClicked);
                dialogueContinueButton.onClick.AddListener(HandleContinueClicked);
            }

            var btnTxt = FindChildComponent<TextMeshProUGUI>(dialoguePanel.transform, "DialogueButton/Text");
            if (btnTxt == null && dialogueContinueButton != null)
            {
                btnTxt = dialogueContinueButton.GetComponentInChildren<TextMeshProUGUI>();
            }
            if (btnTxt != null) btnTxt.text = "Continue [SPACE] >";

            EnsureCanvasOverlay(dialoguePanel, 500);

            if (dialoguePortraitContainer == null)
            {
                var existingPortrait = dialoguePanel.transform.Find("DialoguePortraitContainer");
                if (existingPortrait != null)
                {
                    dialoguePortraitContainer = existingPortrait.gameObject;
                    dialoguePortraitImage = FindChildComponent<Image>(existingPortrait, "DialoguePortrait");
                }
                else
                {
                    dialoguePortraitContainer = ProceduralUIFactory.CreatePanel("DialoguePortraitContainer", dialoguePanel.transform,
                        Vector2.zero, Vector2.one, new Color(0.14f, 0.18f, 0.22f, 0.92f), true);
                    ProceduralUIFactory.SetAnchoredRect(dialoguePortraitContainer.GetComponent<RectTransform>(),
                        new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(104f, 104f));

                    dialoguePortraitImage = ProceduralUIFactory.CreateImage("DialoguePortrait", dialoguePortraitContainer.transform,
                        Vector2.zero, Vector2.one, preserveAspect: true, raycastTarget: true);
                    ProceduralUIFactory.StretchFull(dialoguePortraitImage.rectTransform, new Vector2(6f, 6f), new Vector2(-6f, -6f));
                }
            }
            if (dialoguePortraitContainer != null) dialoguePortraitContainer.SetActive(false);
            dialoguePanel.SetActive(false);
        }

        private void EnsureOverlayPanel()
        {
            if (overlayPanel == null)
            {
                var existingOverlay = targetCanvas.transform.Find("StoryOverlayPanel");
                if (existingOverlay != null)
                {
                    overlayPanel = existingOverlay.gameObject;
                    overlayCanvasGroup = overlayPanel.GetComponent<CanvasGroup>();
                    overlayTitleText = FindChildComponent<TextMeshProUGUI>(overlayPanel.transform, "OverlayTitle");
                    overlayBodyText = FindChildComponent<TextMeshProUGUI>(overlayPanel.transform, "OverlayBody");
                    overlayPromptText = FindChildComponent<TextMeshProUGUI>(overlayPanel.transform, "OverlayPrompt");
                }
                else
                {
                    overlayPanel = ProceduralUIFactory.CreatePanel("StoryOverlayPanel", targetCanvas.transform,
                        Vector2.zero, Vector2.one, new Color(0.02f, 0.02f, 0.03f, 0.98f), true);
                    overlayCanvasGroup = overlayPanel.AddComponent<CanvasGroup>();

                    overlayTitleText = ProceduralUIFactory.CreateLabel("OverlayTitle", overlayPanel.transform,
                        new Vector2(0.1f, 0.65f), new Vector2(0.9f, 0.85f), null, 42f, new Color(1f, 0.88f, 0.5f),
                        TextAlignmentOptions.Center, FontStyles.Bold);
                    overlayBodyText = ProceduralUIFactory.CreateLabel("OverlayBody", overlayPanel.transform,
                        new Vector2(0.15f, 0.25f), new Vector2(0.85f, 0.65f), null, 24f, new Color(0.9f, 0.9f, 0.92f),
                        TextAlignmentOptions.Center);
                    overlayPromptText = ProceduralUIFactory.CreateLabel("OverlayPrompt", overlayPanel.transform,
                        new Vector2(0.1f, 0.1f), new Vector2(0.9f, 0.2f), null, 15f, new Color(0.6f, 0.6f, 0.6f),
                        TextAlignmentOptions.Center);
                }
            }

            if (overlayPanel == null) return;
            if (overlayTitleText == null) overlayTitleText = FindChildComponent<TextMeshProUGUI>(overlayPanel.transform, "OverlayTitle");
            if (overlayBodyText == null) overlayBodyText = FindChildComponent<TextMeshProUGUI>(overlayPanel.transform, "OverlayBody");
            if (overlayPromptText == null) overlayPromptText = FindChildComponent<TextMeshProUGUI>(overlayPanel.transform, "OverlayPrompt");
            if (overlayTitleText == null || overlayBodyText == null || overlayPromptText == null)
            {
                var tmps = overlayPanel.GetComponentsInChildren<TextMeshProUGUI>(true);
                for (int i = 0; i < tmps.Length; i++)
                {
                    var t = tmps[i];
                    if (overlayTitleText == null && t.name.IndexOf("Title", StringComparison.OrdinalIgnoreCase) >= 0) overlayTitleText = t;
                    else if (overlayBodyText == null && t.name.IndexOf("Body", StringComparison.OrdinalIgnoreCase) >= 0) overlayBodyText = t;
                    else if (overlayPromptText == null && t.name.IndexOf("Prompt", StringComparison.OrdinalIgnoreCase) >= 0) overlayPromptText = t;
                }
                if (overlayTitleText == null && tmps.Length > 0) overlayTitleText = tmps[0];
                if (overlayBodyText == null && tmps.Length > 1) overlayBodyText = tmps[1];
                if (overlayPromptText == null && tmps.Length > 2) overlayPromptText = tmps[2];
            }
            if (overlayCanvasGroup == null) overlayCanvasGroup = EnsureCanvasGroup(overlayPanel);

            if (overlayTitleText != null) overlayTitleText.fontSize = 42f;
            if (overlayBodyText != null) overlayBodyText.fontSize = 24f;
            EnsureCanvasOverlay(overlayPanel, 600);
            overlayPanel.SetActive(false);
        }

        private void EnsureDreamPanel()
        {
            if (dreamPanel == null)
            {
                var existingDream = targetCanvas.transform.Find("StoryDreamPanel");
                if (existingDream != null)
                {
                    dreamPanel = existingDream.gameObject;
                    dreamCanvasGroup = dreamPanel.GetComponent<CanvasGroup>();
                    dreamBodyText = FindChildComponent<TextMeshProUGUI>(dreamPanel.transform, "DreamBody");
                }
                else
                {
                    dreamPanel = ProceduralUIFactory.CreatePanel("StoryDreamPanel", targetCanvas.transform,
                        Vector2.zero, Vector2.one, new Color(0.04f, 0.02f, 0.08f, 0.95f), true);
                    dreamCanvasGroup = dreamPanel.AddComponent<CanvasGroup>();
                    dreamBodyText = ProceduralUIFactory.CreateLabel("DreamBody", dreamPanel.transform,
                        new Vector2(0.15f, 0.3f), new Vector2(0.85f, 0.7f), null, 22f, new Color(0.85f, 0.7f, 1f),
                        TextAlignmentOptions.Center, FontStyles.Italic);
                }
            }

            if (dreamPanel == null) return;
            if (dreamBodyText == null)
            {
                dreamBodyText = FindChildComponent<TextMeshProUGUI>(dreamPanel.transform, "DreamBody");
                if (dreamBodyText == null) dreamBodyText = dreamPanel.GetComponentInChildren<TextMeshProUGUI>(true);
            }
            if (dreamCanvasGroup == null) dreamCanvasGroup = EnsureCanvasGroup(dreamPanel);
            EnsureCanvasOverlay(dreamPanel, 800);
            dreamPanel.SetActive(false);
        }

        private void EnsureCombatBarkPanel()
        {
            if (combatBarkPanel == null)
            {
                var existingBark = targetCanvas.transform.Find("StoryCombatBarkPanel");
                if (existingBark != null)
                {
                    combatBarkPanel = existingBark.gameObject;
                    combatBarkCanvasGroup = EnsureCanvasGroup(combatBarkPanel);
                    combatBarkSpeakerText = FindChildComponent<TextMeshProUGUI>(combatBarkPanel.transform, "CombatBarkSpeaker");
                    combatBarkBodyText = FindChildComponent<TextMeshProUGUI>(combatBarkPanel.transform, "CombatBarkBody");
                }
                else
                {
                    combatBarkPanel = ProceduralUIFactory.CreatePanel("StoryCombatBarkPanel", targetCanvas.transform,
                        Vector2.zero, Vector2.one, new Color(0.14f, 0.05f, 0.05f, 0.90f), false);
                    ProceduralUIFactory.SetAnchoredRect(combatBarkPanel.GetComponent<RectTransform>(),
                        new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -92f), new Vector2(640f, 82f));

                    combatBarkCanvasGroup = combatBarkPanel.AddComponent<CanvasGroup>();
                    combatBarkCanvasGroup.alpha = 0f;
                    combatBarkCanvasGroup.blocksRaycasts = false;
                    combatBarkCanvasGroup.interactable = false;

                    combatBarkSpeakerText = CreateOffsetLabel("CombatBarkSpeaker", combatBarkPanel.transform,
                        new Vector2(0f, 0.58f), Vector2.one, new Vector2(16f, 0f), new Vector2(-16f, -6f),
                        15f, new Color(1f, 0.8f, 0.35f), TextAlignmentOptions.TopLeft, FontStyles.Bold);
                    combatBarkBodyText = CreateOffsetLabel("CombatBarkBody", combatBarkPanel.transform,
                        Vector2.zero, new Vector2(1f, 0.62f), new Vector2(16f, 8f), new Vector2(-16f, 0f),
                        16f, Color.white, TextAlignmentOptions.TopLeft);
                }
            }

            if (combatBarkPanel != null)
            {
                if (combatBarkCanvasGroup != null)
                {
                    combatBarkCanvasGroup.alpha = 0f;
                    combatBarkCanvasGroup.blocksRaycasts = false;
                    combatBarkCanvasGroup.interactable = false;
                }
                combatBarkPanel.SetActive(false);
            }
        }

        private static TextMeshProUGUI CreateOffsetLabel(
            string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax,
            float fontSize, Color color, TextAlignmentOptions alignment, FontStyles style = FontStyles.Normal)
        {
            var tmp = ProceduralUIFactory.CreateLabel(name, parent, anchorMin, anchorMax, null, fontSize, color, alignment, style);
            tmp.rectTransform.offsetMin = offsetMin;
            tmp.rectTransform.offsetMax = offsetMax;
            return tmp;
        }

        private static T FindChildComponent<T>(Transform root, string path) where T : Component
        {
            if (root == null) return null;
            Transform tr = root.Find(path);
            return tr != null && tr.TryGetComponent(out T comp) ? comp : null;
        }

        private static CanvasGroup EnsureCanvasGroup(GameObject panel)
        {
            if (panel == null) return null;
            return panel.TryGetComponent(out CanvasGroup cg) ? cg : panel.AddComponent<CanvasGroup>();
        }

        private static void EnsureCanvasOverlay(GameObject panel, int sortingOrder)
        {
            if (panel == null) return;
            if (!panel.TryGetComponent(out Canvas canvas)) canvas = panel.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = sortingOrder;
            if (!panel.TryGetComponent<GraphicRaycaster>(out _)) panel.AddComponent<GraphicRaycaster>();
        }

        private void EnsureTypewriterAudio()
        {
            if (typewriterAudioSource == null)
            {
                if (!TryGetComponent<AudioSource>(out typewriterAudioSource))
                {
                    typewriterAudioSource = gameObject.AddComponent<AudioSource>();
                }
                typewriterAudioSource.playOnAwake = false;
                typewriterAudioSource.spatialBlend = 0f;
            }

            if (typewriterAudioChit == null)
            {
                int sampleRate = 44100;
                int sampleCount = (int)(sampleRate * 0.015f);
                float[] samples = new float[sampleCount];
                float freq = 880f;
                for (int i = 0; i < sampleCount; i++)
                {
                    float t = (float)i / sampleRate;
                    float env = 1f - ((float)i / sampleCount);
                    samples[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.25f;
                }
                var clip = AudioClip.Create("TypewriterProceduralChit", sampleCount, 1, sampleRate, false);
                clip.SetData(samples, 0);
                typewriterAudioChit = clip;
            }
        }
    }
}
