using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlayerUI
{
    /// <summary>
    /// Controls the active buff bar container on the HUD.
    /// Subscribes directly to PlayerBuffManager.OnBuffsChanged to refresh slot visuals.
    /// Supports automatic procedural UI generation if no prefab is assigned in the Inspector.
    /// Automatically loads thematic icons from Resources/Icons/Buffs/ (heart for health, lightning for stamina, etc.).
    /// </summary>
    public class ActiveBuffHUDController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerBuffManager buffManager;
        [SerializeField] private GameObject buffSlotPrefab;
        [SerializeField] private Transform containerTransform;

        [Header("Buff Type Default Icons (Opsional / Override)")]
        [SerializeField] private Sprite healthBuffIcon;
        [SerializeField] private Sprite healthRegenBuffIcon;
        [SerializeField] private Sprite staminaBuffIcon;
        [SerializeField] private Sprite staminaRegenBuffIcon;
        [SerializeField] private Sprite speedBuffIcon;
        [SerializeField] private Sprite attackDamageBuffIcon;
        [SerializeField] private Sprite attackSpeedBuffIcon;

        private static ActiveBuffHUDController instance;
        private static Sprite _cachedFrameBg;
        private static Sprite _cachedCooldownOverlay;
        private static Sprite _cachedFrameBorder;
        private static readonly Dictionary<BuffType, Sprite> _cachedFallbackIcons = new Dictionary<BuffType, Sprite>();
        private readonly List<BuffSlotUI> activeSlots = new List<BuffSlotUI>();

        private void Awake()
        {
            instance = this;

            if (containerTransform == null)
                containerTransform = transform;

            EnsureLayoutGroup();
        }

        private void Start()
        {
            BindAndSubscribeBuffManager();
            RefreshHUD();
        }

        private void OnEnable()
        {
            BindAndSubscribeBuffManager();
            RefreshHUD();
        }

        private void OnDisable()
        {
            if (buffManager != null)
            {
                buffManager.OnBuffsChanged -= RefreshHUD;
            }
        }

        private void BindAndSubscribeBuffManager()
        {
            if (buffManager == null)
            {
                if (FarmBeware.Core.Runtime.ServiceLocator.TryResolve<FarmBeware.Core.Runtime.IBuffStateService>(out var svc)
                    && svc is PlayerBuffManager mgr)
                {
                    buffManager = mgr;
                }
                else
                {
                    buffManager = FindFirstObjectByType<PlayerBuffManager>();
                }
            }

            if (buffManager != null)
            {
                buffManager.OnBuffsChanged -= RefreshHUD;
                buffManager.OnBuffsChanged += RefreshHUD;
            }
        }

        private void EnsureLayoutGroup()
        {
            if (containerTransform == null)
            {
                containerTransform = transform;
            }

            // Capture GameObject first: adding HorizontalLayoutGroup/ContentSizeFitter to a plain Transform
            // upgrades it to RectTransform, which invalidates the previously cached Transform reference.
            GameObject containerGo = containerTransform.gameObject;
            var hlg = containerGo.GetComponent<HorizontalLayoutGroup>();
            if (hlg == null)
            {
                hlg = containerGo.AddComponent<HorizontalLayoutGroup>();
                hlg.spacing = 8f;
                hlg.childAlignment = TextAnchor.MiddleLeft;
                hlg.childControlWidth = false;
                hlg.childControlHeight = false;
                hlg.childForceExpandWidth = false;
                hlg.childForceExpandHeight = false;
            }

            var csf = containerGo.GetComponent<ContentSizeFitter>();
            if (csf == null)
            {
                csf = containerGo.AddComponent<ContentSizeFitter>();
                csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
                csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }

            containerTransform = containerGo.transform;
        }

        public void RefreshHUD()
        {
            if (buffManager == null) return;

            var buffs = buffManager.ActiveBuffs;

            // Match slot count to active buff count
            while (activeSlots.Count < buffs.Count)
            {
                activeSlots.Add(CreateSlotInstance());
            }

            for (int i = 0; i < activeSlots.Count; i++)
            {
                if (i < buffs.Count)
                {
                    Sprite icon = GetDefaultIconForType(buffs[i].data.buffType);
                    activeSlots[i].Bind(buffs[i], icon);
                }
                else
                {
                    activeSlots[i].gameObject.SetActive(false);
                }
            }
        }

        private BuffSlotUI CreateSlotInstance()
        {
            if (buffSlotPrefab != null)
            {
                GameObject obj = Instantiate(buffSlotPrefab, containerTransform);
                return obj.GetComponent<BuffSlotUI>();
            }

            // Build slot UI structure procedurally with rounded slate & rim visuals
            return BuildProceduralSlot(containerTransform);
        }

        public static BuffSlotUI BuildProceduralSlot(Transform parent)
        {
            // Root Slot
            GameObject slotObj = new GameObject("BuffSlot_Item", typeof(RectTransform));
            slotObj.transform.SetParent(parent, false);

            RectTransform rt = slotObj.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(46f, 62f);

            // Container for Icon & Frame (44 x 44)
            GameObject frameObj = new GameObject("FrameContainer", typeof(RectTransform));
            frameObj.transform.SetParent(slotObj.transform, false);
            RectTransform frameRt = frameObj.GetComponent<RectTransform>();
            frameRt.anchorMin = new Vector2(0.5f, 1f);
            frameRt.anchorMax = new Vector2(0.5f, 1f);
            frameRt.pivot = new Vector2(0.5f, 1f);
            frameRt.anchoredPosition = Vector2.zero;
            frameRt.sizeDelta = new Vector2(44f, 44f);

            // 1. Background Image (Dark slate rounded glass)
            GameObject bgObj = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bgObj.transform.SetParent(frameObj.transform, false);
            RectTransform bgRt = bgObj.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            Image bgImg = bgObj.GetComponent<Image>();
            if (_cachedFrameBg == null) _cachedFrameBg = Resources.Load<Sprite>("Icons/Buffs/Buff_Frame_Background");
            bgImg.sprite = _cachedFrameBg;
            bgImg.type = Image.Type.Sliced;
            bgImg.color = Color.white;

            // 2. Icon Image (thematic icon: heart, lightning, boot, sword, etc.)
            GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(frameObj.transform, false);
            RectTransform iconRt = iconObj.GetComponent<RectTransform>();
            iconRt.anchorMin = new Vector2(0.10f, 0.10f);
            iconRt.anchorMax = new Vector2(0.90f, 0.90f);
            iconRt.offsetMin = Vector2.zero;
            iconRt.offsetMax = Vector2.zero;
            Image iconImg = iconObj.GetComponent<Image>();
            iconImg.preserveAspect = true;

            // 3. Radial Cooldown Overlay (Clockwise dark sweep)
            GameObject radialObj = new GameObject("RadialCooldown", typeof(RectTransform), typeof(Image));
            radialObj.transform.SetParent(frameObj.transform, false);
            RectTransform radialRt = radialObj.GetComponent<RectTransform>();
            radialRt.anchorMin = Vector2.zero;
            radialRt.anchorMax = Vector2.one;
            radialRt.offsetMin = Vector2.zero;
            radialRt.offsetMax = Vector2.zero;
            Image radialImg = radialObj.GetComponent<Image>();
            if (_cachedCooldownOverlay == null) _cachedCooldownOverlay = Resources.Load<Sprite>("Icons/Buffs/Buff_Cooldown_Overlay");
            radialImg.sprite = _cachedCooldownOverlay;
            radialImg.type = Image.Type.Filled;
            radialImg.fillMethod = Image.FillMethod.Radial360;
            radialImg.fillOrigin = (int)Image.Origin360.Top;
            radialImg.fillClockwise = true;
            radialImg.color = new Color(0f, 0f, 0f, 0.65f);

            // 4. Border Rim (glowing rounded border matching buff color)
            GameObject borderObj = new GameObject("BorderRim", typeof(RectTransform), typeof(Image));
            borderObj.transform.SetParent(frameObj.transform, false);
            RectTransform borderRt = borderObj.GetComponent<RectTransform>();
            borderRt.anchorMin = Vector2.zero;
            borderRt.anchorMax = Vector2.one;
            borderRt.offsetMin = Vector2.zero;
            borderRt.offsetMax = Vector2.zero;
            Image borderImg = borderObj.GetComponent<Image>();
            if (_cachedFrameBorder == null) _cachedFrameBorder = Resources.Load<Sprite>("Icons/Buffs/Buff_Frame_Border");
            borderImg.sprite = _cachedFrameBorder;
            borderImg.type = Image.Type.Sliced;
            borderImg.color = Color.white;
            borderImg.raycastTarget = false;

            // 5. Timer Text (TMP below icon frame)
            GameObject textObj = new GameObject("TimerText", typeof(RectTransform), typeof(TextMeshProUGUI));
            textObj.transform.SetParent(slotObj.transform, false);
            RectTransform textRt = textObj.GetComponent<RectTransform>();
            textRt.anchorMin = new Vector2(0f, 0f);
            textRt.anchorMax = new Vector2(1f, 0f);
            textRt.pivot = new Vector2(0.5f, 0f);
            textRt.anchoredPosition = new Vector2(0f, 0f);
            textRt.sizeDelta = new Vector2(46f, 16f);
            TextMeshProUGUI timerTmp = textObj.GetComponent<TextMeshProUGUI>();
            timerTmp.fontSize = 11f;
            timerTmp.fontStyle = FontStyles.Bold;
            timerTmp.alignment = TextAlignmentOptions.Center;
            timerTmp.color = Color.white;
            timerTmp.textWrappingMode = TextWrappingModes.NoWrap;
            timerTmp.raycastTarget = false;

            BuffSlotUI slotUi = slotObj.AddComponent<BuffSlotUI>();
            slotUi.SetReferences(iconImg, radialImg, bgImg, borderImg, timerTmp);
            return slotUi;
        }

        private Sprite GetDefaultIconForType(BuffType type)
        {
            Sprite icon = type switch
            {
                BuffType.MaxHealthPercent => healthBuffIcon,
                BuffType.HealthRegenTick or BuffType.HealthRegenPercent => healthRegenBuffIcon != null ? healthRegenBuffIcon : healthBuffIcon,
                BuffType.MaxStaminaPercent => staminaBuffIcon,
                BuffType.StaminaRegenPercent => staminaRegenBuffIcon != null ? staminaRegenBuffIcon : staminaBuffIcon,
                BuffType.MoveSpeedPercent => speedBuffIcon,
                BuffType.AttackDamagePercent => attackDamageBuffIcon,
                BuffType.AttackSpeedPercent => attackSpeedBuffIcon,
                _ => null
            };

            if (icon != null) return icon;
            return GetDefaultBuffIcon(type);
        }

        /// <summary>
        /// Loads the default built-in icon for a BuffType directly from Resources/Icons/Buffs/.
        /// </summary>
        private static Sprite LoadSpriteWithFallback(string primaryPath, string fallbackPath)
        {
            Sprite primary = Resources.Load<Sprite>(primaryPath);
            return primary != null ? primary : Resources.Load<Sprite>(fallbackPath);
        }

        public static Sprite GetDefaultBuffIcon(BuffType type)
        {
            if (instance != null)
            {
                Sprite instIcon = type switch
                {
                    BuffType.MaxHealthPercent => instance.healthBuffIcon,
                    BuffType.HealthRegenTick or BuffType.HealthRegenPercent => instance.healthRegenBuffIcon != null ? instance.healthRegenBuffIcon : instance.healthBuffIcon,
                    BuffType.MaxStaminaPercent => instance.staminaBuffIcon,
                    BuffType.StaminaRegenPercent => instance.staminaRegenBuffIcon != null ? instance.staminaRegenBuffIcon : instance.staminaBuffIcon,
                    BuffType.MoveSpeedPercent => instance.speedBuffIcon,
                    BuffType.AttackDamagePercent => instance.attackDamageBuffIcon,
                    BuffType.AttackSpeedPercent => instance.attackSpeedBuffIcon,
                    _ => null
                };
                if (instIcon != null) return instIcon;
            }

            if (_cachedFallbackIcons.TryGetValue(type, out Sprite cached) && cached != null)
            {
                return cached;
            }

            Sprite loaded = type switch
            {
                BuffType.MaxHealthPercent => Resources.Load<Sprite>("Icons/Buffs/Icon_Buff_Heart"),
                BuffType.HealthRegenTick or BuffType.HealthRegenPercent => LoadSpriteWithFallback("Icons/Buffs/Icon_Buff_HealthRegen", "Icons/Buffs/Icon_Buff_Heart"),
                BuffType.MaxStaminaPercent => Resources.Load<Sprite>("Icons/Buffs/Icon_Buff_Lightning"),
                BuffType.StaminaRegenPercent => LoadSpriteWithFallback("Icons/Buffs/Icon_Buff_StaminaRegen", "Icons/Buffs/Icon_Buff_Lightning"),
                BuffType.MoveSpeedPercent => Resources.Load<Sprite>("Icons/Buffs/Icon_Buff_Speed"),
                BuffType.AttackDamagePercent => Resources.Load<Sprite>("Icons/Buffs/Icon_Buff_AttackDamage"),
                BuffType.AttackSpeedPercent => Resources.Load<Sprite>("Icons/Buffs/Icon_Buff_AttackSpeed"),
                _ => null
            };

            if (loaded != null)
            {
                _cachedFallbackIcons[type] = loaded;
            }

            return loaded;
        }
    }
}
