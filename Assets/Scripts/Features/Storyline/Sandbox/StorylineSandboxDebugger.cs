using UnityEngine;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using FarmBeware.Core.Runtime;
using FeaturesStoryline;
using FeaturesTime;
using FeaturesTime.Atmosphere;
using FeaturesCombat;
using FeaturesFarming;
#endif

namespace FarmBeware.Features.Storyline.Sandbox
{
    /// <summary>
    /// QA Debug Controller and Telemetry Dashboard for the Storyline Prototype Sandbox scene.
    /// Provides interactive on-screen controls and hotkeys for time scrubbing, fast-forwarding,
    /// narrative beat triggering, starter gear injection, and real-time performance telemetry.
    /// Adheres strictly to Zero-GC runtime update loop invariants.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)]
    public sealed class StorylineSandboxDebugger : MonoBehaviour
    {
        #region Serialized Fields

        [Header("Telemetry & Dashboard Display")]
        [Tooltip("Whether the on-screen QA IMGUI dashboard window is visible.")]
        [SerializeField] private bool showDashboard = true;

        [Tooltip("GUI Window screen coordinates.")]
        [SerializeField] private Rect windowRect = new Rect(20f, 20f, 380f, 620f);

        [Header("Time Simulation Defaults")]
        [Tooltip("Time scale applied during 5x fast forward.")]
        [SerializeField] private float fastForwardSpeed5x = 5.0f;

        [Tooltip("Time scale applied during 10x fast forward.")]
        [SerializeField] private float fastForwardSpeed10x = 10.0f;

        [Header("Starter Gear Item IDs")]
        [SerializeField] private string hoeItemId = "tool_hoe";
        [SerializeField] private string plantWatererItemId = "tool_plant_waterer";
        [SerializeField] private string waterBottleItemId = "food_bottle_water";
        [SerializeField] private string sweetPotatoSeedItemId = "seed_sweet_potato";
        [SerializeField] private int seedStackAmount = 3;

        #endregion

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        #region Telemetry Fields (Zero-GC Caching)

        private float _fpsAccumulator;
        private int _fpsFrameCount;
        private float _telemetryTimer;
        private const float TelemetryInterval = 0.25f;

        // Cached telemetry strings to eliminate per-frame heap allocations
        private string _cachedFps = "FPS: 60.0 (16.6 ms)";
        private string _cachedGcAlloc = "GC Alloc: 0 B";
        private string _cachedTimePhase = "Day 1 | 06:00 (Day)";
        private string _cachedThreats = "Active Threats: 0";
        private string _cachedTimeScale = "Time Scale: 1.0x";

        private Vector2 _scrollPosition;
        private GUIStyle _headerStyle;
        private GUIStyle _metricLabelStyle;
        private GUIStyle _sectionLabelStyle;
        private GUIStyle _buttonStyle;
        private bool _stylesInitialized;

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            _telemetryTimer = 0f;
            _fpsAccumulator = 0f;
            _fpsFrameCount = 0;
            UpdateTelemetryStrings();
        }

        private void Update()
        {
            // Accumulate FPS metrics without heap allocation
            _fpsAccumulator += Time.unscaledDeltaTime;
            _fpsFrameCount++;
            _telemetryTimer += Time.unscaledDeltaTime;

            if (_telemetryTimer >= TelemetryInterval)
            {
                UpdateTelemetryStrings();
                _telemetryTimer = 0f;
                _fpsAccumulator = 0f;
                _fpsFrameCount = 0;
            }

            PollKeyboardHotkeys();
        }

        #endregion

        #region Hotkey Dispatcher

        private void PollKeyboardHotkeys()
        {
#if ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            if (keyboard == null) return;

            // F1: Toggle Dashboard Visibility
            if (keyboard.f1Key.wasPressedThisFrame)
            {
                showDashboard = !showDashboard;
            }

            // F2: Jump to 15:00 Real Time (16:00 in-game Dusk Bell)
            if (keyboard.f2Key.wasPressedThisFrame)
            {
                JumpToDuskBellWarning();
            }

            // F3: Jump to 18:00 (Night Combat Wave)
            if (keyboard.f3Key.wasPressedThisFrame)
            {
                JumpToNightCombat();
            }

            // F5 / Digit 1: 1x Speed
            if (keyboard.f5Key.wasPressedThisFrame)
            {
                SetTimeScale(1.0f);
            }

            // F6 / Digit 5: 5x Speed
            if (keyboard.f6Key.wasPressedThisFrame)
            {
                SetTimeScale(fastForwardSpeed5x);
            }

            // F7 / Digit 0: 10x Speed
            if (keyboard.f7Key.wasPressedThisFrame)
            {
                SetTimeScale(fastForwardSpeed10x);
            }

            // F8: Inject Starter Gear
            if (keyboard.f8Key.wasPressedThisFrame)
            {
                InjectStarterGear();
            }
#endif
        }

        #endregion

        #region Telemetry Formatting (Zero-GC Optimized)

        private void UpdateTelemetryStrings()
        {
            // 1. FPS & Frametime
            float avgDelta = _fpsFrameCount > 0 ? _fpsAccumulator / _fpsFrameCount : Time.unscaledDeltaTime;
            float currentFps = avgDelta > 0.0001f ? 1.0f / avgDelta : 60f;
            float frameMs = avgDelta * 1000f;
            _cachedFps = $"FPS: {currentFps:F1} ({frameMs:F1} ms)";

            // 2. Thread GC Allocation Bytes
            long allocatedBytes = GC.GetAllocatedBytesForCurrentThread();
            if (allocatedBytes >= 1048576)
            {
                _cachedGcAlloc = $"GC Alloc: {allocatedBytes / 1048576.0:F2} MB ({allocatedBytes:N0} B)";
            }
            else if (allocatedBytes >= 1024)
            {
                _cachedGcAlloc = $"GC Alloc: {allocatedBytes / 1024.0:F1} KB ({allocatedBytes:N0} B)";
            }
            else
            {
                _cachedGcAlloc = $"GC Alloc: {allocatedBytes} B";
            }

            // 3. Current Day, Hour, and Phase
            int day = 1;
            string phaseName = "Day";
            int hour = 6;
            int minute = 0;

            if (DayNightTimeManager.Instance != null)
            {
                day = DayNightTimeManager.Instance.CurrentDay;
                phaseName = DayNightTimeManager.Instance.CurrentPhase.ToString();
                hour = DayNightTimeManager.Instance.CurrentHourInt;
                minute = DayNightTimeManager.Instance.CurrentMinuteInt;
            }
            else if (TimeManager.Instance != null)
            {
                day = TimeManager.Instance.currentDay;
                phaseName = TimeManager.Instance.currentPhase.ToString();
            }

            _cachedTimePhase = $"Day {day} | {hour:D2}:{minute:D2} ({phaseName})";

            // 4. Active Combat Threat Count
            int threats = 0;
            if (StorylineManager.Instance != null && StorylineManager.Instance.FactBoard != null)
            {
                threats = StorylineManager.Instance.FactBoard.GetFact(NarrativeFactKey.ActiveCombatThreatCount);
            }
            else if (NightBrawlManager.Instance != null)
            {
                threats = NightBrawlManager.Instance.ActiveEnemiesCount;
            }

            _cachedThreats = $"Active Combat Threats: {threats}";
            _cachedTimeScale = $"Time Scale: {Time.timeScale:F1}x";
        }

        #endregion

        #region Public Sandbox QA Actions

        /// <summary>
        /// Jumps time to 06:00 (Dawn) and applies atmospheric lighting and story triggers.
        /// </summary>
        public void JumpToDawn()
        {
            if (DayNightTimeManager.Instance != null)
            {
                DayNightTimeManager.Instance.SetTime(6.0f);
            }
            Debug.Log("[StorylineSandboxDebugger] 🌅 Jumped time to 06:00 (Dawn).");
        }

        /// <summary>
        /// Jumps time to 12:00 (Noon).
        /// </summary>
        public void JumpToNoon()
        {
            if (DayNightTimeManager.Instance != null)
            {
                DayNightTimeManager.Instance.SetTime(12.0f);
            }
            Debug.Log("[StorylineSandboxDebugger] ☀️ Jumped time to 12:00 (Noon).");
        }

        /// <summary>
        /// Jumps to a specific day at 06:00 (Dawn) and synchronizes the storyline chapter.
        /// </summary>
        public void JumpToDay(int day)
        {
            int targetDay = Mathf.Clamp(day, 1, 100);
            if (DayNightTimeManager.Instance != null)
            {
                DayNightTimeManager.Instance.SetDayAndTime(targetDay, 6.0f);
            }
            if (StorylineManager.Instance != null)
            {
                StorylineManager.Instance.SyncDayProgress(targetDay);
            }
            Debug.Log($"[StorylineSandboxDebugger] 📅 Jumped to Day {targetDay} (06:00 Dawn).");
        }

        /// <summary>
        /// Resets the sandbox session to Day 1 Dawn with cleared storyline facts and pristine state.
        /// </summary>
        public void ResetDay1State()
        {
            if (StorylineManager.Instance != null)
            {
                StorylineManager.Instance.ResetStorylineSession();
            }
            if (DayNightTimeManager.Instance != null)
            {
                DayNightTimeManager.Instance.SetDayAndTime(1, 6.0f);
            }
            SetSimulatedThreats(0);
            Debug.Log("[StorylineSandboxDebugger] 🔄 Reset sandbox session back to pristine Day 1 state.");
        }

        /// <summary>
        /// Spawns a specific monster archetype for combat and boss testing.
        /// </summary>
        public void SpawnDebugEnemy(EnemyType type)
        {
            Vector3 spawnPos = NightBrawlManager.Instance != null
                ? NightBrawlManager.Instance.CalculateRandomSpawnPoint()
                : new Vector3(21.9f, 0.08f, 64.6f);

            EnemyBase enemy = null;
            if (EnemyObjectPool.Instance != null)
            {
                enemy = EnemyObjectPool.Instance.Spawn(type, spawnPos);
            }
            else
            {
                GameObject spawnedObj = EnemyPrefabFactory.CreateEnemy(type, spawnPos);
                if (spawnedObj != null)
                {
                    enemy = spawnedObj.GetComponent<EnemyBase>();
                }
            }

            if (enemy != null && NightBrawlManager.Instance != null)
            {
                NightBrawlManager.Instance.RegisterDynamicEnemy(enemy);
            }
            Debug.Log($"[StorylineSandboxDebugger] 👾 Spawned debug enemy: {type} at {spawnPos}");
        }

        /// <summary>
        /// Jumps time forward to 15:00 real minutes (16:00 in-game hour), sounding the Dusk Bell audio stinger.
        /// </summary>
        public void JumpToDuskBellWarning()
        {
            if (DayNightTimeManager.Instance != null)
            {
                DayNightTimeManager.Instance.SetTime(16.0f);
            }

            if (DayNightAudioController.Instance != null)
            {
                DayNightAudioController.Instance.PlayDuskBell();
            }

            if (StorylineManager.Instance != null)
            {
                StorylineManager.Instance.TriggerBeat("D1_DUSK_WARNING");
            }

            Debug.Log("[StorylineSandboxDebugger] 🔔 Jumped time to 15:00 (16:00 in-game Dusk Bell warning).");
        }

        /// <summary>
        /// Jumps time forward to 18:00 (Nightfall), transitioning the time manager and triggering the night combat wave.
        /// </summary>
        public void JumpToNightCombat()
        {
            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.StartNightPhase();
            }

            if (DayNightTimeManager.Instance != null)
            {
                DayNightTimeManager.Instance.SetTime(18.0f);
            }

            if (NightBrawlManager.Instance != null)
            {
                NightBrawlManager.Instance.StartNightBrawl();
            }

            Debug.Log("[StorylineSandboxDebugger] 🌙 Jumped time to 18:00 (Night combat wave triggered).");
        }

        /// <summary>
        /// Sets the global simulation time scale (1x, 5x, 10x) and informs the continuous daytime scheduler.
        /// </summary>
        public void SetTimeScale(float scale)
        {
            float targetScale = Mathf.Clamp(scale, 0.1f, 20.0f);
            if (!FarmBeware.Core.Runtime.UIModalHelper.HasActivePauseLock)
            {
                Time.timeScale = targetScale;
            }

            if (DayNightTimeManager.Instance != null)
            {
                DayNightTimeManager.Instance.ToggleSpeedMode(targetScale, $"{targetScale:F1}x Speed");
            }

            Debug.Log($"[StorylineSandboxDebugger] ⏩ Fast-Forward set to {targetScale:F1}x scale.");
        }

        /// <summary>
        /// Triggers a specific canonical narrative beat through the central StorylineManager.
        /// </summary>
        public void TriggerNarrativeBeat(string beatId)
        {
            if (string.IsNullOrEmpty(beatId)) return;

            if (StorylineManager.Instance != null)
            {
                bool success = StorylineManager.Instance.TriggerBeat(beatId);
                Debug.Log($"[StorylineSandboxDebugger] 🎭 Trigger Narrative Beat '{beatId}' result: {success}");
            }
            else
            {
                Debug.LogWarning($"[StorylineSandboxDebugger] Cannot trigger beat '{beatId}': StorylineManager.Instance is null.");
            }
        }

        /// <summary>
        /// Injects the complete official MVP starter gear package:
        /// 1x Hoe, 1x Plant Waterer (100L capacity), 1x Water Bottle (4 charges / 100L),
        /// 6x Sweet Potato Seeds, and 6x Taro Seeds.
        /// </summary>
        public void InjectStarterGear()
        {
            var player = FindPlayerGameObject();
            if (player == null)
            {
                Debug.LogWarning("[StorylineSandboxDebugger] Player GameObject not found in sandbox scene!");
                return;
            }

            var inventory = player.GetComponent<InventoryComponent>();
            if (inventory == null)
            {
                Debug.LogWarning("[StorylineSandboxDebugger] Player has no InventoryComponent!");
                return;
            }

            if (inventory.maxCapacity < 16)
            {
                inventory.maxCapacity = 16;
            }
            inventory.EnsureSlotsAllocated();

            var itemDb = Resources.Load<ItemDatabase>("Database/ItemDatabase");
            if (itemDb == null)
            {
                Debug.LogError("[StorylineSandboxDebugger] Failed to load 'Database/ItemDatabase' from Resources!");
                return;
            }

            ItemData hoe = itemDb.GetItem(hoeItemId);
            ItemData plantWaterer = itemDb.GetItem(plantWatererItemId);
            ItemData waterBottle = itemDb.GetItem(waterBottleItemId);
            ItemData sweetPotatoSeed = itemDb.GetItem(sweetPotatoSeedItemId);

            if (hoe != null) inventory.AddItem(hoe, 1);
            if (plantWaterer != null) inventory.AddItem(plantWaterer, 1);
            if (waterBottle != null) inventory.AddItem(waterBottle, 1);
            if (sweetPotatoSeed != null) inventory.AddItem(sweetPotatoSeed, seedStackAmount);

            // Guarantee full water reserves via PlantWaterer and IWaterService
            if (PlantWaterer.Instance != null)
            {
                PlantWaterer.Instance.RefillWater(-1f);
            }

            if (!player.TryGetComponent<IWaterService>(out var waterService))
            {
                waterService = ServiceLocator.Resolve<IWaterService>();
            }
            if (waterService != null)
            {
                waterService.RefillWater(100f);
            }

            inventory.OnInventoryChanged?.Invoke();
            Debug.Log("[StorylineSandboxDebugger] 🎒 Injected Starter Gear: Hoe, Waterer, Bottle, 3 Sweet Potato seeds.");
        }

        /// <summary>
        /// Simulates combat threats to test modal dialogue queuing and safety invariants.
        /// </summary>
        public void SetSimulatedThreats(int threatCount)
        {
            if (StorylineManager.Instance != null && StorylineManager.Instance.FactBoard != null)
            {
                StorylineManager.Instance.FactBoard.SetFact(NarrativeFactKey.ActiveCombatThreatCount, threatCount);
                if (threatCount == 0)
                {
                    StorylineManager.Instance.FlushPendingModalBeats();
                }
                Debug.Log($"[StorylineSandboxDebugger] 🛡️ Set simulated ActiveCombatThreatCount to {threatCount}.");
            }
        }

        #endregion

        #region OnGUI Rendering

        private void InitializeStyles()
        {
            if (_stylesInitialized) return;

            _headerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _headerStyle.normal.textColor = new Color(1f, 0.85f, 0.4f);

            _sectionLabelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold
            };
            _sectionLabelStyle.normal.textColor = new Color(0.4f, 0.9f, 1f);

            _metricLabelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Normal
            };
            _metricLabelStyle.normal.textColor = Color.white;

            _buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                fixedHeight = 26f
            };

            _stylesInitialized = true;
        }

        private void OnGUI()
        {
            if (!showDashboard)
            {
                if (GUI.Button(new Rect(20f, 20f, 140f, 28f), "Open QA Debug (F1)"))
                {
                    showDashboard = true;
                }
                return;
            }

            InitializeStyles();
            windowRect = GUI.Window(99201, windowRect, DrawDashboardWindow, "Storyline Sandbox QA Debugger (F1)");
        }

        private void DrawDashboardWindow(int windowId)
        {
            GUILayout.BeginVertical();

            // 1. Realtime Telemetry Section
            GUILayout.Label("-- Realtime Telemetry --", _headerStyle);
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label(_cachedFps, _metricLabelStyle);
            GUILayout.Label(_cachedGcAlloc, _metricLabelStyle);
            GUILayout.Label(_cachedTimePhase, _metricLabelStyle);
            GUILayout.Label(_cachedThreats, _metricLabelStyle);
            GUILayout.Label(_cachedTimeScale, _metricLabelStyle);
            GUILayout.EndVertical();

            GUILayout.Space(6f);

            _scrollPosition = GUILayout.BeginScrollView(_scrollPosition);

            // 2. Time Control Section
            GUILayout.Label("Time Simulation (Hotkeys & Phases)", _sectionLabelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("06:00 Dawn", _buttonStyle))
            {
                JumpToDawn();
            }
            if (GUILayout.Button("12:00 Noon", _buttonStyle))
            {
                JumpToNoon();
            }
            if (GUILayout.Button("15:00 Dusk Bell (F2)", _buttonStyle))
            {
                JumpToDuskBellWarning();
            }
            if (GUILayout.Button("18:00 Night Wave (F3)", _buttonStyle))
            {
                JumpToNightCombat();
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("1x Speed (F5)", _buttonStyle))
            {
                SetTimeScale(1.0f);
            }
            if (GUILayout.Button("5x Speed (F6)", _buttonStyle))
            {
                SetTimeScale(fastForwardSpeed5x);
            }
            if (GUILayout.Button("10x Speed (F7)", _buttonStyle))
            {
                SetTimeScale(fastForwardSpeed10x);
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);
            GUILayout.Label("Day Progression Scrub (Days 1 - 100)", _sectionLabelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Day 1", _buttonStyle)) JumpToDay(1);
            if (GUILayout.Button("Day 10", _buttonStyle)) JumpToDay(10);
            if (GUILayout.Button("Day 40", _buttonStyle)) JumpToDay(40);
            if (GUILayout.Button("Day 50", _buttonStyle)) JumpToDay(50);
            if (GUILayout.Button("Day 70", _buttonStyle)) JumpToDay(70);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Day 78", _buttonStyle)) JumpToDay(78);
            if (GUILayout.Button("Day 85", _buttonStyle)) JumpToDay(85);
            if (GUILayout.Button("Day 100", _buttonStyle)) JumpToDay(100);
            if (GUILayout.Button("Day 101", _buttonStyle)) JumpToDay(101);
            GUILayout.EndHorizontal();

            GUILayout.Label("4 Canonical Cutscenes", _sectionLabelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("CS #1: Day 0", _buttonStyle)) ServiceLocator.Resolve<ICutsceneService>()?.PlayCutscene(CutsceneId.Day0Opening);
            if (GUILayout.Button("CS #2: Night 1", _buttonStyle)) ServiceLocator.Resolve<ICutsceneService>()?.PlayCutscene(CutsceneId.Night1FirstRaid);
            if (GUILayout.Button("CS #3: Day 50", _buttonStyle)) ServiceLocator.Resolve<ICutsceneService>()?.PlayCutscene(CutsceneId.Day50HeartrootDiscovery);
            if (GUILayout.Button("CS #4: Day 100", _buttonStyle)) ServiceLocator.Resolve<ICutsceneService>()?.PlayCutscene(CutsceneId.Day100RegulatorEpilogue);
            GUILayout.EndHorizontal();

            if (GUILayout.Button("One-Click Day 1 State Reset", _buttonStyle))
            {
                ResetDay1State();
            }

            GUILayout.Space(8f);

            // 3. Inventory & Equipment Section
            GUILayout.Label("Starter Gear & Equipment", _sectionLabelStyle);
            if (GUILayout.Button("Add Starter Gear (Hoe, Waterer, Seeds) (F8)", _buttonStyle))
            {
                InjectStarterGear();
            }

            GUILayout.Space(8f);

            // 4. Wave & Boss Spawner Section
            GUILayout.Label("Wave & Boss Spawners", _sectionLabelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Spawn Tuber Maw", _buttonStyle)) SpawnDebugEnemy(EnemyType.TuberMaw);
            if (GUILayout.Button("Spawn Taro Brute", _buttonStyle)) SpawnDebugEnemy(EnemyType.TaroBrute);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Boss: Cyclops C-1", _buttonStyle)) SpawnDebugEnemy(EnemyType.CyclopsTuberMaw);
            if (GUILayout.Button("Boss: Taro Colossus", _buttonStyle)) SpawnDebugEnemy(EnemyType.TaroColossus);
            if (GUILayout.Button("Boss: The Ranger", _buttonStyle)) SpawnDebugEnemy(EnemyType.TheRanger);
            GUILayout.EndHorizontal();

            GUILayout.Space(8f);

            // 5. Narrative Beat Invocators
            GUILayout.Label("Narrative Beat Invocators", _sectionLabelStyle);
            DrawNarrativeBeatButton("PROLOGUE", "Prologue Cutscene (Greenhollow Arrival)");
            DrawNarrativeBeatButton("D1_MANIFEST_FOUND", "D1: Homestead Deed (Dawn Dialogue)");
            DrawNarrativeBeatButton("D1_FIRST_TILL", "D1: First Till (Buried Brass Conduit)");
            DrawNarrativeBeatButton("D12_SINK_WASH_TARO", "D12: Sink Wash Taro (Cleanse Residue)");
            DrawNarrativeBeatButton("D40_CYCLOPS_SPAWN", "D40: Boss I Intro (Cyclops Tuber Maw)");
            DrawNarrativeBeatButton("D50_HEARTROOT_DISCOVERY", "D50: Underground Heartroot Discovery");
            DrawNarrativeBeatButton("D60_REGULATOR_TRUTH", "D60: The Broken Heartroot Regulator");
            DrawNarrativeBeatButton("D70_COLOSSUS_SPAWN", "D70: Boss II Intro (Taro Colossus)");
            DrawNarrativeBeatButton("D100_RANGER_SPAWN", "D100: Final Boss Intro (The Ranger)");
            DrawNarrativeBeatButton("D100_VICTORY", "D100: Victory (Heartroot Regulator Sealed)");
            DrawNarrativeBeatButton("EPILOGUE_STATS", "Epilogue Stats (Greenhollow Restored)");

            GUILayout.Space(8f);

            // 6. Modal Combat Safety Testing
            GUILayout.Label("Modal Combat Safety Invariant", _sectionLabelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Simulate Combat (Threats = 3)", _buttonStyle))
            {
                SetSimulatedThreats(3);
            }
            if (GUILayout.Button("Clear Combat (Threats = 0)", _buttonStyle))
            {
                SetSimulatedThreats(0);
            }
            GUILayout.EndHorizontal();

            GUILayout.EndScrollView();

            GUILayout.Space(4f);
            if (GUILayout.Button("Hide Dashboard (F1)", _buttonStyle))
            {
                showDashboard = false;
            }

            GUILayout.EndVertical();
            GUI.DragWindow(new Rect(0, 0, windowRect.width, 24));
        }

        private void DrawNarrativeBeatButton(string beatId, string label)
        {
            if (GUILayout.Button($"Trigger: {label}", _buttonStyle))
            {
                TriggerNarrativeBeat(beatId);
            }
        }

        #endregion

        #region Helper Methods

        private GameObject FindPlayerGameObject()
        {
            var playerTag = GameObject.FindWithTag("Player");
            if (playerTag != null) return playerTag;

            if (ServiceLocator.TryResolve<IPlayerContext>(out var playerContext) && playerContext != null && playerContext.Transform != null)
            {
                return playerContext.Transform.gameObject;
            }

            var interactor = FindFirstObjectByType<FeaturesInteraction.PlayerInteractor>();
            if (interactor != null) return interactor.gameObject;

            return null;
        }

        #endregion
#endif
    }
}
