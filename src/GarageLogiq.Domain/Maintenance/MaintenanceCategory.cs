namespace GarageLogiq.Domain.Maintenance;

/// <summary>
/// Categorizes vehicle service, repair, inspection, and ownership expense records.
/// </summary>
public enum MaintenanceCategory
{
    /// <summary>Scheduled periodic inspection and preventive service.</summary>
    RegularService = 1,

    /// <summary>Engine oil and oil/air/cabin filter replacement.</summary>
    OilChange = 2,

    /// <summary>Brake pads, rotors, calipers, or brake fluid service.</summary>
    Brakes = 3,

    /// <summary>Tire change, seasonal swap, balancing, wheel alignment, or new tires.</summary>
    Tires = 4,

    /// <summary>Mandatory technical roadworthiness and emissions inspection (STK / ME).</summary>
    InspectionStk = 5,

    /// <summary>12V/HV battery, spark/glow plugs, alternator, lighting, or electronics.</summary>
    BatteryAndElectrical = 6,

    /// <summary>Shock absorbers, springs, control arms, bearings, or steering components.</summary>
    SuspensionAndSteering = 7,

    /// <summary>Timing belt/chain, clutch, gearbox/transmission fluid, or engine repair.</summary>
    EngineAndTransmission = 8,

    /// <summary>HVAC refrigerant recharge, disinfection, or climate control repair.</summary>
    AirConditioning = 9,

    /// <summary>Windshield replacement, paintwork, corrosion protection, or bodywork.</summary>
    BodyworkAndGlass = 10,

    /// <summary>Fault diagnostics or unscheduled breakdown repair.</summary>
    DiagnosticsAndRepair = 11,

    /// <summary>Insurance, highway vignette, road tax, or registration fee.</summary>
    InsuranceAndTaxes = 12,

    /// <summary>Miscellaneous maintenance or accessory expense not covered by other categories.</summary>
    Other = 99
}
