using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Core40k;

//Hitscan projectile: resolves the whole shot inside Launch and leaves a Mote_LaserBeam behind.
public class Projectile_Laser : Bullet
{
    private const float StepSize = 0.3f;

    private DefModExtension_Laser ext;

    private bool tracing;

    private bool traced;

    private Vector3 impactPos;

    private int impactCount;

    private bool reachedDestination;

    private readonly HashSet<Thing> alreadyHit = new HashSet<Thing>();

    private readonly List<Thing> tmpThings = new List<Thing>();

    public override Vector3 ExactPosition => traced ? impactPos.Yto0() + Vector3.up * def.Altitude : base.ExactPosition;

    public override void Launch(Thing launcher, Vector3 origin, LocalTargetInfo usedTarget, LocalTargetInfo intendedTarget, ProjectileHitFlags hitFlags, bool preventFriendlyFire = false, Thing equipment = null, ThingDef targetCoverDef = null)
    {
        base.Launch(launcher, origin, usedTarget, intendedTarget, hitFlags, preventFriendlyFire, equipment, targetCoverDef);

        ext = def.GetModExtension<DefModExtension_Laser>() ?? DefModExtension_Laser.Default;
        var map = Map;
        var start = origin.Yto0();
        var end = destination.Yto0();

        impactPos = end;
        traced = true;
        tracing = true;
        try
        {
            end = Trace(map, start);
        }
        finally
        {
            tracing = false;
            if (!Destroyed)
            {
                base.Destroy();
            }
        }

        var beamVector = end - start;
        var beamStart = start + beamVector.normalized * Mathf.Min(ext.startOffset, beamVector.magnitude * 0.5f);
        Mote_LaserBeam.MakeBeam(ext, map, launcher, equipment, beamStart, end);
    }

    //Impact destroys the projectile; hold that off until the whole line is resolved.
    public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
    {
        if (tracing)
        {
            return;
        }

        base.Destroy(mode);
    }

    protected override void Impact(Thing hitThing, bool blockedByShield = false)
    {
        impactCount++;
        if (def.projectile.explosionRadius > 0f)
        {
            Explode();
            return;
        }

        base.Impact(hitThing, blockedByShield);
    }

    //Same explosion as Projectile_Explosive, without the delay and without destroying the projectile.
    private void Explode()
    {
        var map = Map;
        var props = def.projectile;

        if (props.explosionEffect != null)
        {
            var effecter = props.explosionEffect.Spawn();
            if (props.explosionEffectLifetimeTicks != 0)
            {
                map.effecterMaintainer.AddEffecterToMaintain(effecter, Position, props.explosionEffectLifetimeTicks);
            }
            else
            {
                effecter.Trigger(new TargetInfo(Position, map), new TargetInfo(Position, map));
                effecter.Cleanup();
            }
        }

        var postExplosionSpawnThingDef = props.postExplosionSpawnThingDef ?? (props.explosionSpawnsSingleFilth ? null : props.filth);
        float? direction = origin.AngleToFlat(destination);
        GenExplosion.DoExplosion(Position, map, props.explosionRadius, DamageDef, launcher, DamageAmount, ArmorPenetration, props.soundExplode, equipmentDef, def, intendedTarget.Thing, postExplosionSpawnThingDef, props.postExplosionSpawnChance, props.postExplosionSpawnThingCount, props.postExplosionGasType, null, 255, props.applyDamageToExplosionCellsNeighbors, props.preExplosionSpawnThingDef, props.preExplosionSpawnChance, props.preExplosionSpawnThingCount, props.explosionChanceToStartFire, props.explosionDamageFalloff, direction, null, null, props.doExplosionVFX, DamageDef.expolosionPropagationSpeed, 0f, doSoundEffects: true, props.postExplosionSpawnThingDefWater, props.screenShakeFactor, null, null, props.postExplosionSpawnSingleThingDef, props.preExplosionSpawnSingleThingDef);

        if (props.explosionSpawnsSingleFilth && props.filth != null && props.filthCount.TrueMax > 0 && Rand.Chance(props.filthChance) && !Position.Filled(map))
        {
            FilthMaker.TryMakeFilth(Position, map, props.filth, props.filthCount.RandomInRange);
        }
    }

    private Vector3 Trace(Map map, Vector3 start)
    {
        var aim = destination.Yto0();
        var aimDistance = (aim - start).magnitude;
        var direction = aimDistance > 0.001f ? (aim - start) / aimDistance : Vector3.forward;
        var totalDistance = aimDistance + Mathf.Max(0f, ext.overshootRange);
        var interceptors = ext.stoppedByShields ? map.listerThings.ThingsInGroup(ThingRequestGroup.ProjectileInterceptor) : null;

        var previous = start;
        var lastCell = start.ToIntVec3();
        var passedAim = false;
        var distance = 0f;

        while (distance < totalDistance)
        {
            distance = Mathf.Min(distance + StepSize, totalDistance);

            //Always sample the aimed point itself, so the destination cell is never stepped over.
            if (!passedAim && distance >= aimDistance)
            {
                distance = aimDistance;
                passedAim = true;
            }

            var current = start + direction * distance;
            if (!current.InBounds(map))
            {
                break;
            }

            if (interceptors != null && InterceptedByShield(interceptors, previous, current))
            {
                Position = current.ToIntVec3();
                impactPos = current;
                Impact(null, true);
                return current;
            }

            var cell = current.ToIntVec3();
            if (cell != lastCell)
            {
                lastCell = cell;
                if (ProcessCell(map, cell, current, passedAim && cell != DestinationCell))
                {
                    return impactPos;
                }
            }

            previous = current;
        }

        //Shooter and target share a cell.
        if (!reachedDestination && DestinationCell.InBounds(map) && ProcessCell(map, DestinationCell, aim, false))
        {
            return impactPos;
        }

        Position = previous.ToIntVec3();
        impactPos = previous;
        if (impactCount == 0)
        {
            Impact(null);
        }

        return previous;
    }

    private bool InterceptedByShield(List<Thing> interceptors, Vector3 from, Vector3 to)
    {
        for (var i = 0; i < interceptors.Count; i++)
        {
            var comp = interceptors[i].TryGetComp<CompProjectileInterceptor>();
            if (comp != null && comp.CheckIntercept(this, from, to))
            {
                return true;
            }
        }

        return false;
    }

    //Returns true when the beam ends in this cell.
    private bool ProcessCell(Map map, IntVec3 cell, Vector3 point, bool pastDestination)
    {
        if (cell == DestinationCell && !reachedDestination)
        {
            reachedDestination = true;

            //Plain laser: the destination resolves exactly like a bullet landing there.
            if (!ext.hitAllInLine && ext.overshootRange <= 0f)
            {
                Position = cell;
                if (usedTarget.HasThing && usedTarget.Thing is Pawn && usedTarget.Thing.Spawned)
                {
                    impactPos = usedTarget.Thing.DrawPos;
                }

                ImpactSomething();
                return true;
            }

            if (usedTarget.HasThing && CanHit(usedTarget.Thing))
            {
                var target = usedTarget.Thing;
                var shielded = HasActiveShield(target);
                Position = cell;
                impactPos = target is Pawn ? target.DrawPos : point;
                alreadyHit.Add(target);
                ImpactSomething();
                if (!ext.hitAllInLine || (shielded && ext.stoppedByShields))
                {
                    return true;
                }
            }
        }

        var distanceFactor = VerbUtility.InterceptChanceFactorFromDistance(origin, cell);
        tmpThings.Clear();
        tmpThings.AddRange(cell.GetThingList(map));

        for (var i = 0; i < tmpThings.Count; i++)
        {
            var thing = tmpThings[i];
            if (!thing.Spawned || thing == launcher || alreadyHit.Contains(thing))
            {
                continue;
            }

            var isDoor = thing is Building_Door;
            var openDoor = thing is Building_Door { Open: true };

            if (thing.def.Fillage == FillCategory.Full && !openDoor)
            {
                if (ext.stoppedByStructures)
                {
                    //Near the shooter full cover is skipped like it is for bullets, so leaning around corners works.
                    if (pastDestination || (distanceFactor > 0f && CanHit(thing)))
                    {
                        HitThing(thing, cell, point);
                        return true;
                    }
                }
                else if (ext.hitAllInLine && CanHit(thing))
                {
                    HitThing(thing, cell, point);
                }

                continue;
            }

            if (!CanHit(thing))
            {
                continue;
            }

            float chance;
            if (thing is Pawn pawn)
            {
                chance = PawnHitChance(pawn, distanceFactor);
            }
            else if (isDoor || thing.def.fillPercent > 0.2f)
            {
                if (!ext.stoppedByStructures && !ext.hitAllInLine)
                {
                    continue;
                }

                if (openDoor)
                {
                    chance = 0.05f;
                }
                else if (DestinationCell.AdjacentTo8Way(cell))
                {
                    chance = thing.def.fillPercent;
                }
                else
                {
                    chance = thing.def.fillPercent * 0.15f;
                }

                chance *= distanceFactor;
            }
            else
            {
                continue;
            }

            if (chance <= 0f || !Rand.Chance(chance))
            {
                continue;
            }

            var shielded = HasActiveShield(thing);
            HitThing(thing, cell, point);
            if (!ext.hitAllInLine || (shielded && ext.stoppedByShields))
            {
                return true;
            }
        }

        return false;
    }

    private float PawnHitChance(Pawn pawn, float distanceFactor)
    {
        var friendly = launcher != null && pawn.Faction != null && launcher.Faction != null && !pawn.Faction.HostileTo(launcher.Faction);
        var lying = pawn.GetPosture() != PawnPosture.Standing;

        if (ext.hitAllInLine)
        {
            var chance = lying ? 0.1f : 1f;
            if (friendly)
            {
                chance = preventFriendlyFire ? 0f : chance * distanceFactor * Find.Storyteller.difficulty.friendlyFireChanceFactor;
            }

            return chance;
        }

        if (!ext.stoppedByPawns)
        {
            return 0f;
        }

        //Same numbers as Projectile.CheckForFreeIntercept.
        var interceptChance = 0.4f * Mathf.Clamp(pawn.BodySize, 0.1f, 2f);
        if (lying)
        {
            interceptChance *= 0.1f;
        }

        if (friendly)
        {
            interceptChance = preventFriendlyFire ? 0f : interceptChance * Find.Storyteller.difficulty.friendlyFireChanceFactor;
        }

        return interceptChance * distanceFactor;
    }

    private void HitThing(Thing thing, IntVec3 cell, Vector3 point)
    {
        Position = cell;
        impactPos = thing is Pawn ? thing.DrawPos : point;
        alreadyHit.Add(thing);
        Impact(thing);
    }

    private static bool HasActiveShield(Thing thing)
    {
        if (thing is not Pawn pawn)
        {
            return false;
        }

        if (pawn.TryGetComp<CompShield>()?.ShieldState == ShieldState.Active)
        {
            return true;
        }

        var apparel = pawn.apparel?.WornApparel;
        if (apparel == null)
        {
            return false;
        }

        for (var i = 0; i < apparel.Count; i++)
        {
            if (apparel[i].TryGetComp<CompShield>()?.ShieldState == ShieldState.Active)
            {
                return true;
            }
        }

        return false;
    }
}
