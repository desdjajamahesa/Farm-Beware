using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;
using FeaturesEconomy;
using FeaturesFarming;
using FeaturesKitchen;
using FeaturesWardrobe;
using FeaturesInteraction;
using FarmBeware.Core.Runtime;

namespace FeaturesSaveSystem
{
    /// <summary>
    /// Modular Multi-Slot Save & Load Manager for Farm Beware.
    /// Manages custom save names, fast manifest index caching, atomic file writes,
    /// input sanitization, and graceful corrupt-save recovery.
    /// </summary>
    public partial class SaveSystemManager : MonoBehaviour
    {
        private static SaveSystemManager instance;
        private static bool isQuitting = false;
        public static bool HasInstance => instance != null && (!isQuitting || !Application.isPlaying);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            instance = null;
            isQuitting = false;
            PendingSaveIdToLoad = null;
            PendingCheckpointRestore = false;
        }

        public static SaveSystemManager Instance
        {
            get
            {
                if (!Application.isPlaying) isQuitting = false;
                if (isQuitting) return null;

                if (instance == null)
                {
                    instance = FindFirstObjectByType<SaveSystemManager>(FindObjectsInactive.Include);
                    if (instance == null && Application.isPlaying && !isQuitting)
                    {
                        var go = new GameObject("SaveSystemManager");
                        instance = go.AddComponent<SaveSystemManager>();
                    }
                }
                return instance;
            }
            private set => instance = value;
        }

        public event Action OnSaveListChanged;
        public event Action<GameSaveData> OnSaveCompleted;
        public event Action<GameSaveData> OnLoadCompleted;

        public static string SavesDirectory
        {
            get
            {
#if UNITY_EDITOR
                return Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Saves");
#else
                return Path.Combine(Application.persistentDataPath, "Saves");
#endif
            }
        }
        public static string ManifestFilePath => Path.Combine(SavesDirectory, "saves_manifest.json");

        private SaveManifest cachedManifest = new SaveManifest();
        private bool isManifestLoaded = false;
        private string _sessionCheckpointJson = null;
        private bool _isRestoringCheckpoint = false;

        public bool HasSessionCheckpoint => !string.IsNullOrEmpty(_sessionCheckpointJson);
        public static string PendingSaveIdToLoad { get; set; } = null;
        public static bool PendingCheckpointRestore { get; set; } = false;
        public static bool IsPendingNewGameIntroCutscene
        {
            get => GameSessionState.IsPendingNewGameIntroCutscene;
            set => GameSessionState.IsPendingNewGameIntroCutscene = value;
        }

        private void OnEnable()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += HandleSceneLoaded;
            FeaturesTime.DayNightTimeManager.OnAnyDayTransitioned -= HandleDayTransitionedForCheckpoint;
            FeaturesTime.DayNightTimeManager.OnAnyDayTransitioned += HandleDayTransitionedForCheckpoint;
        }

        private void OnDisable()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= HandleSceneLoaded;
            FeaturesTime.DayNightTimeManager.OnAnyDayTransitioned -= HandleDayTransitionedForCheckpoint;
            ClearStateCaptureCaches();
        }

        private void HandleDayTransitionedForCheckpoint(int newDay)
        {
            if (!Application.isPlaying || newDay < 1 || _isRestoringCheckpoint || PendingCheckpointRestore || IsPendingNewGameIntroCutscene)
            {
                return;
            }
            if (SceneNames.IsGameplayScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name))
            {
                StartCoroutine(RoutineCaptureMorningCheckpoint());
            }
        }

        private System.Collections.IEnumerator RoutineCaptureMorningCheckpoint()
        {
            yield return new WaitForEndOfFrame();
            if (!_isRestoringCheckpoint && !PendingCheckpointRestore && !IsPendingNewGameIntroCutscene)
            {
                CaptureSessionCheckpoint();
            }
        }

        private void HandleSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            ClearStateCaptureCaches();
            if (SceneNames.IsGameplayScene(scene.name))
            {
                if (PendingCheckpointRestore)
                {
                    PendingCheckpointRestore = false;
                    PendingSaveIdToLoad = null;
                    IsPendingNewGameIntroCutscene = false;
                    StartCoroutine(RoutineApplyPendingCheckpoint());
                }
                else if (!string.IsNullOrEmpty(PendingSaveIdToLoad))
                {
                    string saveToLoad = PendingSaveIdToLoad;
                    PendingSaveIdToLoad = null;
                    IsPendingNewGameIntroCutscene = false;
                    StartCoroutine(RoutineApplyPendingLoad(saveToLoad));
                }
                else if (IsPendingNewGameIntroCutscene)
                {
                    // Synchronously set Day 0 BEFORE Start() runs on any scene components
                    if (FeaturesTime.DayNightTimeManager.Instance != null)
                    {
                        FeaturesTime.DayNightTimeManager.Instance.SetDayAndTime(0, 16.0f);
                        FeaturesTime.DayNightTimeManager.Instance.SetPaused(true);
                    }
                    if (TimeManager.Instance != null)
                    {
                        TimeManager.Instance.SetTimeState(0, TimeManager.DayPhase.Day, false, notifyPhaseChanged: false, notifyDayChanged: false);
                    }

                    StartCoroutine(RoutineApplyNewGameInitialization());
                }
            }
        }

        private System.Collections.IEnumerator RoutineApplyPendingLoad(string saveId)
        {
            yield return new WaitForEndOfFrame();
            bool success = LoadSave(saveId, out string msg);
            Debug.Log($"[SaveSystemManager] Auto-applied pending save on scene start: '{saveId}' - Success: {success}, {msg}");
        }

        private System.Collections.IEnumerator RoutineApplyPendingCheckpoint()
        {
            yield return new WaitForEndOfFrame();

            if (string.IsNullOrEmpty(_sessionCheckpointJson))
            {
                yield break;
            }

            _isRestoringCheckpoint = true;
            try
            {
                var checkpointData = JsonUtility.FromJson<GameSaveData>(_sessionCheckpointJson);
                if (checkpointData != null)
                {
                    ApplyLoadedGameState(checkpointData);
                    UIModalHelper.ClearAllPauseLocks();
                    UIModalHelper.ClearAllPauseMenuBlocks();
                    Time.timeScale = 1f;
                    OnLoadCompleted?.Invoke(checkpointData);
                    Debug.Log($"[SaveSystemManager] Session checkpoint restored cleanly (Day {checkpointData.currentDay}).");
                }
            }
            finally
            {
                _isRestoringCheckpoint = false;
            }
        }

        private System.Collections.IEnumerator RoutineApplyNewGameInitialization()
        {
            yield return new WaitForEndOfFrame();

            // 1. Confirm Day 0 (Arrival Day)
            if (FeaturesTime.DayNightTimeManager.Instance != null)
            {
                FeaturesTime.DayNightTimeManager.Instance.SetDayAndTime(0, 16.0f);
                FeaturesTime.DayNightTimeManager.Instance.SetPaused(true);
            }
            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.SetTimeState(0, TimeManager.DayPhase.Day, false, notifyPhaseChanged: false, notifyDayChanged: false);
            }

            ResetSessionNarrativeAndAchievements();

            ResetWorldStationsAndBuffs();

            // 2. Play Opening Cutscene or Fallback Position
            var cutscene = ServiceLocator.Resolve<ICutsceneService>();
            if (cutscene == null)
            {
                foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (mb is ICutsceneService cs)
                    {
                        cutscene = cs;
                        break;
                    }
                }
            }

            if (cutscene != null)
            {
                if (!cutscene.IsCutscenePlaying)
                {
                    cutscene.PlayOpeningCutscene();
                }
            }
            else
            {
                // Fallback: If no cutscene service exists, teleport player outside gate facing south
                Vector3 gateSpawn = new Vector3(20.40f, 0.04f, 52.00f);
                Quaternion gateRot = Quaternion.Euler(0f, 180f, 0f);

                var playerCtx = ServiceLocator.Resolve<IPlayerContext>();
                if (playerCtx != null)
                {
                    playerCtx.Teleport(gateSpawn, gateRot);
                }
                else
                {
                    var player = Core.SaveContributorContext.FindPlayerGameObject();
                    if (player != null)
                    {
                        var rb = player.GetComponent<Rigidbody>();
                        if (rb != null)
                        {
                            rb.linearVelocity = Vector3.zero;
                            rb.angularVelocity = Vector3.zero;
                            rb.position = gateSpawn;
                            rb.rotation = gateRot;
                        }
                        player.transform.position = gateSpawn;
                        player.transform.rotation = gateRot;
                        Physics.SyncTransforms();
                    }
                }
                Debug.LogWarning("[SaveSystemManager] ICutsceneService not found in scene. Opening cutscene skipped, player spawned at gate.");
            }

            IsPendingNewGameIntroCutscene = false;
            CaptureSessionCheckpoint();
            Debug.Log("[SaveSystemManager] Initialized fresh New Game session on Day 0 outside homestead gate.");
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            isQuitting = false;
            instance = this;
            if (Application.isPlaying)
                DontDestroyOnLoad(gameObject);

            EnsureDirectory();
            LoadManifest();
        }

        private void OnApplicationQuit()
        {
            isQuitting = true;
        }

        private void OnDestroy()
        {
            ClearStateCaptureCaches();
            if (instance == this)
            {
                instance = null;
            }
        }

        private void EnsureDirectory()
        {
            if (!Directory.Exists(SavesDirectory))
            {
                Directory.CreateDirectory(SavesDirectory);
            }

            // Auto-migrate legacy saves if SavesDirectory is newly created or missing them
            try
            {
#if UNITY_EDITOR
                string legacyPath = Path.Combine(Application.persistentDataPath, "Saves");
#else
                string legacyPath = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Saves");
#endif
                if (Directory.Exists(legacyPath) && !string.Equals(Path.GetFullPath(legacyPath), Path.GetFullPath(SavesDirectory), StringComparison.OrdinalIgnoreCase))
                {
                    var legacyFiles = Directory.GetFiles(legacyPath, "*.json");
                    foreach (var file in legacyFiles)
                    {
                        string destFile = Path.Combine(SavesDirectory, Path.GetFileName(file));
                        if (!File.Exists(destFile))
                        {
                            File.Copy(file, destFile);
                            Debug.Log($"[SaveSystemManager] Auto-migrated save file from legacy path: {Path.GetFileName(file)}");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveSystemManager] Legacy saves migration warning: {ex.Message}");
            }
        }

        #region Name Validation & Sanitization

        /// <summary>
        /// Sanitizes player input: removes illegal filesystem characters, trims whitespace,
        /// bounds length between 3 and 25 characters, and applies auto-naming fallback if empty.
        /// </summary>
        public static string SanitizeSaveName(string rawName)
        {
            if (string.IsNullOrWhiteSpace(rawName))
            {
                return GenerateDefaultSaveName();
            }

            // Remove invalid filesystem characters: \ / : * ? " < > | and control characters
            string clean = Regex.Replace(rawName, @"[\\/:*?""<>|\a\b\e\f\n\r\t\v\0]", "");
            clean = clean.Trim();

            // Truncate to max 25 characters
            if (clean.Length > 25)
            {
                clean = clean.Substring(0, 25).Trim();
            }

            // If stripped down to less than 3 characters, use default naming fallback
            if (clean.Length < 3)
            {
                return GenerateDefaultSaveName();
            }

            return clean;
        }

        public static string GenerateDefaultSaveName()
        {
            return $"Save_{DateTime.Now:yyyyMMdd_HHmmss}";
        }

        #endregion

        #region Manifest Management

        public void LoadManifest()
        {
            EnsureDirectory();

            if (File.Exists(ManifestFilePath))
            {
                try
                {
                    string json = File.ReadAllText(ManifestFilePath);
                    cachedManifest = JsonUtility.FromJson<SaveManifest>(json);
                    if (cachedManifest == null || cachedManifest.slots == null)
                    {
                        cachedManifest = new SaveManifest();
                        RebuildManifestFromDisk();
                    }
                    else
                    {
                        // Clean up any missing files
                        bool changed = false;
                        for (int i = cachedManifest.slots.Count - 1; i >= 0; i--)
                        {
                            if (!TryResolveSafeSavePath(cachedManifest.slots[i].fileName, out string fPath) || !File.Exists(fPath))
                            {
                                cachedManifest.slots.RemoveAt(i);
                                changed = true;
                            }
                        }
                        if (changed) SaveManifestToDisk();
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[SaveSystemManager] Failed to read manifest, rebuilding from disk: {ex.Message}");
                    RebuildManifestFromDisk();
                }
            }
            else
            {
                RebuildManifestFromDisk();
            }

            isManifestLoaded = true;
        }

        public void SaveManifestToDisk()
        {
            EnsureDirectory();
            try
            {
                string json = JsonUtility.ToJson(cachedManifest, true);
                WriteAtomicFile(ManifestFilePath, json);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveSystemManager] Failed to write manifest: {ex.Message}");
            }
        }

        public void RebuildManifestFromDisk()
        {
            EnsureDirectory();
            cachedManifest = new SaveManifest();

            var files = Directory.GetFiles(SavesDirectory, "*.json");
            foreach (var file in files)
            {
                string fName = Path.GetFileName(file);
                if (fName.Equals("saves_manifest.json", StringComparison.OrdinalIgnoreCase) ||
                    fName.Equals("wardrobeSave.json", StringComparison.OrdinalIgnoreCase))
                    continue;

                try
                {
                    string json = File.ReadAllText(file);
                    var data = JsonUtility.FromJson<GameSaveData>(json);
                    if (data != null && data.metadata != null)
                    {
                        if (string.IsNullOrEmpty(data.metadata.saveId))
                            data.metadata.saveId = Path.GetFileNameWithoutExtension(file);

                        data.metadata.fileName = fName;
                        data.metadata.fileSizeBytes = new FileInfo(file).Length;
                        cachedManifest.slots.Add(data.metadata);
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[SaveSystemManager] Skipped corrupted save file during manifest rebuild: {fName} - {ex.Message}");
                }
            }

            SaveManifestToDisk();
        }

        public List<SaveMetadata> GetSaveList()
        {
            if (!isManifestLoaded) LoadManifest();

            // Sort newest first
            cachedManifest.slots.Sort((a, b) => string.Compare(b.timestamp, a.timestamp, StringComparison.Ordinal));
            return new List<SaveMetadata>(cachedManifest.slots);
        }

        public string GetLastPlayedSaveId()
        {
            if (!isManifestLoaded) LoadManifest();
            if (!string.IsNullOrEmpty(cachedManifest.lastPlayedSaveId))
            {
                var meta = GetMetadataById(cachedManifest.lastPlayedSaveId);
                if (meta != null && TryResolveSafeSavePath(meta.fileName, out string lastFilePath) && File.Exists(lastFilePath))
                    return cachedManifest.lastPlayedSaveId;
            }

            var list = GetSaveList();
            if (list != null && list.Count > 0)
            {
                return list[0].saveId;
            }

            return null;
        }

        public void SetLastPlayedSaveId(string saveId)
        {
            if (!isManifestLoaded) LoadManifest();
            cachedManifest.lastPlayedSaveId = saveId;
            SaveManifestToDisk();
        }

        public SaveMetadata GetMetadataById(string saveId)
        {
            if (string.IsNullOrEmpty(saveId)) return null;
            if (!isManifestLoaded) LoadManifest();

            var meta = cachedManifest.slots.Find(s =>
                s.saveId == saveId ||
                (!string.IsNullOrEmpty(s.fileName) && s.fileName.Equals(saveId, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrEmpty(s.fileName) && Path.GetFileNameWithoutExtension(s.fileName).Equals(saveId, StringComparison.OrdinalIgnoreCase))
            );

            if (meta == null)
            {
                // Try disk recovery if file exists directly inside SavesDirectory
                string rawCandidate = saveId.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? saveId : $"{saveId}.json";
                if (TryResolveSafeSavePath(rawCandidate, out string candidate) && File.Exists(candidate))
                {
                    RebuildManifestFromDisk();
                    string safeFileName = Path.GetFileName(candidate);
                    meta = cachedManifest.slots.Find(s =>
                        s.saveId == saveId ||
                        (!string.IsNullOrEmpty(s.fileName) && s.fileName.Equals(safeFileName, StringComparison.OrdinalIgnoreCase))
                    );
                }
            }

            return meta;
        }

        #endregion

        #region Path Safety & Atomic File Operations

        /// <summary>
        /// Validates and resolves a save file name strictly inside <see cref="SavesDirectory"/>,
        /// blocking path traversal segments, directory separators, rooted paths, and illegal characters.
        /// </summary>
        internal static bool TryResolveSafeSavePath(string fileNameOrId, out string fullPath)
        {
            fullPath = null;
            if (string.IsNullOrWhiteSpace(fileNameOrId))
            {
                return false;
            }

            string trimmed = fileNameOrId.Trim();
            if (trimmed.Contains("..") ||
                trimmed.IndexOf(Path.DirectorySeparatorChar) >= 0 ||
                trimmed.IndexOf(Path.AltDirectorySeparatorChar) >= 0 ||
                Path.IsPathRooted(trimmed) ||
                trimmed.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                return false;
            }

            string fileNameOnly = Path.GetFileName(trimmed);
            if (!string.Equals(fileNameOnly, trimmed, StringComparison.Ordinal))
            {
                return false;
            }

            try
            {
                string rootFull = Path.GetFullPath(SavesDirectory);
                if (!rootFull.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal))
                {
                    rootFull += Path.DirectorySeparatorChar;
                }

                string combinedFull = Path.GetFullPath(Path.Combine(rootFull, fileNameOnly));
                if (!combinedFull.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                fullPath = combinedFull;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// Writes data safely using a temporary file and atomic <see cref="File.Replace"/> with a `.bak` rollback file.
        /// </summary>
        private static void WriteAtomicFile(string targetPath, string content)
        {
            string tempPath = targetPath + ".tmp";
            string backupPath = targetPath + ".bak";
            File.WriteAllText(tempPath, content);
            if (File.Exists(targetPath))
            {
                File.Replace(tempPath, targetPath, backupPath, ignoreMetadataErrors: true);
            }
            else
            {
                File.Move(tempPath, targetPath);
            }
        }

        private static GameSaveData TryReadValidSaveFile(string path, out string json)
        {
            json = null;
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                return null;
            }

            try
            {
                json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json))
                {
                    return null;
                }

                return JsonUtility.FromJson<GameSaveData>(json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveSystemManager] Failed to parse save candidate '{path}': {ex.Message}");
                return null;
            }
        }

        private static GameSaveData LoadWithFallbackRecovery(string filePath, out string recoveredSourcePath)
        {
            recoveredSourcePath = null;

            // 1. Primary save file
            var primary = TryReadValidSaveFile(filePath, out _);
            if (primary != null)
            {
                recoveredSourcePath = filePath;
                return primary;
            }

            // 2. Fallback order: .tmp then .bak
            string[] fallbacks = { filePath + ".tmp", filePath + ".bak" };
            for (int i = 0; i < fallbacks.Length; i++)
            {
                string fbPath = fallbacks[i];
                var recovered = TryReadValidSaveFile(fbPath, out string fbJson);
                if (recovered != null)
                {
                    try
                    {
                        WriteAtomicFile(filePath, fbJson);
                        Debug.LogWarning($"[SaveSystemManager] Recovered corrupted/missing save '{filePath}' from '{fbPath}'.");
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning($"[SaveSystemManager] Loaded backup '{fbPath}' but failed to rewrite primary '{filePath}': {ex.Message}");
                    }
                    recoveredSourcePath = fbPath;
                    return recovered;
                }
            }

            return null;
        }

        private static void DeleteSidecarFiles(string filePath)
        {
            string[] sidecars = { filePath + ".tmp", filePath + ".bak" };
            for (int i = 0; i < sidecars.Length; i++)
            {
                if (File.Exists(sidecars[i]))
                {
                    File.Delete(sidecars[i]);
                }
            }
        }

        #endregion

        #region Save / Overwrite / Load / Delete API

        public static bool IsNightCombatActive()
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "MainMenuScene") return false;
            var timeService = FarmBeware.Core.Runtime.ServiceLocator.Resolve<FarmBeware.Core.Runtime.ITimeService>();
            if (timeService != null && timeService.IsNight && !timeService.IsNightEncounterCleared)
            {
                return true;
            }
            if (FeaturesCombat.NightBrawlManager.Instance != null && FeaturesCombat.NightBrawlManager.Instance.IsNightBrawlActive)
            {
                return true;
            }
            return false;
        }

        /// <summary>
        /// Creates a brand new save slot with a custom player name.
        /// </summary>
        public bool CreateNewSave(string customName, out string statusMessage)
        {
            if (IsNightCombatActive())
            {
                statusMessage = "Cannot save during Night Brawl! Clear all waves first.";
                ShowNotification("[Warning] Cannot save during Night Brawl! Clear all waves first.", new Color(1f, 0.4f, 0.4f));
                return false;
            }

            EnsureDirectory();

            string safeDisplayName = SanitizeSaveName(customName);
            string saveId = "save_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            string fileName = $"{saveId}.json";
            if (!TryResolveSafeSavePath(fileName, out string filePath))
            {
                statusMessage = "Invalid save file path.";
                return false;
            }

            try
            {
                var data = CaptureCurrentGameState();
                data.metadata = new SaveMetadata
                {
                    saveId = saveId,
                    displayName = safeDisplayName,
                    fileName = fileName,
                    timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                    formattedDate = DateTime.Now.ToString("dd MMM yyyy, HH:mm"),
                    dayNumber = data.currentDay,
                    phaseName = data.currentPhase == 1 ? "Night" : "Day",
                    gold = data.gold,
                    currentHealth = data.health,
                    maxHealth = 100,
                    locationName = GetCurrentPlayerLocationName()
                };

                string json = JsonUtility.ToJson(data, true);
                WriteAtomicFile(filePath, json);

                data.metadata.fileSizeBytes = new FileInfo(filePath).Length;

                cachedManifest.slots.Add(data.metadata);
                cachedManifest.lastPlayedSaveId = saveId;
                SaveManifestToDisk();

                statusMessage = $"Game Saved as '{safeDisplayName}'!";
                Debug.Log($"[SaveSystemManager] New save created successfully: {filePath}");

                ShowNotification($"[Saved] '{safeDisplayName}' (Day {data.currentDay})", new Color(0.35f, 0.95f, 0.45f));
                OnSaveCompleted?.Invoke(data);
                OnSaveListChanged?.Invoke();
                return true;
            }
            catch (Exception ex)
            {
                statusMessage = $"Failed to Save: {ex.Message}";
                Debug.LogError($"[SaveSystemManager] Save creation failed: {ex}");
                ShowNotification("[Failed] Save Game Failed!", new Color(1f, 0.35f, 0.35f));
                return false;
            }
        }

        /// <summary>
        /// Overwrites an existing save slot while keeping or updating its name.
        /// </summary>
        public bool OverwriteSave(string saveId, out string statusMessage, string updatedName = null)
        {
            if (IsNightCombatActive())
            {
                statusMessage = "Cannot save during Night Brawl! Clear all waves first.";
                ShowNotification("[Warning] Cannot save during Night Brawl! Clear all waves first.", new Color(1f, 0.4f, 0.4f));
                return false;
            }

            EnsureDirectory();

            var existingMeta = GetMetadataById(saveId);
            if (existingMeta == null)
            {
                statusMessage = "Save slot not found to overwrite.";
                return false;
            }

            if (!TryResolveSafeSavePath(existingMeta.fileName, out string filePath))
            {
                statusMessage = "Invalid save file path.";
                return false;
            }

            try
            {
                var data = CaptureCurrentGameState();

                string displayName = !string.IsNullOrWhiteSpace(updatedName)
                    ? SanitizeSaveName(updatedName)
                    : existingMeta.displayName;

                data.metadata = new SaveMetadata
                {
                    saveId = existingMeta.saveId,
                    displayName = displayName,
                    fileName = existingMeta.fileName,
                    timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                    formattedDate = DateTime.Now.ToString("dd MMM yyyy, HH:mm"),
                    dayNumber = data.currentDay,
                    phaseName = data.currentPhase == 1 ? "Night" : "Day",
                    gold = data.gold,
                    currentHealth = data.health,
                    maxHealth = 100,
                    locationName = GetCurrentPlayerLocationName()
                };

                string json = JsonUtility.ToJson(data, true);
                WriteAtomicFile(filePath, json);

                data.metadata.fileSizeBytes = new FileInfo(filePath).Length;

                // Replace in manifest
                int idx = cachedManifest.slots.FindIndex(s => s.saveId == saveId);
                if (idx >= 0)
                {
                    cachedManifest.slots[idx] = data.metadata;
                }
                cachedManifest.lastPlayedSaveId = saveId;
                SaveManifestToDisk();

                statusMessage = $"Overwrote '{displayName}'!";
                Debug.Log($"[SaveSystemManager] Save overwritten successfully: {filePath}");

                ShowNotification($"[Overwrote] '{displayName}'", new Color(0.35f, 0.95f, 0.45f));
                OnSaveCompleted?.Invoke(data);
                OnSaveListChanged?.Invoke();
                return true;
            }
            catch (Exception ex)
            {
                statusMessage = $"Overwrite Failed: {ex.Message}";
                Debug.LogError($"[SaveSystemManager] Overwrite error: {ex}");
                ShowNotification("[Failed] Overwrite Failed!", new Color(1f, 0.35f, 0.35f));
                return false;
            }
        }

        /// <summary>
        /// Loads an existing save slot and applies all restored game variables.
        /// </summary>
        public bool LoadSave(string saveId, out string statusMessage)
        {
            if (IsNightCombatActive())
            {
                statusMessage = "Cannot load during Night Brawl! Clear all waves first.";
                ShowNotification("[Warning] Cannot load during Night Brawl! Clear all waves first.", new Color(1f, 0.4f, 0.4f));
                return false;
            }

            var meta = GetMetadataById(saveId);
            if (meta == null)
            {
                // Try finding save file directly inside SavesDirectory
                string rawDirect = !string.IsNullOrEmpty(saveId) && saveId.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
                    ? saveId
                    : $"{saveId}.json";
                if (TryResolveSafeSavePath(rawDirect, out string directFile) && File.Exists(directFile))
                {
                    RebuildManifestFromDisk();
                    meta = GetMetadataById(saveId);
                }
            }

            if (meta == null)
            {
                statusMessage = "Save slot record not found!";
                ShowNotification("[Warning] Save slot record not found!", new Color(1f, 0.65f, 0.25f));
                return false;
            }

            if (!TryResolveSafeSavePath(meta.fileName, out string filePath))
            {
                statusMessage = "Invalid save file path!";
                ShowNotification("[Error] Invalid Save Path!", new Color(1f, 0.35f, 0.35f));
                return false;
            }

            try
            {
                var data = LoadWithFallbackRecovery(filePath, out string loadedSource);
                if (data == null)
                {
                    bool primaryExists = File.Exists(filePath);
                    statusMessage = primaryExists ? "Save data is corrupted." : "Save file is missing on disk!";
                    ShowNotification(primaryExists ? "[Error] Corrupt Save Data!" : "[Error] Save file missing on disk!", new Color(1f, 0.35f, 0.35f));
                    if (!primaryExists && !File.Exists(filePath + ".tmp") && !File.Exists(filePath + ".bak"))
                    {
                        cachedManifest.slots.Remove(meta);
                        SaveManifestToDisk();
                        OnSaveListChanged?.Invoke();
                    }
                    return false;
                }

                ApplyLoadedGameState(data);

                // Ensure normal time scale after loading (e.g. from pause or death screen)
                UIModalHelper.ClearAllPauseLocks();

                cachedManifest.lastPlayedSaveId = saveId;
                SaveManifestToDisk();

                statusMessage = $"Loaded '{meta.displayName}'!";
                Debug.Log($"[SaveSystemManager] Game loaded from {loadedSource}");

                ShowNotification($"[Loaded] '{meta.displayName}' (Day {data.currentDay})", new Color(0.35f, 0.85f, 1f));
                CaptureSessionCheckpoint();
                OnLoadCompleted?.Invoke(data);
                return true;
            }
            catch (Exception ex)
            {
                statusMessage = $"Load Failed: {ex.Message}";
                Debug.LogError($"[SaveSystemManager] Error while loading {filePath}: {ex}");
                ShowNotification("[Error] Error Loading Save!", new Color(1f, 0.35f, 0.35f));
                return false;
            }
        }

        /// <summary>
        /// Deletes a save slot and its file from disk (including `.tmp` and `.bak` sidecar files).
        /// </summary>
        public bool DeleteSave(string saveId, out string statusMessage)
        {
            var meta = GetMetadataById(saveId);
            if (meta == null)
            {
                statusMessage = "Save slot not found.";
                return false;
            }

            if (!TryResolveSafeSavePath(meta.fileName, out string filePath))
            {
                statusMessage = "Invalid save file path.";
                return false;
            }

            try
            {
                if (File.Exists(filePath))
                {
                    File.Delete(filePath);
                }
                DeleteSidecarFiles(filePath);

                cachedManifest.slots.Remove(meta);
                if (cachedManifest.lastPlayedSaveId == saveId)
                    cachedManifest.lastPlayedSaveId = null;

                SaveManifestToDisk();

                statusMessage = $"Deleted '{meta.displayName}'!";
                ShowNotification($"[Deleted] '{meta.displayName}'", new Color(0.85f, 0.4f, 0.4f));
                OnSaveListChanged?.Invoke();
                return true;
            }
            catch (Exception ex)
            {
                statusMessage = $"Failed to delete save: {ex.Message}";
                Debug.LogError($"[SaveSystemManager] Error deleting {filePath}: {ex}");
                return false;
            }
        }

        /// <summary>
        /// Captures an immutable deep-copy JSON snapshot of the current session state as the active checkpoint.
        /// Called strictly after New Game init, after Load Save, and at the start of a new morning (Day >= 1).
        /// </summary>
        public void CaptureSessionCheckpoint()
        {
            if (_isRestoringCheckpoint) return;

            var snapshot = CaptureCurrentGameState();
            if (snapshot != null)
            {
                _sessionCheckpointJson = JsonUtility.ToJson(snapshot, prettyPrint: false);
            }
        }

        public void ClearSessionCheckpoint()
        {
            _sessionCheckpointJson = null;
        }

        /// <summary>
        /// Performs a full deterministic state rollback to the last captured session checkpoint
        /// by cleanly reloading MainScene and applying the deep-copied snapshot.
        /// </summary>
        public bool RestoreSessionCheckpoint()
        {
            if (string.IsNullOrEmpty(_sessionCheckpointJson))
            {
                return false;
            }

            PendingSaveIdToLoad = null;
            IsPendingNewGameIntroCutscene = false;
            PendingCheckpointRestore = true;

            UIModalHelper.ClearAllPauseLocks();
            UIModalHelper.ClearAllPauseMenuBlocks();
            Time.timeScale = 1f;

            if (ModalStackManager.HasInstance && ModalStackManager.Instance != null)
            {
                ModalStackManager.Instance.CloseAll();
            }

            if (SaveSystemUI.HasInstance && SaveSystemUI.Instance != null)
            {
                SaveSystemUI.Instance.Close();
            }

            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            var fade = ServiceLocator.Resolve<IFadeService>();
            if (fade != null)
            {
                fade.FadeIn(0.4f, () =>
                {
                    UnityEngine.SceneManagement.SceneManager.LoadScene(SceneNames.MainScene);
                });
            }
            else
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene(SceneNames.MainScene);
            }

            return true;
        }

        /// <summary>
        /// Starts a fresh New Game session:
        /// Resets PendingSaveIdToLoad, session checkpoint, DontDestroyOnLoad managers,
        /// restores normal timescale, unlocks input, and cleanly reloads MainScene.
        /// </summary>
        public void StartNewGame()
        {
            PendingSaveIdToLoad = null;
            PendingCheckpointRestore = false;
            ClearSessionCheckpoint();
            IsPendingNewGameIntroCutscene = true;
            UIModalHelper.ClearAllPauseLocks();
            UIModalHelper.ClearAllPauseMenuBlocks();
            Time.timeScale = 1f;

            ResetSessionNarrativeAndAchievements();

            if (DailyEconomyManager.Instance != null)
            {
                DailyEconomyManager.Instance.ResetEconomyState();
            }

            if (FeaturesFarming.FarmlandExpansionManager.Instance != null)
            {
                FeaturesFarming.FarmlandExpansionManager.Instance.SetUnlockedPlotCount(6);
                FeaturesFarming.FarmlandExpansionManager.Instance.SetHarvestMoonState(false, false);
            }

            ResetWorldStationsAndBuffs();

            // Close any open modals
            if (ModalStackManager.HasInstance && ModalStackManager.Instance != null)
            {
                ModalStackManager.Instance.CloseAll();
            }

            if (SaveSystemUI.HasInstance && SaveSystemUI.Instance != null)
            {
                SaveSystemUI.Instance.Close();
            }

            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            Debug.Log("[SaveSystemManager] Starting fresh New Game, loading MainScene...");

            var fade = ServiceLocator.Resolve<IFadeService>();
            if (fade != null)
            {
                fade.FadeIn(0.4f, () =>
                {
                    UnityEngine.SceneManagement.SceneManager.LoadScene(SceneNames.MainScene);
                });
            }
            else
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene(SceneNames.MainScene);
            }
        }

        private void ResetSessionNarrativeAndAchievements()
        {
            ServiceLocator.Resolve<IStorylineService>()?.ResetStorylineState();
            ServiceLocator.Resolve<INarrativeFactBoard>()?.ResetFacts();

            if (ServiceLocator.Resolve<INarrativeObjectiveService>() is IResettableQuestService resettableQuests)
            {
                resettableQuests.ResetQuests();
            }

            ServiceLocator.Resolve<IAchievementService>()?.ResetAchievements();
        }

        private void ResetWorldStationsAndBuffs()
        {
            var buffService = ServiceLocator.Resolve<IBuffStateService>() ?? ServiceLocator.Resolve<IPlayerContext>()?.GetPlayerComponent<IBuffStateService>();
            buffService?.ClearAllBuffs();

            var kitchenSink = KitchenSinkInteractable.Instance;
            if (kitchenSink == null) kitchenSink = FindFirstObjectByType<KitchenSinkInteractable>(FindObjectsInactive.Include);
            if (kitchenSink != null) kitchenSink.ResetSinkState();

            var kitchenStove = KitchenStove.Instance;
            if (kitchenStove == null) kitchenStove = FindFirstObjectByType<KitchenStove>(FindObjectsInactive.Include);
            if (kitchenStove != null) kitchenStove.ResetStoveState();
        }

        #endregion
    }
}
