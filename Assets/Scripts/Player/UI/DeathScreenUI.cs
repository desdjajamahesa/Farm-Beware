using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using TMPro;
using FarmBeware.Core.Runtime;
using FeaturesCommon.UI;
using FeaturesSaveSystem;

/// <summary>
/// Death Screen Menu UI (YOU DIED).
/// Shown when the player dies / collapses:
/// 1. Screen dims with a dark vignette and "YOU DIED" animates in via scale and fade.
/// 2. After the text animation finishes (or is skipped), the banner shifts upward and the action menu appears:
///    - Checkpoint: Awaken in the bedroom bed on the morning before nightfall with restored vitals.
///    - Load Game: Opens the multi-slot Save & Load modal to load a saved file.
///    - Main Menu: Smoothly exits to the main menu scene.
/// </summary>
public class DeathScreenUI : MonoBehaviour, IModalWindow
{
    public static bool HasInstance => instance != null;
    private static bool isApplicationQuitting = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        isApplicationQuitting = false;
        instance = null;
    }

    public static DeathScreenUI Instance
    {
        get
        {
            if (isApplicationQuitting && !Application.isPlaying) return null;

            if (instance == null)
            {
                instance = FindFirstObjectByType<DeathScreenUI>(FindObjectsInactive.Include);
                if (instance == null)
                {
                    var canvas = GameObject.Find("UI_Canvas");
                    if (canvas == null)
                    {
                        var c = FindFirstObjectByType<Canvas>();
                        if (c != null) canvas = c.gameObject;
                    }

                    if (canvas != null)
                    {
                        var panelTr = canvas.transform.Find("Panel_DeathScreen");
                        if (panelTr != null)
                        {
                            instance = panelTr.GetComponent<DeathScreenUI>() ?? panelTr.gameObject.AddComponent<DeathScreenUI>();
                        }
                    }

                    if (instance == null)
                    {
                        var go = new GameObject("DeathScreenUI");
                        instance = go.AddComponent<DeathScreenUI>();
                    }
                }
            }
            return instance;
        }
        private set => instance = value;
    }
    private static DeathScreenUI instance;

    [Header("UI Root")]
    [SerializeField] private GameObject modalPanel;
    [SerializeField] private CanvasGroup modalCanvasGroup;
    [SerializeField] private Image backdropImage;
    [Tooltip("Tingkat kegelapan latar belakang layar. 0f = sepenuhnya transparan.")]
    [SerializeField] private float backdropMaxAlpha = 0f;

    [Header("Banner 'YOU DIED'")]
    [SerializeField] private RectTransform bannerContainer;
    [SerializeField] private CanvasGroup bannerCanvasGroup;
    [SerializeField] private Image youDiedImage;
    [SerializeField] private TextMeshProUGUI youDiedFallbackText;
    [SerializeField] private CanvasGroup subtitleCanvasGroup;
    [SerializeField] private TextMeshProUGUI subtitleText;

    [Header("Menu Card & Buttons")]
    [SerializeField] private RectTransform menuCard;
    [SerializeField] private CanvasGroup menuCanvasGroup;
    [SerializeField] private Button checkpointButton;
    [SerializeField] private Button loadGameButton;
    [SerializeField] private Button mainMenuButton;
    [SerializeField] private TextMeshProUGUI feedbackText;

    [Header("Audio Feedback")]
    [SerializeField] private AudioSource audioSource;

    public enum DeathScreenState
    {
        Hidden,
        IntroAnimating,
        MenuActive,
        BrowsingSaveUI,
        ExecutingAction
    }

    public bool IsOpen => isOpen;
    public bool CanDismissWithEscape => false;

    public DeathScreenState CurrentState
    {
        get
        {
            if (!isOpen) return DeathScreenState.Hidden;
            if (isHandlingAction) return DeathScreenState.ExecutingAction;
            if (isBrowsingSaveUI) return DeathScreenState.BrowsingSaveUI;
            if (isIntroAnimating) return DeathScreenState.IntroAnimating;
            return DeathScreenState.MenuActive;
        }
    }

    private bool isOpen = false;
    private bool isIntroAnimating = false;
    private bool isHandlingAction = false;
    private bool isBrowsingSaveUI = false;
    private Coroutine activeSequenceCoroutine;

    private readonly Vector2 bannerCenterPos = Vector2.zero;
    private readonly Vector2 bannerHeaderPos = new Vector2(0f, 168f);
    private readonly Vector3 bannerCenterScale = Vector3.one;
    private readonly Vector3 bannerHeaderScale = new Vector3(0.88f, 0.88f, 1f);

    private readonly Vector2 menuStartPos = new Vector2(0f, -80f);
    private readonly Vector2 menuFinalPos = new Vector2(0f, -44f);

    public void OpenModal() => Open();
    public void CloseModal() => Close();

    private void Awake()
    {
        isApplicationQuitting = false;

        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;

        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
            }
            audioSource.playOnAwake = false;
            audioSource.ignoreListenerPause = true;
        }

        EnsureUIHierarchy();
        WireButtons();
    }

    private void WireButtons()
    {
        if (checkpointButton != null)
        {
            checkpointButton.onClick.RemoveListener(OnCheckpointClicked);
            checkpointButton.onClick.AddListener(OnCheckpointClicked);
        }
        if (loadGameButton != null)
        {
            loadGameButton.onClick.RemoveListener(OnLoadGameClicked);
            loadGameButton.onClick.AddListener(OnLoadGameClicked);
        }
        if (mainMenuButton != null)
        {
            mainMenuButton.onClick.RemoveListener(OnMainMenuClicked);
            mainMenuButton.onClick.AddListener(OnMainMenuClicked);
        }
    }

    private void OnEnable()
    {
        if (SaveSystemManager.Instance != null)
        {
            SaveSystemManager.Instance.OnLoadCompleted += HandleLoadCompleted;
        }

        if (SaveSystemUI.Instance != null)
        {
            SaveSystemUI.Instance.OnSaveUIClosed += HandleSaveUIClosed;
        }
    }

    private void OnDisable()
    {
        if (SaveSystemManager.HasInstance && SaveSystemManager.Instance != null)
        {
            SaveSystemManager.Instance.OnLoadCompleted -= HandleLoadCompleted;
        }

        if (SaveSystemUI.HasInstance && SaveSystemUI.Instance != null)
        {
            SaveSystemUI.Instance.OnSaveUIClosed -= HandleSaveUIClosed;
        }
    }

    private void OnApplicationQuit()
    {
        isApplicationQuitting = true;
    }

    private void OnDestroy()
    {
        UIModalHelper.RemovePauseLock("DeathScreenUI");
        if (ModalStackManager.HasInstance && ModalStackManager.Instance != null)
        {
            ModalStackManager.Instance.PopSpecific(this);
        }
        if (instance == this)
        {
            instance = null;
        }
    }

    private void HandleLoadCompleted(GameSaveData saveData)
    {
        isHandlingAction = false;
        isBrowsingSaveUI = false;
        SetButtonsInteractable(true);
        CloseInstant();
    }

    private void HandleSaveUIClosed()
    {
        if (SaveSystemUI.Instance != null)
        {
            SaveSystemUI.Instance.OnSaveUIClosed -= HandleSaveUIClosed;
        }

        if (isBrowsingSaveUI && !isHandlingAction)
        {
            isBrowsingSaveUI = false;
            var playerStats = FindFirstObjectByType<PlayerStats>();
            if (playerStats == null || playerStats.currentHealth <= 0)
            {
                if (modalPanel != null)
                {
                    modalPanel.SetActive(true);
                }
                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;
            }
        }
    }

    private void Update()
    {
        if (!isOpen) return;

        // Keep world simulation paused via central pause lock stack unless executing a respawn
        bool isRespawning = PlayerRespawnController.Instance != null && PlayerRespawnController.Instance.IsRespawning;
        if (!isRespawning && !isBrowsingSaveUI && (!UIModalHelper.HasPauseLock("DeathScreenUI") || Time.timeScale != 0f))
        {
            UIModalHelper.AddPauseLock("DeathScreenUI");
        }

        // Skip intro if player presses any key or clicks mouse during intro animation
        if (isIntroAnimating && CheckAnyInputPressed())
        {
            SkipIntroToMenu();
            return;
        }

        // Keep cursor visible and unlocked while on the Death Screen Menu
        if (!Cursor.visible || Cursor.lockState != CursorLockMode.None)
        {
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
        }

        // Subtle breathing pulse on 'YOU DIED' banner once menu is open
        if (!isIntroAnimating && bannerContainer != null)
        {
            float breath = 1f + Mathf.Sin(Time.unscaledTime * 2.0f) * 0.012f;
            bannerContainer.localScale = bannerHeaderScale * breath;
        }
    }

    private bool CheckAnyInputPressed()
    {
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && (kb.anyKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame))
        {
            return true;
        }

        var ms = UnityEngine.InputSystem.Mouse.current;
        if (ms != null && (ms.leftButton.wasPressedThisFrame || ms.rightButton.wasPressedThisFrame))
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// Ensures the UI hierarchy exists on the canvas, building it dynamically if missing from the scene.
    /// </summary>
    public void EnsureUIHierarchy()
    {
        if (modalPanel != null && bannerContainer != null && menuCard != null) return;

        var canvas = GameObject.Find("UI_Canvas");
        if (canvas == null)
        {
            var c = FindFirstObjectByType<Canvas>();
            if (c != null) canvas = c.gameObject;
        }
        if (canvas == null) return;

        var existing = canvas.transform.Find("Panel_DeathScreen");
        if (existing != null)
        {
            var oldGlow = existing.Find("Banner_YouDied/BackglowHalo");
            if (oldGlow != null) DestroyImmediate(oldGlow.gameObject);

            var bd = existing.Find("Backdrop")?.GetComponent<Image>();
            if (bd != null) bd.color = new Color(0f, 0f, 0f, backdropMaxAlpha);

            modalPanel = existing.gameObject;
            ResolveComponentReferences();
            if (bannerContainer != null && menuCard != null) return;

            // Rebuild cleanly if an incomplete legacy hierarchy exists
            DestroyImmediate(existing.gameObject);
            modalPanel = null;
        }

        BuildUI(canvas.transform);
    }

    private void ResolveComponentReferences()
    {
        if (modalPanel == null) return;

        modalCanvasGroup = modalPanel.GetComponent<CanvasGroup>();
        if (backdropImage == null)
            backdropImage = ProceduralUIFactory.FindChildComponent<Image>(modalPanel.transform, "Backdrop");

        if (bannerContainer == null)
        {
            var b = modalPanel.transform.Find("Banner_YouDied");
            if (b != null)
            {
                bannerContainer = b.GetComponent<RectTransform>();
                bannerCanvasGroup = b.GetComponent<CanvasGroup>();
                var oldGlow = b.Find("BackglowHalo");
                if (oldGlow != null) RuntimeUnityHelpers.SafeDestroy(oldGlow.gameObject);
                youDiedImage = ProceduralUIFactory.FindChildComponent<Image>(b, "Image_YouDied");
                youDiedFallbackText = ProceduralUIFactory.FindChildComponent<TextMeshProUGUI>(b, "Text_YouDiedFallback");
                subtitleCanvasGroup = ProceduralUIFactory.FindChildComponent<CanvasGroup>(b, "SubtitleText");
                subtitleText = ProceduralUIFactory.FindChildComponent<TextMeshProUGUI>(b, "SubtitleText");
            }
        }

        if (menuCard == null)
        {
            var mc = modalPanel.transform.Find("DeathMenuCard");
            if (mc != null)
            {
                menuCard = mc.GetComponent<RectTransform>();
                menuCanvasGroup = mc.GetComponent<CanvasGroup>();
                checkpointButton = ProceduralUIFactory.FindChildComponent<Button>(mc, "Btn_Checkpoint");
                loadGameButton = ProceduralUIFactory.FindChildComponent<Button>(mc, "Btn_LoadGame");
                mainMenuButton = ProceduralUIFactory.FindChildComponent<Button>(mc, "Btn_MainMenu");
                feedbackText = ProceduralUIFactory.FindChildComponent<TextMeshProUGUI>(mc, "FeedbackText");
            }
        }
    }

    private void BuildUI(Transform canvasTr)
    {
        Vector2 center = new Vector2(0.5f, 0.5f);
        modalPanel = ProceduralUIFactory.CreateContainer("Panel_DeathScreen", canvasTr, Vector2.zero, Vector2.one);
        modalCanvasGroup = ProceduralUIFactory.EnsureCanvasGroup(modalPanel);
        modalCanvasGroup.alpha = 0f;

        backdropImage = ProceduralUIFactory.CreatePanel("Backdrop", modalPanel.transform, Vector2.zero, Vector2.one, new Color(0f, 0f, 0f, backdropMaxAlpha), true).GetComponent<Image>();

        GameObject bannerGO = ProceduralUIFactory.CreateContainer("Banner_YouDied", modalPanel.transform, center, center);
        bannerContainer = bannerGO.GetComponent<RectTransform>();
        ProceduralUIFactory.SetAnchoredRect(bannerContainer, center, center, center, bannerCenterPos, new Vector2(580f, 210f));
        bannerCanvasGroup = ProceduralUIFactory.EnsureCanvasGroup(bannerGO);
        bannerCanvasGroup.alpha = 0f;

        youDiedImage = ProceduralUIFactory.CreateImage("Image_YouDied", bannerContainer, center, center);
        ProceduralUIFactory.SetAnchoredRect(youDiedImage.rectTransform, center, center, center, new Vector2(0f, 15f), new Vector2(560f, 186f));
        Sprite loadedSprite = LoadYouDiedSprite();
        if (loadedSprite != null)
        {
            youDiedImage.sprite = loadedSprite;
            youDiedImage.color = Color.white;
        }

        youDiedFallbackText = ProceduralUIFactory.CreateLabel("Text_YouDiedFallback", bannerContainer, center, center,
            "<b>YOU DIED</b>", 58, new Color(0.98f, 0.78f, 0.25f, 1f), TextAlignmentOptions.Center, wordWrap: false);
        ProceduralUIFactory.SetAnchoredRect(youDiedFallbackText.rectTransform, center, center, center, new Vector2(0f, 15f), new Vector2(560f, 100f));
        youDiedFallbackText.characterSpacing = 12f;
        if (loadedSprite != null) youDiedFallbackText.gameObject.SetActive(false);

        subtitleText = ProceduralUIFactory.CreateLabel("SubtitleText", bannerContainer, center, center,
            "Exhaustion overtook you in the fields of darkness...", 14, new Color(0.90f, 0.75f, 0.80f, 0.95f),
            TextAlignmentOptions.Center, FontStyles.Italic, wordWrap: false);
        ProceduralUIFactory.SetAnchoredRect(subtitleText.rectTransform, center, center, center, new Vector2(0f, -76f), new Vector2(520f, 28f));
        subtitleCanvasGroup = ProceduralUIFactory.EnsureCanvasGroup(subtitleText.gameObject);
        subtitleCanvasGroup.alpha = 0f;

        GameObject cardGO = ProceduralUIFactory.CreatePanel("DeathMenuCard", modalPanel.transform, center, center, new Color(0.08f, 0.05f, 0.07f, 0.95f), true);
        menuCard = cardGO.GetComponent<RectTransform>();
        ProceduralUIFactory.SetAnchoredRect(menuCard, center, center, center, menuFinalPos, new Vector2(520f, 275f));
        menuCanvasGroup = ProceduralUIFactory.EnsureCanvasGroup(cardGO);
        menuCanvasGroup.alpha = 0f;
        menuCanvasGroup.interactable = false;
        menuCanvasGroup.blocksRaycasts = false;
        var outline = cardGO.AddComponent<Outline>();
        outline.effectColor = new Color(0.68f, 0.18f, 0.22f, 0.85f);
        outline.effectDistance = new Vector2(2f, -2f);

        GameObject divGO = ProceduralUIFactory.CreatePanel("DividerLine", menuCard, center, center, new Color(0.60f, 0.16f, 0.20f, 0.75f));
        ProceduralUIFactory.SetAnchoredRect(divGO.GetComponent<RectTransform>(), center, center, center, new Vector2(0f, 108f), new Vector2(440f, 2f));

        Vector2 btnSize = new Vector2(450f, 52f);
        checkpointButton = CreateMenuButton(menuCard, "Btn_Checkpoint", "<b>CHECKPOINT (BED RECOVERY)</b>",
            "Awaken in bedroom at morning with restored vitals",
            new Color(0.72f, 0.38f, 0.06f, 1f), new Color(0.88f, 0.50f, 0.12f, 1f), new Color(0.50f, 0.24f, 0.03f, 1f),
            btnSize, new Vector2(0f, 64f), OnCheckpointClicked);
        loadGameButton = CreateMenuButton(menuCard, "Btn_LoadGame", "<b>LOAD SAVED GAME</b>",
            "Select and resume from a saved file slot",
            new Color(0.12f, 0.35f, 0.78f, 1f), new Color(0.20f, 0.48f, 0.94f, 1f), new Color(0.08f, 0.22f, 0.55f, 1f),
            btnSize, new Vector2(0f, 2f), OnLoadGameClicked);
        mainMenuButton = CreateMenuButton(menuCard, "Btn_MainMenu", "<b>RETURN TO MAIN MENU</b>",
            "Exit current session and return to title screen",
            new Color(0.22f, 0.26f, 0.34f, 1f), new Color(0.32f, 0.38f, 0.48f, 1f), new Color(0.15f, 0.18f, 0.24f, 1f),
            btnSize, new Vector2(0f, -60f), OnMainMenuClicked);

        feedbackText = ProceduralUIFactory.CreateLabel("FeedbackText", menuCard, center, center,
            "Select an option above to continue.", 12, new Color(0.72f, 0.72f, 0.78f, 0.85f), TextAlignmentOptions.Center, wordWrap: false);
        ProceduralUIFactory.SetAnchoredRect(feedbackText.rectTransform, center, center, center, new Vector2(0f, -108f), new Vector2(460f, 24f));

        modalPanel.SetActive(false);
    }

    private Sprite LoadYouDiedSprite()
    {
        var sprite = Resources.Load<Sprite>("UI/YouDied");
        if (sprite != null) return sprite;

#if UNITY_EDITOR
        string[] paths = new string[]
        {
            System.IO.Path.Combine(Application.dataPath, "Resources", "UI", "YouDied.png"),
            System.IO.Path.Combine(Application.dataPath, "Art", "Textures", "YouDied.png")
        };

        foreach (var p in paths)
        {
            if (System.IO.File.Exists(p))
            {
                try
                {
                    byte[] bytes = System.IO.File.ReadAllBytes(p);
                    Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (tex.LoadImage(bytes))
                    {
                        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[DeathScreenUI] Failed to load sprite fallback: {ex.Message}");
                }
            }
        }
#endif
        return null;
    }

    private Button CreateMenuButton(
        Transform parent, string name, string title, string subtitle,
        Color normalColor, Color hoverColor, Color pressedColor,
        Vector2 size, Vector2 pos, UnityEngine.Events.UnityAction onClick)
    {
        Vector2 center = new Vector2(0.5f, 0.5f);
        GameObject btnGO = ProceduralUIFactory.CreateButton(name, parent, center, center, title, normalColor, 14, Vector2.zero, Vector2.zero, out Button btn, out TextMeshProUGUI titleTmp);
        ProceduralUIFactory.SetAnchoredRect(btnGO.GetComponent<RectTransform>(), center, center, center, pos, size);

        var outline = btnGO.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.50f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);

        ProceduralUIFactory.ApplyButtonColors(btn, normalColor, hoverColor, pressedColor, WoodenBoardStyle.BtnDisabled);
        var colors = btn.colors;
        colors.selectedColor = normalColor;
        colors.fadeDuration = 0.1f;
        btn.colors = colors;
        if (onClick != null) btn.onClick.AddListener(onClick);

        titleTmp.gameObject.name = "Text_Title";
        titleTmp.rectTransform.anchoredPosition = new Vector2(0, 8);
        TextMeshProUGUI subTmp = ProceduralUIFactory.CreateLabel("Text_Subtitle", btnGO.transform, Vector2.zero, Vector2.one,
            subtitle, 11, new Color(0.92f, 0.92f, 0.96f, 0.78f), TextAlignmentOptions.Center, wordWrap: false);
        subTmp.rectTransform.anchoredPosition = new Vector2(0, -10);

        btnGO.AddComponent<DeathMenuButtonAnimator>();
        return btn;
    }

    /// <summary>
    /// Opens the Death Screen UI:
    /// Plays the 'YOU DIED' intro animation, then reveals the Checkpoint, Load Game, and Main Menu options.
    /// </summary>
    public void Open()
    {
        if (isOpen) return;
        EnsureUIHierarchy();
        WireButtons();
        if (modalPanel == null) return;

        isOpen = true;
        isIntroAnimating = true;
        isHandlingAction = false;
        isBrowsingSaveUI = false;

        SetButtonsInteractable(false);

        if (feedbackText != null)
        {
            feedbackText.text = "Select an option above to continue.";
        }

        // Activate panel and GameObject so coroutines can run
        modalPanel.SetActive(true);
        if (!gameObject.activeInHierarchy)
        {
            gameObject.SetActive(true);
        }

        if (ModalStackManager.Instance != null)
        {
            ModalStackManager.Instance.Push(this);
        }

        // Stop combat camera shake
        if (FeaturesCamera.IsometricCameraController.Instance != null)
        {
            FeaturesCamera.IsometricCameraController.Instance.StopShake();
        }
        if (FeaturesCombat.Adapters.TraumaCameraShake.Instance != null)
        {
            FeaturesCombat.Adapters.TraumaCameraShake.Instance.ResetTrauma();
        }

        // Ensure cursor is visible and unlocked
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        // Pause game time immediately
        UIModalHelper.AddPauseLock("DeathScreenUI");

        if (activeSequenceCoroutine != null) StopCoroutine(activeSequenceCoroutine);
        activeSequenceCoroutine = StartCoroutine(RoutineDeathIntroSequence());
    }

    /// <summary>
    /// Death animation sequence coroutine:
    /// 1. Dark vignette fades in; 'YOU DIED' appears centered with gentle scale & fade.
    /// 2. Death gong chime resonates.
    /// 3. Dramatic hold while text scales smoothly & subtitle fades in.
    /// 4. 'YOU DIED' banner slides smoothly up into header position.
    /// 5. Menu card (Checkpoint, Load, Main Menu) slides up from below.
    /// </summary>
    private IEnumerator RoutineDeathIntroSequence()
    {
        if (modalCanvasGroup != null) modalCanvasGroup.alpha = 1f;

        if (backdropImage != null)
        {
            backdropImage.color = new Color(0f, 0f, 0f, backdropMaxAlpha);
        }

        if (bannerContainer != null)
        {
            bannerContainer.anchoredPosition = bannerCenterPos;
            bannerContainer.localScale = bannerCenterScale * 0.75f;
        }

        if (bannerCanvasGroup != null)
        {
            bannerCanvasGroup.alpha = 0f;
        }

        if (subtitleCanvasGroup != null)
        {
            subtitleCanvasGroup.alpha = 0f;
        }

        if (menuCard != null)
        {
            menuCard.anchoredPosition = menuStartPos;
        }

        if (menuCanvasGroup != null)
        {
            menuCanvasGroup.alpha = 0f;
            menuCanvasGroup.interactable = false;
            menuCanvasGroup.blocksRaycasts = false;
        }

        PlayDeathGongSound();

        // 1. Appear Phase (0.75s) - Fade & Scale
        float elapsed = 0f;
        float appearDuration = 0.75f;

        while (elapsed < appearDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / appearDuration);
            float easeOut = 1f - Mathf.Pow(1f - t, 3f);

            if (bannerCanvasGroup != null)
            {
                bannerCanvasGroup.alpha = Mathf.Lerp(0f, 1f, easeOut);
            }

            if (bannerContainer != null)
            {
                bannerContainer.localScale = bannerCenterScale * Mathf.Lerp(0.75f, 1.04f, easeOut);
            }

            yield return null;
        }

        // 2. Hold & Subtitle Phase (0.95s)
        elapsed = 0f;
        float holdDuration = 0.95f;

        while (elapsed < holdDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / holdDuration);

            if (bannerContainer != null)
            {
                bannerContainer.localScale = bannerCenterScale * Mathf.Lerp(1.04f, 1.08f, t);
            }

            if (subtitleCanvasGroup != null)
            {
                subtitleCanvasGroup.alpha = Mathf.Clamp01(t * 1.5f);
            }

            yield return null;
        }

        // 3. Transition Phase: Banner shifts up & Menu Card slides in (0.4s)
        elapsed = 0f;
        float transitionDuration = 0.40f;
        Vector2 bStartPos = bannerContainer != null ? bannerContainer.anchoredPosition : bannerCenterPos;
        Vector3 bStartScale = bannerContainer != null ? bannerContainer.localScale : bannerCenterScale;

        while (elapsed < transitionDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / transitionDuration);
            float easeOut = 1f - Mathf.Pow(1f - t, 2.5f);

            if (bannerContainer != null)
            {
                bannerContainer.anchoredPosition = Vector2.Lerp(bStartPos, bannerHeaderPos, easeOut);
                bannerContainer.localScale = Vector3.Lerp(bStartScale, bannerHeaderScale, easeOut);
            }

            if (menuCard != null)
            {
                menuCard.anchoredPosition = Vector2.Lerp(menuStartPos, menuFinalPos, easeOut);
            }

            if (menuCanvasGroup != null)
            {
                menuCanvasGroup.alpha = Mathf.Lerp(0f, 1f, easeOut);
            }

            yield return null;
        }

        FinalizeMenuReveal();
    }

    /// <summary>
    /// Immediately skips the intro animation when the player presses any input for quick response.
    /// </summary>
    private void SkipIntroToMenu()
    {
        if (activeSequenceCoroutine != null)
        {
            StopCoroutine(activeSequenceCoroutine);
            activeSequenceCoroutine = null;
        }

        if (backdropImage != null)
        {
            backdropImage.color = new Color(0f, 0f, 0f, backdropMaxAlpha);
        }

        if (bannerContainer != null)
        {
            bannerContainer.anchoredPosition = bannerHeaderPos;
            bannerContainer.localScale = bannerHeaderScale;
        }

        if (bannerCanvasGroup != null)
        {
            bannerCanvasGroup.alpha = 1f;
        }

        if (subtitleCanvasGroup != null)
        {
            subtitleCanvasGroup.alpha = 1f;
        }

        if (menuCard != null)
        {
            menuCard.anchoredPosition = menuFinalPos;
        }

        if (menuCanvasGroup != null)
        {
            menuCanvasGroup.alpha = 1f;
        }

        FinalizeMenuReveal();
    }

    private void FinalizeMenuReveal()
    {
        isIntroAnimating = false;
        activeSequenceCoroutine = null;

        if (bannerContainer != null)
        {
            bannerContainer.anchoredPosition = bannerHeaderPos;
            bannerContainer.localScale = bannerHeaderScale;
        }

        if (bannerCanvasGroup != null)
        {
            bannerCanvasGroup.alpha = 1f;
        }

        if (subtitleCanvasGroup != null)
        {
            subtitleCanvasGroup.alpha = 1f;
        }

        if (menuCard != null)
        {
            menuCard.anchoredPosition = menuFinalPos;
        }

        if (menuCanvasGroup != null)
        {
            menuCanvasGroup.alpha = 1f;
            menuCanvasGroup.interactable = true;
            menuCanvasGroup.blocksRaycasts = true;
        }

        SetButtonsInteractable(true);

        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
    }

    /// <summary>
    /// Closes the Death Screen UI with a fade-out animation.
    /// </summary>
    public void Close()
    {
        if (!isOpen) return;
        isOpen = false;
        isIntroAnimating = false;
        UIModalHelper.RemovePauseLock("DeathScreenUI");

        if (ModalStackManager.Instance != null)
        {
            ModalStackManager.Instance.PopSpecific(this);
        }

        if (modalPanel != null && gameObject.activeInHierarchy)
        {
            if (activeSequenceCoroutine != null) StopCoroutine(activeSequenceCoroutine);
            activeSequenceCoroutine = StartCoroutine(RoutineFadeAlpha(0f, 0.2f, () =>
            {
                if (modalPanel != null) modalPanel.SetActive(false);
            }));
        }
        else if (modalPanel != null)
        {
            modalPanel.SetActive(false);
        }
    }

    /// <summary>
    /// Closes the Death Screen panel immediately without waiting for the fade coroutine.
    /// </summary>
    public void CloseInstant()
    {
        isOpen = false;
        isIntroAnimating = false;
        UIModalHelper.RemovePauseLock("DeathScreenUI");

        if (ModalStackManager.Instance != null)
        {
            ModalStackManager.Instance.PopSpecific(this);
        }

        if (activeSequenceCoroutine != null)
        {
            StopCoroutine(activeSequenceCoroutine);
            activeSequenceCoroutine = null;
        }

        if (modalCanvasGroup != null)
        {
            modalCanvasGroup.alpha = 0f;
        }

        if (modalPanel != null)
        {
            modalPanel.SetActive(false);
        }
    }

    private IEnumerator RoutineFadeAlpha(float targetAlpha, float duration, Action onComplete = null)
    {
        if (modalCanvasGroup == null)
        {
            onComplete?.Invoke();
            yield break;
        }

        float startAlpha = modalCanvasGroup.alpha;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            modalCanvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, t);
            yield return null;
        }

        modalCanvasGroup.alpha = targetAlpha;
        activeSequenceCoroutine = null;
        onComplete?.Invoke();
    }

    private void SetButtonsInteractable(bool interactable)
    {
        if (checkpointButton != null) checkpointButton.interactable = interactable;
        if (loadGameButton != null) loadGameButton.interactable = interactable;
        if (mainMenuButton != null) mainMenuButton.interactable = interactable;
    }

    #region Procedural Audio

    private static AudioClip deathGongClip;

    private void PlayDeathGongSound()
    {
        if (deathGongClip == null)
        {
            deathGongClip = CreateProceduralGong();
        }

        if (audioSource != null && deathGongClip != null)
        {
            audioSource.PlayOneShot(deathGongClip, 0.70f);
        }
    }

    private static AudioClip CreateProceduralGong()
    {
        int sampleRate = 44100;
        float duration = 2.4f;
        int count = (int)(sampleRate * duration);
        float[] samples = new float[count];

        for (int i = 0; i < count; i++)
        {
            float t = (float)i / sampleRate;
            float env = Mathf.Exp(-t * 1.8f);
            float osc = (Mathf.Sin(2f * Mathf.PI * 110f * t) * 0.45f)
                      + (Mathf.Sin(2f * Mathf.PI * 220f * t) * 0.35f)
                      + (Mathf.Sin(2f * Mathf.PI * 330f * t) * 0.20f);
            samples[i] = osc * env * 0.55f;
        }

        var clip = AudioClip.Create("DeathGongProcedural", count, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    #endregion

    #region Button Actions

    private void OnCheckpointClicked()
    {
        if (isHandlingAction) return;
        isHandlingAction = true;
        SetButtonsInteractable(false);

        if (feedbackText != null)
        {
            feedbackText.text = "Reloading last checkpoint...";
        }

        if (SaveSystemManager.HasInstance && SaveSystemManager.Instance != null && SaveSystemManager.Instance.HasSessionCheckpoint)
        {
            CloseInstant();
            UIModalHelper.ClearAllPauseLocks();
            Time.timeScale = 1f;
            SaveSystemManager.Instance.RestoreSessionCheckpoint();
            return;
        }

        if (PlayerRespawnController.Instance != null)
        {
            PlayerRespawnController.Instance.ExecuteBedRespawn(() =>
            {
                Close();
            });
        }
        else
        {
            Close();
            UIModalHelper.RemovePauseLock("DeathScreenUI");
        }
    }

    private void OnLoadGameClicked()
    {
        if (isHandlingAction) return;

        isBrowsingSaveUI = true;

        if (SaveSystemUI.Instance != null)
        {
            SaveSystemUI.Instance.OnSaveUIClosed -= HandleSaveUIClosed;
            SaveSystemUI.Instance.OnSaveUIClosed += HandleSaveUIClosed;
            SaveSystemUI.Instance.Open();
        }
        else
        {
            Debug.LogWarning("[DeathScreenUI] SaveSystemUI.Instance is not available.");
            isBrowsingSaveUI = false;
        }
    }

    private void OnMainMenuClicked()
    {
        if (isHandlingAction) return;
        isHandlingAction = true;
        SetButtonsInteractable(false);

        if (feedbackText != null)
        {
            feedbackText.text = "Returning to Main Menu...";
        }

        UIModalHelper.ClearAllPauseLocks();
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        var fadeService = ServiceLocator.Resolve<IFadeService>();
        if (fadeService != null)
        {
            fadeService.FadeIn(0.35f, () =>
            {
                SceneManager.LoadScene("MainMenuScene");
            });
        }
        else
        {
            SceneManager.LoadScene("MainMenuScene");
        }
    }

    #endregion
}

/// <summary>
/// Tactile micro-animation helper for Death Screen Menu buttons.
/// Provides spring scale feedback on hover and press.
/// </summary>
public class DeathMenuButtonAnimator : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    private Vector3 baseScale = Vector3.one;
    private Vector3 targetScale = Vector3.one;
    private bool isHovered = false;
    private bool isPressed = false;

    private static AudioClip popClip;

    private void Awake()
    {
        baseScale = transform.localScale != Vector3.zero ? transform.localScale : Vector3.one;
        targetScale = baseScale;
    }

    private void OnEnable()
    {
        transform.localScale = baseScale;
        targetScale = baseScale;
        isHovered = false;
        isPressed = false;
    }

    private void Update()
    {
        transform.localScale = Vector3.Lerp(transform.localScale, targetScale, Time.unscaledDeltaTime * 15f);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        isHovered = true;
        targetScale = baseScale * 1.025f;
        PlayPopSound();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isHovered = false;
        targetScale = isPressed ? (baseScale * 0.96f) : baseScale;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        isPressed = true;
        targetScale = baseScale * 0.96f;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        isPressed = false;
        targetScale = isHovered ? (baseScale * 1.025f) : baseScale;
    }

    private void PlayPopSound()
    {
        if (popClip == null)
        {
            int sampleRate = 44100;
            float dur = 0.08f;
            int count = (int)(sampleRate * dur);
            float[] samples = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / sampleRate;
                float env = Mathf.Exp(-t * 22f);
                samples[i] = Mathf.Sin(2f * Mathf.PI * 720f * t) * env * 0.25f;
            }
            popClip = AudioClip.Create("BtnPopSound", count, 1, sampleRate, false);
            popClip.SetData(samples, 0);
        }

        if (DeathScreenUI.Instance != null)
        {
            var src = DeathScreenUI.Instance.GetComponent<AudioSource>();
            if (src != null && popClip != null)
            {
                src.PlayOneShot(popClip, 0.45f);
            }
        }
    }
}
