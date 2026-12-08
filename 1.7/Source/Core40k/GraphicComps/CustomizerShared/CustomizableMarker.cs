using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace Core40k;

//A small icon on bills and research projects whose item can be restyled in the customizer.
[StaticConstructorOnStartup]
public static class CustomizableMarker
{
    public const float IconSize = 16f;

    private static readonly Texture2D Icon = ContentFinder<Texture2D>.Get("UI/Misc/PaintableIcon");

    private static readonly Dictionary<ResearchProjectDef, bool> researchCache = new();
    private static readonly Dictionary<string, float> labelWidthCache = new();

    public static bool IsCustomizable(ThingDef def)
    {
        return def != null && (def.IsApparel || def.IsWeapon) && CustomizationTabResolver.HasAnyTab(def);
    }

    public static bool IsCustomizable(ResearchProjectDef project)
    {
        if (project == null)
        {
            return false;
        }

        if (!researchCache.TryGetValue(project, out var result))
        {
            result = project.UnlockedDefs.Any(def => IsCustomizable(def as ThingDef));
            researchCache.Add(project, result);
        }

        return result;
    }

    public static void Draw(Rect rect, bool tooltip = true)
    {
        var color = GUI.color;
        GUI.color = Color.white;
        GUI.DrawTexture(rect, Icon, ScaleMode.ScaleToFit);
        GUI.color = color;
        if (tooltip)
        {
            TooltipHandler.TipRegionByKey(rect, "BEWH.Framework.Customization.CustomizableTip");
        }
    }

    public static float LabelWidth(string label)
    {
        if (!labelWidthCache.TryGetValue(label, out var width))
        {
            width = Text.CalcSize(label).x;
            labelWidthCache.Add(label, width);
        }

        return width;
    }
}

[HarmonyPatch(typeof(Bill), nameof(Bill.DoInterface))]
public static class CustomizableMarker_BillRow
{
    public static void Postfix(Bill __instance, float x, float y, float width)
    {
        if (!CustomizableMarker.IsCustomizable(__instance.recipe?.ProducedThingDef))
        {
            return;
        }

        //Right after the name, but never under the suspend/copy/delete buttons.
        Text.Font = GameFont.Small;
        var offset = Mathf.Min(28f + CustomizableMarker.LabelWidth(__instance.LabelCap) + 4f, width - 76f - CustomizableMarker.IconSize - 2f);
        CustomizableMarker.Draw(new Rect(x + offset, y + 3f, CustomizableMarker.IconSize, CustomizableMarker.IconSize));
    }
}

//The "add bill" menu is built by a local function inside ITab_Bills.FillTab.
[HarmonyPatch]
public static class CustomizableMarker_BillMenu
{
    private const float ExtraWidth = 20f;

    private static readonly AccessTools.FieldRef<FloatMenuOption, ThingDef> ShownItem =
        AccessTools.FieldRefAccess<FloatMenuOption, ThingDef>("shownItem");

    private static MethodBase target;

    public static bool Prepare()
    {
        var types = new List<System.Type> { typeof(ITab_Bills) };
        types.AddRange(typeof(ITab_Bills).GetNestedTypes(AccessTools.all));
        target = types.SelectMany(type => AccessTools.GetDeclaredMethods(type))
            .FirstOrDefault(method => method.Name.Contains("OptionsMaker") && method.ReturnType == typeof(List<FloatMenuOption>));
        if (target == null)
        {
            Log.Warning("[RimDark 40k - Framework] Could not find the bill menu builder; customizable icons are not shown in the add-bill menu.");
        }

        return target != null;
    }

    public static MethodBase TargetMethod()
    {
        return target;
    }

    public static void Postfix(List<FloatMenuOption> __result)
    {
        if (__result == null)
        {
            return;
        }

        foreach (var option in __result)
        {
            if (!CustomizableMarker.IsCustomizable(ShownItem(option)))
            {
                continue;
            }

            //Widen the info-button part and put the icon in front of it.
            var inner = option.extraPartOnGUI;
            option.extraPartWidth += ExtraWidth;
            option.extraPartOnGUI = rect =>
            {
                CustomizableMarker.Draw(new Rect(rect.x + 2f, rect.y + (rect.height - CustomizableMarker.IconSize) / 2f, CustomizableMarker.IconSize, CustomizableMarker.IconSize));
                rect.xMin += ExtraWidth;
                return inner != null && inner(rect);
            };
        }
    }
}

[HarmonyPatch(typeof(MainTabWindow_Research), "DrawBottomRow")]
public static class CustomizableMarker_ResearchNode
{
    private const float Size = 12f;

    //Bottom-left corner of the node.
    public static void Postfix(Rect rect, ResearchProjectDef project)
    {
        if (CustomizableMarker.IsCustomizable(project))
        {
            CustomizableMarker.Draw(new Rect(rect.x + 3f, rect.y + (rect.height - Size) / 2f, Size, Size));
        }
    }
}

//Marks the entries of the "Unlocks" list in the research project's side panel.
[HarmonyPatch(typeof(MainTabWindow_Research), "DrawUnlockableHyperlinks")]
public static class CustomizableMarker_ResearchUnlocks
{
    public static bool Drawing;

    public static void Prefix()
    {
        Drawing = true;
    }

    public static void Finalizer()
    {
        Drawing = false;
    }
}

[HarmonyPatch(typeof(Widgets), nameof(Widgets.HyperlinkWithIcon))]
public static class CustomizableMarker_ResearchUnlockLink
{
    public static void Postfix(Rect rect, Dialog_InfoCard.Hyperlink hyperlink, string text, float iconMargin, float textOffsetX, string textSuffix)
    {
        if (!CustomizableMarker_ResearchUnlocks.Drawing || !CustomizableMarker.IsCustomizable(hyperlink.def as ThingDef))
        {
            return;
        }

        //Same label and offsets the link itself was drawn with.
        var label = (text ?? hyperlink.Label.CapitalizeFirst()) + textSuffix;
        var offset = rect.height - iconMargin + textOffsetX + CustomizableMarker.LabelWidth(label) + 4f;
        if (offset + CustomizableMarker.IconSize > rect.width)
        {
            return;
        }

        CustomizableMarker.Draw(new Rect(rect.x + offset, rect.y + (rect.height - CustomizableMarker.IconSize) / 2f, CustomizableMarker.IconSize, CustomizableMarker.IconSize));
    }
}
