using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace Core40k;

/// <summary>
/// Optional Vehicle Framework integration, resolved by name. Applies DefModExtension_VehicleCrewEfficiency.
/// </summary>
public static class VehicleFrameworkCompat
{
    private const string TurretTypeName = "Vehicles.VehicleTurret";
    private const string TurretDefTypeName = "Vehicles.VehicleTurretDef";
    private const string VehiclePawnTypeName = "Vehicles.VehiclePawn";
    private const string RoleHandlerTypeName = "Vehicles.VehicleRoleHandler";
    private const string RoleTypeName = "Vehicles.VehicleRole";
    private const string HandlingTypeName = "Vehicles.HandlingType";

    //What MaxRange returns for a turret without a range limit.
    private const float UnlimitedRange = 9999f;

    private const int CacheTicks = 30;

    private static Func<object, object> turretDef;
    private static Func<object, object> turretVehicle;
    private static Func<object, object> turretKey;
    private static Func<object, object> turretGroupKey;
    private static Func<object, object> vehicleHandlers;
    private static Func<object, object> handlerRole;
    private static Func<object, object> handlerThingOwner;
    private static Func<object, object> roleTurretIds;
    private static Func<object, int> roleHandlingTypes;
    private static int turretHandlingFlag;

    private static FieldInfo rotationSpeedField;

    private static readonly MethodInfo ScaleRotationSpeedMethod = AccessTools.Method(typeof(VehicleFrameworkCompat), nameof(ScaleRotationSpeed));

    private static readonly ConditionalWeakTable<object, Factors> cache = new();

    private class Factors
    {
        public int tick = -1;
        public float rotationSpeed = 1f;
        public float maxRange = 1f;
        public float warmup = 1f;
    }

    public static bool Active { get; private set; }

    //Called after PatchAll: attribute patches would throw when Vehicle Framework is absent.
    public static void Apply(Harmony harmony)
    {
        var turretType = AccessTools.TypeByName(TurretTypeName);
        if (turretType == null)
        {
            return;
        }

        try
        {
            if (!ResolveAccessors(turretType, out var missing))
            {
                Log.Warning($"[RimDark Framework] Vehicle Framework is present but {missing} was not found, so DefModExtension_VehicleCrewEfficiency will do nothing. This usually means Vehicle Framework changed its turret or crew code.");
                return;
            }
        }
        catch (Exception e)
        {
            Log.Warning($"[RimDark Framework] Could not set up Vehicle Framework crew efficiency: {e}");
            return;
        }

        var patched = 0;
        patched += TryPatch(harmony, AccessTools.PropertyGetter(turretType, "MaxRange"), "VehicleTurret.MaxRange", "max range", postfix: nameof(MaxRangePostfix));
        patched += TryPatch(harmony, AccessTools.PropertyGetter(turretType, "WarmupTicks"), "VehicleTurret.WarmupTicks", "warm-up", postfix: nameof(WarmupTicksPostfix));
        patched += TryPatch(harmony, AccessTools.Method(turretType, "TurretRotationTick"), "VehicleTurret.TurretRotationTick", "rotation speed", transpiler: nameof(RotationSpeedTranspiler));

        Active = patched > 0;
    }

    private static int TryPatch(Harmony harmony, MethodBase target, string targetName, string effect, string postfix = null, string transpiler = null)
    {
        if (target == null)
        {
            Log.Warning($"[RimDark Framework] Vehicle Framework's {targetName} was not found, so crew efficiency will not affect turret {effect}.");
            return 0;
        }

        try
        {
            harmony.Patch(target,
                postfix: postfix == null ? null : new HarmonyMethod(typeof(VehicleFrameworkCompat), postfix),
                transpiler: transpiler == null ? null : new HarmonyMethod(typeof(VehicleFrameworkCompat), transpiler));
            return 1;
        }
        catch (Exception e)
        {
            Log.Warning($"[RimDark Framework] Failed to patch Vehicle Framework's {targetName}, so crew efficiency will not affect turret {effect}: {e}");
            return 0;
        }
    }

    private static bool ResolveAccessors(Type turretType, out string missing)
    {
        var turretDefType = AccessTools.TypeByName(TurretDefTypeName);
        var vehicleType = AccessTools.TypeByName(VehiclePawnTypeName);
        var handlerType = AccessTools.TypeByName(RoleHandlerTypeName);
        var roleType = AccessTools.TypeByName(RoleTypeName);
        var handlingType = AccessTools.TypeByName(HandlingTypeName);

        if (turretDefType == null || vehicleType == null || handlerType == null || roleType == null || handlingType == null)
        {
            missing = "one of its types (VehicleTurretDef, VehiclePawn, VehicleRoleHandler, VehicleRole, HandlingType)";
            return false;
        }

        rotationSpeedField = AccessTools.Field(turretDefType, "rotationSpeed");
        if (rotationSpeedField == null || rotationSpeedField.FieldType != typeof(float))
        {
            missing = "VehicleTurretDef.rotationSpeed";
            return false;
        }

        if (!Enum.IsDefined(handlingType, "Turret"))
        {
            missing = "HandlingType.Turret";
            return false;
        }
        turretHandlingFlag = Convert.ToInt32(Enum.Parse(handlingType, "Turret"));

        var roleHandlingTypesGetter = Getter<int>(roleType, "HandlingTypes");

        missing = null;
        if ((turretDef = Getter<object>(turretType, "def")) == null) missing = "VehicleTurret.def";
        else if ((turretVehicle = Getter<object>(turretType, "vehicle")) == null) missing = "VehicleTurret.vehicle";
        else if ((turretKey = Getter<object>(turretType, "key")) == null) missing = "VehicleTurret.key";
        else if ((turretGroupKey = Getter<object>(turretType, "groupKey")) == null) missing = "VehicleTurret.groupKey";
        else if ((vehicleHandlers = Getter<object>(vehicleType, "handlers")) == null) missing = "VehiclePawn.handlers";
        else if ((handlerRole = Getter<object>(handlerType, "role")) == null) missing = "VehicleRoleHandler.role";
        else if ((handlerThingOwner = Getter<object>(handlerType, "thingOwner")) == null) missing = "VehicleRoleHandler.thingOwner";
        else if ((roleTurretIds = Getter<object>(roleType, "TurretIds")) == null) missing = "VehicleRole.TurretIds";
        else if ((roleHandlingTypes = roleHandlingTypesGetter) == null) missing = "VehicleRole.HandlingTypes";

        return missing == null;
    }

    //Compiled accessor for a field or property found by name; much cheaper per tick than reflection.
    private static Func<object, TResult> Getter<TResult>(Type type, string memberName)
    {
        MemberInfo member = AccessTools.Field(type, memberName);
        member ??= AccessTools.Property(type, memberName);
        if (member == null)
        {
            return null;
        }

        var instance = Expression.Parameter(typeof(object), "instance");
        var typed = Expression.Convert(instance, type);
        Expression access = member is FieldInfo field
            ? Expression.Field(typed, field)
            : Expression.Property(typed, (PropertyInfo)member);

        return Expression.Lambda<Func<object, TResult>>(Expression.Convert(access, typeof(TResult)), instance).Compile();
    }

    public static void MaxRangePostfix(object __instance, ref float __result)
    {
        if (__result >= UnlimitedRange)
        {
            return;
        }

        __result *= GetFactors(__instance).maxRange;
    }

    public static void WarmupTicksPostfix(object __instance, ref int __result)
    {
        var factor = GetFactors(__instance).warmup;
        if (factor != 1f)
        {
            __result = Mathf.CeilToInt(__result * factor);
        }
    }

    //TurretRotationTick has no result to postfix, so every read of VehicleTurretDef.rotationSpeed in
    //it is followed by a call that scales the value on the stack. Position and count do not matter.
    public static IEnumerable<CodeInstruction> RotationSpeedTranspiler(IEnumerable<CodeInstruction> instructions)
    {
        var scaled = 0;

        foreach (var instruction in instructions)
        {
            yield return instruction;

            if (!instruction.LoadsField(rotationSpeedField))
            {
                continue;
            }

            yield return new CodeInstruction(OpCodes.Ldarg_0);
            yield return new CodeInstruction(OpCodes.Call, ScaleRotationSpeedMethod);
            scaled++;
        }

        if (scaled == 0)
        {
            Log.Warning("[RimDark Framework] Vehicle Framework's TurretRotationTick no longer reads VehicleTurretDef.rotationSpeed, so crew efficiency will not affect turret rotation speed.");
        }
    }

    public static float ScaleRotationSpeed(float rotationSpeed, object turret)
    {
        return rotationSpeed * GetFactors(turret).rotationSpeed;
    }

    private static Factors GetFactors(object turret)
    {
        var factors = cache.GetOrCreateValue(turret);

        var tick = Current.Game != null ? Find.TickManager.TicksGame : -1;
        if (tick >= 0 && factors.tick >= 0 && tick - factors.tick is >= 0 and < CacheTicks)
        {
            return factors;
        }

        try
        {
            Recalculate(turret, factors);
        }
        catch (Exception e)
        {
            factors.rotationSpeed = factors.maxRange = factors.warmup = 1f;
            Log.ErrorOnce($"[RimDark Framework] Failed to work out vehicle crew efficiency: {e}", 0x40C0A7E1);
        }

        factors.tick = tick;
        return factors;
    }

    private static void Recalculate(object turret, Factors factors)
    {
        factors.rotationSpeed = factors.maxRange = factors.warmup = 1f;

        var vehicle = turretVehicle(turret) as Thing;
        var extension = (turretDef(turret) as Def)?.GetModExtension<DefModExtension_VehicleCrewEfficiency>()
                        ?? vehicle?.def?.GetModExtension<DefModExtension_VehicleCrewEfficiency>();
        if (extension == null || vehicle == null)
        {
            return;
        }

        var crew = CrewCount(turret, vehicle, extension.crewScope);

        factors.rotationSpeed = Evaluate(extension.rotationSpeedFactorByCrew, crew);
        factors.maxRange = Evaluate(extension.maxRangeFactorByCrew, crew);
        factors.warmup = Evaluate(extension.warmupFactorByCrew, crew);
    }

    private static float Evaluate(SimpleCurve curve, int crew)
    {
        return curve == null ? 1f : Mathf.Max(0f, curve.Evaluate(crew));
    }

    private static int CrewCount(object turret, object vehicle, VehicleCrewScope scope)
    {
        if (vehicleHandlers(vehicle) is not IList handlers)
        {
            return 0;
        }

        var key = turretKey(turret) as string;
        var groupKey = turretGroupKey(turret) as string;

        var count = 0;
        for (var i = 0; i < handlers.Count; i++)
        {
            var handler = handlers[i];
            var role = handler == null ? null : handlerRole(handler);
            if (role == null || (roleHandlingTypes(role) & turretHandlingFlag) == 0)
            {
                continue;
            }

            if (scope == VehicleCrewScope.Turret)
            {
                if (roleTurretIds(role) is not ICollection<string> turretIds)
                {
                    continue;
                }

                var mansThisTurret = (key != null && turretIds.Contains(key))
                                     || (!groupKey.NullOrEmpty() && turretIds.Contains(groupKey));
                if (!mansThisTurret)
                {
                    continue;
                }
            }

            if (handlerThingOwner(handler) is ThingOwner owner)
            {
                count += owner.Count;
            }
        }

        return count;
    }
}
