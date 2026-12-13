using System;
using FarmBeware.Core.Runtime;

namespace FeaturesStoryline.Core
{
    public enum NightDrivePhase : byte
    {
        Inactive = 0,
        ColdOpenRoll = 1,
        TypingPrimary = 2,
        SideQuoteDelay = 3,
        TypingSideQuote = 4,
        WaitingAdvance = 5,
        ChoiceSelect = 6,
        ChoiceConfirm = 7,
        ArrivalDeceleration = 8,
        EngineOffSilence = 9,
        Completed = 10
    }

    /// <summary>
    /// Pure C# Zero-GC state machine driving the Day 0 Night-Drive Vignette.
    /// Handles 2-press Submit progression, ChoiceSelect/ChoiceConfirm/Back transitions,
    /// punctuation-aware typewriter cadence, pause locking, and bounded modulo treadmill math.
    /// </summary>
    public sealed class OpeningNightDriveBeatModel
    {
        public const float DefaultCharsPerSecond = 34f;
        public const float SubmitDebounceSeconds = 0.12f;
        public const float ArrivalDecelDuration = 1.8f;
        public const float ArrivalMinRollSpeedMps = 2.5f;
        public const float EngineOffSilenceDuration = 1.8f;
        public const float DefaultLoopSpanMeters = 72.0f;
        public const float DefaultCruiseSpeedMps = 11.5f;
        public const int DefaultSkipChoiceId = (int)IntroKeepsakeId.BrassCabinKey;

        private NightDriveBeatSpec[] _beats;
        private KeepsakeChoiceSpec[] _choices;
        private INarrativeFactBoard _factBoard;
        private float _phaseTimer;
        private float _typeCharAccumulator;
        private float _typePauseTimer;
        private float _submitDebounceTimer;
        private float _decelStartSpeed;
        private int _beat4TeethCharEnd;
        private bool _beat4TeethCuePending;

        public NightDrivePhase Phase { get; private set; }
        public int CurrentBeatIndex { get; private set; }
        public int PrimaryVisibleChars { get; private set; }
        public int PrimaryTotalChars { get; private set; }
        public int SideVisibleChars { get; private set; }
        public int SideTotalChars { get; private set; }
        public int SelectedChoiceIndex { get; private set; }
        public int ConfirmedChoiceId { get; private set; }
        public float CurrentSpeedMps { get; private set; }
        public float WrappedScrollPhase { get; private set; }
        public int BeatChangedVersion { get; private set; }
        public char LastRevealedChar { get; private set; }
        public int TypewriterRevealSequence { get; private set; }
        public bool HasTriggeredBeat4TeethCue { get; private set; }

        public int BeatCount => _beats != null ? _beats.Length : 0;
        public int ChoiceCount => _choices != null ? _choices.Length : 0;

        public bool IsActive => Phase != NightDrivePhase.Inactive && Phase != NightDrivePhase.Completed;
        public bool IsChoicePanelVisible => Phase == NightDrivePhase.ChoiceSelect || Phase == NightDrivePhase.ChoiceConfirm;
        public bool IsChoiceConfirmStage => Phase == NightDrivePhase.ChoiceConfirm;
        public bool IsWaitingForPlayerAdvance => Phase == NightDrivePhase.WaitingAdvance;

        public bool UseCloseCabinCamera
        {
            get
            {
                if (_beats == null || CurrentBeatIndex < 0 || CurrentBeatIndex >= _beats.Length)
                    return false;
                return _beats[CurrentBeatIndex].UseCloseCabinCamera;
            }
        }

        public NightDriveBeatSpec CurrentBeat
        {
            get
            {
                if (_beats == null || CurrentBeatIndex < 0 || CurrentBeatIndex >= _beats.Length)
                    return default;
                return _beats[CurrentBeatIndex];
            }
        }

        public KeepsakeChoiceSpec SelectedChoice
        {
            get
            {
                if (_choices == null || SelectedChoiceIndex < 0 || SelectedChoiceIndex >= _choices.Length)
                    return default;
                return _choices[SelectedChoiceIndex];
            }
        }

        public KeepsakeChoiceSpec GetChoiceAt(int index)
        {
            if (_choices == null || index < 0 || index >= _choices.Length)
                return default;
            return _choices[index];
        }

        public void Begin(NightDriveBeatSpec[] beats = null, KeepsakeChoiceSpec[] choices = null, INarrativeFactBoard factBoard = null)
        {
            _beats = (beats != null && beats.Length > 0) ? beats : OpeningNightDriveCatalog.DefaultBeats;
            _choices = (choices != null && choices.Length > 0) ? choices : OpeningNightDriveCatalog.DefaultChoices;
            _factBoard = factBoard;

            SelectedChoiceIndex = 0;
            ConfirmedChoiceId = 0;
            WrappedScrollPhase = 0f;
            _submitDebounceTimer = 0f;
            _decelStartSpeed = DefaultCruiseSpeedMps;
            LastRevealedChar = '\0';
            TypewriterRevealSequence = 0;
            HasTriggeredBeat4TeethCue = false;
            _beat4TeethCuePending = false;
            _beat4TeethCharEnd = 0;

            EnterBeat(0);
        }

        public void BindFactBoard(INarrativeFactBoard factBoard)
        {
            _factBoard = factBoard;
        }

        public bool ConsumeBeat4TeethCuePending()
        {
            if (!_beat4TeethCuePending) return false;
            _beat4TeethCuePending = false;
            return true;
        }

        public void ResetToInactive()
        {
            Phase = NightDrivePhase.Inactive;
            _factBoard = null;
            CurrentBeatIndex = 0;
            PrimaryVisibleChars = 0;
            PrimaryTotalChars = 0;
            SideVisibleChars = 0;
            SideTotalChars = 0;
            CurrentSpeedMps = 0f;
            _phaseTimer = 0f;
            _typeCharAccumulator = 0f;
            _typePauseTimer = 0f;
            _submitDebounceTimer = 0f;
            LastRevealedChar = '\0';
            HasTriggeredBeat4TeethCue = false;
            _beat4TeethCuePending = false;
            _beat4TeethCharEnd = 0;
        }

        public void EnterEngineOffSilenceImmediate()
        {
            CurrentSpeedMps = 0f;
            _phaseTimer = 0f;
            Phase = NightDrivePhase.EngineOffSilence;
        }

        public void Tick(float rawUnscaledDeltaTime, bool isPauseMenuLocked)
        {
            if (isPauseMenuLocked || Phase == NightDrivePhase.Inactive || Phase == NightDrivePhase.Completed || rawUnscaledDeltaTime <= 0f)
            {
                return;
            }

            float dt = rawUnscaledDeltaTime;

            if (_submitDebounceTimer > 0f)
            {
                _submitDebounceTimer = _submitDebounceTimer > dt ? _submitDebounceTimer - dt : 0f;
            }

            UpdateDriveSpeedAndPhase(dt);

            if (Phase == NightDrivePhase.ColdOpenRoll)
            {
                _phaseTimer += dt;
                float hold = CurrentBeat.PreHoldSeconds > 0f ? CurrentBeat.PreHoldSeconds : 0.1f;
                if (_phaseTimer >= hold)
                {
                    AdvanceAfterColdOpen();
                }
                return;
            }

            if (Phase == NightDrivePhase.TypingPrimary)
            {
                TickTypewriterPrimary(dt);
                return;
            }

            if (Phase == NightDrivePhase.SideQuoteDelay)
            {
                _phaseTimer += dt;
                if (_phaseTimer >= CurrentBeat.SideDelaySeconds)
                {
                    Phase = NightDrivePhase.TypingSideQuote;
                    _typeCharAccumulator = 0f;
                    _typePauseTimer = 0f;
                }
                return;
            }

            if (Phase == NightDrivePhase.TypingSideQuote)
            {
                TickTypewriterSide(dt);
                return;
            }

            if (Phase == NightDrivePhase.ArrivalDeceleration)
            {
                _phaseTimer += dt;
                float t = _phaseTimer / ArrivalDecelDuration;
                if (t >= 1f)
                {
                    CurrentSpeedMps = 0f;
                    Phase = NightDrivePhase.EngineOffSilence;
                    _phaseTimer = 0f;
                }
                else
                {
                    float easeOut = 1f - (1f - t) * (1f - t);
                    float startSpeed = _decelStartSpeed > ArrivalMinRollSpeedMps ? _decelStartSpeed : ArrivalMinRollSpeedMps;
                    CurrentSpeedMps = startSpeed + (ArrivalMinRollSpeedMps - startSpeed) * easeOut;
                }
                return;
            }

            if (Phase == NightDrivePhase.EngineOffSilence)
            {
                CurrentSpeedMps = 0f;
                _phaseTimer += dt;
                if (_phaseTimer >= EngineOffSilenceDuration)
                {
                    Phase = NightDrivePhase.Completed;
                }
            }
        }

        public bool TrySubmit()
        {
            if (_submitDebounceTimer > 0f) return false;
            if (Phase == NightDrivePhase.Inactive ||
                Phase == NightDrivePhase.ColdOpenRoll ||
                Phase == NightDrivePhase.ArrivalDeceleration ||
                Phase == NightDrivePhase.EngineOffSilence ||
                Phase == NightDrivePhase.Completed)
            {
                return false;
            }

            if (Phase == NightDrivePhase.TypingPrimary ||
                Phase == NightDrivePhase.SideQuoteDelay ||
                Phase == NightDrivePhase.TypingSideQuote)
            {
                PrimaryVisibleChars = PrimaryTotalChars;
                SideVisibleChars = SideTotalChars;
                _typeCharAccumulator = 0f;
                _typePauseTimer = 0f;
                _submitDebounceTimer = SubmitDebounceSeconds;

                if (CurrentBeatIndex == 4 && !HasTriggeredBeat4TeethCue && _beat4TeethCharEnd > 0)
                {
                    HasTriggeredBeat4TeethCue = true;
                    _beat4TeethCuePending = true;
                }

                if (CurrentBeat.Kind == NightDriveBeatKind.MicroInteraction)
                {
                    Phase = NightDrivePhase.ChoiceSelect;
                }
                else
                {
                    Phase = NightDrivePhase.WaitingAdvance;
                }
                return true;
            }

            if (Phase == NightDrivePhase.WaitingAdvance)
            {
                _submitDebounceTimer = SubmitDebounceSeconds;
                if (CurrentBeat.Kind == NightDriveBeatKind.ArrivalFinal || CurrentBeatIndex >= _beats.Length - 1)
                {
                    BeginArrivalDeceleration();
                }
                else
                {
                    EnterBeat(CurrentBeatIndex + 1);
                }
                return true;
            }

            if (Phase == NightDrivePhase.ChoiceSelect)
            {
                _submitDebounceTimer = SubmitDebounceSeconds;
                Phase = NightDrivePhase.ChoiceConfirm;
                return true;
            }

            if (Phase == NightDrivePhase.ChoiceConfirm)
            {
                _submitDebounceTimer = SubmitDebounceSeconds;
                int choiceId = (int)OpeningNightDriveCatalog.SanitizeKeepsakeId(SelectedChoice.ChoiceId);
                if (choiceId == 0) choiceId = DefaultSkipChoiceId;
                ConfirmedChoiceId = choiceId;
                if (_factBoard != null)
                {
                    _factBoard.SetFact(NarrativeFactKey.IntroKeepsakeChoice, choiceId);
                }
                if (CurrentBeatIndex >= _beats.Length - 1)
                {
                    BeginArrivalDeceleration();
                }
                else
                {
                    EnterBeat(CurrentBeatIndex + 1);
                }
                return true;
            }

            return false;
        }

        public bool TryNavigateChoice(int delta)
        {
            if (Phase != NightDrivePhase.ChoiceSelect || _choices == null || _choices.Length == 0 || delta == 0)
            {
                return false;
            }

            int count = _choices.Length;
            int next = (SelectedChoiceIndex + delta) % count;
            if (next < 0) next += count;
            SelectedChoiceIndex = next;
            return true;
        }

        public bool TrySelectChoiceIndex(int index)
        {
            if (Phase != NightDrivePhase.ChoiceSelect || _choices == null || index < 0 || index >= _choices.Length)
            {
                return false;
            }

            SelectedChoiceIndex = index;
            return true;
        }

        public bool TryBack()
        {
            if (Phase != NightDrivePhase.ChoiceConfirm)
            {
                return false;
            }

            Phase = NightDrivePhase.ChoiceSelect;
            _submitDebounceTimer = SubmitDebounceSeconds;
            return true;
        }

        public void MarkSkipped()
        {
            int existingFact = _factBoard != null
                ? (int)OpeningNightDriveCatalog.SanitizeKeepsakeId(_factBoard.GetFact(NarrativeFactKey.IntroKeepsakeChoice))
                : 0;

            if (ConfirmedChoiceId > 0)
            {
                if (_factBoard != null && existingFact == 0)
                {
                    _factBoard.SetFact(NarrativeFactKey.IntroKeepsakeChoice, ConfirmedChoiceId);
                }
            }
            else if (existingFact > 0)
            {
                ConfirmedChoiceId = existingFact;
            }
            else
            {
                ConfirmedChoiceId = DefaultSkipChoiceId;
                if (_factBoard != null)
                {
                    _factBoard.SetFact(NarrativeFactKey.IntroKeepsakeChoice, DefaultSkipChoiceId);
                }
            }

            CurrentSpeedMps = 0f;
            Phase = NightDrivePhase.Completed;
        }

        public void EnsureFactCommitted(INarrativeFactBoard fallbackFactBoard, bool isSkipped)
        {
            INarrativeFactBoard board = fallbackFactBoard != null ? fallbackFactBoard : _factBoard;
            if (board == null)
            {
                return;
            }

            int existingFact = (int)OpeningNightDriveCatalog.SanitizeKeepsakeId(board.GetFact(NarrativeFactKey.IntroKeepsakeChoice));
            if (existingFact > 0)
            {
                if (ConfirmedChoiceId <= 0)
                {
                    ConfirmedChoiceId = existingFact;
                }
                return;
            }

            if (ConfirmedChoiceId > 0)
            {
                board.SetFact(NarrativeFactKey.IntroKeepsakeChoice, ConfirmedChoiceId);
                return;
            }

            if (isSkipped)
            {
                ConfirmedChoiceId = DefaultSkipChoiceId;
                board.SetFact(NarrativeFactKey.IntroKeepsakeChoice, DefaultSkipChoiceId);
            }
        }

        public static float AdvanceWrappedPhase(float phase, float speedMps, float dt, float loopSpan = DefaultLoopSpanMeters)
        {
            if (loopSpan <= 0.001f || dt <= 0f || speedMps <= 0f)
            {
                return phase;
            }

            float next = phase + speedMps * dt;
            if (next >= loopSpan || next < 0f)
            {
                next %= loopSpan;
                if (next < 0f) next += loopSpan;
            }
            return next;
        }

        public static float ComputeWrappedLocalX(float baseOffset, float phase, float loopSpan = DefaultLoopSpanMeters)
        {
            if (loopSpan <= 0.001f) return 0f;

            float halfSpan = loopSpan * 0.5f;
            float sum = (baseOffset + phase) % loopSpan;
            if (sum < 0f) sum += loopSpan;
            return halfSpan - sum;
        }

        private void EnterBeat(int index)
        {
            CurrentBeatIndex = index;
            BeatChangedVersion++;
            _phaseTimer = 0f;
            _typeCharAccumulator = 0f;
            _typePauseTimer = 0f;

            NightDriveBeatSpec beat = CurrentBeat;
            PrimaryVisibleChars = 0;
            PrimaryTotalChars = beat.PrimaryText != null ? beat.PrimaryText.Length : 0;
            SideVisibleChars = 0;
            SideTotalChars = beat.SideQuoteText != null ? beat.SideQuoteText.Length : 0;

            _beat4TeethCharEnd = 0;
            if (index == 4 && !string.IsNullOrEmpty(beat.SideQuoteText))
            {
                int pos = beat.SideQuoteText.IndexOf("teeth", StringComparison.OrdinalIgnoreCase);
                _beat4TeethCharEnd = pos >= 0 ? pos + 5 : beat.SideQuoteText.Length;
            }

            if (beat.BeatIndex == 0 && CurrentBeatIndex == 0)
            {
                CurrentSpeedMps = DefaultCruiseSpeedMps * beat.TargetNormalizedSpeed;
            }

            if (beat.Kind == NightDriveBeatKind.ColdOpen)
            {
                Phase = NightDrivePhase.ColdOpenRoll;
            }
            else if (PrimaryTotalChars > 0)
            {
                Phase = NightDrivePhase.TypingPrimary;
            }
            else if (SideTotalChars > 0)
            {
                Phase = NightDrivePhase.TypingSideQuote;
            }
            else
            {
                Phase = NightDrivePhase.WaitingAdvance;
            }
        }

        private void AdvanceAfterColdOpen()
        {
            if (CurrentBeatIndex + 1 < _beats.Length)
            {
                EnterBeat(CurrentBeatIndex + 1);
            }
            else
            {
                BeginArrivalDeceleration();
            }
        }

        private void BeginArrivalDeceleration()
        {
            _decelStartSpeed = CurrentSpeedMps > 0.1f ? CurrentSpeedMps : DefaultCruiseSpeedMps * 0.25f;
            _phaseTimer = 0f;
            Phase = NightDrivePhase.ArrivalDeceleration;
        }

        private void UpdateDriveSpeedAndPhase(float dt)
        {
            if (Phase != NightDrivePhase.ArrivalDeceleration && Phase != NightDrivePhase.EngineOffSilence)
            {
                float targetSpeed = DefaultCruiseSpeedMps * CurrentBeat.TargetNormalizedSpeed;
                float speedDiff = targetSpeed - CurrentSpeedMps;
                float step = 3.5f * dt;
                if (speedDiff > step) CurrentSpeedMps += step;
                else if (speedDiff < -step) CurrentSpeedMps -= step;
                else CurrentSpeedMps = targetSpeed;
            }

            WrappedScrollPhase = AdvanceWrappedPhase(WrappedScrollPhase, CurrentSpeedMps, dt, DefaultLoopSpanMeters);
        }

        private void TickTypewriterPrimary(float dt)
        {
            if (_typePauseTimer > 0f)
            {
                _typePauseTimer = _typePauseTimer > dt ? _typePauseTimer - dt : 0f;
                return;
            }

            string text = CurrentBeat.PrimaryText;
            if (PrimaryVisibleChars >= PrimaryTotalChars || string.IsNullOrEmpty(text))
            {
                OnPrimaryFinished();
                return;
            }

            _typeCharAccumulator += DefaultCharsPerSecond * dt;
            while (_typeCharAccumulator >= 1f && PrimaryVisibleChars < PrimaryTotalChars)
            {
                _typeCharAccumulator -= 1f;
                char ch = text[PrimaryVisibleChars];
                PrimaryVisibleChars++;
                LastRevealedChar = ch;
                TypewriterRevealSequence++;

                float pause = GetPunctuationPause(ch);
                if (pause > 0f && PrimaryVisibleChars < PrimaryTotalChars)
                {
                    _typePauseTimer = pause;
                    break;
                }
            }

            if (PrimaryVisibleChars >= PrimaryTotalChars)
            {
                OnPrimaryFinished();
            }
        }

        private void OnPrimaryFinished()
        {
            if (CurrentBeat.Kind == NightDriveBeatKind.MicroInteraction)
            {
                Phase = NightDrivePhase.ChoiceSelect;
                return;
            }

            if (SideTotalChars > 0)
            {
                if (CurrentBeat.SideDelaySeconds > 0f)
                {
                    _phaseTimer = 0f;
                    Phase = NightDrivePhase.SideQuoteDelay;
                }
                else
                {
                    _typeCharAccumulator = 0f;
                    _typePauseTimer = 0f;
                    Phase = NightDrivePhase.TypingSideQuote;
                }
                return;
            }

            Phase = NightDrivePhase.WaitingAdvance;
        }

        private void TickTypewriterSide(float dt)
        {
            if (_typePauseTimer > 0f)
            {
                _typePauseTimer = _typePauseTimer > dt ? _typePauseTimer - dt : 0f;
                return;
            }

            string text = CurrentBeat.SideQuoteText;
            if (SideVisibleChars >= SideTotalChars || string.IsNullOrEmpty(text))
            {
                Phase = NightDrivePhase.WaitingAdvance;
                return;
            }

            _typeCharAccumulator += (DefaultCharsPerSecond * 1.15f) * dt;
            while (_typeCharAccumulator >= 1f && SideVisibleChars < SideTotalChars)
            {
                _typeCharAccumulator -= 1f;
                char ch = text[SideVisibleChars];
                SideVisibleChars++;
                LastRevealedChar = ch;
                TypewriterRevealSequence++;

                if (CurrentBeatIndex == 4 && !HasTriggeredBeat4TeethCue && _beat4TeethCharEnd > 0 && SideVisibleChars >= _beat4TeethCharEnd)
                {
                    HasTriggeredBeat4TeethCue = true;
                    _beat4TeethCuePending = true;
                }

                float pause = GetPunctuationPause(ch);
                if (pause > 0f && SideVisibleChars < SideTotalChars)
                {
                    _typePauseTimer = pause * 0.75f;
                    break;
                }
            }

            if (SideVisibleChars >= SideTotalChars)
            {
                Phase = NightDrivePhase.WaitingAdvance;
            }
        }

        private static float GetPunctuationPause(char ch)
        {
            if (ch == '.' || ch == '!' || ch == '?') return 0.24f;
            if (ch == ',' || ch == ';' || ch == ':' || ch == '-') return 0.12f;
            return 0f;
        }
    }
}
