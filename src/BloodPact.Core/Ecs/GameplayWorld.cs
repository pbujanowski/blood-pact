using Arch.Core;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Ecs;

public sealed class GameplayWorld : IDisposable
{
    public ArchWorld Entities { get; } = ArchWorld.Create();

    public void Dispose()
    {
        Entities.Dispose();
    }
}
