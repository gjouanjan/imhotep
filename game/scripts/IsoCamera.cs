using Godot;

namespace Imhotep.Game;

/// <summary>
/// Caméra : déplacement clavier (ZQSD / WASD / flèches) et clic milieu, zoom à la molette
/// sur trois plages (vue d'ensemble, intermédiaire, rapprochée), avec lissage.
/// </summary>
public partial class IsoCamera : Camera2D
{
    public const float MinZoom = 0.12f;
    public const float MaxZoom = 3f;
    /// <summary>Crans de la molette : ×1, ×2 et ×3 affichent les sprites au pixel près.</summary>
    private static readonly float[] Steps = { 0.06f, 0.09f, 0.12f, 0.16f, 0.2f, 0.25f, 0.3f, 0.36f, 0.43f, 0.5f, 0.6f, 0.75f, 0.87f, 1f, 1.25f, 1.5f, 2f, 2.5f, 3f, 4f, 5.5f, 7.5f, 10f };
    /// <summary>Zoom le plus fort permis ; la coupe d'une pyramide va au-delà, pour approcher les petites salles.</summary>
    public float Closest = Nearest;
    /// <summary>À l'échelle réelle, il faut s'approcher davantage pour voir travailler les hommes.</summary>
    public static float Nearest => Iso.Figure < 1f ? 7.5f : MaxZoom;
    /// <summary>Zoom le plus faible permis ; KV20, qui descend de près de 100 m, demande plus de recul.</summary>
    public float Farthest = MinZoom;
    public float TargetZoom = 0.5f;
    public bool UserControl = true;
    private bool _dragging;
    private float _scale = 1;

    /// <summary>Un zoom choisi pour une fenêtre de 1600 × 900, à l'échelle de celle-ci : on voit la même étendue sur tous les écrans.</summary>
    public float Fitted(float zoom) => zoom * HudFrame.Factor(GetViewportRect().Size);

    public override void _EnterTree()
    {
        _scale = HudFrame.Factor(GetViewportRect().Size);
        GetViewport().SizeChanged += Follow;
    }

    public override void _ExitTree() => GetViewport().SizeChanged -= Follow;

    /// <summary>La fenêtre change de taille, ou passe en plein écran : le cadrage reste le même, au lieu de découvrir tout le désert.</summary>
    private void Follow()
    {
        float scale = HudFrame.Factor(GetViewportRect().Size), ratio = scale / _scale;
        _scale = scale;
        TargetZoom *= ratio;
        Zoom *= ratio;
        if (Farthest < MinZoom) Farthest *= ratio; // recul propre à une grande tombe
    }

    public override void _Ready()
    {
        Zoom = new Vector2(TargetZoom, TargetZoom);
    }

    public override void _Process(double delta)
    {
        float z = Mathf.Lerp(Zoom.X, TargetZoom, 1f - Mathf.Exp(-12f * (float)delta));
        if (Mathf.Abs(z - TargetZoom) < TargetZoom * 0.002f) z = TargetZoom;
        Zoom = new Vector2(z, z);
        if (!UserControl) return;

        var move = Vector2.Zero;
        if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Z) || Input.IsKeyPressed(Key.Up)) move.Y -= 1;
        if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down)) move.Y += 1;
        if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Q) || Input.IsKeyPressed(Key.Left)) move.X -= 1;
        if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) move.X += 1;
        Position += move * 900f * GameSettings.CameraFactor * (float)delta / z;
    }

    /// <summary>Un cran de zoom : 1 pour approcher, -1 pour reculer.</summary>
    public void Step(int way) => TargetZoom = way > 0
        ? Math.Min(Closest, Steps.FirstOrDefault(s => s > TargetZoom + 0.001f, Closest)) : Steps.LastOrDefault(s => s >= Farthest && s < TargetZoom - 0.001f, Farthest);

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!UserControl) return;
        if (@event is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.WheelUp && mb.Pressed) Step(1);
            if (mb.ButtonIndex == MouseButton.WheelDown && mb.Pressed) Step(-1);
            if (mb.ButtonIndex == MouseButton.Middle) _dragging = mb.Pressed;
        }
        else if (@event is InputEventMouseMotion mm && _dragging)
        {
            Position -= mm.Relative / Zoom.X;
        }
    }

    /// <summary>Rectangle du monde actuellement visible (pour le culling).</summary>
    public Rect2 VisibleWorldRect()
    {
        var size = GetViewportRect().Size / Zoom;
        return new Rect2(GetScreenCenterPosition() - size / 2f, size);
    }
}
