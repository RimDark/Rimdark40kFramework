using System.Collections.Generic;
using HarmonyLib;
using Verse;

namespace Core40k;

//The game drops a mod's patch list once the patches are applied, so the options are recorded as they load.
[HarmonyPatch(typeof(ModContentPack), "LoadPatches")]
public static class HarmonyPatch_RegisterPatchToggles
{
    public static void Postfix(ModContentPack __instance, List<PatchOperation> ___patches)
    {
        PatchToggleUtility.Register(__instance, ___patches);
    }
}
