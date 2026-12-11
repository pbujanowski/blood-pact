namespace BloodPact.Core.Ecs.Components;

/// <summary>
/// Marks a static procedural prop. <see cref="Kind"/> matches an environment atlas key
/// such as <c>prop_gravestone</c> or <c>prop_blood_altar</c>.
/// </summary>
public struct PropComponent
{
    public string Kind;
}
