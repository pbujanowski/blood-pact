using Arch.Core;
using BloodPact.Core.Audio;
using BloodPact.Core.Events;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Ecs;

public sealed class GameplayWorld : IDisposable
{
    public ArchWorld Entities { get; } = ArchWorld.Create();

    public AudioEventBuffer AudioEvents { get; } = new();

    public GameplayEventBuffer GameplayEvents { get; } = new();

    public void Dispose()
    {
        Entities.Dispose();
    }
}
