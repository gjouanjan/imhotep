using Godot;
using Imhotep.Simulation.Knowledge;

namespace Imhotep.Game;

/// <summary>La petite fiche qui s'ouvre près d'un cartouche : le nom du roi en grand, sa lecture et sa traduction. Un clic ailleurs ou Échap la ferme.</summary>
public partial class CartoucheCard : CanvasLayer
{
    private const float Wide = 430;
    private HudFrame _frame = null!;
    private PanelContainer _panel = null!;
    private TextureRect _image = null!;
    private Label _king = null!, _kind = null!, _reading = null!, _meaning = null!, _signs = null!;
    private Vector2 _near;

    public bool Shown => _panel.Visible;

    public override void _Ready()
    {
        Layer = 5;
        _frame = HudFrame.On(this);
        _frame.AddChild(_panel = TombUi.Panel());
        _panel.CustomMinimumSize = new Vector2(Wide, 0);
        _panel.Visible = false;
        _panel.Resized += Settle;
        var rows = new VBoxContainer();
        rows.AddThemeConstantOverride("separation", 6);
        _panel.AddChild(rows);
        _king = TombUi.Label(rows, 27, color: WoodStyle.Title);
        _king.AddThemeFontOverride("font", WoodStyle.Heading);
        _kind = TombUi.Label(rows, 16, color: TombUi.Soft);
        var sheet = new PanelContainer();
        sheet.AddThemeStyleboxOverride("panel", MapStyle.Box(new Color("ecd9b0"), WoodStyle.Border, 2, 10));
        rows.AddChild(sheet);
        _image = new TextureRect { CustomMinimumSize = new Vector2(0, 84), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps };
        sheet.AddChild(_image);
        _reading = TombUi.Label(rows, 21, wrap: true);
        _reading.AddThemeFontOverride("font", WoodStyle.Bold);
        _meaning = TombUi.Label(rows, 20, wrap: true);
        _meaning.AddThemeFontOverride("font", WoodStyle.Italic);
        _signs = TombUi.Label(rows, 16, wrap: true, color: TombUi.Soft);
        foreach (var l in new[] { _reading, _meaning, _signs }) l.CustomMinimumSize = new Vector2(Wide, 0); // largeur connue d'avance : la hauteur du texte est juste du premier coup
    }

    public void Open(string key, string monument, Vector2 near)
    {
        if (Cartouches.Of(key) is not { } name) return;
        (_king.Text, _kind.Text, _reading.Text, _meaning.Text, _signs.Text) = (name.King, RoyalName.KindOf(key), name.Reading, $"« {name.Meaning} »", name.Signs);
        _image.Texture = Cartouches.Image(key, monument);
        _near = near / _frame.Scale;
        _panel.Visible = true;
        _panel.ResetSize();
        Settle();
        Callable.From(_panel.ResetSize).CallDeferred();
    }

    public void Close() => _panel.Visible = false;

    /// <summary>À droite du doigt, ou à gauche s'il n'y a pas la place ; jamais hors de l'écran.</summary>
    private void Settle()
    {
        var window = _frame.Size;
        var size = _panel.Size;
        float x = _near.X + 28 + size.X < window.X ? _near.X + 28 : _near.X - 28 - size.X;
        _panel.Position = new Vector2(Mathf.Clamp(x, 8, Math.Max(8, window.X - size.X - 8)), Mathf.Clamp(_near.Y - size.Y / 2, 8, Math.Max(8, window.Y - size.Y - 8)));
    }
}
