using Verse;

namespace Core40k;

//A player-facing patch option listed on the "Patch options" settings tab.
public abstract class PatchOperationToggleBase : PatchOperation
{
    public string label;
    public string tooltip;
    //defName of a PatchToggleCategoryDef; optional.
    public string category;
    public int order;

    public abstract bool Listable { get; }

    public abstract void Draw(Listing_Standard listing);

    public abstract void ResetToDefault();
}
