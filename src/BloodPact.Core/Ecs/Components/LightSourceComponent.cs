namespace BloodPact.Core.Ecs.Components;

/// <summary>
/// Warm point light emitted by braziers, blood altars and witch hunter torches.
/// The radius is expressed in tiles and prevents shadow stealth while the
/// player stands inside it. <see cref="ColorRgba"/> is packed as 0xRRGGBBAA.
/// </summary>
public struct LightSourceComponent
{
    public float Radius;
    public float Intensity;
    public uint ColorRgba;
    public bool IsActive;
}
