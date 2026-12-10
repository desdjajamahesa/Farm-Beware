using System;
using System.Collections.Generic;
using FarmBeware.Core.Runtime;
using FeaturesStoryline.Data;

namespace FeaturesStoryline.Core
{
    public enum BeatDeliveryAction
    {
        None = 0,
        Suppress = 1,
        DeferDuringBlock = 2,
        DeferCombatModal = 3,
        DispatchNow = 4
    }

    public readonly struct FlushModalResult
    {
        public readonly StoryBeatData BeatToDispatch;
        public readonly bool ShouldStop;
        public readonly StoryBeatData DiscardedStaleBeat;

        public FlushModalResult(StoryBeatData beatToDispatch, bool shouldStop, StoryBeatData discardedStaleBeat = null)
        {
            BeatToDispatch = beatToDispatch;
            ShouldStop = shouldStop;
            DiscardedStaleBeat = discardedStaleBeat;
        }
    }

    /// <summary>
    /// Pure C# Zero-GC coordinator collaborator for StorylineManager.
    /// Aligns with the four M0.3 ISP storyline roles:
    /// query, journal management, gated delivery dispatch, and snapshot persistence/reset.
    /// </summary>
    public sealed class StorylineCoordinatorCore
    {
        private readonly StorylineEngine _engine;
        private readonly Queue<StoryBeatData> _pendingNonModalBeats = new Queue<StoryBeatData>();

        public StorylineCoordinatorCore(StorylineEngine engine)
        {
            _engine = engine ?? throw new ArgumentNullException(nameof(engine));
        }

        public StorylineEngine Engine => _engine;
        public int CurrentChapter => _engine.CurrentChapter;
        public bool IsStoryComplete => _engine.IsStoryComplete;
        public bool HasCompletedDay100Ending => _engine.HasCompletedDay100Ending;
        public int UnlockedJournalCount => _engine.UnlockedJournalCount;
        public int UnreadJournalCount => _engine.UnreadJournalCount;
        public bool HasUnreadJournals => _engine.HasUnreadJournals;
        public int PendingNonModalBeatsCount => _pendingNonModalBeats.Count;
        public bool HasPendingModalBeats => _engine.HasPendingModalBeats;
        public IReadOnlyCollection<string> TriggeredBeatIds => _engine.TriggeredBeatIds;
        public IReadOnlyCollection<string> UnlockedJournalIds => _engine.UnlockedJournalIds;
        public IReadOnlyCollection<string> ReadJournalIds => _engine.ReadJournalIds;

        public bool HasTriggered(string beatId) => _engine.HasTriggered(beatId);
        public bool HasJournalEntry(string entryId) => _engine.HasJournalEntry(entryId);
        public bool IsJournalRead(string entryId) => _engine.IsJournalRead(entryId);
        public bool MarkJournalRead(string entryId) => _engine.MarkJournalRead(entryId);
        public bool UnlockJournal(string entryId) => _engine.UnlockJournal(entryId);
        public bool RecordBeatTriggered(string beatId) => _engine.RecordBeatTriggered(beatId);
        public bool RecordBeatTriggered(StoryBeatData beat) => _engine.RecordBeatTriggered(beat);
        public void SetChapter(int chapter) => _engine.SetChapter(chapter);
        public void SyncChapterForDay(int day) => _engine.SyncChapterForDay(day);
        public void MarkDay100EndingCompleted() => _engine.MarkDay100EndingCompleted();

        /// <summary>
        /// Evaluates how a story beat should be routed given current phase, cutscene/transition gating, and combat threats.
        /// Preserves Dawn suppression during Night and BossIntro modal exemption during combat.
        /// </summary>
        public static BeatDeliveryAction EvaluateDeliveryAction(
            StoryBeatData beat,
            bool isNight,
            bool isTransitionOrCutsceneActive,
            int activeCombatThreats)
        {
            if (beat == null) return BeatDeliveryAction.None;

            if (beat.triggerType == StoryTriggerType.Dawn && isNight)
            {
                return BeatDeliveryAction.Suppress;
            }

            if (isTransitionOrCutsceneActive)
            {
                if (beat.deliveryType == StoryDeliveryType.TimelineCutscene)
                {
                    return BeatDeliveryAction.Suppress;
                }

                return BeatDeliveryAction.DeferDuringBlock;
            }

            if (beat.IsNonBlockingDelivery)
            {
                return BeatDeliveryAction.DispatchNow;
            }

            if (activeCombatThreats > 0 && beat.deliveryType != StoryDeliveryType.BossIntro)
            {
                return BeatDeliveryAction.DeferCombatModal;
            }

            return BeatDeliveryAction.DispatchNow;
        }

        /// <summary>
        /// Queues a deferred beat according to blocking channel (non-modal queue vs modal queue).
        /// Non-modal queue deduplicates beatId case-insensitively to keep dispatch idempotent.
        /// </summary>
        public bool EnqueueDeferredBeat(StoryBeatData beat)
        {
            if (beat == null) return false;

            if (beat.IsNonBlockingDelivery)
            {
                return EnqueuePendingNonModalBeat(beat);
            }

            _engine.EnqueuePendingModalBeat(beat);
            return true;
        }

        public bool EnqueuePendingNonModalBeat(StoryBeatData beat)
        {
            if (beat == null) return false;

            if (!string.IsNullOrEmpty(beat.beatId))
            {
                foreach (var existing in _pendingNonModalBeats)
                {
                    if (existing != null && string.Equals(existing.beatId, beat.beatId, StringComparison.OrdinalIgnoreCase))
                    {
                        return false;
                    }
                }
            }

            _pendingNonModalBeats.Enqueue(beat);
            return true;
        }

        public StoryBeatData DequeuePendingNonModalBeat()
        {
            return _pendingNonModalBeats.Count > 0 ? _pendingNonModalBeats.Dequeue() : null;
        }

        public void ClearPendingNonModalBeats()
        {
            _pendingNonModalBeats.Clear();
        }

        /// <summary>
        /// Steps once through the pending modal queue for flush execution:
        /// stops cleanly if next beat belongs to a future day, discards stale Dawn beats during Night,
        /// or pops the next ready modal beat for presentation.
        /// </summary>
        public FlushModalResult TryStepFlushModalBeat(int currentDay, bool isNight)
        {
            if (!_engine.HasPendingModalBeats)
            {
                return new FlushModalResult(null, true);
            }

            var nextBeat = _engine.PeekPendingModalBeat();
            if (nextBeat != null && nextBeat.triggerDay > 0 && currentDay < nextBeat.triggerDay)
            {
                return new FlushModalResult(null, true);
            }

            var beat = _engine.DequeuePendingModalBeat();
            if (beat == null)
            {
                return new FlushModalResult(null, false);
            }

            if (beat.triggerType == StoryTriggerType.Dawn && isNight)
            {
                return new FlushModalResult(null, false, beat);
            }

            return new FlushModalResult(beat, true);
        }

        public StorylineSavePayload BuildSavePayload(INarrativeFactBoard facts)
        {
            return _engine.CreateSavePayload(facts);
        }

        public void RestoreFromPayload(
            StorylineSavePayload payload,
            INarrativeFactBoard facts,
            IReadOnlyList<StoryBeatData> beatCatalog)
        {
            _pendingNonModalBeats.Clear();
            if (payload == null) return;
            _engine.RestoreState(payload, facts, beatCatalog);
        }

        public void ExportCooldowns(INarrativeFactBoard facts, out List<string> keys, out List<int> days)
        {
            var payload = _engine.CreateSavePayload(facts);
            keys = new List<string>(payload.lastPlayedBeatKeys);
            days = new List<int>(payload.lastPlayedDays);
        }

        public void ExportPendingModals(INarrativeFactBoard facts, out List<string> pendingBeats)
        {
            var payload = _engine.CreateSavePayload(facts);
            pendingBeats = new List<string>(payload.pendingModalBeatIds);
        }

        public void ResetSession(INarrativeFactBoard facts = null, bool resetFacts = true)
        {
            _pendingNonModalBeats.Clear();
            _engine.Reset();
            if (resetFacts && facts != null)
            {
                facts.ResetFacts();
            }
        }
    }
}
