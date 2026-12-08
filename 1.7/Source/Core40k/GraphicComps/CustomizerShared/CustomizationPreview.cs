using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace Core40k;

//Shows the customizer for an item nobody owns yet: a fresh copy of it on a throwaway pawn.
//Nothing chosen there is kept, so requirements and costs are not enforced for that pawn.
public static class CustomizationPreview
{
    private static Pawn standIn;
    private static Game standInGame;

    public static bool IsStandIn(Pawn pawn)
    {
        return pawn != null && pawn == standIn;
    }

    public static bool CanPreview(ThingDef def)
    {
        return def != null && (def.IsApparel || def.IsWeapon && def.equipmentType == EquipmentType.Primary)
               && Current.ProgramState == ProgramState.Playing
               && CustomizationTabResolver.HasAnyTab(def);
    }

    public static void Open(ThingDef def, ThingDef stuff = null)
    {
        if (!CanPreview(def))
        {
            return;
        }

        if (standIn != null)
        {
            //Closing the previous preview discards its pawn.
            Find.WindowStack.TryRemove(typeof(Dialog_CustomizeApparel), false);
            Find.WindowStack.TryRemove(typeof(Dialog_CustomizeWeapon), false);
            Discard();
        }

        var request = new PawnGenerationRequest(PawnKindDefOf.Colonist, Faction.OfPlayer)
        {
            ForceGenerateNewPawn = true,
            CanGeneratePawnRelations = false,
            ColonistRelationChanceFactor = 0f,
            AllowAddictions = false,
            ForceNoGear = true,
            FixedGender = Gender.Male,
            FixedBiologicalAge = 25f,
            FixedChronologicalAge = 25f,
        };
        if (ModsConfig.BiotechActive)
        {
            request.ForcedXenotype = XenotypeDefOf.Baseliner;
        }

        var pawn = PawnGenerator.GeneratePawn(request);
        pawn.apparel.DestroyAll();

        MakePlain(pawn);

        if (!def.MadeFromStuff)
        {
            stuff = null;
        }
        else if (stuff == null)
        {
            stuff = GenStuff.DefaultStuffFor(def);
        }

        standIn = pawn;
        standInGame = Current.Game;

        var thing = ThingMaker.MakeThing(def, stuff);
        if (thing is Apparel apparel)
        {
            pawn.apparel.Wear(apparel, false);
            if (pawn.apparel.WornApparel.Contains(apparel))
            {
                Find.WindowStack.Add(new Dialog_CustomizeApparel(pawn, true));
                return;
            }
        }
        else if (thing is ThingWithComps weapon && pawn.equipment != null)
        {
            pawn.equipment.DestroyAllEquipment();
            pawn.equipment.AddEquipment(weapon);
            if (pawn.equipment.Primary == weapon)
            {
                Find.WindowStack.Add(new Dialog_CustomizeWeapon(pawn, true));
                return;
            }
        }

        if (!thing.Destroyed)
        {
            thing.Destroy();
        }
        Discard();
    }

    //Bald, beardless, no tattoos or scars, so only the item itself draws attention.
    private static void MakePlain(Pawn pawn)
    {
        pawn.health.RemoveAllHediffs();
        pawn.story.bodyType = BodyTypeDefOf.Male;
        pawn.story.headType = DefDatabase<HeadTypeDef>.GetNamedSilentFail("Male_AverageNormal") ?? pawn.story.headType;
        pawn.story.hairDef = HairDefOf.Bald;
        if (pawn.style != null)
        {
            pawn.style.beardDef = BeardDefOf.NoBeard;
            if (ModsConfig.IdeologyActive)
            {
                pawn.style.FaceTattoo = TattooDefOf.NoTattoo_Face;
                pawn.style.BodyTattoo = TattooDefOf.NoTattoo_Body;
            }
        }
    }

    public static void Discard()
    {
        var pawn = standIn;
        standIn = null;
        //A stand-in left over from another game is just dropped.
        if (pawn == null || pawn.Discarded || standInGame != Current.Game)
        {
            return;
        }

        pawn.apparel?.DestroyAll();
        pawn.equipment?.DestroyAllEquipment();
        Find.WorldPawns.PassToWorld(pawn, PawnDiscardDecideMode.Discard);
    }

    public static List<BodyTypeDef> BodyTypes()
    {
        return DefDatabase<BodyTypeDef>.AllDefs
            .Where(bodyType => bodyType != BodyTypeDefOf.Baby && bodyType != BodyTypeDefOf.Child)
            .ToList();
    }
}

[HarmonyPatch(typeof(Dialog_InfoCard), nameof(Dialog_InfoCard.DoWindowContents))]
public static class CustomizationPreviewInfoCardButton
{
    private const float ButtonWidth = 200f;
    private const float ButtonHeight = 40f;

    //Same row as vanilla's "show materials" and back buttons, to the left of whichever are shown.
    public static void Postfix(Rect inRect, Thing ___thing, Def ___def, ThingDef ___stuff, List<Dialog_InfoCard.Hyperlink> ___history)
    {
        var def = ___thing?.def ?? ___def as ThingDef;
        if (!CustomizationPreview.CanPreview(def))
        {
            return;
        }

        var x = inRect.x + inRect.width - 14f - ButtonWidth - 16f;
        if (___history.Count > 0)
        {
            x -= 136f;
        }
        if (___def is BuildableDef buildable && GenStuff.AllowedStuffsFor(buildable).Any())
        {
            x -= ButtonWidth + 8f;
        }

        var rect = new Rect(x, inRect.y + 18f, ButtonWidth, ButtonHeight);
        if (Widgets.ButtonText(rect, "BEWH.Framework.Customization.PreviewButton".Translate()))
        {
            CustomizationPreview.Open(def, ___thing?.Stuff ?? ___stuff);
        }
    }
}
