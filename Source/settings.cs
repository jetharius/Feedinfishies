using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using Verse;

namespace FeedinFishies
{

    // ==========================
    // Settings
    // ==========================
    public class FeedinFishiesSettings : ModSettings
    {
        public float fishDamageMultiplier = 1f;
        public float populationGrowthRate = 1f;
        public float fishiesTickRate = 2f;
        public bool showFishMotes = true;
        public bool fishiesDebug = false;

        public override void ExposeData()
        {
            Scribe_Values.Look(ref fishDamageMultiplier, "fishDamageMultiplier", 1f);
            Scribe_Values.Look(ref populationGrowthRate, "populationGrowthRate", 1f);
            Scribe_Values.Look(ref fishiesTickRate, "fishiesTickRate", 2f);
            Scribe_Values.Look(ref showFishMotes, "showFishMotes", true);
            Scribe_Values.Look(ref fishiesDebug, "fishiesDebug", false);
            base.ExposeData();
        }
    }


    // ==========================
    // Mod UI
    // ==========================
    public class FeedinFishiesMod : Mod
    {
        public static FeedinFishiesSettings settings;


        public FeedinFishiesMod(ModContentPack content) : base(content)
        {
            settings = GetSettings<FeedinFishiesSettings>();
        }

        public override string SettingsCategory() => "Feedin Fishies!";

        public override void DoSettingsWindowContents(Rect inRect)
        {
            Listing_Standard list = new Listing_Standard();
            list.Begin(inRect);

            list.Label($"Fish damage multiplier: {settings.fishDamageMultiplier:F2}");
            settings.fishDamageMultiplier = list.Slider(settings.fishDamageMultiplier, 0f, 5f);
            list.Gap();

            list.Label("Fish population growth rate: " + settings.populationGrowthRate.ToString("F2"));
            settings.populationGrowthRate = list.Slider(settings.populationGrowthRate, 0f, 5f);
            list.Gap();

            list.Label("Fish feeding rate (lower is faster): " + settings.fishiesTickRate.ToString("F2"));
            settings.fishiesTickRate = list.Slider(settings.fishiesTickRate, 0.5f, 10f);

            list.CheckboxLabeled("Show fish ripples (visual effects, they are subtle and don't show up on swamp)", ref settings.showFishMotes);
            list.Gap();

            list.CheckboxLabeled("Debug logging", ref settings.fishiesDebug);

            list.End();
            base.DoSettingsWindowContents(inRect);
        }
    }
}
