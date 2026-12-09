using System;
using System.Collections.Generic;

namespace FarmBeware.Core.Runtime
{
    /// <summary>
    /// Read-only query contract for storyline chapters, triggered beats, dialogue states, and narrative facts.
    /// </summary>
    public interface IStorylineQuery
    {
        /// <summary>Current story chapter / 10-day arc (1-10 across Days 1-100).</summary>
        int CurrentChapter { get; }

        /// <summary>Whether a specific story beat has been triggered.</summary>
        bool HasTriggered(string beatId);

        /// <summary>Whether the main story has been completed (epilogue reached).</summary>
        bool IsStoryComplete { get; }

        /// <summary>Whether a blocking modal dialogue or full-screen overlay is currently active.</summary>
        bool IsBlockingDialogueActive { get; }

        /// <summary>Whether a night-cleared dream sequence is currently playing.</summary>
        bool IsDreamPlaying { get; }

        /// <summary>Whether the Day 100 Regulator repair ending has been completed.</summary>
        bool HasCompletedDay100Ending { get; }

        /// <summary>Returns readonly list of all triggered beat IDs.</summary>
        IReadOnlyCollection<string> TriggeredBeatIds { get; }

        /// <summary>Fact blackboard associated with the narrative state.</summary>
        INarrativeFactBoard FactBoard { get; }
    }

    /// <summary>
    /// Contract for querying, displaying, and marking collectible journal entries.
    /// </summary>
    public interface IStorylineJournalService
    {
        /// <summary>Whether the journal has a specific entry unlocked.</summary>
        bool HasJournalEntry(string entryId);

        /// <summary>Total number of journal entries unlocked.</summary>
        int UnlockedJournalCount { get; }

        /// <summary>Opens the journal UI browser.</summary>
        void ShowJournal();

        /// <summary>Closes the journal UI browser.</summary>
        void HideJournal();

        /// <summary>Whether the journal UI is currently visible.</summary>
        bool IsJournalOpen { get; }

        /// <summary>Returns readonly list of all unlocked journal entry IDs.</summary>
        IReadOnlyCollection<string> UnlockedJournalIds { get; }

        /// <summary>Returns readonly list of all read journal entry IDs.</summary>
        IReadOnlyCollection<string> ReadJournalIds { get; }

        /// <summary>Number of unlocked journal entries that have not yet been opened/read.</summary>
        int UnreadJournalCount { get; }

        /// <summary>Whether at least one unlocked journal entry remains unread.</summary>
        bool HasUnreadJournals { get; }

        /// <summary>Marks an unlocked journal entry as read and updates unread counters.</summary>
        void MarkJournalRead(string entryId);

        /// <summary>Fired when a new journal entry is unlocked.</summary>
        event Action<string> OnJournalEntryUnlocked;

        /// <summary>Fired when the unread journal count changes.</summary>
        event Action<int> OnUnreadJournalCountChanged;
    }

    /// <summary>
    /// Command and event contract for triggering story beats and observing narrative progression.
    /// </summary>
    public interface IStorylineDispatcher
    {
        /// <summary>Directly records a story beat as triggered without delivering its UI.</summary>
        bool RecordBeatTriggered(string beatId);

        /// <summary>Trigger a story beat by ID. Returns false if already triggered or conditions unmet.</summary>
        bool TriggerBeat(string beatId);

        /// <summary>Fired when a story beat is triggered.</summary>
        event Action<string> OnStoryBeatTriggered;

        /// <summary>Fired when story chapter advances.</summary>
        event Action<int> OnChapterChanged;

        /// <summary>Fired when the main storyline is completed.</summary>
        event Action OnStoryCompleted;
    }

    /// <summary>
    /// Persistence contract for saving, restoring, and resetting storyline state across sessions.
    /// </summary>
    public interface IStorylinePersistence
    {
        /// <summary>Restores story state during save game load.</summary>
        void RestoreState(int chapter, IEnumerable<string> beats, IEnumerable<string> journals, bool isComplete);

        /// <summary>Restores extended narrative state with facts and last-played maps.</summary>
        void RestoreState(int chapter, IEnumerable<string> beats, IEnumerable<string> journals, bool isComplete, int[] rawFacts, IList<string> lastPlayedKeys, IList<int> lastPlayedDays);

        /// <summary>Restores extended narrative state with facts, last-played maps, and deferred modal beat IDs.</summary>
        void RestoreState(int chapter, IEnumerable<string> beats, IEnumerable<string> journals, bool isComplete, int[] rawFacts, IList<string> lastPlayedKeys, IList<int> lastPlayedDays, IList<string> pendingModalBeatIds);

        /// <summary>Restores full V0.5 narrative state including read journals and Day 100 ending completion.</summary>
        void RestoreState(int chapter, IEnumerable<string> beats, IEnumerable<string> journals, bool isComplete, int[] rawFacts, IList<string> lastPlayedKeys, IList<int> lastPlayedDays, IList<string> pendingModalBeatIds, IEnumerable<string> readJournals, bool hasCompletedDay100Ending);

        /// <summary>Synchronizes day, chapter, active threat count, and atmosphere after save load hydration.</summary>
        void SyncAfterSaveLoad(int currentDay, int activeCombatThreats);

        /// <summary>Exports cooldown and repeat maps for persistence.</summary>
        void ExportCooldowns(out List<string> keys, out List<int> days);

        /// <summary>Exports pending modal beat IDs queued for delivery post-combat.</summary>
        void ExportPendingModals(out List<string> pendingBeats);

        /// <summary>Fully resets narrative facts and story beats for a fresh new game session.</summary>
        void ResetStorylineState();
    }

    /// <summary>
    /// Composite service contract for the storyline progression system.
    /// Inherits role-focused ISP sub-interfaces while preserving full backward compatibility.
    /// </summary>
    public interface IStorylineService :
        IStorylineQuery,
        IStorylineJournalService,
        IStorylineDispatcher,
        IStorylinePersistence
    {
    }
}
