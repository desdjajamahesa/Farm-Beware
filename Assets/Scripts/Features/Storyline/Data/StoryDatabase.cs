using System;
using System.Collections.Generic;
using UnityEngine;
using FeaturesCombat;
using FarmBeware.Core.Runtime;

namespace FeaturesStoryline.Data
{
    /// <summary>
    /// Procedural factory and curated database supplying collectible journals, story beats,
    /// and pre-allocated trigger bucket caches for the 100-Day "Greenhollow &amp; Heartroot" campaign.
    /// </summary>
    public static class StoryDatabase
    {
        private static Dictionary<StoryTriggerType, List<StoryBeatData>> _triggerBuckets;
        private static List<StoryBeatData> _cachedBeats;
        private static List<JournalEntryData> _cachedJournals;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _triggerBuckets = null;
            _cachedBeats = null;
            _cachedJournals = null;
        }

        public static List<JournalEntryData> CreateDefaultJournalEntries()
        {
            var list = new List<JournalEntryData>(10)
            {
                JournalEntryData.CreateRuntimeInstance(
                    "JOURNAL_01_HOMESTEAD_DEED", 1,
                    "Greenhollow Homestead Deed",
                    "Grandfather's Desk Note",
                    "Greenhollow Parcel - Outer Hollow Farm.\n\n" +
                    "\"If you are reading this, Ucup, the orchard has gone wild again. The soil down on the south flat " +
                    "hums after sundown, and roots have grown teeth. Keep your lamp lit, draw from the upper well, " +
                    "and lock the door before the crimson mist rises.\"",
                    order: 1),

                JournalEntryData.CreateRuntimeInstance(
                    "JOURNAL_02_SOIL_SAMPLES", 2,
                    "Field Survey: Mutated Soil",
                    "Grandfather's Research Notebook",
                    "Daylight Survey Log #14:\n\n" +
                    "Faint radiation traces linger in the subsoil across Greenhollow's lower terraces. Sweet Potato " +
                    "vines warp first into aggressive swarms, while deeper Taro clusters fuse minerals around their hides. " +
                    "Fresh well water in the kitchen sink still strips the glowing residue right off harvested roots.",
                    order: 2),

                JournalEntryData.CreateRuntimeInstance(
                    "JOURNAL_03_THREE_SEEDS", 3,
                    "Almanac of the Three Seeds",
                    "Grandfather's Seed Ledger",
                    "Sweet Potato, Taro, and Corn react violently—yet predictably—to the underground anomaly.\n\n" +
                    "Refined extracts at the workbench turn Sweet Potato into swift agility gear, Taro into dense carapace " +
                    "plating, and Corn into pressurized ballistic shells. Grow all three, or the night will outpace you.",
                    order: 3),

                JournalEntryData.CreateRuntimeInstance(
                    "JOURNAL_04_CYCLOPS_RECORD", 4,
                    "The First Guardian Sighting",
                    "Charred Watchtower Sketch",
                    "A massive single-eyed Tuber Maw stalks the outer sinkhole line whenever deep tremors surge.\n\n" +
                    "Its core beats in time with pulses rising from beneath the cellar stones. Defeating it may finally " +
                    "open a way down into whatever still breathes under Greenhollow.",
                    order: 4),

                JournalEntryData.CreateRuntimeInstance(
                    "JOURNAL_05_HEARTROOT_ENTRY", 5,
                    "Subterranean Survey: The Heartroot",
                    "Ucup's Underground Notes",
                    "Behind the shattered sinkhole wall lies a vaulted cavern webbed with glowing amber tendrils.\n\n" +
                    "Grandfather called it the Heartroot: an ancient botanical core threading through the entire valley. " +
                    "The soil here isn't poisoned by outsiders—it's reacting to a living engine starving for stability.",
                    order: 5),

                JournalEntryData.CreateRuntimeInstance(
                    "JOURNAL_06_REGULATOR_SCHEMATIC", 6,
                    "The Broken Heartroot Regulator",
                    "Old Brass Assembly Blueprint",
                    "Brass-and-basalt conduit housings ring the lower chamber, meant to throttle the Heartroot's pulse.\n\n" +
                    "Three pressure locks have cracked clean through. Every surge leaks unshielded radiation upward into the beds, " +
                    "warping the seeds before dawn can settle them.",
                    order: 6),

                JournalEntryData.CreateRuntimeInstance(
                    "JOURNAL_07_COLOSSUS_LOG", 7,
                    "Excavation Warning: The Colossus",
                    "Grandfather's Final Margin Note",
                    "A towering Taro Colossus guards the central Regulator collar.\n\n" +
                    "Stone-hard tuber bark shrugs off glancing blows. Only cooked sustenance, sharp workbench tempering, and " +
                    "patient dodges can crack its armor when it charges the ring.",
                    order: 7),

                JournalEntryData.CreateRuntimeInstance(
                    "JOURNAL_08_CORRUPTION_REPORT", 8,
                    "Deepening Corruption Telemetry",
                    "Ucup's Aquifer Readings",
                    "With the outer guardians down, raw Heartroot pulses reach the surface faster each week.\n\n" +
                    "Soil moisture sours faster unless tended carefully, and night waves are marshaling all three mutated strains " +
                    "together. Repairing the Regulator won't happen unless the farm holds through the apex surge.",
                    order: 8),

                JournalEntryData.CreateRuntimeInstance(
                    "JOURNAL_09_REPAIR_LIST", 9,
                    "Regulator Stabilization Checklist",
                    "Ucup's Workbench Diagram",
                    "Replacement sleeves machined from tempered Taro shell, Sweet Potato tension springs, and Corn seals " +
                    "are packed and ready for final assembly.\n\n" +
                    "One dominant sentinel—The Ranger—still commands the ridge gunfire above the main shaft. Hold the yard " +
                    "through Night 100 and lock the Heartroot Regulator home.",
                    order: 9),

                JournalEntryData.CreateRuntimeInstance(
                    "JOURNAL_10_HEARTROOT_DAWN", 10,
                    "The Last Harvest: Greenhollow Restored",
                    "Ucup's Closing Ledger",
                    "Day 100 ended with sparks cooling along the repaired brass collar.\n\n" +
                    "The Heartroot's glow faded from fever crimson to calm ember gold. Grandfather's crops can finally grow " +
                    "as food again—and Greenhollow belongs to the living once more.",
                    order: 10)
            };

            _cachedJournals = list;
            return list;
        }

        public static List<StoryBeatData> CreateDefaultStoryBeats(List<JournalEntryData> journals = null)
        {
            if (journals == null) journals = CreateDefaultJournalEntries();

            JournalEntryData GetJournal(string id)
            {
                for (int i = 0; i < journals.Count; i++)
                {
                    if (journals[i] != null && string.Equals(journals[i].entryId, id, StringComparison.OrdinalIgnoreCase))
                        return journals[i];
                }
                return null;
            }

            var beats = new List<StoryBeatData>(42);

            // =========================================================================
            // DAY 0: ARRIVAL AT GREENHOLLOW
            // =========================================================================
            beats.Add(StoryBeatData.CreateRuntimeInstance(
                "PROLOGUE", 1, StoryTriggerType.GameStart, StoryDeliveryType.FullScreenOverlay,
                "Greenhollow Homestead",
                "Years after Grandfather left the keys behind, Ucup returns to the silent homestead at the edge of Greenhollow. " +
                "Get inside before dark, rest until Dawn, and see what still sleeps beneath this soil.",
                day: 0,
                mutations: new[]
                {
                    new NarrativeFactMutation(NarrativeFactKey.NexaPhytoTruthLevel, FactMutationOp.Set, 1),
                    new NarrativeFactMutation(NarrativeFactKey.NexaPhytoCorruptionLevel, FactMutationOp.Set, 5)
                },
                saliencePriority: 10,
                speaker: "Ucup"));

            // =========================================================================
            // ARC 1 (DAYS 1–10): THE RETURN
            // =========================================================================
            var arc1Beat = StoryBeatData.CreateRuntimeInstance(
                "D1_MANIFEST_FOUND", 1, StoryTriggerType.Dawn, StoryDeliveryType.DialogueBox,
                "Arc 1: The Return",
                "Grandfather's homestead deed and margin letter were tucked inside the front ledger box. " +
                "Till a plot, draw clean well water, and plant Sweet Potato before sunset settles over Greenhollow.",
                day: 1,
                journal: GetJournal("JOURNAL_01_HOMESTEAD_DEED"),
                criteria: new[]
                {
                    new NarrativeFactCondition(NarrativeFactKey.IntroCutsceneCompleted, FactOperator.GreaterOrEqual, 1)
                },
                saliencePriority: 10,
                speaker: "Ucup");
            arc1Beat.dialogueLines = new[]
            {
                new DialogueLine { speaker = "Ucup", text = "Morning light finally reaches the porch. Grandfather's homestead deed was tucked right inside the ledger box." },
                new DialogueLine { speaker = "Ucup", text = "In the margin he wrote: 'Tend the terraces, draw clean aquifer water, and fortify the fence before sunset.'" },
                new DialogueLine { speaker = "Ucup", text = "Let's check the fridge stores, till the first loam plot, and plant Sweet Potato before Dusk settles." }
            };
            beats.Add(arc1Beat);

            beats.Add(StoryBeatData.CreateRuntimeInstance(
                "D1_WELL_WATER_100", 1, StoryTriggerType.WellWaterRefilled, StoryDeliveryType.HudBanner,
                "Upper Well Aquifer",
                "At least the stone well still taps clean water ({WaterLiters}L drawn). Enough to keep new shoots hydrated.",
                day: 0,
                criteria: new[]
                {
                    new NarrativeFactCondition(NarrativeFactKey.TotalWellWaterDrawnLiters, FactOperator.GreaterOrEqual, 50)
                },
                saliencePriority: 3,
                speaker: "Ucup"));

            beats.Add(StoryBeatData.CreateRuntimeInstance(
                "D1_FIRST_TILL", 1, StoryTriggerType.FirstTill, StoryDeliveryType.DialogueBox,
                "Buried Conduit",
                "Whoa—my hoe just hit something metal! A damp copper-and-brass conduit runs straight underneath Grandfather's south plot. " +
                "What kind of machinery did they bury beneath Greenhollow?",
                day: 0,
                mutations: new[]
                {
                    new NarrativeFactMutation(NarrativeFactKey.NexaPhytoTruthLevel, FactMutationOp.Max, 2)
                },
                saliencePriority: 6,
                speaker: "Ucup"));

            beats.Add(StoryBeatData.CreateRuntimeInstance(
                "D1_FIRST_PLANT", 1, StoryTriggerType.FirstPlant, StoryDeliveryType.HudBanner,
                "First Roots in Loam",
                "Sweet Potato slips pressed into warm soil. Water them well before Dusk.",
                day: 0,
                saliencePriority: 2,
                speaker: "Ucup"));

            beats.Add(StoryBeatData.CreateRuntimeInstance(
                "D1_DUSK_WARNING", 1, StoryTriggerType.Dusk, StoryDeliveryType.HudBanner,
                "Dusk Over Greenhollow",
                "16:00 — Cold vapor lifts from the furrows. Mutated tubers stir when the sun drops!",
                day: 1,
                saliencePriority: 8,
                speaker: "Ucup"));

            beats.Add(StoryBeatData.CreateRuntimeInstance(
                "D1_NIGHT_START", 1, StoryTriggerType.WaveStart, StoryDeliveryType.DialogueBox,
                "Roots That Walk",
                "Sweet Potatoes bursting out of the soil?! Something underground has twisted the harvest itself—grab your weapon!",
                day: 1, wave: 1,
                mutations: new[]
                {
                    new NarrativeFactMutation(NarrativeFactKey.NexaPhytoTruthLevel, FactMutationOp.Max, 3)
                },
                saliencePriority: 9,
                speaker: "Ucup"));

            beats.Add(StoryBeatData.CreateRuntimeInstance(
                "D1_NIGHT_CLEARED", 1, StoryTriggerType.WaveCleared, StoryDeliveryType.HudBanner,
                "Dawn Earned",
                "First night survived. Rest in bed when ready to face the next harvest.",
                day: 1,
                saliencePriority: 7,
                speaker: "Ucup"));

            beats.Add(StoryBeatData.CreateRuntimeInstance(
                "D10_ARC1_MILESTONE", 1, StoryTriggerType.Dawn, StoryDeliveryType.DialogueBox,
                "Day 10 — Survival Takes Root",
                "Ten nights clearing Tuber Maws off Grandfather's terraces. Yet every morning the loam feels warmer underfoot, " +
                "as if a deeper seam is waking up.",
                day: 10,
                mutations: new[]
                {
                    new NarrativeFactMutation(NarrativeFactKey.NexaPhytoCorruptionLevel, FactMutationOp.Max, 15)
                },
                saliencePriority: 9,
                speaker: "Ucup"));

            // =========================================================================
            // ARC 2 (DAYS 11–20): THE CORRUPTED SOIL
            // =========================================================================
            beats.Add(StoryBeatData.CreateRuntimeInstance(
                "D11_ARC2_START", 2, StoryTriggerType.Dawn, StoryDeliveryType.DialogueBox,
                "Arc 2: The Corrupted Soil",
                "Thick-shelled Taro stalks were waiting near the trellises before sunrise. I pulled Grandfather's soil notebook " +
                "out of storage—radiation telemetry down the terraces is climbing.",
                day: 11,
                journal: GetJournal("JOURNAL_02_SOIL_SAMPLES"),
                mutations: new[]
                {
                    new NarrativeFactMutation(NarrativeFactKey.NexaPhytoTruthLevel, FactMutationOp.Max, 4),
                    new NarrativeFactMutation(NarrativeFactKey.NexaPhytoCorruptionLevel, FactMutationOp.Max, 22)
                },
                saliencePriority: 9,
                speaker: "Ucup"));

            beats.Add(StoryBeatData.CreateRuntimeInstance(
                "D12_SINK_WASH_TARO", 1, StoryTriggerType.CropWashedInSink, StoryDeliveryType.HudBanner,
                "Cleansed in Well Water",
                "The ash-gray residue washes clean under cold well water, leaving sound Taro fit for cooking or crafting.",
                day: 0,
                criteria: new[]
                {
                    new NarrativeFactCondition(NarrativeFactKey.WashedCount_Taro, FactOperator.GreaterOrEqual, 1)
                },
                saliencePriority: 5,
                speaker: "Ucup"));

            beats.Add(StoryBeatData.CreateRuntimeInstance(
                "D20_ARC2_MILESTONE", 2, StoryTriggerType.Dawn, StoryDeliveryType.DialogueBox,
                "Day 20 — Grandfather's Research",
                "Cross-checking Grandfather's notebook confirms it: the contamination radiates upward from beneath the cellar line, " +
                "strengthening both our crops and the creatures hunting them.",
                day: 20,
                mutations: new[]
                {
                    new NarrativeFactMutation(NarrativeFactKey.NexaPhytoCorruptionLevel, FactMutationOp.Max, 30)
                },
                saliencePriority: 9,
                speaker: "Ucup"));

            // =========================================================================
            // ARC 3 (DAYS 21–30): THE THREE SEEDS
            // =========================================================================
            beats.Add(StoryBeatData.CreateRuntimeInstance(
                "D21_ARC3_START", 3, StoryTriggerType.Dawn, StoryDeliveryType.DialogueBox,
                "Arc 3: The Three Seeds",
                "Long-range Corn Musketeers have begun firing from the dark ridges! Grandfather's Three Seeds Almanac shows " +
                "how Sweet Potato, Taro, and Corn each forge different gear at the workbench.",
                day: 21,
                journal: GetJournal("JOURNAL_03_THREE_SEEDS"),
                mutations: new[]
                {
                    new NarrativeFactMutation(NarrativeFactKey.NexaPhytoTruthLevel, FactMutationOp.Max, 5),
                    new NarrativeFactMutation(NarrativeFactKey.NexaPhytoCorruptionLevel, FactMutationOp.Max, 38)
                },
                saliencePriority: 9,
                speaker: "Ucup"));

            beats.Add(StoryBeatData.CreateRuntimeInstance(
                "D30_ARC3_MILESTONE", 3, StoryTriggerType.Dawn, StoryDeliveryType.DialogueBox,
                "Day 30 — Roots Balanced",
                "Thirty days defending the terraces. Sweet Potato, Taro, and Corn are all thriving under care—yet the earth " +
                "trembles louder along the outer sinkhole every twilight.",
                day: 30,
                mutations: new[]
                {
                    new NarrativeFactMutation(NarrativeFactKey.NexaPhytoCorruptionLevel, FactMutationOp.Max, 45)
                },
                saliencePriority: 9,
                speaker: "Ucup"));

            // =========================================================================
            // ARC 4 (DAYS 31–40): THE FIRST GUARDIAN (DAY 40 CYCLOPS)
            // =========================================================================
            beats.Add(StoryBeatData.CreateRuntimeInstance(
                "D31_ARC4_START", 4, StoryTriggerType.Dawn, StoryDeliveryType.DialogueBox,
                "Arc 4: The First Guardian",
                "Deep thuds shake the floorboards before first light. Grandfather's tower sketch warns of an alpha single-eyed Tuber Maw " +
                "guarding the sinkhole approach.",
                day: 31,
                journal: GetJournal("JOURNAL_04_CYCLOPS_RECORD"),
                mutations: new[]
                {
                    new NarrativeFactMutation(NarrativeFactKey.NexaPhytoCorruptionLevel, FactMutationOp.Max, 50)
                },
                saliencePriority: 9,
                speaker: "Ucup"));

            beats.Add(StoryBeatData.CreateRuntimeInstance(
                "D40_DAWN_GUARDIAN", 4, StoryTriggerType.Dawn, StoryDeliveryType.HudBanner,
                "Day 40 — Tremors at the Sinkhole",
                "Heavy footfalls circle the fence line. Sharpen tools and cook combat rations before nightfall!",
                day: 40,
                saliencePriority: 9,
                speaker: "Ucup"));

            beats.Add(StoryBeatData.CreateRuntimeInstance(
                "D40_CYCLOPS_SPAWN", 4, StoryTriggerType.BossSpawn, StoryDeliveryType.BossIntro,
                "Cyclops Tuber Maw",
                "The First Guardian tears out of the sinkhole clearing—one glaring eye locked onto the farmhouse!",
                day: 40, bossType: EnemyType.CyclopsTuberMaw,
                saliencePriority: 10,
                speaker: "System",
                shake: true, shakeIntensity: 0.7f, shakeDuration: 0.9f));

            beats.Add(StoryBeatData.CreateRuntimeInstance(
                "D40_CYCLOPS_VICTORY", 4, StoryTriggerType.BossDeath, StoryDeliveryType.DialogueBox,
                "The First Guardian Fallen",
                "The Cyclops collapses beside the south ridge, splitting open a sunken stairwell lined with warm stone. " +
                "Tomorrow, I follow the corridor beneath Greenhollow.",
                day: 40, bossType: EnemyType.CyclopsTuberMaw,
                mutations: new[]
                {
                    new NarrativeFactMutation(NarrativeFactKey.NexaPhytoTruthLevel, FactMutationOp.Max, 6),
                    new NarrativeFactMutation(NarrativeFactKey.TrophyUnlockedBitmask, FactMutationOp.BitwiseOr, 1)
                },
                saliencePriority: 10,
                speaker: "Ucup"));

            // =========================================================================
            // ARC 5 (DAYS 41–50): THE UNDERGROUND (DAY 50 HEARTROOT DISCOVERY)
            // =========================================================================
            beats.Add(StoryBeatData.CreateRuntimeInstance(
                "D41_ARC5_START", 5, StoryTriggerType.Dawn, StoryDeliveryType.HudBanner,
                "Arc 5: The Underground",
                "Steam breathes out of the stairwell unlocked beyond the sinkhole. The roots run deep.",
                day: 41,
                saliencePriority: 8,
                speaker: "Ucup"));

            var d50Beat = StoryBeatData.CreateRuntimeInstance(
                "D50_HEARTROOT_DISCOVERY", 5, StoryTriggerType.Dawn, StoryDeliveryType.DialogueBox,
                "Day 50 — The Heartroot",
                "Halfway through the season, I traced the conduits down to the cavern floor: the Heartroot itself. " +
                "A colossal glowing taproot pulses under the entire Greenhollow valley—alive, feverish, and uncontained.",
                day: 50,
                journal: GetJournal("JOURNAL_05_HEARTROOT_ENTRY"),
                mutations: new[]
                {
                    new NarrativeFactMutation(NarrativeFactKey.HeartrootTruthLevel, FactMutationOp.Max, 7),
                    new NarrativeFactMutation(NarrativeFactKey.HeartrootCorruptionLevel, FactMutationOp.Max, 58)
                },
                saliencePriority: 10,
                speaker: "Ucup");
            d50Beat.dialogueLines = new[]
            {
                new DialogueLine { speaker = "Ucup", text = "The stone stair beneath the south sinkhole opens right onto a vaulted cavern bathed in amber veins." },
                new DialogueLine { speaker = "Ucup", text = "That's the Heartroot from Grandfather's notes—a living taproot feeding the entire valley, running fever-hot." },
                new DialogueLine { speaker = "Ucup", text = "Keep holding the perimeter above ground. If we locate its cracked Regulator, we can stop the mutation at the source." }
            };
            beats.Add(d50Beat);

            // =========================================================================
            // ARC 6 (DAYS 51–60): THE BROKEN REGULATOR (DAY 60 REGULATOR TRUTH)
            // =========================================================================
            beats.Add(StoryBeatData.CreateRuntimeInstance(
                "D51_ARC6_START", 6, StoryTriggerType.Dawn, StoryDeliveryType.HudBanner,
                "Arc 6: Fractured Conduits",
                "Pressure gauges along the cellar pipework chatter wildly before Dawn.",
                day: 51,
                saliencePriority: 8,
                speaker: "Ucup"));

            beats.Add(StoryBeatData.CreateRuntimeInstance(
                "D60_REGULATOR_TRUTH", 6, StoryTriggerType.Dawn, StoryDeliveryType.DialogueBox,
                "Day 60 — The Broken Regulator",
                "Here is why Greenhollow went wild: an ancient brass-and-stone Heartroot Regulator wraps the taproot, " +
                "and its pressure collar is split wide open. Repairing it is the only way to heal the soil permanently.",
                day: 60,
                journal: GetJournal("JOURNAL_06_REGULATOR_SCHEMATIC"),
                mutations: new[]
                {
                    new NarrativeFactMutation(NarrativeFactKey.NexaPhytoTruthLevel, FactMutationOp.Max, 8),
                    new NarrativeFactMutation(NarrativeFactKey.NexaPhytoCorruptionLevel, FactMutationOp.Max, 66)
                },
                saliencePriority: 10,
                speaker: "Ucup"));

            // =========================================================================
            // ARC 7 (DAYS 61–70): THE COLOSSUS (DAY 70 TARO COLOSSUS)
            // =========================================================================
            beats.Add(StoryBeatData.CreateRuntimeInstance(
                "D61_ARC7_START", 7, StoryTriggerType.Dawn, StoryDeliveryType.DialogueBox,
                "Arc 7: Armor Beneath Stone",
                "Heavy basalt-plated Taro roots are converging near the inner shaft—a juggernaut stands between me " +
                "and the Heartroot Regulator housing.",
                day: 61,
                journal: GetJournal("JOURNAL_07_COLOSSUS_LOG"),
                saliencePriority: 9,
                speaker: "Ucup"));

            beats.Add(StoryBeatData.CreateRuntimeInstance(
                "D70_DAWN_COLOSSUS", 7, StoryTriggerType.Dawn, StoryDeliveryType.HudBanner,
                "Day 70 — The Armored Siege",
                "Earthquake rumbles roll through the yard. Keep parries and cooked meals ready for tonight!",
                day: 70,
                saliencePriority: 9,
                speaker: "Ucup"));

            beats.Add(StoryBeatData.CreateRuntimeInstance(
                "D70_COLOSSUS_SPAWN", 7, StoryTriggerType.BossSpawn, StoryDeliveryType.BossIntro,
                "Taro Colossus",
                "Towering plates of fossilized Taro rise over the perimeter—the armored warden of the Regulator shaft!",
                day: 70, bossType: EnemyType.TaroColossus,
                saliencePriority: 10,
                speaker: "System",
                shake: true, shakeIntensity: 0.9f, shakeDuration: 1.1f));

            beats.Add(StoryBeatData.CreateRuntimeInstance(
                "D70_COLOSSUS_VICTORY", 7, StoryTriggerType.BossDeath, StoryDeliveryType.DialogueBox,
                "The Colossus Shattered",
                "Mineral plates shatter across the courtyard as the Colossus falls. The path to the Regulator's main " +
                "collar is open—but the Heartroot itself is swelling faster now.",
                day: 70, bossType: EnemyType.TaroColossus,
                mutations: new[]
                {
                    new NarrativeFactMutation(NarrativeFactKey.TrophyUnlockedBitmask, FactMutationOp.BitwiseOr, 2),
                    new NarrativeFactMutation(NarrativeFactKey.NexaPhytoTruthLevel, FactMutationOp.Max, 9)
                },
                saliencePriority: 10,
                speaker: "Ucup"));

            // =========================================================================
            // ARC 8 (DAYS 71–80): THE DEEPENING CORRUPTION
            // =========================================================================
            beats.Add(StoryBeatData.CreateRuntimeInstance(
                "D71_ARC8_START", 8, StoryTriggerType.Dawn, StoryDeliveryType.DialogueBox,
                "Arc 8: The Deepening Corruption",
                "With the shaft unsealed, pulses from the broken Regulator saturate the terraces ({CorruptionLevel}% blight). " +
                "Every wave hits harder from here on out.",
                day: 71,
                journal: GetJournal("JOURNAL_08_CORRUPTION_REPORT"),
                mutations: new[]
                {
                    new NarrativeFactMutation(NarrativeFactKey.NexaPhytoCorruptionLevel, FactMutationOp.Max, 78)
                },
                saliencePriority: 9,
                speaker: "Ucup"));

            beats.Add(StoryBeatData.CreateRuntimeInstance(
                "D80_CORRUPTION_PEAK", 8, StoryTriggerType.Dawn, StoryDeliveryType.DialogueBox,
                "Day 80 — On the Razor's Edge",
                "Amber static sparks over the fences before dawn. The Heartroot cannot endure many more fractured cycles—time " +
                "to gather final repair components.",
                day: 80,
                mutations: new[]
                {
                    new NarrativeFactMutation(NarrativeFactKey.NexaPhytoCorruptionLevel, FactMutationOp.Max, 86)
                },
                saliencePriority: 10,
                speaker: "Ucup"));

            // =========================================================================
            // ARC 9 (DAYS 81–90): THE FINAL PREPARATION
            // =========================================================================
            beats.Add(StoryBeatData.CreateRuntimeInstance(
                "D81_ARC9_START", 9, StoryTriggerType.Dawn, StoryDeliveryType.DialogueBox,
                "Arc 9: The Final Preparation",
                "Drawn from Grandfather's schematics, I drafted the Regulator stabilization list at the bench. Ten days left " +
                "to finish forging tools, armor, and rations.",
                day: 81,
                journal: GetJournal("JOURNAL_09_REPAIR_LIST"),
                saliencePriority: 9,
                speaker: "Ucup"));

            beats.Add(StoryBeatData.CreateRuntimeInstance(
                "D90_FINAL_PREP_MILESTONE", 9, StoryTriggerType.Dawn, StoryDeliveryType.DialogueBox,
                "Day 90 — Regulator Seals Forged",
                "Ninety nights behind me, and the brass Regulator sleeve sits packed by the workbench. Tomorrow begins " +
                "the final ten nights—The Last Harvest.",
                day: 90,
                mutations: new[]
                {
                    new NarrativeFactMutation(NarrativeFactKey.NexaPhytoCorruptionLevel, FactMutationOp.Max, 94)
                },
                saliencePriority: 10,
                speaker: "Ucup"));

            // =========================================================================
            // ARC 10 (DAYS 91–100): THE LAST HARVEST (DAY 100 THE RANGER & REGULATOR)
            // =========================================================================
            var arc10Dawn = StoryBeatData.CreateRuntimeInstance(
                "D91_ARC10_CRIMSON_SKY", 10, StoryTriggerType.Dawn, StoryDeliveryType.DialogueBox,
                "Arc 10: Crimson Horizon",
                "A deep crimson glow hangs over Greenhollow at dawn. The Heartroot Regulator is redlining—hold the line " +
                "across these final ten nights!",
                day: 91,
                mutations: new[]
                {
                    new NarrativeFactMutation(NarrativeFactKey.NexaPhytoCorruptionLevel, FactMutationOp.Set, 100)
                },
                saliencePriority: 10,
                speaker: "Ucup",
                shake: true, shakeIntensity: 0.35f, shakeDuration: 0.6f);
            arc10Dawn.triggersAtmosphericChange = true;
            beats.Add(arc10Dawn);

            beats.Add(StoryBeatData.CreateRuntimeInstance(
                "D99_EVE_OF_HARVEST", 10, StoryTriggerType.Dusk, StoryDeliveryType.HudBanner,
                "Eve of Day 100",
                "One more sunrise until stabilization. Make every seed, forge upgrade, and dish count!",
                day: 99,
                saliencePriority: 9,
                speaker: "Ucup"));

            beats.Add(StoryBeatData.CreateRuntimeInstance(
                "D100_DAWN_LAST_STAND", 10, StoryTriggerType.Dawn, StoryDeliveryType.DialogueBox,
                "Day 100 — The Last Harvest",
                "Day 100. All conduits converge under the yard tonight. Defeat the apex sentinel guarding the crown " +
                "and lock the Heartroot Regulator back into equilibrium!",
                day: 100,
                saliencePriority: 10,
                speaker: "Ucup"));

            beats.Add(StoryBeatData.CreateRuntimeInstance(
                "D100_RANGER_SPAWN", 10, StoryTriggerType.BossSpawn, StoryDeliveryType.BossIntro,
                "The Ranger",
                "Born from the Heartroot's highest surge, The Ranger steps onto the ridge beneath a crimson sky!",
                day: 100, bossType: EnemyType.TheRanger,
                saliencePriority: 10,
                speaker: "System",
                shake: true, shakeIntensity: 1.0f, shakeDuration: 1.2f));

            var d100Victory = StoryBeatData.CreateRuntimeInstance(
                "D100_VICTORY", 10, StoryTriggerType.BossDeath, StoryDeliveryType.DialogueBox,
                "Heartroot Regulator Repaired",
                "The Ranger dissolves into amber spores as Ucup slams the replacement collar onto the Heartroot Regulator! " +
                "Across Greenhollow, the trembling earth exhales into stillness.",
                day: 100, bossType: EnemyType.TheRanger,
                journal: GetJournal("JOURNAL_10_HEARTROOT_DAWN"),
                criteria: new[]
                {
                    new NarrativeFactCondition(NarrativeFactKey.CurrentDay, FactOperator.GreaterOrEqual, 100)
                },
                mutations: new[]
                {
                    new NarrativeFactMutation(NarrativeFactKey.TheRangerSlayed, FactMutationOp.Set, 1),
                    new NarrativeFactMutation(NarrativeFactKey.HeartrootTruthLevel, FactMutationOp.Set, 10),
                    new NarrativeFactMutation(NarrativeFactKey.HeartrootCorruptionLevel, FactMutationOp.Set, 0),
                    new NarrativeFactMutation(NarrativeFactKey.TrophyUnlockedBitmask, FactMutationOp.BitwiseOr, 4)
                },
                saliencePriority: 10,
                speaker: "Ucup");
            d100Victory.dialogueLines = new[]
            {
                new DialogueLine { speaker = "Ucup", text = "The Ranger scatters into harmless gold pollen! Clear out any remaining stragglers before locking the collar!" },
                new DialogueLine { speaker = "Ucup", text = "Tonight Greenhollow breaks free of the blight—Grandfather's homestead will finally know dawn without siege." }
            };
            beats.Add(d100Victory);

            // =========================================================================
            // 15 REACTIVE BOSS COMBAT BARKS (NON-BLOCKING 0s INPUT LOCK) + DAY 101+ ENDLESS
            // =========================================================================
            StoryBeatData CreateCombatBark(string id, int arc, int dayNum, EnemyType boss, string title, string line, int priority = 8, NarrativeFactCondition[] crit = null, RepeatPolicy policy = RepeatPolicy.MatchOnce)
            {
                var b = StoryBeatData.CreateRuntimeInstance(
                    id, arc, StoryTriggerType.BossSpawn, StoryDeliveryType.CombatBark,
                    title, line, day: dayNum, bossType: boss,
                    criteria: crit, repeatPolicy: policy, saliencePriority: priority, speaker: "Ucup");
                b.isNonBlockingBark = true;
                return b;
            }

            beats.Add(CreateCombatBark("D45_CYCLOPS_BARK", 5, 45, EnemyType.CyclopsTuberMaw,
                "Day 45 — Twilight Stalker", "Another single-eyed Cyclops stalks up from the sinkhole mist—stay mobile!"));
            beats.Add(CreateCombatBark("D50_CYCLOPS_BARK", 5, 50, EnemyType.CyclopsTuberMaw,
                "Day 50 — Cavern Sentinel", "A cavern Cyclops surged up after our discovery! Cut it down before it reaches the plots!"));
            beats.Add(CreateCombatBark("D55_CYCLOPS_BARK", 6, 55, EnemyType.CyclopsTuberMaw,
                "Day 55 — Sinkhole Alpha", "Pressure spikes underground draw another Cyclops Alpha toward the fence!"));
            beats.Add(CreateCombatBark("D60_CYCLOPS_BARK", 6, 60, EnemyType.CyclopsTuberMaw,
                "Day 60 — Conduit Warden", "Watch your flanks—an alpha Cyclops is guarding the broken conduit ridge!"));
            beats.Add(CreateCombatBark("D75_COLOSSUS_BARK", 8, 75, EnemyType.TaroColossus,
                "Day 75 — Basalt Breaker", "An armored Taro Colossus hits the perimeter! Bait its slam and punish the backswing!"));
            beats.Add(CreateCombatBark("D78_RANGER_VANGUARD_SPAWN", 8, 78, EnemyType.TheRanger,
                "Day 78 — Ranger Vanguard", "Watch the shadows—The Ranger's vanguard marksman has stepped onto the field early!"));

            var vanguardRetreat = StoryBeatData.CreateRuntimeInstance(
                "D78_RANGER_VANGUARD_RETREAT", 8, StoryTriggerType.BossDeath, StoryDeliveryType.CombatBark,
                "Vanguard Driven Back",
                "That vanguard marksman vanished into the spore haze before hitting the dust—it's only probing our defenses ahead of Day 100!",
                day: 0, bossType: EnemyType.TheRanger,
                criteria: new[] { new NarrativeFactCondition(NarrativeFactKey.CurrentDay, FactOperator.LessOrEqual, 99) },
                mutations: new[] { new NarrativeFactMutation(NarrativeFactKey.RangerVanguardKills, FactMutationOp.Add, 1) },
                repeatPolicy: RepeatPolicy.AlwaysRepeatable, saliencePriority: 9, speaker: "Ucup");
            vanguardRetreat.isNonBlockingBark = true;
            beats.Add(vanguardRetreat);

            beats.Add(CreateCombatBark("D80_COLOSSUS_BARK", 8, 80, EnemyType.TaroColossus,
                "Day 80 — Stoneheart Colossus", "A Stoneheart Colossus lumbers through the gate—hold the terrace line!"));
            beats.Add(CreateCombatBark("D82_RANGER_VANGUARD_BARK", 9, 82, EnemyType.TheRanger,
                "Day 82 — Vanguard Snipers", "A Ranger sniper prowls the brush—keep moving between shots!"));
            beats.Add(CreateCombatBark("D85_DUAL_GUARDIAN_BARK", 9, 85, EnemyType.CyclopsTuberMaw,
                "Day 85 — Twin Siege (Cyclops)", "Two bosses at once?! Watch the Cyclops lunging from the brush!"));
            beats.Add(CreateCombatBark("D85_DUAL_COLOSSUS_BARK", 9, 85, EnemyType.TaroColossus,
                "Day 85 — Twin Siege (Colossus)", "And a Taro Colossus beside it—isolate one giant at a time!"));
            beats.Add(CreateCombatBark("D86_RANGER_VANGUARD_BARK", 9, 86, EnemyType.TheRanger,
                "Day 86 — Ranger Scout", "The Ranger's shadow returns on the ridge—don't drop your guard!"));
            beats.Add(CreateCombatBark("D90_COLOSSUS_BARK", 9, 90, EnemyType.TaroColossus,
                "Day 90 — Warden of Outer Seals", "Last Colossus before the Crimson Surge—crack its basalt shell!"));
            beats.Add(CreateCombatBark("D92_RANGER_VANGUARD_BARK", 10, 92, EnemyType.TheRanger,
                "Day 92 — Redline Overseer", "The Ranger enters the crimson haze—its main confrontation awaits on Day 100!"));
            beats.Add(CreateCombatBark("D95_COLOSSUS_BARK", 10, 95, EnemyType.TaroColossus,
                "Day 95 — Siege Colossus", "A massive Taro Colossus charges under red skies—five nights left!"));
            beats.Add(CreateCombatBark("D96_RANGER_VANGUARD_BARK", 10, 96, EnemyType.TheRanger,
                "Day 96 — Ranger Commando", "Another Vanguard phantom! Drive it off and prepare for Day 100!"));

            var endlessDawn = StoryBeatData.CreateRuntimeInstance(
                "D101_ENDLESS_DAWN", 10, StoryTriggerType.Dawn, StoryDeliveryType.HudBanner,
                "Day 101+ — Endless Free-Farm",
                "With the Heartroot Regulator sealed, Greenhollow welcomes peaceful harvests—and endless nights for defenders who stay!",
                day: 101,
                saliencePriority: 9,
                speaker: "Ucup");
            beats.Add(endlessDawn);

            var endlessCrit = new[] { new NarrativeFactCondition(NarrativeFactKey.CurrentDay, FactOperator.GreaterOrEqual, 101) };
            var endlessCyclops = CreateCombatBark("ENDLESS_CYCLOPS_BARK", 10, 0, EnemyType.CyclopsTuberMaw,
                "Endless Ridge Stalker", "A stray Cyclops Tuber Maw prowls Greenhollow's restored perimeter!",
                priority: 5, crit: endlessCrit, policy: RepeatPolicy.CooldownDays);
            endlessCyclops.cooldownDays = 1;
            beats.Add(endlessCyclops);

            var endlessColossus = CreateCombatBark("ENDLESS_COLOSSUS_BARK", 10, 0, EnemyType.TaroColossus,
                "Endless Stone Warden", "A wandering Taro Colossus rises beyond the terraces—show it we still hold this valley!",
                priority: 5, crit: endlessCrit, policy: RepeatPolicy.CooldownDays);
            endlessColossus.cooldownDays = 1;
            beats.Add(endlessColossus);

            var endlessRanger = CreateCombatBark("ENDLESS_RANGER_BARK", 10, 0, EnemyType.TheRanger,
                "Endless Phantom Ranger", "A shadow Ranger emerges under open skies—stand your ground!",
                priority: 5, crit: endlessCrit, policy: RepeatPolicy.CooldownDays);
            endlessRanger.cooldownDays = 1;
            beats.Add(endlessRanger);

            var epilogueBeat = StoryBeatData.CreateRuntimeInstance(
                "EPILOGUE_STATS", 10, StoryTriggerType.Custom, StoryDeliveryType.FullScreenOverlay,
                "Greenhollow Restored",
                "After 100 nights of toil and defense, the Heartroot Regulator beats steady beneath Grandfather's farm.\n\n" +
                "Greenhollow awakens to uncorrupted morning sun. Thank you for bringing the Last Harvest home.",
                day: 0,
                criteria: new[]
                {
                    new NarrativeFactCondition(NarrativeFactKey.TheRangerSlayed, FactOperator.GreaterOrEqual, 1)
                },
                saliencePriority: 10,
                speaker: "Greenhollow Ledger");
            epilogueBeat.prerequisiteBeatIds = new[] { "D100_VICTORY" };
            beats.Add(epilogueBeat);

            // =========================================================================
            // REACTIVE WORLD & DREAM STORYLETS (ZERO-GC CONTEXTUAL BEATS)
            // =========================================================================
            beats.Add(StoryBeatData.CreateRuntimeInstance(
                "WORKBENCH_CRAFTED", 1, StoryTriggerType.WeaponUpgradedAtBench, StoryDeliveryType.HudBanner,
                "Tempered at the Workbench",
                "Infusing Greenhollow roots into cold steel—each upgrade tips the odds back toward daylight.",
                day: 0,
                saliencePriority: 4,
                speaker: "Ucup"));

            beats.Add(StoryBeatData.CreateRuntimeInstance(
                "FIRST_HARVEST_REACTION", 1, StoryTriggerType.FirstHarvest, StoryDeliveryType.HudBanner,
                "Clean Roots Reclaimed",
                "A full basket harvested before nightfall. Clean them at the sink or cook rations at the stove!",
                day: 0,
                saliencePriority: 3,
                speaker: "Ucup"));

            var merchantBeat = StoryBeatData.CreateRuntimeInstance(
                "MERCHANT_WELCOME", 1, StoryTriggerType.MerchantOpen, StoryDeliveryType.HudBanner,
                "Supply Exchange",
                "Fresh heirloom seed packets and pantry stock ready to sustain another stretch in Greenhollow.",
                day: 0,
                repeatPolicy: RepeatPolicy.CooldownDays,
                saliencePriority: 2,
                speaker: "Merchant");
            merchantBeat.cooldownDays = 3;
            beats.Add(merchantBeat);

            var trophyBeat = StoryBeatData.CreateRuntimeInstance(
                "TROPHY_INSPECTED", 4, StoryTriggerType.TrophyInspected, StoryDeliveryType.DialogueBox,
                "Cabinet of Guardians",
                "Fossilized horns and brass shards resting inside Grandfather's oak trophy case—proof the valley is healing.",
                day: 0,
                criteria: new[]
                {
                    new NarrativeFactCondition(NarrativeFactKey.TrophyUnlockedBitmask, FactOperator.GreaterOrEqual, 1)
                },
                repeatPolicy: RepeatPolicy.CooldownDays,
                saliencePriority: 3,
                speaker: "Ucup");
            trophyBeat.cooldownDays = 2;
            beats.Add(trophyBeat);

            beats.Add(StoryBeatData.CreateRuntimeInstance(
                "DREAM_ARC1", 1, StoryTriggerType.Sleep, StoryDeliveryType.DreamSequence,
                "Roots in the Dark",
                "In half-sleep, golden veins trace patterns beneath the floorboards—waiting to be tended, not feared.",
                day: 0,
                saliencePriority: 2,
                speaker: "Dream"));

            beats.Add(StoryBeatData.CreateRuntimeInstance(
                "DREAM_HEARTROOT", 5, StoryTriggerType.Sleep, StoryDeliveryType.DreamSequence,
                "The Pulse Below",
                "A slow, steady heartbeat echoes through the stone foundation—like Grandfather's clockwork ticking deep underground.",
                day: 0,
                saliencePriority: 4,
                speaker: "Dream"));

            beats.Add(StoryBeatData.CreateRuntimeInstance(
                "DREAM_LAST_HARVEST", 9, StoryTriggerType.Sleep, StoryDeliveryType.DreamSequence,
                "Before Dawn Breaks",
                "The crimson haze softens into emerald shoots in the distance. Hold on—the Last Harvest is almost within reach.",
                day: 0,
                saliencePriority: 6,
                speaker: "Dream"));

            BakeTriggerBuckets(beats);
            return beats;
        }

        public static void BakeTriggerBuckets(List<StoryBeatData> beats)
        {
            _cachedBeats = beats;
            _triggerBuckets = new Dictionary<StoryTriggerType, List<StoryBeatData>>();

            if (beats == null) return;

            for (int i = 0; i < beats.Count; i++)
            {
                var b = beats[i];
                if (b == null) continue;

                if (!_triggerBuckets.TryGetValue(b.triggerType, out var list))
                {
                    list = new List<StoryBeatData>();
                    _triggerBuckets[b.triggerType] = list;
                }
                list.Add(b);
            }
        }

        public static IReadOnlyList<StoryBeatData> GetBeatsForTrigger(StoryTriggerType trigger)
        {
            if (_triggerBuckets == null)
            {
                CreateDefaultStoryBeats();
            }

            if (_triggerBuckets != null && _triggerBuckets.TryGetValue(trigger, out var list))
            {
                return list;
            }
            return Array.Empty<StoryBeatData>();
        }
    }
}
