using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using FeaturesStoryline.Data;

namespace FarmBeware.EditorTools
{
    /// <summary>
    /// Idempotent V0.5 Storyline Asset Migrator &amp; Generator.
    /// Generates and updates ScriptableObject .asset files for all JournalEntryData and StoryBeatData
    /// under Assets/Resources/Storyline/Journals/ and Assets/Resources/Storyline/Beats/ without hand-editing YAML.
    /// </summary>
    public static class FarmBewareV05StoryAssetMigrator
    {
        private const string ResourcesRoot = "Assets/Resources";
        private const string StorylineFolder = "Assets/Resources/Storyline";
        private const string JournalsFolder = "Assets/Resources/Storyline/Journals";
        private const string BeatsFolder = "Assets/Resources/Storyline/Beats";

        [MenuItem("FarmBeware/V0.5/Migrate & Generate Story Assets")]
        public static void RunMigration()
        {
            EnsureFolderHierarchy();

            var defaultJournals = StoryDatabase.CreateDefaultJournalEntries();
            var persistedJournalsById = new Dictionary<string, JournalEntryData>(StringComparer.OrdinalIgnoreCase);
            var persistedJournalList = new List<JournalEntryData>(defaultJournals.Count);
            var validJournalPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            int journalCount = 0;
            for (int i = 0; i < defaultJournals.Count; i++)
            {
                var src = defaultJournals[i];
                if (src == null || string.IsNullOrEmpty(src.entryId)) continue;

                string path = $"{JournalsFolder}/{SanitizeFileName(src.entryId)}.asset";
                validJournalPaths.Add(path);
                var existing = AssetDatabase.LoadAssetAtPath<JournalEntryData>(path);
                JournalEntryData target = existing;
                if (target == null)
                {
                    target = ScriptableObject.CreateInstance<JournalEntryData>();
                    AssetDatabase.CreateAsset(target, path);
                }

                target.entryId = src.entryId;
                target.chapter = src.chapter;
                target.title = src.title;
                target.author = src.author;
                target.sortOrder = src.sortOrder;
                target.content = src.content;
                if (src.pageIllustration != null)
                {
                    target.pageIllustration = src.pageIllustration;
                }

                EditorUtility.SetDirty(target);
                persistedJournalsById[target.entryId] = target;
                persistedJournalList.Add(target);
                journalCount++;

                UnityEngine.Object.DestroyImmediate(src);
            }

            var defaultBeats = StoryDatabase.CreateDefaultStoryBeats(persistedJournalList);
            var persistedBeatList = new List<StoryBeatData>(defaultBeats.Count);
            var validBeatPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int beatCount = 0;
            for (int i = 0; i < defaultBeats.Count; i++)
            {
                var src = defaultBeats[i];
                if (src == null || string.IsNullOrEmpty(src.beatId)) continue;

                string path = $"{BeatsFolder}/{SanitizeFileName(src.beatId)}.asset";
                validBeatPaths.Add(path);
                var existing = AssetDatabase.LoadAssetAtPath<StoryBeatData>(path);
                StoryBeatData target = existing;
                if (target == null)
                {
                    target = ScriptableObject.CreateInstance<StoryBeatData>();
                    AssetDatabase.CreateAsset(target, path);
                }

                target.beatId = src.beatId;
                target.chapter = src.chapter;
                target.tags = src.tags != null ? (string[])src.tags.Clone() : Array.Empty<string>();
                target.triggerType = src.triggerType;
                target.triggerDay = src.triggerDay;
                target.triggerWave = src.triggerWave;
                target.triggerBossType = src.triggerBossType;
                target.prerequisiteBeatIds = src.prerequisiteBeatIds != null ? (string[])src.prerequisiteBeatIds.Clone() : Array.Empty<string>();
                target.criteria = src.criteria != null ? (FarmBeware.Core.Runtime.NarrativeFactCondition[])src.criteria.Clone() : Array.Empty<FarmBeware.Core.Runtime.NarrativeFactCondition>();
                target.mutations = src.mutations != null ? (FarmBeware.Core.Runtime.NarrativeFactMutation[])src.mutations.Clone() : Array.Empty<FarmBeware.Core.Runtime.NarrativeFactMutation>();
                target.repeatPolicy = src.repeatPolicy;
                target.saliencePriority = src.saliencePriority;
                target.cooldownDays = src.cooldownDays;
                target.deliveryType = src.deliveryType;
                target.title = src.title;
                target.speakerName = src.speakerName;
                target.narrativeText = src.narrativeText;
                target.hudBannerText = src.hudBannerText;
                target.unlocksJournalEntry = src.unlocksJournalEntry;
                target.journalEntry = (src.journalEntry != null && persistedJournalsById.TryGetValue(src.journalEntry.entryId, out var persistedJournal))
                    ? persistedJournal
                    : null;
                target.displayDuration = src.displayDuration;
                target.pausesGameplay = src.pausesGameplay;
                if (src.narrativeAudioCue != null)
                {
                    target.narrativeAudioCue = src.narrativeAudioCue;
                }
                target.triggersScreenShake = src.triggersScreenShake;
                target.screenShakeIntensity = src.screenShakeIntensity;
                target.screenShakeDuration = src.screenShakeDuration;
                target.triggersAtmosphericChange = src.triggersAtmosphericChange;
                if (src.timelineAsset != null)
                {
                    target.timelineAsset = src.timelineAsset;
                }
                target.dialogueLines = src.dialogueLines != null ? (DialogueLine[])src.dialogueLines.Clone() : Array.Empty<DialogueLine>();
                target.choices = src.choices != null ? (StoryDialogueChoiceData[])src.choices.Clone() : Array.Empty<StoryDialogueChoiceData>();
                target.isNonBlockingBark = src.isNonBlockingBark;

                EditorUtility.SetDirty(target);
                persistedBeatList.Add(target);
                beatCount++;

                UnityEngine.Object.DestroyImmediate(src);
            }

            int deletedJournals = DeleteStaleAssets(JournalsFolder, validJournalPaths);
            int deletedBeats = DeleteStaleAssets(BeatsFolder, validBeatPaths);

            // Re-bake trigger buckets with persisted assets so live database cache never holds destroyed temps
            StoryDatabase.BakeTriggerBuckets(persistedBeatList);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[V0.5 Story Migrator] Migrated {journalCount} JournalEntryData assets (deleted {deletedJournals} stale) and {beatCount} StoryBeatData assets (deleted {deletedBeats} stale).");
        }

        private static int DeleteStaleAssets(string folderPath, HashSet<string> validPaths)
        {
            string[] guids = AssetDatabase.FindAssets(string.Empty, new[] { folderPath });
            int deleted = 0;
            for (int i = 0; i < guids.Length; i++)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (string.IsNullOrEmpty(assetPath) || AssetDatabase.IsValidFolder(assetPath)) continue;
                if (!validPaths.Contains(assetPath))
                {
                    if (AssetDatabase.DeleteAsset(assetPath))
                    {
                        deleted++;
                    }
                }
            }
            return deleted;
        }

        private static void EnsureFolderHierarchy()
        {
            if (!AssetDatabase.IsValidFolder(ResourcesRoot))
            {
                AssetDatabase.CreateFolder("Assets", "Resources");
            }
            if (!AssetDatabase.IsValidFolder(StorylineFolder))
            {
                AssetDatabase.CreateFolder(ResourcesRoot, "Storyline");
            }
            if (!AssetDatabase.IsValidFolder(JournalsFolder))
            {
                AssetDatabase.CreateFolder(StorylineFolder, "Journals");
            }
            if (!AssetDatabase.IsValidFolder(BeatsFolder))
            {
                AssetDatabase.CreateFolder(StorylineFolder, "Beats");
            }
        }

        private static string SanitizeFileName(string id)
        {
            if (string.IsNullOrEmpty(id)) return "Unnamed";
            foreach (char c in System.IO.Path.GetInvalidFileNameChars())
            {
                id = id.Replace(c, '_');
            }
            return id;
        }
    }
}
