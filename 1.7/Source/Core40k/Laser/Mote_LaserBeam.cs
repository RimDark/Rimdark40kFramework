using System.Collections.Generic;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace Core40k;

//The beam left by Projectile_Laser: stretched from the shooter to the point of impact.
public class Mote_LaserBeam : MoteDualAttached
{
    //Two sustained beams from one launcher count as the same beam when their start points are this close.
    private const float SameBeamDistance = 0.75f;

    private static readonly List<Mote_LaserBeam> sustainedBeams = new List<Mote_LaserBeam>();

    private DefModExtension_Laser ext;

    private Thing launcher;

    private Thing equipment;

    private Vector3 launcherOffset;

    private Vector3 end;

    private Vector3 targetEnd;

    private Sustainer sustainer;

    private bool StillSolid => AgeSecs <= def.mote.fadeInTime + SolidTime;

    public static void MakeBeam(DefModExtension_Laser ext, Map map, Thing launcher, Thing equipment, Vector3 start, Vector3 end)
    {
        if (ext.beamMoteDef == null)
        {
            return;
        }

        start = start.Yto0();
        end = end.Yto0();
        var launcherOffset = launcher != null ? start - launcher.DrawPos.Yto0() : Vector3.zero;

        if (ext.sustained)
        {
            for (var i = sustainedBeams.Count - 1; i >= 0; i--)
            {
                var existing = sustainedBeams[i];
                if (!existing.Spawned)
                {
                    sustainedBeams.RemoveAt(i);
                    continue;
                }

                if (existing.Map != map || existing.def != ext.beamMoteDef || existing.launcher != launcher || existing.equipment != equipment)
                {
                    continue;
                }

                if ((existing.launcherOffset - launcherOffset).MagnitudeHorizontal() > SameBeamDistance)
                {
                    continue;
                }

                existing.Refresh(launcherOffset, end);
                return;
            }
        }

        var startCell = start.ToIntVec3();
        if (!startCell.InBounds(map))
        {
            return;
        }

        var beam = (Mote_LaserBeam)ThingMaker.MakeThing(ext.beamMoteDef);
        beam.ext = ext;
        beam.launcher = launcher;
        beam.equipment = equipment;
        beam.launcherOffset = launcherOffset;
        beam.end = end;
        beam.targetEnd = end;
        beam.instanceColor = ext.beamColor;

        var startTarget = launcher != null ? new TargetInfo(launcher) : new TargetInfo(startCell, map);
        var startOffset = launcher != null ? launcherOffset : start - startCell.ToVector3Shifted().Yto0();
        var endCell = end.ToIntVec3();
        beam.Attach(startTarget, new TargetInfo(endCell, map), startOffset, end - endCell.ToVector3Shifted().Yto0());
        GenSpawn.Spawn(beam, startCell, map);

        if (ext.sustained)
        {
            sustainedBeams.Add(beam);
            if (ext.sustainSound != null)
            {
                beam.sustainer = ext.sustainSound.TrySpawnSustainer(SoundInfo.InMap(new TargetInfo(startCell, map), MaintenanceType.PerTick));
            }
        }
    }

    //A new shot of a sustained beam: back to full brightness, and the end starts sliding to the new point.
    private void Refresh(Vector3 newLauncherOffset, Vector3 newEnd)
    {
        launcherOffset = newLauncherOffset;
        targetEnd = newEnd;
        link1.UpdateTarget(link1.Target, newLauncherOffset);
        ForceSpawnTick(Find.TickManager.TicksGame - def.mote.fadeInTime.SecondsToTicks());
    }

    protected override void Tick()
    {
        base.Tick();
        if (Destroyed || ext == null || !ext.sustained)
        {
            return;
        }

        end = Vector3.Lerp(end, targetEnd, Mathf.Clamp01(ext.sweepSpeed));
        var endCell = end.ToIntVec3();
        link2.UpdateTarget(new TargetInfo(endCell, Map), end - endCell.ToVector3Shifted().Yto0());

        //Unmaintained, the sustainer ends by itself.
        if (StillSolid && sustainer is { Ended: false })
        {
            sustainer.Maintain();
        }
    }

    protected override void DrawAt(Vector3 drawLoc, bool flip = false)
    {
        UpdatePositionAndRotation();
        if (ext is { shrinkWhileFading: true } && !StillSolid)
        {
            linearScale.x *= Mathf.Clamp01(Alpha);
        }

        //Just under the other motes of its layer, so a muzzle flash covers the start of the beam.
        DrawMote(def.altitudeLayer.AltitudeFor() - 0.02f);
    }

    public override void DeSpawn(DestroyMode mode = DestroyMode.Vanish)
    {
        sustainedBeams.Remove(this);
        base.DeSpawn(mode);
    }
}
