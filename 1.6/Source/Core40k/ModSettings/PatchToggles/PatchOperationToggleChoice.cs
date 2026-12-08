using System.Collections.Generic;
using System.Linq;
using System.Xml;
using UnityEngine;
using Verse;

namespace Core40k;

//Radio buttons: exactly one of its options (each a PatchOperationToggle) runs.
public class PatchOperationToggleChoice : PatchOperationToggleBase
{
    private List<PatchOperationToggle> options;

    public override bool Listable => !options.NullOrEmpty() && options.All(o => o.Listable);

    private PatchOperationToggle Selected =>
        options.FirstOrDefault(PatchToggleUtility.IsEnabled)
        ?? options.FirstOrDefault(o => o.defaultValue)
        ?? options[0];

    protected override bool ApplyWorker(XmlDocument xml)
    {
        return options.NullOrEmpty() || Selected.ApplyOperations(xml);
    }

    public override void Draw(Listing_Standard listing)
    {
        if (!label.NullOrEmpty())
        {
            listing.Label(label, -1f, (TipSignal?)tooltip);
        }

        var selected = Selected;
        foreach (var option in options)
        {
            var rect = listing.GetRect(Text.LineHeight);
            rect.xMin += 15f;
            if (!option.tooltip.NullOrEmpty())
            {
                if (Mouse.IsOver(rect))
                {
                    Widgets.DrawHighlight(rect);
                }
                TooltipHandler.TipRegion(rect, option.tooltip);
            }

            if (Widgets.RadioButtonLabeled(rect, option.label ?? option.id, option == selected) && option != selected)
            {
                Select(option);
            }
            listing.Gap(listing.verticalSpacing);
        }
    }

    public override void ResetToDefault()
    {
        foreach (var option in options)
        {
            PatchToggleUtility.SetEnabled(option, option.defaultValue, false);
        }
        PatchToggleUtility.Save();
    }

    private void Select(PatchOperationToggle chosen)
    {
        foreach (var option in options)
        {
            PatchToggleUtility.SetEnabled(option, option == chosen, false);
        }
        PatchToggleUtility.Save();
    }
}
