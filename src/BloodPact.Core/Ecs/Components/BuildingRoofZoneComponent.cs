namespace BloodPact.Core.Ecs.Components;

/// <summary>
/// Marks a rectangular building footprint whose roof fades out while the player
/// approaches or stands inside it, revealing the interior floor and actors.
/// </summary>
public struct BuildingRoofZoneComponent
{
    public int BuildingId;
    public float MinX;
    public float MinY;
    public float MaxX;
    public float MaxY;
    public float RevealMargin;
    public float CurrentAlpha;
    public float TargetAlpha;
    public bool Initialized;
}
