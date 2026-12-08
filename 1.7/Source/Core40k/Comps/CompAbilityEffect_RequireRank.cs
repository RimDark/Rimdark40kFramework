using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace Core40k;

public class CompAbilityEffect_RequireRank : CompAbilityEffect
{
    private new CompProperties_AbilityRequireRank Props => (CompProperties_AbilityRequireRank)props;

    private string requirementLabel;

    private string RequirementLabel => requirementLabel ??= BuildRequirementLabel();

    private string BuildRequirementLabel()
    {
        var parts = new List<string>();
        if (!Props.requiredRanksAll.NullOrEmpty())
        {
            foreach (var rank in Props.requiredRanksAll)
            {
                parts.Add(rank.label);
            }
        }
        if (!Props.requiredRanksOneAmong.NullOrEmpty())
        {
            parts.Add(Props.requiredRanksOneAmong.Select(rank => rank.label).ToCommaListOr());
        }
        return parts.ToCommaList();
    }

    /// <summary>
    /// True when the pawn currently holds every rank in requiredRanksAll and at least one rank in requiredRanksOneAmong.
    /// A pawn without a CompRankInfo only passes if no ranks are required.
    /// </summary>
    public static bool MeetsRequirement(Pawn pawn, CompProperties_AbilityRequireRank props)
    {
        var needsAll = !props.requiredRanksAll.NullOrEmpty();
        var needsOneAmong = !props.requiredRanksOneAmong.NullOrEmpty();
        if (!needsAll && !needsOneAmong)
        {
            return true;
        }

        var rankComp = Core40kPawnData.Of(pawn);
        if (rankComp == null)
        {
            return false;
        }

        if (needsAll)
        {
            foreach (var rank in props.requiredRanksAll)
            {
                if (!rankComp.HasRank(rank))
                {
                    return false;
                }
            }
        }

        if (!needsOneAmong)
        {
            return true;
        }

        foreach (var rank in props.requiredRanksOneAmong)
        {
            if (rankComp.HasRank(rank))
            {
                return true;
            }
        }

        return false;
    }

    public override bool GizmoDisabled(out string reason)
    {
        if (MeetsRequirement(parent.pawn, Props))
        {
            reason = null;
            return false;
        }

        reason = "BEWH.Framework.Comp.CasterMissingRequiredRank".Translate(RequirementLabel);
        return true;
    }

    public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
    {
        if (MeetsRequirement(parent.pawn, Props))
        {
            return base.Valid(target, throwMessages);
        }

        if (throwMessages)
        {
            Messages.Message("BEWH.Framework.Comp.CasterMissingRequiredRank".Translate(RequirementLabel), parent.pawn, MessageTypeDefOf.RejectInput, false);
        }
        return false;
    }
}
