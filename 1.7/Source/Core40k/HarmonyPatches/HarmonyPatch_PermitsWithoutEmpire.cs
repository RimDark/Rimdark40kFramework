using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Core40k;

// Vanilla only ever points the Permits tab at the Empire. Without the Empire in the world
// the tab is hidden and the "Choose permit" gizmo opens it with no faction and throws.
// Fall back to another faction that hands out permits (e.g. the Imperium).
[HarmonyPatch(typeof(StatsReportUtility), nameof(StatsReportUtility.Reset))]
public static class PermitsWithoutEmpire_Reset
{
    public static void Postfix()
    {
        if (PermitsCardUtility.selectedFaction != null || !ModsConfig.RoyaltyActive || Current.ProgramState != ProgramState.Playing)
        {
            return;
        }
        PermitsCardUtility.selectedFaction = Find.FactionManager.AllFactionsVisibleInViewOrder.FirstOrDefault(PermitsWithoutEmpireUtility.GivesPermits);
    }
}

[HarmonyPatch(typeof(Pawn_RoyaltyTracker), nameof(Pawn_RoyaltyTracker.OpenPermitWindow))]
public static class PermitsWithoutEmpire_OpenPermitWindow
{
    public static void Postfix(Pawn_RoyaltyTracker __instance)
    {
        // Same test and order as the gizmo in Pawn_RoyaltyTracker.GetGizmos, so the tab opens
        // on the faction whose icon the gizmo shows.
        var withPoints = Find.FactionManager.AllFactionsVisibleInViewOrder.FirstOrDefault(f => __instance.GetPermitPoints(f) > 0);
        if (withPoints != null && withPoints != PermitsCardUtility.selectedFaction)
        {
            PermitsCardUtility.selectedFaction = withPoints;
            PermitsCardUtility.selectedPermit = null;
        }
    }
}

public static class PermitsWithoutEmpireUtility
{
    public static bool GivesPermits(Faction faction)
    {
        if (faction.IsPlayer || faction.def.permanentEnemy || faction.temporary)
        {
            return false;
        }
        return DefDatabase<RoyalTitlePermitDef>.AllDefs.Any(p => p.faction == faction.def);
    }
}
