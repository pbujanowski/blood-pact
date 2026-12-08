using Arch.Core;

namespace BloodPact.Core.Ecs;

public sealed class GameplayWorld : IDisposable
{
    public World Entities { get; } = World.Create();

    public void Dispose()
    {
        Entities.Dispose();
    }
}
