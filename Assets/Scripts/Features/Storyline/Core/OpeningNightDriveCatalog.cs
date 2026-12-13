using System;
using FarmBeware.Core.Runtime;

namespace FeaturesStoryline.Core
{
    public enum NightDriveBeatKind : byte
    {
        ColdOpen = 0,
        Narrative = 1,
        MicroInteraction = 2,
        ArrivalFinal = 3
    }

    public readonly struct NightDriveBeatSpec
    {
        public readonly int BeatIndex;
        public readonly NightDriveBeatKind Kind;
        public readonly string PrimaryText;
        public readonly string SideQuoteText;
        public readonly string SideAttributionText;
        public readonly float PreHoldSeconds;
        public readonly float SideDelaySeconds;
        public readonly bool UseCloseCabinCamera;
        public readonly float TargetNormalizedSpeed;

        public NightDriveBeatSpec(
            int beatIndex,
            NightDriveBeatKind kind,
            string primaryText,
            string sideQuoteText = "",
            string sideAttributionText = "",
            float preHoldSeconds = 0f,
            float sideDelaySeconds = 0.35f,
            bool useCloseCabinCamera = false,
            float targetNormalizedSpeed = 1f)
        {
            BeatIndex = beatIndex;
            Kind = kind;
            PrimaryText = primaryText ?? string.Empty;
            SideQuoteText = sideQuoteText ?? string.Empty;
            SideAttributionText = sideAttributionText ?? string.Empty;
            PreHoldSeconds = preHoldSeconds;
            SideDelaySeconds = sideDelaySeconds;
            UseCloseCabinCamera = useCloseCabinCamera;
            TargetNormalizedSpeed = targetNormalizedSpeed;
        }
    }

    public readonly struct KeepsakeChoiceSpec
    {
        public readonly int ChoiceId;
        public readonly string Title;
        public readonly string Tagline;
        public readonly string InspectDetail;

        public KeepsakeChoiceSpec(int choiceId, string title, string tagline, string inspectDetail)
        {
            ChoiceId = choiceId;
            Title = title ?? string.Empty;
            Tagline = tagline ?? string.Empty;
            InspectDetail = inspectDetail ?? string.Empty;
        }
    }

    public enum IntroKeepsakeId : byte
    {
        Unset = 0,
        BrassCabinKey = 1,
        SubsoilSurveySlip = 2,
        TiedSeedTwine = 3
    }

    public readonly struct KeepsakeNarrativeCallbackSpec
    {
        public readonly IntroKeepsakeId Keepsake;
        public readonly string TargetDay1BeatId;
        public readonly string Day0ArrivalLine;
        public readonly string Day1ReflectionLine;

        public KeepsakeNarrativeCallbackSpec(
            IntroKeepsakeId keepsake,
            string targetDay1BeatId,
            string day0ArrivalLine,
            string day1ReflectionLine)
        {
            Keepsake = keepsake;
            TargetDay1BeatId = targetDay1BeatId ?? string.Empty;
            Day0ArrivalLine = day0ArrivalLine ?? string.Empty;
            Day1ReflectionLine = day1ReflectionLine ?? string.Empty;
        }
    }

    /// <summary>
    /// Static canonical catalog of Greenhollow Day 0 Night-Drive Vignette beats and keepsake options.
    /// Zero UnityEngine dependencies, zero runtime allocations, 100% canonical lore.
    /// </summary>
    public static class OpeningNightDriveCatalog
    {
        public static readonly NightDriveBeatSpec[] DefaultBeats =
        {
            new NightDriveBeatSpec(
                beatIndex: 0,
                kind: NightDriveBeatKind.ColdOpen,
                primaryText: string.Empty,
                sideQuoteText: string.Empty,
                sideAttributionText: string.Empty,
                preHoldSeconds: 2.2f,
                sideDelaySeconds: 0f,
                useCloseCabinCamera: false,
                targetNormalizedSpeed: 1.0f),
            new NightDriveBeatSpec(
                beatIndex: 1,
                kind: NightDriveBeatKind.Narrative,
                primaryText: "Three hours past the last paved mile, and the pines still haven't thinned out.",
                sideQuoteText: string.Empty,
                sideAttributionText: string.Empty,
                preHoldSeconds: 0f,
                sideDelaySeconds: 0f,
                useCloseCabinCamera: false,
                targetNormalizedSpeed: 1.0f),
            new NightDriveBeatSpec(
                beatIndex: 2,
                kind: NightDriveBeatKind.Narrative,
                primaryText: "One crate of dry rations in the bed. Empty pockets. And an envelope I waited too long to open.",
                sideQuoteText: "Greenhollow Parcel - Outer Hollow Farm.",
                sideAttributionText: "GRANDFATHER'S DEED MARGIN",
                preHoldSeconds: 0f,
                sideDelaySeconds: 0.35f,
                useCloseCabinCamera: false,
                targetNormalizedSpeed: 1.0f),
            new NightDriveBeatSpec(
                beatIndex: 3,
                kind: NightDriveBeatKind.Narrative,
                primaryText: "Grandfather never asked me to come back while he was alive. He just left the keys where he knew I'd look.",
                sideQuoteText: "If you are reading this, Ucup, the orchard has gone wild again.",
                sideAttributionText: "GRANDFATHER'S DEED MARGIN",
                preHoldSeconds: 0f,
                sideDelaySeconds: 0.35f,
                useCloseCabinCamera: false,
                targetNormalizedSpeed: 1.0f),
            new NightDriveBeatSpec(
                beatIndex: 4,
                kind: NightDriveBeatKind.Narrative,
                primaryText: "Half the ink on the margin is smudged with red loam - like he wrote it the same night he bolted the shutters.",
                sideQuoteText: "...the soil down on the south flat hums after sundown, and roots have grown teeth.",
                sideAttributionText: "GRANDFATHER'S DEED MARGIN",
                preHoldSeconds: 0f,
                sideDelaySeconds: 0.35f,
                useCloseCabinCamera: false,
                targetNormalizedSpeed: 1.0f),
            new NightDriveBeatSpec(
                beatIndex: 5,
                kind: NightDriveBeatKind.MicroInteraction,
                primaryText: "Before the turnoff into the hollow, I check the open parcel on the passenger seat - one thing goes straight into my coat pocket:",
                sideQuoteText: string.Empty,
                sideAttributionText: string.Empty,
                preHoldSeconds: 0f,
                sideDelaySeconds: 0f,
                useCloseCabinCamera: true,
                targetNormalizedSpeed: 0.92f),
            new NightDriveBeatSpec(
                beatIndex: 6,
                kind: NightDriveBeatKind.Narrative,
                primaryText: "Up ahead through the mist - the north fence line. Still standing.",
                sideQuoteText: "Keep your lamp lit, draw from the upper well, and lock the door before the crimson mist rises.",
                sideAttributionText: "GRANDFATHER'S DEED MARGIN",
                preHoldSeconds: 0f,
                sideDelaySeconds: 0.35f,
                useCloseCabinCamera: false,
                targetNormalizedSpeed: 0.85f),
            new NightDriveBeatSpec(
                beatIndex: 7,
                kind: NightDriveBeatKind.ArrivalFinal,
                primaryText: "Too dark to work the terraces tonight. Get inside, lock up, and sleep till first light.",
                sideQuoteText: string.Empty,
                sideAttributionText: string.Empty,
                preHoldSeconds: 0f,
                sideDelaySeconds: 0f,
                useCloseCabinCamera: false,
                targetNormalizedSpeed: 0.2174f)
        };

        public static readonly KeepsakeChoiceSpec[] DefaultChoices =
        {
            new KeepsakeChoiceSpec(
                choiceId: 1,
                title: "The Brass Cabin Key",
                tagline: "Keep the cabin lamp lit & shutters whole.",
                inspectDetail: "Heavy tarnish-dark brass cut for the homestead deadbolt. Grandfather filed a fresh notch on the bow before sealing the parcel."),
            new KeepsakeChoiceSpec(
                choiceId: 2,
                title: "The Subsoil Survey Slip",
                tagline: "Find why the south flat hums after dark.",
                inspectDetail: "A folded graphite depth reading stamped beneath the south terrace line. Faint amber ash clings to the crease."),
            new KeepsakeChoiceSpec(
                choiceId: 3,
                title: "The Tied Seed Twine",
                tagline: "Prove clean food can still take root here.",
                inspectDetail: "Coarse hemp twine knotted around three dried sweet potato tags. Smells faintly of cellar cedar and clean loam.")
        };

        public static readonly KeepsakeNarrativeCallbackSpec[] KeepsakeCallbacks =
        {
            new KeepsakeNarrativeCallbackSpec(
                keepsake: IntroKeepsakeId.Unset,
                targetDay1BeatId: string.Empty,
                day0ArrivalLine: "Cold mist already clings to the north fence. Grandfather's parcel is safe in my coat - head inside, lock up, and sleep until morning.",
                day1ReflectionLine: "Morning light finally reaches the porch. Grandfather's homestead deed was tucked right inside the ledger box."),
            new KeepsakeNarrativeCallbackSpec(
                keepsake: IntroKeepsakeId.BrassCabinKey,
                targetDay1BeatId: "D1_MANIFEST_FOUND",
                day0ArrivalLine: "Grandfather's brass cabin key still feels heavy against my coat lining. Unlock the homestead, bolt the shutters tight, and sleep till first light.",
                day1ReflectionLine: "Morning light finally reaches the porch. The notched brass cabin key from my coat turned the front deadbolt on the first try - and Grandfather's homestead deed was waiting inside the ledger box."),
            new KeepsakeNarrativeCallbackSpec(
                keepsake: IntroKeepsakeId.SubsoilSurveySlip,
                targetDay1BeatId: "D1_FIRST_TILL",
                day0ArrivalLine: "That folded subsoil survey slip rustles in my coat pocket as the hollow goes quiet. Get inside first - I'll trace the south flat readings at dawn.",
                day1ReflectionLine: "Whoa - my hoe just struck damp copper-and-brass pipework under the south plot! That graphite depth reading on Grandfather's subsoil survey slip wasn't exaggerating: something massive runs beneath Greenhollow."),
            new KeepsakeNarrativeCallbackSpec(
                keepsake: IntroKeepsakeId.TiedSeedTwine,
                targetDay1BeatId: "D1_FIRST_PLANT",
                day0ArrivalLine: "The cedar-scented seed twine sits dry inside my coat pocket. Rest under a solid roof tonight; tomorrow we see if clean roots still hold here.",
                day1ReflectionLine: "Sweet Potato slips pressed into warm loam - knotted row-straight just like Grandfather's tied seed twine. Water them well before Dusk.")
        };

        public static IntroKeepsakeId SanitizeKeepsakeId(int rawFactValue)
        {
            if (rawFactValue >= 1 && rawFactValue <= 3)
            {
                return (IntroKeepsakeId)rawFactValue;
            }
            return IntroKeepsakeId.Unset;
        }

        public static KeepsakeNarrativeCallbackSpec GetKeepsakeCallback(int rawFactValue)
        {
            return KeepsakeCallbacks[(int)SanitizeKeepsakeId(rawFactValue)];
        }

        public static string ResolveDay0ArrivalMonologue(int rawFactValue)
        {
            return GetKeepsakeCallback(rawFactValue).Day0ArrivalLine;
        }

        public static string ResolveDay0ArrivalMonologue(INarrativeFactBoard facts)
        {
            int raw = facts != null ? facts.GetFact(NarrativeFactKey.IntroKeepsakeChoice) : 0;
            return ResolveDay0ArrivalMonologue(raw);
        }

        public static string ResolveDay1BeatText(string beatId, string baseText, int rawFactValue, int lineIndex = 0)
        {
            if (string.IsNullOrEmpty(beatId) || lineIndex != 0)
            {
                return baseText ?? string.Empty;
            }

            IntroKeepsakeId keepsake = SanitizeKeepsakeId(rawFactValue);
            if (keepsake == IntroKeepsakeId.Unset)
            {
                return baseText ?? string.Empty;
            }

            KeepsakeNarrativeCallbackSpec spec = KeepsakeCallbacks[(int)keepsake];
            if (!string.IsNullOrEmpty(spec.TargetDay1BeatId) &&
                string.Equals(beatId, spec.TargetDay1BeatId, StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrEmpty(spec.Day1ReflectionLine))
            {
                return spec.Day1ReflectionLine;
            }

            return baseText ?? string.Empty;
        }

        public static string ResolveDay1BeatText(string beatId, string baseText, INarrativeFactBoard facts, int lineIndex = 0)
        {
            int raw = facts != null ? facts.GetFact(NarrativeFactKey.IntroKeepsakeChoice) : 0;
            return ResolveDay1BeatText(beatId, baseText, raw, lineIndex);
        }
    }
}
