using HarmonyLib;
using LudeonTK;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using Verse;

namespace FeedinFishies
{
    [StaticConstructorOnStartup]
    public static class FeedinFishiesMod_Startup
    {
        static FeedinFishiesMod_Startup()
        {
            var harmony = new Harmony("com.jetharius.rimworld.feedinfishies");
            harmony.PatchAll();
            Log.Message("[FeedinFishies] Harmony patches applied.");
        }
    }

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


    // ===========================
    // Feeding Target Class
    // ===========================
    public class FeedingTarget
    {
        public Thing Target;

        public FeedingTarget(Thing target)
        {
            Target = target;
        }

        public bool IsValid
        {
            get
            {
                if (Target == null || Target.Destroyed || !Target.Spawned)
                    return false;

                // skip ice terrain
                var terrain = Target.Map.terrainGrid.TerrainAt(Target.Position);
                if (terrain != null && terrain.defName.Contains("Ice"))
                    return false;

                // must be in water
                if (terrain == null) return false;

                if (!(terrain.IsWater || terrain.defName.ToLower().Contains("water") || terrain.defName.ToLower().Contains("marsh")))
                    return false;

                // skip dessicated corpses but allow rotten and fresh corpses
                if (Target is Corpse corpse)
                {
                    var rotComp = corpse.GetComp<CompRottable>();
                    if (rotComp != null && rotComp.Stage == RotStage.Dessicated)
                        return false;
                    return true;
                } 

                // now edible things only
                if (Target is Thing thing && Target.def.IsNutritionGivingIngestible && !(thing is Plant)) return true;

                return false;
            }
        }
    }

    // ===========================
    // Fish Feeding Manager
    // ===========================
    public static class FishFeedingManager
    {
        private static readonly Dictionary<WaterBody, float> _nutritionTracker = new Dictionary<WaterBody, float>();

        public static void FishFeedingTick(Map map)
        {
            var settings = FeedinFishiesMod.settings;
            var feedingTargetsByWaterBody = new Dictionary<WaterBody, List<FeedingTarget>>();


            //Log.Message($"[FeedinFishies] FishFeedingTick called for map {map}");
            var foodThings = map.listerThings.ThingsInGroup(ThingRequestGroup.FoodSourceNotPlantOrTree);
            var corpses = map.listerThings.ThingsInGroup(ThingRequestGroup.Corpse);
            //Building water body groups
            foreach (var thing in foodThings.Concat(corpses))
            {
                var ft = new FeedingTarget(thing);
                if (!ft.IsValid) continue;

                if (!map.waterBodyTracker.TryGetWaterBodyAt(thing.Position, out var body))
                    continue;

                if (!feedingTargetsByWaterBody.TryGetValue(body, out var list))
                {
                    list = new List<FeedingTarget>();
                    feedingTargetsByWaterBody[body] = list;
                }

                list.Add(ft);
                if (settings.fishiesDebug) Log.Message($"[FeedinFishies] Item {ft} added to array {body}");
            }

            //Apply fish eating logic
            foreach(var kvp in feedingTargetsByWaterBody)
{
                var body = kvp.Key;
                var items = kvp.Value;

                float fishCount = body.Population;
                if (fishCount <= 0f)
                    continue;

                int fishFactor = Math.Max(1, (int)Math.Sqrt(fishCount / 2));

                if (settings.fishiesDebug)
                    Log.Message($"[FeedinFishies] Iterating {fishFactor} times on items in {body}");

                float totalNutrition = 0f;
                for (int i = 0; i < fishFactor; i++)
                {
                    if (items.Count == 0) break;

                    var ft = items[Rand.Range(0, items.Count)];
                    if (ft.IsValid)
                    {
                        totalNutrition += ApplyFishNibble(ft, fishFactor);
                    }
                }
                if (settings.fishiesDebug) Log.Message($"[FeedinFishies] {items.Count()} available to eat, {fishFactor} times eating, {totalNutrition} available");

                //Spawn fish for this water body
                FishSpawner(body, totalNutrition);
            }
            //dump the dictionary so we don't try and get destroyed list elements
            feedingTargetsByWaterBody.Clear();
        }

        private static float ApplyFishNibble(FeedingTarget ft, float fishFactor)
        {
            var settings = FeedinFishiesMod.settings;

            //if (settings.fishiesDebug) Log.Message($"[FeedinFishies] nibbling.");

            if (ft.Target == null) return 0;

 //TODO: consider queuing up smaller damage and if >=1 then do the damage -1 or wtvr.
            int damage = Rand.Range(0, Mathf.RoundToInt((settings.fishDamageMultiplier * fishFactor)/2)+1);
            if (settings.fishiesDebug) Log.Message($"[FeedinFishies] Doing {damage} to corpse.");

            if (ft.Target is Corpse corpse)
            {
                float scaledNut = 0;
                corpse.HitPoints = Mathf.Max(1, corpse.HitPoints - damage);
                if (corpse.HitPoints <= 25)
                {
                    float maxNut = Mathf.Max(1f, fishFactor); 
                    scaledNut = Mathf.Min(corpse.GetStatValue(StatDefOf.Nutrition), maxNut);

                    var rotComp = corpse.GetComp<CompRottable>();
                    if (rotComp != null)
                    {
                        rotComp.RotProgress = rotComp.RotProgress * 60000f;
                    }
                    //in special cases where fish do 26+ damage to a corpse and jump over the dessicated and slurp up the entire corpse, dont leave it floating with 0hp
                    if (corpse.HitPoints <= 0 && !corpse.DestroyedOrNull()) corpse.Destroy();
                }
                //some magic maths here to try and balance things, scaling down big body sizes and scaling up smaller ones.
                if (settings.fishiesDebug) Log.Message($"[FeedinFishies] Nutrition from corpse for a total of {scaledNut} nutrition added");
                FishBiteAnimation.DrawBubbles(ft.Target.Position, ft.Target.Map);
                return scaledNut;
            }
            else if (ft.Target.def.IsNutritionGivingIngestible)
            {
                int stackCount = ft.Target.stackCount;
                float singleNut = ft.Target.GetStatValue(StatDefOf.Nutrition);
                float totalNut = stackCount * singleNut;
                float newNut = totalNut - ((damage/2)+1);

                ft.Target.stackCount = (int)Mathf.Max(0, newNut / singleNut);
                if (ft.Target.stackCount == 0 && !ft.Target.DestroyedOrNull()) ft.Target.Destroy();
                if (settings.fishiesDebug) Log.Message($"[FeedinFishies] Nutrition from food item for a total of {totalNut - newNut} nutrition added");
                FishBiteAnimation.DrawBubbles(ft.Target.Position, ft.Target.Map);
                return totalNut - newNut;
            }
            else return 0;
        }

        private static void FishSpawner(WaterBody wb, float nut)
        {
            var settings = FeedinFishiesMod.settings;
            //if (settings.fishiesDebug) Log.Message($"[FeedinFishies] Spawner method called.");

            if (wb == null || nut <= 0f) return;
            if (wb.CommonFish == null || !wb.CommonFish.Any()) return;

            var fish = wb.CommonFish.RandomElement();
            float fishNut = 0;
            if (settings.fishiesDebug) Log.Message($"[FeedinFishies] Fish {fish} called to switch case.");

            switch (fish.defName)
            {
                case ("Fish_Anchovies"):
                    fishNut = 0.01f;
                    break;
                case ("Fish_Angelfish"):
                    fishNut = 0.05f;
                    break;
                case ("Fish_Guppy"):
                    fishNut = 0.01f;
                    break;
                case ("Fish_Bass"):
                    fishNut = 0.05f;
                    break;
                case ("Fish_Eel"):
                    fishNut = 0.05f;
                    break;
                case ("Fish_Salmon"):
                    fishNut = 0.25f;
                    break;
                case ("Fish_Goldfish"):
                    fishNut = 0.02f;
                    break;
                case ("Fish_Minnow"):
                    fishNut = 0.01f;
                    break;
                case ("Fish_Bluefish"):
                    fishNut = 0.05f;
                    break;
                case ("Fish_Catfish"):
                    fishNut = 0.05f;
                    break;
                case ("Fish_Cod"):
                    fishNut = 0.05f;
                    break;
                case ("Fish_Dogfish"):
                    fishNut = 0.05f;
                    break;
                case ("Fish_Flounder"):
                    fishNut = 0.05f;
                    break;
                case ("Fish_Frostfish"):
                    fishNut = 0.05f;
                    break;
                case ("Fish_Marlin"):
                    fishNut = 0.25f;
                    break;
                case ("Fish_Piranha"):
                    fishNut = 0.01f;
                    break;
                case ("Fish_Tilapia"):
                    fishNut = 0.05f;
                    break;
                case ("Fish_Tuna"):
                    fishNut = 0.25f;
                    break;
                case ("Fish_Toxfish"):
                    fishNut = 0.05f;
                    break;
                default:
                    fishNut = 0.10f;
                    break;
            }

            int numFish = (int)Rand.Range(1, 1 / fishNut);

            if (wb.Population > 0)
            {
                while (nut > 5)
                {
                    nut -= 5;
                    wb.Population = Mathf.Min(wb.Population + numFish, wb.MaxPopulation);
                    if (settings.fishiesDebug) Log.Message($"[FeedinFishies] {numFish} fish in {wb} spawned");
                }

            }
        }
    }

    //=============
    // Animation
    //=============

    public static class FishBiteAnimation
    {
        public static void DrawBubbles(IntVec3 position, Map map)
        {
            var settings = FeedinFishiesMod.settings;

            if (map == null) return;
            if (!settings.showFishMotes) return;

            Vector3 drawPos = position.ToVector3Shifted();

            int bubbleCount = Rand.RangeInclusive(0, 6);

            if (settings.fishiesDebug) Log.Message($"[FeedinFishies] animating watersplash at {drawPos}");

            for (int i = 0; i < bubbleCount; i++)
            {
                Vector3 effectPos = drawPos + new Vector3(Rand.Range(-0.3f, 0.3f), 0f, Rand.Range(-0.3f, 0.3f));
                FleckMaker.ThrowDustPuff(effectPos, map, 0.05f);
                FleckMaker.WaterSplash(effectPos, map, 0.5f, 0.5f);
                FleckMaker.WaterRipple(effectPos, map, 0.8f);
            }
        }

        //================
        //Main Hook
        //================

        public class FeedinFishies_MapComponent : MapComponent
        {
            private int tickCounter = 0;

            public FeedinFishies_MapComponent(Map map) : base(map) { }

            public override void MapComponentTick()
            {
                tickCounter++;
                if (tickCounter >= (int)(250f * FeedinFishiesMod.settings.fishiesTickRate))
                {
                    tickCounter = 0;
                    FishFeedingManager.FishFeedingTick(map);
                }
            }
        }


        /*
         * HARMONY PATCHES
         */


        //=====================
        // Thing INSPECT PATCH
        //=====================

        [HarmonyPatch(typeof(ThingWithComps), "GetInspectString")]
        public static class FoodAndCorpse_GetInspectString_Patch
        {
            [HarmonyPostfix]
            public static void Postfix(ThingWithComps __instance, ref string __result)
            {
                if (__instance == null || __instance.Map == null) return;

                // Skip ice terrain
                var terrain = __instance.Map.terrainGrid.TerrainAt(__instance.Position);
                if (terrain != null && (terrain.defName.Contains("Ice") || terrain.IsIce)) return;

                // Skip non-food/non-corpses
                if (__instance.def.ingestible == null && !(__instance is Corpse)) return;
                if (__instance.IsDessicated()) return;
                // Find water body
                var waterTracker = __instance.Map.waterBodyTracker;
                if (waterTracker == null) return;

                if (!waterTracker.TryGetWaterBodyAt(__instance.Position, out var waterBody) || waterBody == null) return;

                if (waterBody.Population > 0)
                {
                    StringBuilder sb = new StringBuilder(__result ?? "");

                    if (!string.IsNullOrEmpty(__result) && !__result.EndsWith("\n"))
                        sb.AppendLine();

                    sb.AppendLine("Deteriorating: Fish are feeding on this.");

                    __result = sb.ToString().TrimEnd();
                }
            }

        }
    }
}



/* TODO::
 * consider queuing up smaller damage and if >=1 then do the damage for small bodies of water.
 * consider fish eating fish and making sure its not multiplicative.
 */