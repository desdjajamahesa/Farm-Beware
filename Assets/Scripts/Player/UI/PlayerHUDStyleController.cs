using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using FarmBeware.Core.Runtime;
using FeaturesEconomy;

namespace FarmBeware.Player.UI
{
    /// <summary>
    /// Restyles the live MainScene HUD into a cohesive Cozy Homestead Dark-Oak &amp; Burnished Gold RPG layout,
    /// keeping gold/stance indicators synced with gameplay state and mirroring hotbar visibility on the keybind bar.
    /// </summary>
    public sealed class PlayerHUDStyleController : MonoBehaviour
    {
        private static readonly Color PanelBgColor = new Color(0.086f, 0.063f, 0.047f, 0.93f);
        private static readonly Color GoldOutlineColor = new Color(0.831f, 0.643f, 0.290f, 0.85f);
        private static readonly Color TrackBgColor = new Color(0.055f, 0.039f, 0.031f, 0.96f);
        private static readonly Color TrackBorderColor = new Color(0.290f, 0.208f, 0.125f, 0.95f);
        private static readonly Color TextCreamColor = new Color(1f, 0.973f, 0.922f, 1f);
        private static readonly Color TextOutlineColor = new Color(0.071f, 0.043f, 0.027f, 0.95f);

        private static readonly Color FarmingBgColor = new Color(0.118f, 0.251f, 0.141f, 0.95f);
        private static readonly Color FarmingOutlineColor = new Color(0.290f, 0.871f, 0.502f, 0.85f);
        private static readonly Color FarmingTextColor = new Color(0.851f, 0.976f, 0.616f, 1f);

        private static readonly Color CombatBgColor = new Color(0.300f, 0.090f, 0.090f, 0.95f);
        private static readonly Color CombatOutlineColor = new Color(0.973f, 0.443f, 0.443f, 0.90f);
        private static readonly Color CombatTextColor = new Color(0.996f, 0.792f, 0.792f, 1f);

        private static bool s_hookRegistered;

        private Transform _uiCanvasTransform;
        private GameObject _hotbarPanelGO;
        private GameObject _keybindLegendGO;

        private Image _stanceBg;
        private Outline _stanceOutline;
        private TMP_Text _stanceText;
        private TMP_Text _goldText;

        private PlayerWallet _subscribedWallet;
        private bool _phaseSubscribed;
        private bool _stylesApplied;
        private int _lastDisplayedGold = int.MinValue;
        private TimeManager.DayPhase _lastDisplayedPhase = (TimeManager.DayPhase)(-1);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticHookState()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            s_hookRegistered = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void RegisterSceneHook()
        {
            if (!s_hookRegistered)
            {
                SceneManager.sceneLoaded -= OnSceneLoaded;
                SceneManager.sceneLoaded += OnSceneLoaded;
                s_hookRegistered = true;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.IsValid() && SceneNames.IsGameplayScene(activeScene.name))
                EnsureControllerInActiveScene();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (SceneNames.IsGameplayScene(scene.name))
                EnsureControllerInActiveScene();
        }

        private static void EnsureControllerInActiveScene()
        {
            if (FindFirstObjectByType<PlayerHUDStyleController>() != null)
                return;

            GameObject go = new GameObject("PlayerHUDStyleController");
            go.AddComponent<PlayerHUDStyleController>();
        }

        private void OnEnable()
        {
            SubscribePhaseEvents();
            SubscribeWalletEvents();
        }

        private void Start()
        {
            ApplyAllStyles();
            SubscribePhaseEvents();
            SubscribeWalletEvents();
            SyncPhaseBadge(force: true);
            SyncGoldDisplay(force: true);
        }

        private void LateUpdate()
        {
            if (!_stylesApplied)
                ApplyAllStyles();

            if (_subscribedWallet == null)
                SubscribeWalletEvents();

            if (_subscribedWallet != null && _subscribedWallet.CurrentGold != _lastDisplayedGold)
                SyncGoldDisplay(force: false);

            if (TimeManager.Instance != null && TimeManager.Instance.currentPhase != _lastDisplayedPhase)
                SyncPhaseBadge(force: false);

            if (_keybindLegendGO != null && _hotbarPanelGO != null)
            {
                bool shouldShow = _hotbarPanelGO.activeInHierarchy;
                if (_keybindLegendGO.activeSelf != shouldShow)
                    _keybindLegendGO.SetActive(shouldShow);
            }
        }

        private void OnDisable()
        {
            UnsubscribeAll();
        }

        private void OnDestroy()
        {
            UnsubscribeAll();
        }

        private void SubscribePhaseEvents()
        {
            if (_phaseSubscribed)
                return;

            TimeManager.OnAnyPhaseChanged += HandlePhaseChanged;
            _phaseSubscribed = true;
        }

        private void SubscribeWalletEvents()
        {
            PlayerWallet wallet = PlayerWallet.Instance;
            if (wallet == null || wallet == _subscribedWallet)
                return;

            if (_subscribedWallet != null)
                _subscribedWallet.OnGoldChanged -= HandleGoldChanged;

            _subscribedWallet = wallet;
            _subscribedWallet.OnGoldChanged += HandleGoldChanged;
        }

        private void UnsubscribeAll()
        {
            if (_phaseSubscribed)
            {
                TimeManager.OnAnyPhaseChanged -= HandlePhaseChanged;
                _phaseSubscribed = false;
            }

            if (_subscribedWallet != null)
            {
                _subscribedWallet.OnGoldChanged -= HandleGoldChanged;
                _subscribedWallet = null;
            }
        }

        private void HandlePhaseChanged(TimeManager.DayPhase phase)
        {
            SyncPhaseBadge(force: true);
        }

        private void HandleGoldChanged(int newGold)
        {
            UpdateGoldLabel(newGold);
        }

        private void ApplyAllStyles()
        {
            if (_stylesApplied)
                return;

            _uiCanvasTransform = ResolveUICanvas();
            if (_uiCanvasTransform == null)
                return;

            RestyleStatsPanel(_uiCanvasTransform);
            RepositionBuffBar(_uiCanvasTransform);
            RestyleHotbarDock(_uiCanvasTransform);
            BuildKeybindLegendBar(_uiCanvasTransform);

            _stylesApplied = true;
        }

        private static Transform ResolveUICanvas()
        {
            GameObject canvasGO = GameObject.Find("UI_Canvas");
            if (canvasGO != null)
                return canvasGO.transform;

            Canvas anyCanvas = FindFirstObjectByType<Canvas>();
            return anyCanvas != null ? anyCanvas.transform : null;
        }

        private void RestyleStatsPanel(Transform canvasTransform)
        {
            Transform statsTr = canvasTransform.Find("HUD_PlayerStatsPanel");
            if (statsTr == null)
                return;

            RectTransform statsRT = statsTr as RectTransform;
            if (statsRT != null)
            {
                statsRT.anchorMin = new Vector2(0f, 1f);
                statsRT.anchorMax = new Vector2(0f, 1f);
                statsRT.pivot = new Vector2(0f, 1f);
                statsRT.anchoredPosition = new Vector2(20f, -20f);
                statsRT.sizeDelta = new Vector2(384f, 154f);
            }

            ApplyOakPanelChrome(statsTr.gameObject, ProceduralUIAssetCache.GetBeveledPanelSprite(), PanelBgColor, GoldOutlineColor);
            BuildHeaderStrip(statsTr);

            RestyleVitalBar(statsTr.Find("HUD_HealthBar"), new Vector2(14f, -42f), new Vector2(356f, 26f),
                barWidth: 324f, barHeight: 22f, minFontSize: 13.5f, replaceBadgeSprite: null, badgeTint: null);

            RestyleVitalBar(statsTr.Find("HUD_StaminaBar"), new Vector2(14f, -74f), new Vector2(356f, 20f),
                barWidth: 324f, barHeight: 16f, minFontSize: 11.5f, replaceBadgeSprite: null, badgeTint: null);

            Transform vitalsRow = statsTr.Find("Vitals_Row");
            if (vitalsRow != null)
            {
                RectTransform rowRT = vitalsRow as RectTransform;
                if (rowRT != null)
                {
                    rowRT.anchorMin = new Vector2(0f, 1f);
                    rowRT.anchorMax = new Vector2(0f, 1f);
                    rowRT.pivot = new Vector2(0f, 1f);
                    rowRT.anchoredPosition = new Vector2(14f, -102f);
                    rowRT.sizeDelta = new Vector2(356f, 24f);
                }

                RestyleVitalBar(vitalsRow.Find("HUD_ThirstBar"), new Vector2(0f, 0f), new Vector2(172f, 24f),
                    barWidth: 146f, barHeight: 20f, minFontSize: 11.5f,
                    replaceBadgeSprite: ProceduralUIAssetCache.GetDropletIconSprite(),
                    badgeTint: new Color(0.220f, 0.741f, 0.973f, 1f));

                RestyleVitalBar(vitalsRow.Find("HUD_HungerBar"), new Vector2(184f, 0f), new Vector2(172f, 24f),
                    barWidth: 146f, barHeight: 20f, minFontSize: 11.5f,
                    replaceBadgeSprite: null, badgeTint: null);
            }
        }

        private void BuildHeaderStrip(Transform statsTransform)
        {
            Transform existing = statsTransform.Find("HUD_HeaderStrip");
            GameObject stripGO = existing != null
                ? existing.gameObject
                : new GameObject("HUD_HeaderStrip", typeof(RectTransform));
            if (existing == null)
                stripGO.transform.SetParent(statsTransform, false);

            stripGO.transform.SetAsFirstSibling();

            RectTransform stripRT = stripGO.GetComponent<RectTransform>();
            stripRT.anchorMin = new Vector2(0f, 1f);
            stripRT.anchorMax = new Vector2(0f, 1f);
            stripRT.pivot = new Vector2(0f, 1f);
            stripRT.anchoredPosition = new Vector2(14f, -8f);
            stripRT.sizeDelta = new Vector2(356f, 26f);

            BuildStanceBadge(stripGO.transform);
            BuildGoldBadge(stripGO.transform);
        }

        private void BuildStanceBadge(Transform stripTransform)
        {
            Transform existing = stripTransform.Find("StanceBadge");
            GameObject badgeGO = existing != null
                ? existing.gameObject
                : new GameObject("StanceBadge", typeof(RectTransform));
            if (existing == null)
                badgeGO.transform.SetParent(stripTransform, false);

            RectTransform badgeRT = badgeGO.GetComponent<RectTransform>();
            badgeRT.anchorMin = new Vector2(0f, 0.5f);
            badgeRT.anchorMax = new Vector2(0f, 0.5f);
            badgeRT.pivot = new Vector2(0f, 0.5f);
            badgeRT.anchoredPosition = Vector2.zero;
            badgeRT.sizeDelta = new Vector2(194f, 24f);

            _stanceBg = GetOrAddComponent<Image>(badgeGO);
            Sprite slotSprite = ProceduralUIAssetCache.GetSlotFrameSprite();
            if (slotSprite != null)
            {
                _stanceBg.sprite = slotSprite;
                _stanceBg.type = Image.Type.Sliced;
            }
            _stanceBg.raycastTarget = false;

            _stanceOutline = GetOrAddComponent<Outline>(badgeGO);
            _stanceOutline.effectDistance = new Vector2(1.2f, -1.2f);

            Transform labelTr = badgeGO.transform.Find("StanceText");
            GameObject labelGO = labelTr != null
                ? labelTr.gameObject
                : new GameObject("StanceText", typeof(RectTransform));
            if (labelTr == null)
                labelGO.transform.SetParent(badgeGO.transform, false);

            RectTransform labelRT = labelGO.GetComponent<RectTransform>();
            labelRT.anchorMin = Vector2.zero;
            labelRT.anchorMax = Vector2.one;
            labelRT.offsetMin = new Vector2(6f, 0f);
            labelRT.offsetMax = new Vector2(-6f, 0f);

            _stanceText = GetOrAddComponent<TextMeshProUGUI>(labelGO);
            _stanceText.fontSize = 11.5f;
            _stanceText.fontStyle = FontStyles.Bold;
            _stanceText.alignment = TextAlignmentOptions.Center;
            _stanceText.raycastTarget = false;
        }

        private void BuildGoldBadge(Transform stripTransform)
        {
            Transform existing = stripTransform.Find("GoldBadge");
            GameObject badgeGO = existing != null
                ? existing.gameObject
                : new GameObject("GoldBadge", typeof(RectTransform));
            if (existing == null)
                badgeGO.transform.SetParent(stripTransform, false);

            RectTransform badgeRT = badgeGO.GetComponent<RectTransform>();
            badgeRT.anchorMin = new Vector2(1f, 0.5f);
            badgeRT.anchorMax = new Vector2(1f, 0.5f);
            badgeRT.pivot = new Vector2(1f, 0.5f);
            badgeRT.anchoredPosition = Vector2.zero;
            badgeRT.sizeDelta = new Vector2(146f, 24f);

            Image bg = GetOrAddComponent<Image>(badgeGO);
            Sprite slotSprite = ProceduralUIAssetCache.GetSlotFrameSprite();
            if (slotSprite != null)
            {
                bg.sprite = slotSprite;
                bg.type = Image.Type.Sliced;
            }
            bg.color = new Color(0.141f, 0.102f, 0.063f, 0.96f);
            bg.raycastTarget = false;

            Outline outline = GetOrAddComponent<Outline>(badgeGO);
            outline.effectColor = new Color(0.831f, 0.643f, 0.290f, 0.72f);
            outline.effectDistance = new Vector2(1.2f, -1.2f);

            Transform iconTr = badgeGO.transform.Find("CoinIcon");
            GameObject iconGO = iconTr != null
                ? iconTr.gameObject
                : new GameObject("CoinIcon", typeof(RectTransform));
            if (iconTr == null)
                iconGO.transform.SetParent(badgeGO.transform, false);

            RectTransform iconRT = iconGO.GetComponent<RectTransform>();
            iconRT.anchorMin = new Vector2(0f, 0.5f);
            iconRT.anchorMax = new Vector2(0f, 0.5f);
            iconRT.pivot = new Vector2(0f, 0.5f);
            iconRT.anchoredPosition = new Vector2(8f, 0f);
            iconRT.sizeDelta = new Vector2(16f, 16f);

            Image iconImg = GetOrAddComponent<Image>(iconGO);
            iconImg.sprite = ProceduralUIAssetCache.GetCoinIconSprite();
            iconImg.color = Color.white;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;

            Transform textTr = badgeGO.transform.Find("GoldText");
            GameObject textGO = textTr != null
                ? textTr.gameObject
                : new GameObject("GoldText", typeof(RectTransform));
            if (textTr == null)
                textGO.transform.SetParent(badgeGO.transform, false);

            RectTransform textRT = textGO.GetComponent<RectTransform>();
            textRT.anchorMin = Vector2.zero;
            textRT.anchorMax = Vector2.one;
            textRT.offsetMin = new Vector2(28f, 0f);
            textRT.offsetMax = new Vector2(-10f, 0f);

            _goldText = GetOrAddComponent<TextMeshProUGUI>(textGO);
            _goldText.fontSize = 13.5f;
            _goldText.fontStyle = FontStyles.Bold;
            _goldText.color = new Color(1f, 0.835f, 0.310f, 1f);
            _goldText.alignment = TextAlignmentOptions.MidlineRight;
            _goldText.raycastTarget = false;
        }

        private static void RestyleVitalBar(
            Transform barRoot,
            Vector2 anchoredPos,
            Vector2 rootSize,
            float barWidth,
            float barHeight,
            float minFontSize,
            Sprite replaceBadgeSprite,
            Color? badgeTint)
        {
            if (barRoot == null)
                return;

            RectTransform rootRT = barRoot as RectTransform;
            if (rootRT != null)
            {
                rootRT.anchorMin = new Vector2(0f, 1f);
                rootRT.anchorMax = new Vector2(0f, 1f);
                rootRT.pivot = new Vector2(0f, 1f);
                rootRT.anchoredPosition = anchoredPos;
                rootRT.sizeDelta = rootSize;
            }

            if (replaceBadgeSprite != null)
            {
                Transform iconBadge = barRoot.Find("Icon_Badge");
                if (iconBadge != null)
                {
                    Image badgeImg = iconBadge.GetComponent<Image>() ?? iconBadge.GetComponentInChildren<Image>(true);
                    if (badgeImg != null)
                    {
                        badgeImg.sprite = replaceBadgeSprite;
                        badgeImg.type = Image.Type.Simple;
                        badgeImg.preserveAspect = true;
                        badgeImg.color = badgeTint ?? Color.white;
                    }
                }
            }

            Transform containerTr = barRoot.Find("Bar_Container");
            if (containerTr == null)
                return;

            RectTransform containerRT = containerTr as RectTransform;
            if (containerRT != null)
                containerRT.sizeDelta = new Vector2(barWidth, barHeight);

            Sprite roundedSprite = ProceduralUIAssetCache.GetRoundedBarSprite();
            Transform bgTr = containerTr.Find("Background");
            if (bgTr != null)
            {
                Image bgImg = bgTr.GetComponent<Image>();
                if (bgImg != null)
                {
                    if (roundedSprite != null)
                    {
                        bgImg.sprite = roundedSprite;
                        bgImg.type = Image.Type.Sliced;
                    }
                    bgImg.color = TrackBgColor;
                }

                Outline trackOutline = GetOrAddComponent<Outline>(bgTr.gameObject);
                trackOutline.effectColor = TrackBorderColor;
                trackOutline.effectDistance = new Vector2(1f, -1f);
            }

            ApplyRoundedFill(containerTr.Find("Ghost_Slider/Fill Area/Fill"), roundedSprite);
            ApplyRoundedFill(containerTr.Find("Fill Area/Fill"), roundedSprite);
            EnsureBarGlossOverlay(containerTr);

            TMP_Text[] labels = containerTr.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < labels.Length; i++)
            {
                TMP_Text label = labels[i];
                if (label == null) continue;

                label.color = TextCreamColor;
                label.fontStyle = FontStyles.Bold;
                if (label.fontSize < minFontSize)
                    label.fontSize = minFontSize;

                Outline txtOutline = GetOrAddComponent<Outline>(label.gameObject);
                txtOutline.effectColor = TextOutlineColor;
                txtOutline.effectDistance = new Vector2(1.2f, -1.2f);
                label.transform.SetAsLastSibling();
            }

            Transform warningTr = containerTr.Find("WarningIndicator");
            if (warningTr != null)
                warningTr.SetAsLastSibling();
        }

        private static void ApplyRoundedFill(Transform fillTr, Sprite roundedSprite)
        {
            if (fillTr == null || roundedSprite == null)
                return;

            Image img = fillTr.GetComponent<Image>();
            if (img != null)
            {
                img.sprite = roundedSprite;
                img.type = Image.Type.Sliced;
            }
        }

        private static void EnsureBarGlossOverlay(Transform containerTr)
        {
            Sprite glossSprite = ProceduralUIAssetCache.GetBarGlossOverlaySprite();
            if (glossSprite == null)
                return;

            Transform existing = containerTr.Find("GlossOverlay");
            GameObject glossGO = existing != null
                ? existing.gameObject
                : new GameObject("GlossOverlay", typeof(RectTransform));
            if (existing == null)
                glossGO.transform.SetParent(containerTr, false);

            RectTransform glossRT = glossGO.GetComponent<RectTransform>();
            glossRT.anchorMin = Vector2.zero;
            glossRT.anchorMax = Vector2.one;
            glossRT.offsetMin = new Vector2(2f, 2f);
            glossRT.offsetMax = new Vector2(-2f, -2f);

            Image glossImg = GetOrAddComponent<Image>(glossGO);
            glossImg.sprite = glossSprite;
            glossImg.type = Image.Type.Sliced;
            glossImg.color = new Color(1f, 1f, 1f, 0.22f);
            glossImg.raycastTarget = false;
        }

        private static void RepositionBuffBar(Transform canvasTransform)
        {
            Transform buffTr = canvasTransform.Find("HUD_BuffBar");
            if (buffTr == null)
                return;

            RectTransform buffRT = buffTr as RectTransform;
            if (buffRT != null)
            {
                buffRT.anchorMin = new Vector2(0f, 1f);
                buffRT.anchorMax = new Vector2(0f, 1f);
                buffRT.pivot = new Vector2(0f, 1f);
                buffRT.anchoredPosition = new Vector2(20f, -182f);
            }
        }

        private void RestyleHotbarDock(Transform canvasTransform)
        {
            Transform legacyHotbar = canvasTransform.Find("HUD_Hotbar");
            if (legacyHotbar != null && legacyHotbar.childCount == 0)
            {
                Image legacyImg = legacyHotbar.GetComponent<Image>();
                if (legacyImg != null)
                    legacyImg.enabled = false;
                legacyHotbar.gameObject.SetActive(false);
            }

            Transform hotbarTr = canvasTransform.Find("HUD_HotbarPanel");
            if (hotbarTr == null)
                return;

            _hotbarPanelGO = hotbarTr.gameObject;

            ApplyOakPanelChrome(_hotbarPanelGO, ProceduralUIAssetCache.GetBeveledPanelSprite(), PanelBgColor, GoldOutlineColor);

            HorizontalLayoutGroup hlg = hotbarTr.GetComponent<HorizontalLayoutGroup>();
            if (hlg != null)
            {
                hlg.padding = new RectOffset(14, 14, 10, 10);
                hlg.spacing = 12f;
                hlg.childAlignment = TextAnchor.MiddleCenter;
            }

            RectTransform hotbarRT = hotbarTr as RectTransform;
            if (hotbarRT != null)
            {
                hotbarRT.anchorMin = new Vector2(0.5f, 0f);
                hotbarRT.anchorMax = new Vector2(0.5f, 0f);
                hotbarRT.pivot = new Vector2(0.5f, 0f);
                hotbarRT.anchoredPosition = new Vector2(0f, 44f);

                float preferredWidth = hlg != null ? LayoutUtility.GetPreferredWidth(hotbarRT) : 372f;
                float preferredHeight = hlg != null ? LayoutUtility.GetPreferredHeight(hotbarRT) : 94f;
                hotbarRT.sizeDelta = new Vector2(
                    Mathf.Max(372f, preferredWidth),
                    Mathf.Max(94f, preferredHeight));
            }
        }

        private void BuildKeybindLegendBar(Transform canvasTransform)
        {
            Transform existing = canvasTransform.Find("HUD_KeybindLegendBar");
            _keybindLegendGO = existing != null
                ? existing.gameObject
                : new GameObject("HUD_KeybindLegendBar", typeof(RectTransform));
            if (existing == null)
                _keybindLegendGO.transform.SetParent(canvasTransform, false);

            RectTransform legendRT = _keybindLegendGO.GetComponent<RectTransform>();
            legendRT.anchorMin = new Vector2(0.5f, 0f);
            legendRT.anchorMax = new Vector2(0.5f, 0f);
            legendRT.pivot = new Vector2(0.5f, 0f);
            legendRT.anchoredPosition = new Vector2(0f, 10f);

            ApplyOakPanelChrome(
                _keybindLegendGO,
                ProceduralUIAssetCache.GetBeveledPanelSprite(),
                new Color(0.063f, 0.047f, 0.035f, 0.88f),
                new Color(0.478f, 0.357f, 0.196f, 0.85f));

            HorizontalLayoutGroup hlg = GetOrAddComponent<HorizontalLayoutGroup>(_keybindLegendGO);
            hlg.padding = new RectOffset(16, 16, 4, 4);
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            ContentSizeFitter csf = GetOrAddComponent<ContentSizeFitter>(_keybindLegendGO);
            csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            Transform textTr = _keybindLegendGO.transform.Find("LegendText");
            GameObject textGO = textTr != null
                ? textTr.gameObject
                : new GameObject("LegendText", typeof(RectTransform));
            if (textTr == null)
                textGO.transform.SetParent(_keybindLegendGO.transform, false);

            TextMeshProUGUI legendTMP = GetOrAddComponent<TextMeshProUGUI>(textGO);
            legendTMP.richText = true;
            legendTMP.fontSize = 11.5f;
            legendTMP.alignment = TextAlignmentOptions.Center;
            legendTMP.textWrappingMode = TextWrappingModes.NoWrap;
            legendTMP.raycastTarget = false;
            legendTMP.text =
                "<color=#FFD54F><b>[Tab]</b></color> <color=#E8DEC8>Bag</color>" +
                "  <color=#6E5A42>|</color>  " +
                "<color=#FFD54F><b>[Q]</b></color> <color=#E8DEC8>Quests</color>" +
                "  <color=#6E5A42>|</color>  " +
                "<color=#FFD54F><b>[J]</b></color> <color=#E8DEC8>Journal</color>" +
                "  <color=#6E5A42>|</color>  " +
                "<color=#FFD54F><b>[K]</b></color> <color=#E8DEC8>Achievements</color>" +
                "  <color=#6E5A42>|</color>  " +
                "<color=#FFD54F><b>[M]</b></color> <color=#E8DEC8>Map</color>" +
                "  <color=#6E5A42>|</color>  " +
                "<color=#FFD54F><b>[ESC]</b></color> <color=#E8DEC8>Pause</color>";

            if (_hotbarPanelGO != null)
                _keybindLegendGO.SetActive(_hotbarPanelGO.activeInHierarchy);
        }

        private void SyncPhaseBadge(bool force)
        {
            if (_stanceText == null || _stanceBg == null)
                return;

            TimeManager.DayPhase phase = TimeManager.Instance != null
                ? TimeManager.Instance.currentPhase
                : TimeManager.DayPhase.Day;

            if (!force && phase == _lastDisplayedPhase)
                return;

            _lastDisplayedPhase = phase;
            bool isNight = phase == TimeManager.DayPhase.Night;
            _stanceBg.color = isNight ? CombatBgColor : FarmingBgColor;
            if (_stanceOutline != null)
                _stanceOutline.effectColor = isNight ? CombatOutlineColor : FarmingOutlineColor;
            _stanceText.color = isNight ? CombatTextColor : FarmingTextColor;
            _stanceText.text = isNight ? "COMBAT STANCE" : "FARMING STANCE";
        }

        private void SyncGoldDisplay(bool force)
        {
            int gold = _subscribedWallet != null
                ? _subscribedWallet.CurrentGold
                : (PlayerWallet.Instance != null ? PlayerWallet.Instance.CurrentGold : 0);

            if (!force && gold == _lastDisplayedGold)
                return;

            UpdateGoldLabel(gold);
        }

        private void UpdateGoldLabel(int gold)
        {
            _lastDisplayedGold = gold;
            if (_goldText != null)
                _goldText.text = $"{gold:N0} G";
        }

        private static void ApplyOakPanelChrome(GameObject target, Sprite sprite, Color fillColor, Color outlineColor)
        {
            if (target == null)
                return;

            Image img = GetOrAddComponent<Image>(target);
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = Image.Type.Sliced;
            }
            img.color = fillColor;
            img.raycastTarget = false;

            Outline outline = GetOrAddComponent<Outline>(target);
            outline.effectColor = outlineColor;
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            Shadow shadow = GetOrAddComponent<Shadow>(target);
            shadow.effectColor = new Color(0f, 0f, 0f, 0.65f);
            shadow.effectDistance = new Vector2(0f, -3f);
        }

        private static T GetOrAddComponent<T>(GameObject go) where T : Component
        {
            T component = go.GetComponent<T>();
            if (component == null)
                component = go.AddComponent<T>();
            return component;
        }
    }
}
