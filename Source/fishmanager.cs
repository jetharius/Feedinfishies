using FeedinFishies;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using Verse;

namespace FeedinFishies
{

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
            foreach (var kvp in feedingTargetsByWaterBody)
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

        private static void FishSpawner(WaterBody wb, float nut)
        {
            var settings = FeedinFishiesMod.settings;
            //if (settings.fishiesDebug) Log.Message($"[FeedinFishies] Spawner method called.");

            if (wb == null || nut <= 0f) return;
            if (wb.CommonFish == null || !wb.CommonFish.Any()) return;

            var fish = wb.CommonFish.RandomElement();
            float fishNut = fish.GetStatValueAbstract(StatDefOf.Nutrition);
            if (settings.fishiesDebug) Log.Message($"[FeedinFishies] Fish nutrition {fishNut} fetched.");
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
        private static float ApplyFishNibble(FeedingTarget ft, float fishFactor)
        {
            var settings = FeedinFishiesMod.settings;

            //if (settings.fishiesDebug) Log.Message($"[FeedinFishies] nibbling.");

            if (ft.Target == null) return 0;

            //TODO: consider queuing up smaller damage and if >=1 then do the damage -1 or wtvr.
            int damage = Rand.Range(0, Mathf.RoundToInt((settings.fishDamageMultiplier * fishFactor) / 2) + 1);
            if (settings.fishiesDebug) Log.Message($"[FeedinFishies] Doing {damage} to corpse.");

            if (ft.Target is Corpse corpse)
            {
                float scaledNut = 0;
                corpse.HitPoints -= Mathf.Max(1, damage);
                float maxNut = Mathf.Max(1f, fishFactor);
                scaledNut = Mathf.Min(corpse.GetStatValue(StatDefOf.Nutrition), maxNut);


                if (corpse.HitPoints <= 25)
                {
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
                float newNut = totalNut - ((damage / 2) + 1);

                ft.Target.stackCount = (int)Mathf.Max(0, newNut / singleNut);
                if (ft.Target.stackCount == 0 && !ft.Target.DestroyedOrNull()) ft.Target.Destroy();
                if (settings.fishiesDebug) Log.Message($"[FeedinFishies] Nutrition from food item for a total of {totalNut - newNut} nutrition added");
                FishBiteAnimation.DrawBubbles(ft.Target.Position, ft.Target.Map);
                return totalNut - newNut;
            }
            else return 0;
        }
    }
}
