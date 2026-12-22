using Godot;

namespace Imhotep.Game;

/// <summary>
/// Cadre plein écran où se posent les panneaux de bois. Dessinés pour 1600 × 900, ils grandissent ou rétrécissent avec la fenêtre :
/// le texte reste lisible en 1080p et rien ne déborde sur un petit portable. Le chantier lui-même n'est pas mis à l'échelle.
/// </summary>
public partial class HudFrame : Control
{
    public HudFrame() => (MouseFilter, TextureFilter) = (MouseFilterEnum.Ignore, TextureFilterEnum.Linear);

    public static HudFrame On(CanvasLayer layer)
    {
        var frame = new HudFrame();
        layer.AddChild(frame);
        return frame;
    }

    public static float Factor(Vector2 window) => Mathf.Clamp(Math.Min(window.X / 1600f, window.Y / 900f), 0.75f, 2f);

    /// <summary>Partie de l'écran que la barre du haut, les onglets, la mini-carte et le panneau du bas laissent libre.</summary>
    public static Rect2 Free(Vector2 window)
    {
        float k = Factor(window), left = 122 * k, top = (TopBar.Height + 24) * k, bottom = (SiteDock.Tall + 8) * k;
        return new Rect2(left, top, window.X - left - (MiniMap.Wide + 6) * k, window.Y - top - bottom);
    }

    public override void _EnterTree()
    {
        GetViewport().SizeChanged += Fit;
        Fit();
    }

    public override void _ExitTree() => GetViewport().SizeChanged -= Fit;

    private void Fit()
    {
        var window = GetViewport().GetVisibleRect().Size;
        float k = Factor(window);
        (Scale, Size) = (Vector2.One * k, window / k);
        WoodStyle.Sharpness = k;
    }
}
