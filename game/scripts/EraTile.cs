using Godot;
using Imhotep.Simulation.Campaign;

namespace Imhotep.Game;

/// <summary>
/// Une époque sur la frise : ankh doré dès qu'un de ses chantiers est ouvert ou achevé, cadenas sinon.
/// La ligne du temps se dore à mesure que ses monuments sont achevés.
/// </summary>
public partial class EraTile : Button
{
    private const int LineY = 53, IconWidth = 26, IconHeight = 32;
    private readonly CampaignDefinition.EraDef _era = null!;
    private int _done, _total;
    private bool _open, _chosen;

    public EraTile() { }

    public EraTile(CampaignDefinition.EraDef era)
    {
        _era = era;
        FocusMode = FocusModeEnum.None;
        foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed" }) AddThemeStyleboxOverride(state, new StyleBoxEmpty());
        var font = MapStyle.Theme.DefaultFont;
        float text = Mathf.Max(font.GetStringSize(era.Name, HorizontalAlignment.Left, -1, 20).X, font.GetStringSize(era.Dates, HorizontalAlignment.Left, -1, 16).X);
        CustomMinimumSize = new Vector2(Mathf.Ceil(text) + 18, 74);
    }

    /// <summary>Faux pour une case qui ne représente qu'un monument : le compte n'a pas de sens.</summary>
    public bool ShowCount = true;

    public void Show(int done, int total, bool open, bool chosen)
    {
        (_done, _total, _open, _chosen) = (done, total, open, chosen);
        QueueRedraw();
    }

    public override void _Draw()
    {
        bool lit = _chosen || IsHovered();
        if (lit) DrawRect(new Rect2(2, 0, Size.X - 4, Size.Y), new Color(MapStyle.Gold, _chosen ? 0.28f : 0.14f));
        Line(_era.Name, 17, 20, _open || lit ? MapStyle.GoldLight : MapStyle.Dim);
        Line(_era.Dates, 33, 16, _open || lit ? MapStyle.Sand : MapStyle.Dim);

        // Ligne du temps, continue d'une case à l'autre
        DrawRect(new Rect2(0, LineY - 2, Size.X, 6), new Color("1c120c"));
        DrawRect(new Rect2(0, LineY, Size.X, 2), new Color("7a6751"));
        if (_done > 0)
        {
            float w = Mathf.Round(Size.X * _done / _total);
            DrawRect(new Rect2(0, LineY - 2, w, 6), MapStyle.Gold);
            DrawRect(new Rect2(0, LineY - 2, w, 2), MapStyle.GoldLight);
        }
        int icon = _open ? 0 : 1;
        var at = new Vector2(Mathf.Round((Size.X - IconWidth) / 2), LineY - IconHeight / 2 + 2);
        DrawTextureRectRegion(MapStyle.Art("icones"), new Rect2(at, IconWidth, IconHeight), new Rect2(icon * IconWidth, 0, IconWidth, IconHeight));
        var font = GetThemeDefaultFont();
        if (ShowCount) DrawString(font, new Vector2(at.X + IconWidth + 4, LineY - 5), $"{_done} / {_total}", HorizontalAlignment.Left, -1, 16, _open || lit ? MapStyle.PapyrusLight : MapStyle.Dim);

        void Line(string text, float baseline, int size, Color color) =>
            DrawString(GetThemeDefaultFont(), new Vector2(0, baseline), text, HorizontalAlignment.Center, Size.X, size, color);
    }
}
