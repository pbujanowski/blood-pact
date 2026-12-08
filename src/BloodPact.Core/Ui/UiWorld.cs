using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Ui;

public sealed class UiWorld : IDisposable
{
    public ArchWorld Entities { get; } = ArchWorld.Create();

    public void Dispose()
    {
        Entities.Dispose();
    }
}
