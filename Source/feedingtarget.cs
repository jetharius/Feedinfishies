using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse;

namespace FeedinFishies
{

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
}
