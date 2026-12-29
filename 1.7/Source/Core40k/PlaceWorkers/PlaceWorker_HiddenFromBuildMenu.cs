using Verse;

namespace Core40k;

// For buildings only raiders raise: they need a designation category to get a blueprint def,
// but must never show in the player's build menu.
public class PlaceWorker_HiddenFromBuildMenu : PlaceWorker
{
    public override bool IsBuildDesignatorVisible(BuildableDef def)
    {
        return false;
    }
}
