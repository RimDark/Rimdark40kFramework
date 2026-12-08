using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace Core40k;

public class ModSettingTab_PatchToggles : ModSettingTab
{
    private readonly List<ModContentPack> packs;

    public ModSettingTab_PatchToggles(List<ModContentPack> packs)
    {
        this.packs = packs;
    }

    public override void DrawTab(Rect inRect, ModSettings settings)
    {
        var viewRect = new Rect(inRect.x, inRect.y, inRect.width - 16f, scrollViewHeight);

        Widgets.BeginScrollView(inRect, ref scrollPos, viewRect);
        //One column, or rows wrap sideways while the view is still shorter than the content.
        var listing = new Listing_Standard { maxOneColumn = true };
        listing.Begin(viewRect);
        listing.Gap(36f);

        GUI.color = Color.gray;
        listing.Label("BEWH.ModSettings.PatchTogglesRestart".Translate());
        GUI.color = Color.white;

        if (listing.ButtonText("BEWH.Framework.CommonKeyword.Reset".Translate(), null, 0.25f))
        {
            foreach (var toggle in packs.SelectMany(PatchToggleUtility.TogglesFor))
            {
                toggle.ResetToDefault();
            }
        }

        foreach (var pack in packs)
        {
            var toggles = PatchToggleUtility.TogglesFor(pack);
            if (toggles.Count == 0)
            {
                continue;
            }

            if (packs.Count > 1)
            {
                listing.GapLine(24f);
                Text.Font = GameFont.Medium;
                listing.Label(pack.Name);
                Text.Font = GameFont.Small;
            }

            DrawToggles(listing, toggles);
        }

        scrollViewHeight = listing.CurHeight + 24f;
        listing.End();
        Widgets.EndScrollView();
    }

    private static void DrawToggles(Listing_Standard listing, List<PatchOperationToggleBase> toggles)
    {
        var groups = toggles
            .GroupBy(t => t.category.NullOrEmpty() ? null : DefDatabase<PatchToggleCategoryDef>.GetNamedSilentFail(t.category))
            .OrderBy(g => g.Key == null ? int.MaxValue : g.Key.order);

        foreach (var group in groups)
        {
            listing.Gap();
            if (group.Key != null)
            {
                listing.Label(group.Key.LabelCap.Colorize(ColoredText.SubtleGrayColor));
                listing.GapLine(6f);
            }

            foreach (var toggle in group.OrderBy(t => t.order))
            {
                toggle.Draw(listing);
            }
        }
    }
}
