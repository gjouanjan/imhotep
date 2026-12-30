using Godot;

namespace Imhotep.Game;

/// <summary>Caméra de la carte : glisser à la souris, clavier, zoom vers le curseur, bornée au cadre de la carte.</summary>
public partial class MapCamera : Camera2D
{
    public Vector2 MapSize;
    public float TargetZoom = 2f;

    /// <summary>Vrai si le dernier appui a déplacé la carte (le relâchement n'est alors pas un clic sur un site).</summary>
    public bool WasDragged { get; private set; }

    /// <summary>Place prise par le panneau de gauche et la frise : la mise au point vise le centre de l'espace libre.</summary>
    private Vector2 FreeOffset => new Vector2(215, -100) * _scale;

    // Tout ce qui suit est réglé pour une fenêtre de 1600 × 900, puis agrandi comme l'interface.
    private float _scale = 1;
    private float MaxZoom => 4f * Math.Max(1, _scale);
    private Vector2 _target;
    private bool _overview;
    private bool _pressed;
    private float _travelled;

    private Vector2 View => GetViewportRect().Size;
    private float MinZoom => Mathf.Min((View.X - 880 * _scale) / MapSize.X, (View.Y - 245 * _scale) / MapSize.Y);

    public override void _EnterTree()
    {
        GetViewport().SizeChanged += Follow;
        Follow();
    }

    public override void _ExitTree() => GetViewport().SizeChanged -= Follow;

    /// <summary>Le cadrage reste le même quand la fenêtre change de taille ou passe en plein écran.</summary>
    private void Follow()
    {
        float scale = HudFrame.Factor(View), ratio = scale / _scale;
        bool all = _overview;
        _scale = scale;
        TargetZoom *= ratio;
        if (all) Overview();
        _target = Clamp(_target, TargetZoom);
        Snap();
    }

    public void Focus(Vector2 point)
    {
        _overview = false;
        _target = Clamp(point - FreeOffset / TargetZoom, TargetZoom);
    }

    public void Frame(Rect2 area)
    {
        var free = View - new Vector2(460, 250) * _scale;
        TargetZoom = Mathf.Clamp(Mathf.Min(free.X / area.Size.X, free.Y / area.Size.Y), MinZoom, 3f * _scale);
        Focus(area.GetCenter());
    }

    public void Overview()
    {
        TargetZoom = MinZoom;
        Focus(MapSize / 2 + new Vector2(FreeOffset.X / TargetZoom, 0));   // centrée sous la frise, sans tenir compte du panneau
        _overview = true;
    }

    /// <summary>Va tout de suite au cadrage demandé, sans mouvement de caméra.</summary>
    public void Snap()
    {
        Zoom = new Vector2(TargetZoom, TargetZoom);
        Position = _target;
        ResetSmoothing();
    }

    public override void _Process(double delta)
    {
        float k = 1f - Mathf.Exp(-7f * (float)delta);
        TargetZoom = Mathf.Clamp(TargetZoom, MinZoom, MaxZoom);
        float z = Mathf.Lerp(Zoom.X, TargetZoom, k);
        Zoom = new Vector2(z, z);

        var move = Vector2.Zero;
        if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Z) || Input.IsKeyPressed(Key.Up)) move.Y -= 1;
        if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down)) move.Y += 1;
        if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Q) || Input.IsKeyPressed(Key.Left)) move.X -= 1;
        if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) move.X += 1;
        _target = Clamp(_target + move * 900f * GameSettings.CameraFactor * (float)delta / z, TargetZoom);
        if (move != Vector2.Zero) _overview = false;
        Position = Position.Lerp(_target, _pressed ? 1f : k);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left or MouseButton.Middle } b:
                if (b.Pressed) { WasDragged = false; _travelled = 0; }
                _pressed = b.Pressed;
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp } b: ZoomAt(1.25f, b.Position); break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown } b: ZoomAt(1 / 1.25f, b.Position); break;
            case InputEventMouseMotion m when _pressed:
                _travelled += m.Relative.Length();
                if (_travelled < 6) break;
                WasDragged = true;
                _overview = false;
                _target = Clamp(_target - m.Relative / Zoom.X, TargetZoom);
                break;
        }
    }

    /// <summary>Zoom en gardant sous le curseur le même point de la carte.</summary>
    private void ZoomAt(float factor, Vector2 cursor)
    {
        float next = Mathf.Clamp(TargetZoom * factor, MinZoom, MaxZoom);
        var fromCenter = cursor - View / 2;
        _target = Clamp(_target + fromCenter / TargetZoom - fromCenter / next, next);
        TargetZoom = next;
        _overview = false;
    }

    private Vector2 Clamp(Vector2 p, float zoom)
    {
        var half = View / zoom / 2;
        // Une marge laisse amener les sites du bord dans l'espace libre, à côté du panneau.
        var slack = new Vector2(420, 240) * _scale / zoom;
        float Axis(float v, float h, float size, float s) => Mathf.Clamp(v, Mathf.Min(h - s, size / 2), Mathf.Max(size - h + s, size / 2));
        return new Vector2(Axis(p.X, half.X, MapSize.X, slack.X), Axis(p.Y, half.Y, MapSize.Y, slack.Y));
    }
}
