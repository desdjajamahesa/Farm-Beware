namespace FeaturesStoryline.Core
{
    /// <summary>
    /// Pure C# Zero-GC catalog supplying Greenhollow &amp; Heartroot merchant greetings across all 10 campaign arcs
    /// and post-ending Endless Free-Farm mode.
    /// </summary>
    public static class MerchantDialogueCatalog
    {
        public static string ResolveGreeting(int day, int arcChapter, bool isBossDay, bool isPostEnding)
        {
            if (day <= 0)
            {
                return "Rest up inside tonight, Ucup. The Greenhollow ledger opens at first dawn.";
            }

            if (isPostEnding || day >= 101)
            {
                return "The Heartroot Regulator hums smooth as spring rain! Stock up for peaceful Endless harvests, Ucup.";
            }

            if (isBossDay)
            {
                switch (day)
                {
                    case 40:
                        return "Ground tremors shook my cart at dawn—Cyclops Tuber Maw stalks the sinkhole tonight. Buy heavy!";
                    case 70:
                        return "Stone-armored roots are massing near the shaft. Take Heartroot dishes and plating before dusk!";
                    case 78:
                        return "Heard rifle cracks along the ridge—some kind of Ranger scout is probing the valley tonight!";
                    case 85:
                        return "Two guardians on the ridge at once?! Empty the pantry and sharpen your blade, Ucup!";
                    case 100:
                        return "Night 100—The Last Harvest! Everything Greenhollow has left is on this table. Bring the dawn home!";
                }
            }

            switch (arcChapter)
            {
                case 1:
                    return "Welcome home to Greenhollow, Ucup! Sweet Potato slips and sturdy tools are ready on the rack.";
                case 2:
                    return "So the lower terraces are mineral-tainted too? Clean Taro at the sink and keep your pantry full.";
                case 3:
                    return "Corn Musketeers on the ridges now—time to balance all Three Seeds at Grandfather's workbench.";
                case 4:
                    return "Something huge paces outside the sinkhole line. Don't skimp on armor plating before Night 40.";
                case 5:
                    return "Heard you found the sunken stairwell! If the Heartroot breathes beneath us, we'll need deep rations.";
                case 6:
                    return "A cracked brass Regulator under the valley? No wonder the soil hums—keep forging better gear!";
                case 7:
                    return "Fossilized Taro wardens guard the inner ring now. Cook hearty stews before stepping into range.";
                case 8:
                    return "Blight surges are hitting every terrace faster. Watch your water reserves and fortify your loadout.";
                case 9:
                    return "We're in the home stretch, Ucup—nine arcs behind us. Pack Regulator seals and full stamina dishes.";
                case 10:
                    return "That crimson sky means the Regulator is redlining! Hold the homestead ten more nights—I'm right behind you.";
                default:
                    return "Fresh heirloom seed packets and pantry stock ready to sustain another stretch in Greenhollow.";
            }
        }
    }
}
