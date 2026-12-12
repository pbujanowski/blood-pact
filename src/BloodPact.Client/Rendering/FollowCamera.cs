using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace BloodPact.Client.Rendering;

public sealed class FollowCamera
{
    private const float MinimumZoom = 0.5f;
    private const float MaximumZoom = 3f;
    private const float FollowSharpness = 8f;
    private const float ZoomSharpness = 10f;

    private float _zoom = 1.5f;
    private float _targetZoom = 1.5f;

    public Vector2 Position { get; private set; }

    /// <summary>Deterministic screen-space shake offset applied on top of the view.</summary>
    public Vector2 ScreenOffset { get; set; }

    public void SnapTo(Vector2 position)
    {
        Position = position;
    }

    public void AdjustZoom(float amount)
    {
        _targetZoom = MathHelper.Clamp(_targetZoom + amount, MinimumZoom, MaximumZoom);
    }

    public void SetZoom(float zoom)
    {
        _zoom = MathHelper.Clamp(zoom, MinimumZoom, MaximumZoom);
        _targetZoom = _zoom;
    }

    public void Update(Vector2 targetPosition, float elapsedSeconds)
    {
        var positionBlend = 1f - MathF.Exp(-FollowSharpness * elapsedSeconds);
        var zoomBlend = 1f - MathF.Exp(-ZoomSharpness * elapsedSeconds);

        Position = Vector2.Lerp(Position, targetPosition, positionBlend);
        _zoom = MathHelper.Lerp(_zoom, _targetZoom, zoomBlend);
    }

    public Matrix CreateTransform(Viewport viewport)
    {
        // Snap the world-space camera target, then round the final screen-space
        // translation so PointClamp sampling never lands on a sub-pixel offset.
        var pixelAlignedPosition = new Vector2(MathF.Round(Position.X), MathF.Round(Position.Y));
        var translationX = MathF.Round(viewport.Width * 0.5f - pixelAlignedPosition.X * _zoom) +
                           MathF.Round(ScreenOffset.X);
        var translationY = MathF.Round(viewport.Height * 0.5f - pixelAlignedPosition.Y * _zoom) +
                           MathF.Round(ScreenOffset.Y);
        return Matrix.CreateScale(_zoom, _zoom, 1f) *
               Matrix.CreateTranslation(translationX, translationY, 0f);
    }

    public Vector2 ScreenToWorld(Vector2 screenPosition, Viewport viewport)
    {
        return Vector2.Transform(screenPosition, Matrix.Invert(CreateTransform(viewport)));
    }
}
