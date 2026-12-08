using System.Collections.Generic;
using System.Xml;
using Verse;

namespace Core40k;

//Runs its operations only while the player has it switched on.
public class PatchOperationToggle : PatchOperationToggleBase
{
    public string id;
    public bool defaultValue;
    //Label this option had as a VEF.PatchOperationToggableSequence, to carry the player's old choice over.
    public string legacyVefLabel;

    private List<PatchOperation> operations;
    private PatchOperation lastFailedOperation;

    public override bool Listable => !id.NullOrEmpty();

    protected override bool ApplyWorker(XmlDocument xml)
    {
        return !PatchToggleUtility.IsEnabled(this) || ApplyOperations(xml);
    }

    public bool ApplyOperations(XmlDocument xml)
    {
        if (operations == null)
        {
            return true;
        }

        foreach (var operation in operations)
        {
            if (!operation.Apply(xml))
            {
                lastFailedOperation = operation;
                return false;
            }
        }

        return true;
    }

    public override void Draw(Listing_Standard listing)
    {
        var enabled = PatchToggleUtility.IsEnabled(this);
        var before = enabled;
        listing.CheckboxLabeled(label ?? id, ref enabled, tooltip);
        if (enabled != before)
        {
            PatchToggleUtility.SetEnabled(this, enabled);
        }
    }

    public override void ResetToDefault()
    {
        PatchToggleUtility.SetEnabled(this, defaultValue);
    }

    public override void Complete(string modIdentifier)
    {
        base.Complete(modIdentifier);
        lastFailedOperation = null;
    }

    public override string ToString()
    {
        var text = $"{base.ToString()}({id}";
        if (lastFailedOperation != null)
        {
            text += ", lastFailedOperation=" + lastFailedOperation;
        }
        return text + ")";
    }
}
