using System;
using Verse;
using RimWorld;
using UnityEngine;

//=============
// Animation
//=============
namespace FeedinFishies
{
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
    }
}
