using System.Collections.Generic;
using Verse;

namespace Core40k;

public enum VehicleCrewScope
{
    //Pawns in a role that lists this turret.
    Turret,

    //Pawns in any turret-handling role of the vehicle.
    Vehicle,
}

/// <summary>
/// Vehicle Framework turret or vehicle def: scales a turret by its crew count (curve X = crew, Y = multiplier).
/// </summary>
public class DefModExtension_VehicleCrewEfficiency : DefModExtension
{
    public VehicleCrewScope crewScope = VehicleCrewScope.Turret;

    public SimpleCurve rotationSpeedFactorByCrew;

    public SimpleCurve maxRangeFactorByCrew;

    public SimpleCurve warmupFactorByCrew;

    public override IEnumerable<string> ConfigErrors()
    {
        foreach (var error in base.ConfigErrors())
        {
            yield return error;
        }

        if (rotationSpeedFactorByCrew == null && maxRangeFactorByCrew == null && warmupFactorByCrew == null)
        {
            yield return "DefModExtension_VehicleCrewEfficiency has no curves set, so it does nothing.";
        }
    }
}
