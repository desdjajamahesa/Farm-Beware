using UnityEngine;
using FarmBeware.Core.Runtime;
using FeaturesInteraction;
using FeaturesRendering.Vision;
using FeaturesSaveSystem.Core;
using FeaturesTime;
using FeaturesTime.Atmosphere;
using FeaturesTime.UI;

namespace FeaturesSaveSystem.Contributors
{
    /// <summary>
    /// Captures and hydrates calendar day, time phase, 24h continuous clock,
    /// and instant atmospheric lighting/audio/vision synchronization.
    /// </summary>
    public sealed class TimeAndAtmosphereSaveContributor : ISaveStateContributor
    {
        public string ContributorId => "TimeAndAtmosphere";
        public int CaptureOrder => 400;
        public int HydrationOrder => 400;

        public void Capture(GameSaveData data, SaveContributorContext context)
        {
            if (data == null || context == null)
            {
                return;
            }

            TimeManager tm = context.ResolveTimeManager();
            if (tm != null)
            {
                data.currentDay = tm.currentDay;
                data.currentPhase = (int)tm.currentPhase;
                data.isNightEncounterCleared = tm.isNightEncounterCleared;
            }
            else
            {
                data.currentDay = 1;
                data.currentPhase = 0;
            }

            if (ServiceLocator.TryResolve<IDayNightClockReader>(out var clockReader) && clockReader != null)
            {
                data.currentHour = clockReader.CurrentHour;
                return;
            }

            DayNightTimeManager dnt = context.ResolveDayNightTimeManager();
            if (dnt != null)
            {
                data.currentHour = dnt.CurrentHour;
            }
            else
            {
                data.currentHour = data.currentPhase == 1 ? 18.0f : 6.0f;
            }
        }

        public void Hydrate(GameSaveData data, SaveContributorContext context)
        {
            if (data == null || context == null)
            {
                return;
            }

            TimeManager.DayPhase phase = (TimeManager.DayPhase)data.currentPhase;
            TimeManager tm = context.ResolveTimeManager();
            if (tm != null)
            {
                tm.SetTimeState(
                    data.currentDay,
                    phase,
                    data.isNightEncounterCleared,
                    notifyPhaseChanged: false);
            }

            DayNightTimeManager dnt = context.ResolveDayNightTimeManager();
            if (dnt != null)
            {
                float targetHour = data.currentHour > 0f ? data.currentHour : (data.currentPhase == 1 ? 18.0f : 6.0f);
                dnt.SetDayAndTime(data.currentDay, targetHour, notifyEvents: false);
                bool isDay0 = data.currentDay == 0;
                dnt.SetPaused(isDay0);
                dnt.SetGameplayHUDState(!isDay0);
            }

            DayNightLightingController[] lightingControllers = Object.FindObjectsByType<DayNightLightingController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < lightingControllers.Length; i++)
            {
                if (lightingControllers[i] != null) lightingControllers[i].ApplyPresetInstant(phase);
            }

            DayNightAudioController[] audioControllers = Object.FindObjectsByType<DayNightAudioController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < audioControllers.Length; i++)
            {
                if (audioControllers[i] != null) audioControllers[i].ApplyInstant(phase);
            }

            HouseSafeZoneLighting[] safeZoneLights = Object.FindObjectsByType<HouseSafeZoneLighting>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < safeZoneLights.Length; i++)
            {
                if (safeZoneLights[i] != null) safeZoneLights[i].ApplyInstant(phase);
            }

            VisionManager vision = context.ResolveVisionManager();
            if (vision != null)
            {
                vision.SetNightState(phase == TimeManager.DayPhase.Night, instant: true);
            }

            CombatPhaseTrackerUI tracker = context.ResolveCombatPhaseTracker();
            if (tracker != null)
            {
                tracker.UpdatePhaseDisplay(phase);
            }

            BedInteractable[] beds = Object.FindObjectsByType<BedInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < beds.Length; i++)
            {
                if (beds[i] != null) beds[i].UpdateLabel();
            }
        }

        public void ClearCaches()
        {
        }
    }
}
