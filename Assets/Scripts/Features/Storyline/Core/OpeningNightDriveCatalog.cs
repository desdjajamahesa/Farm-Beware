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
                targetNormalizedSpeed: 0.25f)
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
    }
}
