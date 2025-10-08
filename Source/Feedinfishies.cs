using HarmonyLib;
using LudeonTK;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using Verse;
using FeedinFishies;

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
            if (tickCounter >= (int)(250f * FeedinFishies.FeedinFishiesMod.settings.fishiesTickRate))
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



/* TODO::
 * consider queuing up smaller damage and if >=1 then do the damage for small bodies of water.
 * consider fish eating fish and making sure its not multiplicative.
 * localizatiion for settings
 * diverge files
 * 
 */