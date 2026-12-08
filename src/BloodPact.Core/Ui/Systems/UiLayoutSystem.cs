using System.Threading;
using Arch.Core;
using BloodPact.Core.Ui.Components;
using ArchWorld = Arch.Core.World;

namespace BloodPact.Core.Ui.Systems;

public sealed class UiLayoutSystem
{
    private readonly QueryDescription _transformQuery =
        new QueryDescription().WithAll<UiTransformComponent>();
    private readonly ForEach _updateLayout;
    private ArchWorld? _world;
    private float _viewportWidth;
    private float _viewportHeight;
    private int _updateInProgress;

    public UiLayoutSystem()
    {
        _updateLayout = UpdateLayout;
    }

    public void Update(ArchWorld world, float viewportWidth, float viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(world);

        if (!float.IsFinite(viewportWidth) || viewportWidth <= 0f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(viewportWidth),
                viewportWidth,
                "Viewport width must be finite and positive.");
        }

        if (!float.IsFinite(viewportHeight) || viewportHeight <= 0f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(viewportHeight),
                viewportHeight,
                "Viewport height must be finite and positive.");
        }

        if (Interlocked.CompareExchange(ref _updateInProgress, 1, 0) != 0)
        {
            throw new InvalidOperationException("UI layout system updates cannot overlap.");
        }

        _world = world;
        _viewportWidth = viewportWidth;
        _viewportHeight = viewportHeight;

        try
        {
            world.Query(in _transformQuery, _updateLayout);
        }
        finally
        {
            _world = null;
            Volatile.Write(ref _updateInProgress, 0);
        }
    }

    private void UpdateLayout(Entity entity)
    {
        var world = _world ?? throw new InvalidOperationException("The UI layout query is not active.");
        ref var transform = ref world.Get<UiTransformComponent>(entity);

        if (!Enum.IsDefined(transform.Anchor) ||
            !float.IsFinite(transform.Offset.X) ||
            !float.IsFinite(transform.Offset.Y) ||
            !float.IsFinite(transform.Size.X) ||
            !float.IsFinite(transform.Size.Y) ||
            transform.Size.X < 0f ||
            transform.Size.Y < 0f)
        {
            throw new InvalidDataException("UI transform anchor, offset, and size must be valid and non-negative.");
        }

        var (anchorX, anchorY) = GetAnchorFactors(transform.Anchor);
        var x = _viewportWidth * anchorX - transform.Size.X * anchorX + transform.Offset.X;
        var y = _viewportHeight * anchorY - transform.Size.Y * anchorY + transform.Offset.Y;
        transform.ComputedBounds = new UiBounds(x, y, transform.Size.X, transform.Size.Y);
    }

    private static (float X, float Y) GetAnchorFactors(UiAnchor anchor)
    {
        return anchor switch
        {
            UiAnchor.TopLeft => (0f, 0f),
            UiAnchor.TopCenter => (0.5f, 0f),
            UiAnchor.TopRight => (1f, 0f),
            UiAnchor.CenterLeft => (0f, 0.5f),
            UiAnchor.Center => (0.5f, 0.5f),
            UiAnchor.CenterRight => (1f, 0.5f),
            UiAnchor.BottomLeft => (0f, 1f),
            UiAnchor.BottomCenter => (0.5f, 1f),
            UiAnchor.BottomRight => (1f, 1f),
            _ => throw new InvalidDataException("UI anchor is invalid.")
        };
    }
}
