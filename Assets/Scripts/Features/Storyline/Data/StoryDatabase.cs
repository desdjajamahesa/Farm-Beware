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
        internal static void ResetStaticState()
        {
            _triggerBuckets = null;
            _cachedBeats = null;
            _cachedJournals = null;
        }

        public static List<JournalEntryData> CreateDefaultJournalEntries()
        {
            static JournalEntryData J(string id, int ch, string title, string author, string text, int order) =>
                JournalEntryData.CreateRuntimeInstance(id, ch, title, author, text, order: order);

            var list = new List<JournalEntryData>(10)
            {
                J("JOURNAL_01_HOMESTEAD_DEED", 1, "Greenhollow Homestead Deed", "Grandfather's Desk Note",
                    "Greenhollow Parcel - Outer Hollow Farm.\n\n\"If you are reading this, Ucup, the orchard has gone wild again. The soil down on the south flat hums after sundown, and roots have grown teeth. Keep your lamp lit, draw from the upper well, and lock the door before the crimson mist rises.\"", 1),
                J("JOURNAL_02_SOIL_SAMPLES", 2, "Field Survey: Mutated Soil", "Grandfather's Research Notebook",
                    "Daylight Survey Log #14:\n\nFaint radiation traces linger in the subsoil across Greenhollow's lower terraces. Sweet Potato vines warp first into aggressive swarms, while deeper Taro clusters fuse minerals around their hides. Fresh well water in the kitchen sink still strips the glowing residue right off harvested roots.", 2),
                J("JOURNAL_03_THREE_SEEDS", 3, "Almanac of the Three Seeds", "Grandfather's Seed Ledger",
                    "Sweet Potato, Taro, and Corn react violently—yet predictably—to the underground anomaly.\n\nRefined extracts at the workbench turn Sweet Potato into swift agility gear, Taro into dense carapace plating, and Corn into pressurized ballistic shells. Grow all three, or the night will outpace you.", 3),
                J("JOURNAL_04_CYCLOPS_RECORD", 4, "The First Guardian Sighting", "Charred Watchtower Sketch",
                    "A massive single-eyed Tuber Maw stalks the outer sinkhole line whenever deep tremors surge.\n\nIts core beats in time with pulses rising from beneath the cellar stones. Defeating it may finally open a way down into whatever still breathes under Greenhollow.", 4),
                J("JOURNAL_05_HEARTROOT_ENTRY", 5, "Subterranean Survey: The Heartroot", "Ucup's Underground Notes",
                    "Behind the shattered sinkhole wall lies a vaulted cavern webbed with glowing amber tendrils.\n\nGrandfather called it the Heartroot: an ancient botanical core threading through the entire valley. The soil here isn't poisoned by outsiders—it's reacting to a living engine starving for stability.", 5),
                J("JOURNAL_06_REGULATOR_SCHEMATIC", 6, "The Broken Heartroot Regulator", "Old Brass Assembly Blueprint",
                    "Brass-and-basalt conduit housings ring the lower chamber, meant to throttle the Heartroot's pulse.\n\nThree pressure locks have cracked clean through. Every surge leaks unshielded radiation upward into the beds, warping the seeds before dawn can settle them.", 6),
                J("JOURNAL_07_COLOSSUS_LOG", 7, "Excavation Warning: The Colossus", "Grandfather's Final Margin Note",
                    "A towering Taro Colossus guards the central Regulator collar.\n\nStone-hard tuber bark shrugs off glancing blows. Only cooked sustenance, sharp workbench tempering, and patient dodges can crack its armor when it charges the ring.", 7),
                J("JOURNAL_08_CORRUPTION_REPORT", 8, "Deepening Corruption Telemetry", "Ucup's Aquifer Readings",
                    "With the outer guardians down, raw Heartroot pulses reach the surface faster each week.\n\nSoil moisture sours faster unless tended carefully, and night waves are marshaling all three mutated strains together. Repairing the Regulator won't happen unless the farm holds through the apex surge.", 8),
                J("JOURNAL_09_REPAIR_LIST", 9, "Regulator Stabilization Checklist", "Ucup's Workbench Diagram",
                    "Replacement sleeves machined from tempered Taro shell, Sweet Potato tension springs, and Corn seals are packed and ready for final assembly.\n\nOne dominant sentinel—The Ranger—still commands the ridge gunfire above the main shaft. Hold the yard through Night 100 and lock the Heartroot Regulator home.", 9),
                J("JOURNAL_10_HEARTROOT_DAWN", 10, "The Last Harvest: Greenhollow Restored", "Ucup's Closing Ledger",
                    "Day 100 ended with sparks cooling along the repaired brass collar.\n\nThe Heartroot's glow faded from fever crimson to calm ember gold. Grandfather's crops can finally grow as food again—and Greenhollow belongs to the living once more.", 10)
            };

            _cachedJournals = list;
            return list;
        }

        private static NarrativeFactCondition[] Cond(NarrativeFactKey key, FactOperator op, int value) =>
            new[] { new NarrativeFactCondition(key, op, value) };

        private static NarrativeFactMutation Mut(NarrativeFactKey key, FactMutationOp op, int value) =>
            new NarrativeFactMutation(key, op, value);

        private static NarrativeFactMutation[] Mut1(NarrativeFactKey key, FactMutationOp op, int value) =>
            new[] { new NarrativeFactMutation(key, op, value) };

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

            StoryBeatData Beat(
                string id, int arc, StoryTriggerType trigger, StoryDeliveryType delivery, string title, string text,
                int day = 0, int wave = 0, EnemyType? boss = null, string journalId = null,
                NarrativeFactCondition[] crit = null, NarrativeFactMutation[] muts = null,
                RepeatPolicy policy = RepeatPolicy.MatchOnce, int priority = 9, string speaker = "Ucup",
                bool shake = false, float shakeInt = 0f, float shakeDur = 0f, int cooldown = 0, DialogueLine[] lines = null)
            {
                var b = StoryBeatData.CreateRuntimeInstance(
                    id, arc, trigger, delivery, title, text, day: day, wave: wave, bossType: boss ?? EnemyType.TuberMaw,
                    journal: journalId != null ? GetJournal(journalId) : null,
                    criteria: crit, mutations: muts, repeatPolicy: policy, saliencePriority: priority,
                    speaker: speaker, shake: shake, shakeIntensity: shakeInt, shakeDuration: shakeDur);
                if (cooldown > 0) b.cooldownDays = cooldown;
                if (lines != null) b.dialogueLines = lines;
                if (delivery == StoryDeliveryType.CombatBark) b.isNonBlockingBark = true;
                return b;
            }

            StoryBeatData Dawn(string id, int arc, int day, string title, string text, string journalId = null,
                NarrativeFactCondition[] crit = null, NarrativeFactMutation[] muts = null, int priority = 9,
                bool shake = false, float shakeInt = 0f, float shakeDur = 0f, DialogueLine[] lines = null) =>
                Beat(id, arc, StoryTriggerType.Dawn, StoryDeliveryType.DialogueBox, title, text, day,
                    journalId: journalId, crit: crit, muts: muts, priority: priority,
                    shake: shake, shakeInt: shakeInt, shakeDur: shakeDur, lines: lines);

            StoryBeatData Banner(string id, int arc, StoryTriggerType trigger, string title, string text,
                int day = 0, NarrativeFactCondition[] crit = null, RepeatPolicy policy = RepeatPolicy.MatchOnce,
                int priority = 8, string speaker = "Ucup", int cooldown = 0) =>
                Beat(id, arc, trigger, StoryDeliveryType.HudBanner, title, text, day,
                    crit: crit, policy: policy, priority: priority, speaker: speaker, cooldown: cooldown);

            StoryBeatData BossSpawn(string id, int arc, int day, EnemyType boss, string title, string text, float shakeInt, float shakeDur) =>
                Beat(id, arc, StoryTriggerType.BossSpawn, StoryDeliveryType.BossIntro, title, text, day,
                    boss: boss, priority: 10, speaker: "System", shake: true, shakeInt: shakeInt, shakeDur: shakeDur);

            StoryBeatData Bark(string id, int arc, int day, EnemyType boss, string title, string line,
                int priority = 8, NarrativeFactCondition[] crit = null, RepeatPolicy policy = RepeatPolicy.MatchOnce, int cooldown = 0) =>
                Beat(id, arc, StoryTriggerType.BossSpawn, StoryDeliveryType.CombatBark, title, line, day,
                    boss: boss, crit: crit, policy: policy, priority: priority, cooldown: cooldown);

            var endlessCrit = Cond(NarrativeFactKey.CurrentDay, FactOperator.GreaterOrEqual, 101);
            var arc10Dawn = Dawn("D91_ARC10_CRIMSON_SKY", 10, 91, "Arc 10: Crimson Horizon",
                "A deep crimson glow hangs over Greenhollow at dawn. The Heartroot Regulator is redlining—hold the line across these final ten nights!",
                muts: Mut1(NarrativeFactKey.NexaPhytoCorruptionLevel, FactMutationOp.Set, 100),
                priority: 10, shake: true, shakeInt: 0.35f, shakeDur: 0.6f);
            arc10Dawn.triggersAtmosphericChange = true;

            var epilogueBeat = Beat("EPILOGUE_STATS", 10, StoryTriggerType.Custom, StoryDeliveryType.FullScreenOverlay,
                "Greenhollow Restored",
                "After 100 nights of toil and defense, the Heartroot Regulator beats steady beneath Grandfather's farm.\n\nGreenhollow awakens to uncorrupted morning sun. Thank you for bringing the Last Harvest home.",
                crit: Cond(NarrativeFactKey.TheRangerSlayed, FactOperator.GreaterOrEqual, 1),
                priority: 10, speaker: "Greenhollow Ledger");
            epilogueBeat.prerequisiteBeatIds = new[] { "D100_VICTORY" };

            var beats = new List<StoryBeatData>(42)
            {
                Beat("PROLOGUE", 1, StoryTriggerType.GameStart, StoryDeliveryType.FullScreenOverlay, "Greenhollow Homestead",
                    "Years after Grandfather left the keys behind, Ucup returns to the silent homestead at the edge of Greenhollow. Get inside before dark, rest until Dawn, and see what still sleeps beneath this soil.",
                    muts: new[] { Mut(NarrativeFactKey.NexaPhytoTruthLevel, FactMutationOp.Set, 1), Mut(NarrativeFactKey.NexaPhytoCorruptionLevel, FactMutationOp.Set, 5) }, priority: 10),

                // Arc 1 (Days 1-10)
                Dawn("D1_MANIFEST_FOUND", 1, 1, "Arc 1: The Return",
                    "Grandfather's homestead deed and margin letter were tucked inside the front ledger box. Till a plot, draw clean well water, and plant Sweet Potato before sunset settles over Greenhollow.",
                    journalId: "JOURNAL_01_HOMESTEAD_DEED", crit: Cond(NarrativeFactKey.IntroCutsceneCompleted, FactOperator.GreaterOrEqual, 1), priority: 10,
                    lines: new[]
                    {
                        new DialogueLine { speaker = "Ucup", text = "Morning light finally reaches the porch. Grandfather's homestead deed was tucked right inside the ledger box." },
                        new DialogueLine { speaker = "Ucup", text = "In the margin he wrote: 'Tend the terraces, draw clean aquifer water, and fortify the fence before sunset.'" },
                        new DialogueLine { speaker = "Ucup", text = "Let's check the fridge stores, till the first loam plot, and plant Sweet Potato before Dusk settles." }
                    }),
                Banner("D1_WELL_WATER_100", 1, StoryTriggerType.WellWaterRefilled, "Upper Well Aquifer",
                    "At least the stone well still taps clean water ({WaterLiters}L drawn). Enough to keep new shoots hydrated.",
                    crit: Cond(NarrativeFactKey.TotalWellWaterDrawnLiters, FactOperator.GreaterOrEqual, 50), priority: 3),
                Beat("D1_FIRST_TILL", 1, StoryTriggerType.FirstTill, StoryDeliveryType.DialogueBox, "Buried Conduit",
                    "Whoa—my hoe just hit something metal! A damp copper-and-brass conduit runs straight underneath Grandfather's south plot. What kind of machinery did they bury beneath Greenhollow?",
                    muts: Mut1(NarrativeFactKey.NexaPhytoTruthLevel, FactMutationOp.Max, 2), priority: 6),
                Banner("D1_FIRST_PLANT", 1, StoryTriggerType.FirstPlant, "First Roots in Loam",
                    "Sweet Potato slips pressed into warm soil. Water them well before Dusk.", priority: 2),
                Banner("D1_DUSK_WARNING", 1, StoryTriggerType.Dusk, "Dusk Over Greenhollow",
                    "16:00 — Cold vapor lifts from the furrows. Mutated tubers stir when the sun drops!", day: 1),
                Beat("D1_NIGHT_START", 1, StoryTriggerType.WaveStart, StoryDeliveryType.DialogueBox, "Roots That Walk",
                    "Sweet Potatoes bursting out of the soil?! Something underground has twisted the harvest itself—grab your weapon!",
                    day: 1, wave: 1, muts: Mut1(NarrativeFactKey.NexaPhytoTruthLevel, FactMutationOp.Max, 3)),
                Banner("D1_NIGHT_CLEARED", 1, StoryTriggerType.WaveCleared, "Dawn Earned",
                    "First night survived. Rest in bed when ready to face the next harvest.", day: 1, priority: 7),
                Dawn("D10_ARC1_MILESTONE", 1, 10, "Day 10 — Survival Takes Root",
                    "Ten nights clearing Tuber Maws off Grandfather's terraces. Yet every morning the loam feels warmer underfoot, as if a deeper seam is waking up.",
                    muts: Mut1(NarrativeFactKey.NexaPhytoCorruptionLevel, FactMutationOp.Max, 15)),

                // Arc 2 (Days 11-20)
                Dawn("D11_ARC2_START", 2, 11, "Arc 2: The Corrupted Soil",
                    "Thick-shelled Taro stalks were waiting near the trellises before sunrise. I pulled Grandfather's soil notebook out of storage—radiation telemetry down the terraces is climbing.",
                    journalId: "JOURNAL_02_SOIL_SAMPLES",
                    muts: new[] { Mut(NarrativeFactKey.NexaPhytoTruthLevel, FactMutationOp.Max, 4), Mut(NarrativeFactKey.NexaPhytoCorruptionLevel, FactMutationOp.Max, 22) }),
                Banner("D12_SINK_WASH_TARO", 1, StoryTriggerType.CropWashedInSink, "Cleansed in Well Water",
                    "The ash-gray residue washes clean under cold well water, leaving sound Taro fit for cooking or crafting.",
                    crit: Cond(NarrativeFactKey.WashedCount_Taro, FactOperator.GreaterOrEqual, 1), priority: 5),
                Dawn("D20_ARC2_MILESTONE", 2, 20, "Day 20 — Grandfather's Research",
                    "Cross-checking Grandfather's notebook confirms it: the contamination radiates upward from beneath the cellar line, strengthening both our crops and the creatures hunting them.",
                    muts: Mut1(NarrativeFactKey.NexaPhytoCorruptionLevel, FactMutationOp.Max, 30)),

                // Arc 3 (Days 21-30)
                Dawn("D21_ARC3_START", 3, 21, "Arc 3: The Three Seeds",
                    "Long-range Corn Musketeers have begun firing from the dark ridges! Grandfather's Three Seeds Almanac shows how Sweet Potato, Taro, and Corn each forge different gear at the workbench.",
                    journalId: "JOURNAL_03_THREE_SEEDS",
                    muts: new[] { Mut(NarrativeFactKey.NexaPhytoTruthLevel, FactMutationOp.Max, 5), Mut(NarrativeFactKey.NexaPhytoCorruptionLevel, FactMutationOp.Max, 38) }),
                Dawn("D30_ARC3_MILESTONE", 3, 30, "Day 30 — Roots Balanced",
                    "Thirty days defending the terraces. Sweet Potato, Taro, and Corn are all thriving under care—yet the earth trembles louder along the outer sinkhole every twilight.",
                    muts: Mut1(NarrativeFactKey.NexaPhytoCorruptionLevel, FactMutationOp.Max, 45)),

                // Arc 4 (Days 31-40)
                Dawn("D31_ARC4_START", 4, 31, "Arc 4: The First Guardian",
                    "Deep thuds shake the floorboards before first light. Grandfather's tower sketch warns of an alpha single-eyed Tuber Maw guarding the sinkhole approach.",
                    journalId: "JOURNAL_04_CYCLOPS_RECORD", muts: Mut1(NarrativeFactKey.NexaPhytoCorruptionLevel, FactMutationOp.Max, 50)),
                Banner("D40_DAWN_GUARDIAN", 4, StoryTriggerType.Dawn, "Day 40 — Tremors at the Sinkhole",
                    "Heavy footfalls circle the fence line. Sharpen tools and cook combat rations before nightfall!", day: 40, priority: 9),
                BossSpawn("D40_CYCLOPS_SPAWN", 4, 40, EnemyType.CyclopsTuberMaw, "Cyclops Tuber Maw",
                    "The First Guardian tears out of the sinkhole clearing—one glaring eye locked onto the farmhouse!", 0.7f, 0.9f),
                Beat("D40_CYCLOPS_VICTORY", 4, StoryTriggerType.BossDeath, StoryDeliveryType.DialogueBox, "The First Guardian Fallen",
                    "The Cyclops collapses beside the south ridge, splitting open a sunken stairwell lined with warm stone. Tomorrow, I follow the corridor beneath Greenhollow.",
                    day: 40, boss: EnemyType.CyclopsTuberMaw,
                    muts: new[] { Mut(NarrativeFactKey.NexaPhytoTruthLevel, FactMutationOp.Max, 6), Mut(NarrativeFactKey.TrophyUnlockedBitmask, FactMutationOp.BitwiseOr, 1) }, priority: 10),

                // Arc 5 (Days 41-50)
                Banner("D41_ARC5_START", 5, StoryTriggerType.Dawn, "Arc 5: The Underground",
                    "Steam breathes out of the stairwell unlocked beyond the sinkhole. The roots run deep.", day: 41),
                Dawn("D50_HEARTROOT_DISCOVERY", 5, 50, "Day 50 — The Heartroot",
                    "Halfway through the season, I traced the conduits down to the cavern floor: the Heartroot itself. A colossal glowing taproot pulses under the entire Greenhollow valley—alive, feverish, and uncontained.",
                    journalId: "JOURNAL_05_HEARTROOT_ENTRY",
                    muts: new[] { Mut(NarrativeFactKey.HeartrootTruthLevel, FactMutationOp.Max, 7), Mut(NarrativeFactKey.HeartrootCorruptionLevel, FactMutationOp.Max, 58) }, priority: 10,
                    lines: new[]
                    {
                        new DialogueLine { speaker = "Ucup", text = "The stone stair beneath the south sinkhole opens right onto a vaulted cavern bathed in amber veins." },
                        new DialogueLine { speaker = "Ucup", text = "That's the Heartroot from Grandfather's notes—a living taproot feeding the entire valley, running fever-hot." },
                        new DialogueLine { speaker = "Ucup", text = "Keep holding the perimeter above ground. If we locate its cracked Regulator, we can stop the mutation at the source." }
                    }),

                // Arc 6 (Days 51-60)
                Banner("D51_ARC6_START", 6, StoryTriggerType.Dawn, "Arc 6: Fractured Conduits",
                    "Pressure gauges along the cellar pipework chatter wildly before Dawn.", day: 51),
                Dawn("D60_REGULATOR_TRUTH", 6, 60, "Day 60 — The Broken Regulator",
                    "Here is why Greenhollow went wild: an ancient brass-and-stone Heartroot Regulator wraps the taproot, and its pressure collar is split wide open. Repairing it is the only way to heal the soil permanently.",
                    journalId: "JOURNAL_06_REGULATOR_SCHEMATIC",
                    muts: new[] { Mut(NarrativeFactKey.NexaPhytoTruthLevel, FactMutationOp.Max, 8), Mut(NarrativeFactKey.NexaPhytoCorruptionLevel, FactMutationOp.Max, 66) }, priority: 10),

                // Arc 7 (Days 61-70)
                Dawn("D61_ARC7_START", 7, 61, "Arc 7: Armor Beneath Stone",
                    "Heavy basalt-plated Taro roots are converging near the inner shaft—a juggernaut stands between me and the Heartroot Regulator housing.",
                    journalId: "JOURNAL_07_COLOSSUS_LOG"),
                Banner("D70_DAWN_COLOSSUS", 7, StoryTriggerType.Dawn, "Day 70 — The Armored Siege",
                    "Earthquake rumbles roll through the yard. Keep parries and cooked meals ready for tonight!", day: 70, priority: 9),
                BossSpawn("D70_COLOSSUS_SPAWN", 7, 70, EnemyType.TaroColossus, "Taro Colossus",
                    "Towering plates of fossilized Taro rise over the perimeter—the armored warden of the Regulator shaft!", 0.9f, 1.1f),
                Beat("D70_COLOSSUS_VICTORY", 7, StoryTriggerType.BossDeath, StoryDeliveryType.DialogueBox, "The Colossus Shattered",
                    "Mineral plates shatter across the courtyard as the Colossus falls. The path to the Regulator's main collar is open—but the Heartroot itself is swelling faster now.",
                    day: 70, boss: EnemyType.TaroColossus,
                    muts: new[] { Mut(NarrativeFactKey.TrophyUnlockedBitmask, FactMutationOp.BitwiseOr, 2), Mut(NarrativeFactKey.NexaPhytoTruthLevel, FactMutationOp.Max, 9) }, priority: 10),

                // Arc 8 (Days 71-80)
                Dawn("D71_ARC8_START", 8, 71, "Arc 8: The Deepening Corruption",
                    "With the shaft unsealed, pulses from the broken Regulator saturate the terraces ({CorruptionLevel}% blight). Every wave hits harder from here on out.",
                    journalId: "JOURNAL_08_CORRUPTION_REPORT", muts: Mut1(NarrativeFactKey.NexaPhytoCorruptionLevel, FactMutationOp.Max, 78)),
                Dawn("D80_CORRUPTION_PEAK", 8, 80, "Day 80 — On the Razor's Edge",
                    "Amber static sparks over the fences before dawn. The Heartroot cannot endure many more fractured cycles—time to gather final repair components.",
                    muts: Mut1(NarrativeFactKey.NexaPhytoCorruptionLevel, FactMutationOp.Max, 86), priority: 10),

                // Arc 9 (Days 81-90)
                Dawn("D81_ARC9_START", 9, 81, "Arc 9: The Final Preparation",
                    "Drawn from Grandfather's schematics, I drafted the Regulator stabilization list at the bench. Ten days left to finish forging tools, armor, and rations.",
                    journalId: "JOURNAL_09_REPAIR_LIST"),
                Dawn("D90_FINAL_PREP_MILESTONE", 9, 90, "Day 90 — Regulator Seals Forged",
                    "Ninety nights behind me, and the brass Regulator sleeve sits packed by the workbench. Tomorrow begins the final ten nights—The Last Harvest.",
                    muts: Mut1(NarrativeFactKey.NexaPhytoCorruptionLevel, FactMutationOp.Max, 94), priority: 10),

                // Arc 10 (Days 91-100)
                arc10Dawn,
                Banner("D99_EVE_OF_HARVEST", 10, StoryTriggerType.Dusk, "Eve of Day 100",
                    "One more sunrise until stabilization. Make every seed, forge upgrade, and dish count!", day: 99, priority: 9),
                Dawn("D100_DAWN_LAST_STAND", 10, 100, "Day 100 — The Last Harvest",
                    "Day 100. All conduits converge under the yard tonight. Defeat the apex sentinel guarding the crown and lock the Heartroot Regulator back into equilibrium!", priority: 10),
                BossSpawn("D100_RANGER_SPAWN", 10, 100, EnemyType.TheRanger, "The Ranger",
                    "Born from the Heartroot's highest surge, The Ranger steps onto the ridge beneath a crimson sky!", 1.0f, 1.2f),
                Beat("D100_VICTORY", 10, StoryTriggerType.BossDeath, StoryDeliveryType.DialogueBox, "Heartroot Regulator Repaired",
                    "The Ranger dissolves into amber spores as Ucup slams the replacement collar onto the Heartroot Regulator! Across Greenhollow, the trembling earth exhales into stillness.",
                    day: 100, boss: EnemyType.TheRanger, journalId: "JOURNAL_10_HEARTROOT_DAWN",
                    crit: Cond(NarrativeFactKey.CurrentDay, FactOperator.GreaterOrEqual, 100),
                    muts: new[]
                    {
                        Mut(NarrativeFactKey.TheRangerSlayed, FactMutationOp.Set, 1),
                        Mut(NarrativeFactKey.HeartrootTruthLevel, FactMutationOp.Set, 10),
                        Mut(NarrativeFactKey.HeartrootCorruptionLevel, FactMutationOp.Set, 0),
                        Mut(NarrativeFactKey.TrophyUnlockedBitmask, FactMutationOp.BitwiseOr, 4)
                    },
                    priority: 10,
                    lines: new[]
                    {
                        new DialogueLine { speaker = "Ucup", text = "The Ranger scatters into harmless gold pollen! Clear out any remaining stragglers before locking the collar!" },
                        new DialogueLine { speaker = "Ucup", text = "Tonight Greenhollow breaks free of the blight—Grandfather's homestead will finally know dawn without siege." }
                    }),

                // Boss combat barks (non-blocking) + Day 101+ endless
                Bark("D45_CYCLOPS_BARK", 5, 45, EnemyType.CyclopsTuberMaw, "Day 45 — Twilight Stalker", "Another single-eyed Cyclops stalks up from the sinkhole mist—stay mobile!"),
                Bark("D50_CYCLOPS_BARK", 5, 50, EnemyType.CyclopsTuberMaw, "Day 50 — Cavern Sentinel", "A cavern Cyclops surged up after our discovery! Cut it down before it reaches the plots!"),
                Bark("D55_CYCLOPS_BARK", 6, 55, EnemyType.CyclopsTuberMaw, "Day 55 — Sinkhole Alpha", "Pressure spikes underground draw another Cyclops Alpha toward the fence!"),
                Bark("D60_CYCLOPS_BARK", 6, 60, EnemyType.CyclopsTuberMaw, "Day 60 — Conduit Warden", "Watch your flanks—an alpha Cyclops is guarding the broken conduit ridge!"),
                Bark("D75_COLOSSUS_BARK", 8, 75, EnemyType.TaroColossus, "Day 75 — Basalt Breaker", "An armored Taro Colossus hits the perimeter! Bait its slam and punish the backswing!"),
                Bark("D78_RANGER_VANGUARD_SPAWN", 8, 78, EnemyType.TheRanger, "Day 78 — Ranger Vanguard", "Watch the shadows—The Ranger's vanguard marksman has stepped onto the field early!"),
                Beat("D78_RANGER_VANGUARD_RETREAT", 8, StoryTriggerType.BossDeath, StoryDeliveryType.CombatBark, "Vanguard Driven Back",
                    "That vanguard marksman vanished into the spore haze before hitting the dust—it's only probing our defenses ahead of Day 100!",
                    boss: EnemyType.TheRanger, crit: Cond(NarrativeFactKey.CurrentDay, FactOperator.LessOrEqual, 99),
                    muts: Mut1(NarrativeFactKey.RangerVanguardKills, FactMutationOp.Add, 1), policy: RepeatPolicy.AlwaysRepeatable),
                Bark("D80_COLOSSUS_BARK", 8, 80, EnemyType.TaroColossus, "Day 80 — Stoneheart Colossus", "A Stoneheart Colossus lumbers through the gate—hold the terrace line!"),
                Bark("D82_RANGER_VANGUARD_BARK", 9, 82, EnemyType.TheRanger, "Day 82 — Vanguard Snipers", "A Ranger sniper prowls the brush—keep moving between shots!"),
                Bark("D85_DUAL_GUARDIAN_BARK", 9, 85, EnemyType.CyclopsTuberMaw, "Day 85 — Twin Siege (Cyclops)", "Two bosses at once?! Watch the Cyclops lunging from the brush!"),
                Bark("D85_DUAL_COLOSSUS_BARK", 9, 85, EnemyType.TaroColossus, "Day 85 — Twin Siege (Colossus)", "And a Taro Colossus beside it—isolate one giant at a time!"),
                Bark("D86_RANGER_VANGUARD_BARK", 9, 86, EnemyType.TheRanger, "Day 86 — Ranger Scout", "The Ranger's shadow returns on the ridge—don't drop your guard!"),
                Bark("D90_COLOSSUS_BARK", 9, 90, EnemyType.TaroColossus, "Day 90 — Warden of Outer Seals", "Last Colossus before the Crimson Surge—crack its basalt shell!"),
                Bark("D92_RANGER_VANGUARD_BARK", 10, 92, EnemyType.TheRanger, "Day 92 — Redline Overseer", "The Ranger enters the crimson haze—its main confrontation awaits on Day 100!"),
                Bark("D95_COLOSSUS_BARK", 10, 95, EnemyType.TaroColossus, "Day 95 — Siege Colossus", "A massive Taro Colossus charges under red skies—five nights left!"),
                Bark("D96_RANGER_VANGUARD_BARK", 10, 96, EnemyType.TheRanger, "Day 96 — Ranger Commando", "Another Vanguard phantom! Drive it off and prepare for Day 100!"),
                Banner("D101_ENDLESS_DAWN", 10, StoryTriggerType.Dawn, "Day 101+ — Endless Free-Farm",
                    "With the Heartroot Regulator sealed, Greenhollow welcomes peaceful harvests—and endless nights for defenders who stay!", day: 101, priority: 9),
                Bark("ENDLESS_CYCLOPS_BARK", 10, 0, EnemyType.CyclopsTuberMaw, "Endless Ridge Stalker",
                    "A stray Cyclops Tuber Maw prowls Greenhollow's restored perimeter!", priority: 5, crit: endlessCrit, policy: RepeatPolicy.CooldownDays, cooldown: 1),
                Bark("ENDLESS_COLOSSUS_BARK", 10, 0, EnemyType.TaroColossus, "Endless Stone Warden",
                    "A wandering Taro Colossus rises beyond the terraces—show it we still hold this valley!", priority: 5, crit: endlessCrit, policy: RepeatPolicy.CooldownDays, cooldown: 1),
                Bark("ENDLESS_RANGER_BARK", 10, 0, EnemyType.TheRanger, "Endless Phantom Ranger",
                    "A shadow Ranger emerges under open skies—stand your ground!", priority: 5, crit: endlessCrit, policy: RepeatPolicy.CooldownDays, cooldown: 1),
                epilogueBeat,

                // Reactive world & dream beats
                Banner("WORKBENCH_CRAFTED", 1, StoryTriggerType.WeaponUpgradedAtBench, "Tempered at the Workbench",
                    "Infusing Greenhollow roots into cold steel—each upgrade tips the odds back toward daylight.", priority: 4),
                Banner("FIRST_HARVEST_REACTION", 1, StoryTriggerType.FirstHarvest, "Clean Roots Reclaimed",
                    "A full basket harvested before nightfall. Clean them at the sink or cook rations at the stove!", priority: 3),
                Banner("MERCHANT_WELCOME", 1, StoryTriggerType.MerchantOpen, "Supply Exchange",
                    "Fresh heirloom seed packets and pantry stock ready to sustain another stretch in Greenhollow.",
                    policy: RepeatPolicy.CooldownDays, priority: 2, speaker: "Merchant", cooldown: 3),
                Beat("TROPHY_INSPECTED", 4, StoryTriggerType.TrophyInspected, StoryDeliveryType.DialogueBox, "Cabinet of Guardians",
                    "Fossilized horns and brass shards resting inside Grandfather's oak trophy case—proof the valley is healing.",
                    crit: Cond(NarrativeFactKey.TrophyUnlockedBitmask, FactOperator.GreaterOrEqual, 1), policy: RepeatPolicy.CooldownDays, priority: 3, cooldown: 2),
                Beat("DREAM_ARC1", 1, StoryTriggerType.Sleep, StoryDeliveryType.DreamSequence, "Roots in the Dark",
                    "In half-sleep, golden veins trace patterns beneath the floorboards—waiting to be tended, not feared.", priority: 2, speaker: "Dream"),
                Beat("DREAM_HEARTROOT", 5, StoryTriggerType.Sleep, StoryDeliveryType.DreamSequence, "The Pulse Below",
                    "A slow, steady heartbeat echoes through the stone foundation—like Grandfather's clockwork ticking deep underground.", priority: 4, speaker: "Dream"),
                Beat("DREAM_LAST_HARVEST", 9, StoryTriggerType.Sleep, StoryDeliveryType.DreamSequence, "Before Dawn Breaks",
                    "The crimson haze softens into emerald shoots in the distance. Hold on—the Last Harvest is almost within reach.", priority: 6, speaker: "Dream")
            };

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
