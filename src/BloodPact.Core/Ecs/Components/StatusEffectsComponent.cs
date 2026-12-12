namespace BloodPact.Core.Ecs.Components;

/// <summary>
/// Fixed-slot status effect storage. Eight inline slots keep the component
/// heap-free and cache friendly.
/// </summary>
public struct StatusEffectsComponent
{
    public StatusEffectSlot Slot0;
    public StatusEffectSlot Slot1;
    public StatusEffectSlot Slot2;
    public StatusEffectSlot Slot3;
    public StatusEffectSlot Slot4;
    public StatusEffectSlot Slot5;
    public StatusEffectSlot Slot6;
    public StatusEffectSlot Slot7;
}
