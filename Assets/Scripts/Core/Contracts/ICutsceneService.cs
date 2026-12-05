using System;

namespace FarmBeware.Core.Runtime
{
    /// <summary>
    /// Canonical identifiers for the four major in-engine cinematic cutscenes in V0.5.
    /// </summary>
    public enum CutsceneId : byte
    {
        Day0Opening = 0,
        Night1FirstRaid = 1,
        Day50HeartrootDiscovery = 2,
        Day100RegulatorEpilogue = 3
    }

    /// <summary>
    /// Contract defining cutscene and cinematic timeline orchestration in Core.Runtime.
    /// Provides lifecycle hooks and input locking governance for cinematic sequences.
    /// </summary>
    public interface ICutsceneService
    {
        /// <summary>Whether a cutscene is currently playing.</summary>
        bool IsCutscenePlaying { get; }

        /// <summary>Whether a brief unscaled boss intro camera focus is currently active.</summary>
        bool IsBossFocusActive { get; }

        /// <summary>Plays one of the canonical V0.5 cutscenes by identifier.</summary>
        void PlayCutscene(CutsceneId cutsceneId, Action onComplete = null);

        /// <summary>Plays the initial New Game opening timeline cutscene.</summary>
        void PlayOpeningCutscene(Action onComplete = null);

        /// <summary>Plays the Night Day 1 monster arrival in-engine cinematic cutscene.</summary>
        void PlayNight1Cutscene(Action onComplete = null);

        /// <summary>Skips the active cutscene immediately, restoring player control and camera framing.</summary>
        void SkipCurrentCutscene();

        /// <summary>Event raised when any cutscene begins playback.</summary>
        event Action OnCutsceneStarted;

        /// <summary>Event raised when any cutscene completes or is skipped.</summary>
        event Action OnCutsceneEnded;
    }
}
