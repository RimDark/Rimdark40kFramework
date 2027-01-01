using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace Core40k;

/// <summary>
/// On a projectile ThingDef with thingClass Core40k.Projectile_Laser: hit rules and the beam mote.
/// </summary>
public class DefModExtension_Laser : DefModExtension
{
    //Area shields (CompProjectileInterceptor) stop the beam. With hitAllInLine, so does a pawn with an active shield belt.
    public bool stoppedByShields = true;

    //Pawns standing in the way can take the hit, with the same chances as a bullet. Ignored with hitAllInLine.
    public bool stoppedByPawns = true;

    //Walls and other full cover stop the beam; partial cover can take the hit like it does for a bullet.
    public bool stoppedByStructures = true;

    //Damages every pawn on the line and keeps going.
    public bool hitAllInLine = false;

    //Cells the beam continues past the aimed point.
    public float overshootRange = 0f;

    //One beam per shooter that stays up and follows it while shots keep coming (use with a burst).
    public bool sustained = false;

    //How fast a sustained beam's end slides to each new shot's end point, per tick (0-1).
    public float sweepSpeed = 0.35f;

    public SoundDef sustainSound;

    //Mote with thingClass Core40k.Mote_LaserBeam (inherit BEWH_LaserBeamMoteBase).
    public ThingDef beamMoteDef;

    public Color beamColor = Color.white;

    //Distance from the shooter's centre to where the beam starts.
    public float startOffset = 0.5f;

    public bool shrinkWhileFading = true;

    public static readonly DefModExtension_Laser Default = new DefModExtension_Laser();

    public override IEnumerable<string> ConfigErrors()
    {
        foreach (var error in base.ConfigErrors())
        {
            yield return error;
        }

        if (beamMoteDef == null)
        {
            yield return "DefModExtension_Laser has no beamMoteDef, so no beam is drawn.";
        }
        else if (!typeof(Mote_LaserBeam).IsAssignableFrom(beamMoteDef.thingClass))
        {
            yield return $"DefModExtension_Laser beamMoteDef {beamMoteDef.defName} needs thingClass Core40k.Mote_LaserBeam.";
        }
        else if (sustained && beamMoteDef.mote is { realTime: true })
        {
            yield return $"DefModExtension_Laser beamMoteDef {beamMoteDef.defName} uses realTime, which sustained beams don't support.";
        }
    }
}
