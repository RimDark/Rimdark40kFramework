using System;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Core40k;

//TrySpawnExplosionThing keeps the spawned thing in a local, so the faction is noted here and applied
//in the GenSpawn.TrySpawn postfix below.
[HarmonyPatch(typeof(Explosion), "TrySpawnExplosionThing")]
public static class InheritInstigatorFaction_ExplosionPatch
{
    internal static Faction pendingFaction;
    internal static ThingDef pendingDef;

    public static void Prefix(Explosion __instance, ThingDef thingDef)
    {
        pendingFaction = null;
        pendingDef = null;

        if (thingDef == null || !thingDef.HasModExtension<DefModExtension_InheritInstigatorFaction>())
        {
            return;
        }

        pendingFaction = __instance.instigator?.Faction;
        pendingDef = thingDef;
    }

    public static void Finalizer()
    {
        pendingFaction = null;
        pendingDef = null;
    }
}

[HarmonyPatch(typeof(GenSpawn), nameof(GenSpawn.TrySpawn), [typeof(ThingDef), typeof(IntVec3), typeof(Map), typeof(Thing), typeof(WipeMode), typeof(bool)],
    [ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Out, ArgumentType.Normal, ArgumentType.Normal])]
public static class InheritInstigatorFaction_TrySpawnPatch
{
    public static void Postfix(ThingDef def, Thing thing)
    {
        var faction = InheritInstigatorFaction_ExplosionPatch.pendingFaction;
        if (faction == null || thing == null || def != InheritInstigatorFaction_ExplosionPatch.pendingDef)
        {
            return;
        }

        if (!thing.def.CanHaveFaction || thing.Faction == faction)
        {
            return;
        }

        try
        {
            thing.SetFaction(faction);
        }
        catch (Exception e)
        {
            Log.ErrorOnce($"[RimDark Framework] Could not give {thing} the faction of the explosion that spawned it: {e}", 0x40C0A7E2);
        }
    }
}
