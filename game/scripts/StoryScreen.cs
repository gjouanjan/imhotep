using Godot;
using Imhotep.Simulation.Knowledge;

namespace Imhotep.Game;

/// <summary>Un fait historique raconté au moment où le joueur le vit : une image d'archive, le récit daté, ce que l'on sait vraiment.</summary>
public partial class StoryScreen : Control
{
    public Action? Closed;
    private Story _tale = null!;
    private ArchiveImage _image = null!;
    private string _close = "";

    public void Init(Story story, ArchiveImage image, string close) => (_tale, _image, _close) = (story, image, close);

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        var veil = new ColorRect { Color = new Color(KnowledgeTheme.Night, 0.82f), MouseFilter = MouseFilterEnum.Ignore };
        veil.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(veil);
        var frame = new HudFrame();
        AddChild(frame);
        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        frame.AddChild(center);

        var panel = KnowledgeTheme.Panel(KnowledgeTheme.PapyrusLight, 2);
        center.AddChild(panel);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 0);
        panel.AddChild(row);
        AddPicture(row);
        AddTale(row);

        Modulate = Colors.Transparent;
        CreateTween().TweenProperty(this, "modulate", Colors.White, 0.35);
    }

    private void AddPicture(Container row)
    {
        const float wide = 500;
        var side = new PanelContainer();
        var night = KnowledgeTheme.Box(KnowledgeTheme.Night, KnowledgeTheme.Night, 0, 0, 0);
        side.AddThemeStyleboxOverride("panel", night);
        row.AddChild(side);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 0);
        side.AddChild(column);

        var tex = GD.Load<Texture2D>($"res://data/savoir/images/{_image.File}");
        column.AddChild(new TextureRect
        {
            Texture = tex, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            TextureFilter = TextureFilterEnum.LinearWithMipmaps, MouseFilter = MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(wide, wide * tex.GetHeight() / tex.GetWidth()),
        });
        var text = Padded(column, 26, 20);
        text.AddThemeConstantOverride("separation", 10);
        text.AddChild(Wrapped(_tale.Caption, 18, KnowledgeTheme.Papyrus, wide - 52, KnowledgeTheme.ItalicFont));
        text.AddChild(Wrapped($"{_image.Title}, {_image.Date}. {_image.Author}. {_image.Licence}.", 14, new Color(KnowledgeTheme.Papyrus, 0.7f), wide - 52));
        text.AddChild(new Control { CustomMinimumSize = new Vector2(0, 4) });
        text.AddChild(KnowledgeTheme.Label("Ce que l'on sait vraiment", 21, KnowledgeTheme.Gold, KnowledgeTheme.TitleFont));
        foreach (var k in _tale.Knowledge)
        {
            var line = KnowledgeTheme.RichText(17);
            line.CustomMinimumSize = new Vector2(wide - 52, 0);
            line.MouseFilter = MouseFilterEnum.Ignore;
            line.AddThemeColorOverride("default_color", KnowledgeTheme.Papyrus);
            line.Text = $"[color=#{KnowledgeTheme.Gold.ToHtml(false)}][b]{KnowledgeTheme.CertaintyLabel(k.Certainty)}.[/b][/color] {KnowledgeTheme.Esc(k.Text)}";
            text.AddChild(line);
        }
    }

    private void AddTale(Container row)
    {
        const float wide = 620;
        var box = Padded(row, 40, 30);
        box.AddThemeConstantOverride("separation", 10);
        box.AddChild(Wrapped(_tale.Title, 34, KnowledgeTheme.Ink, wide, KnowledgeTheme.TitleFont));
        box.AddChild(KnowledgeTheme.Label(_tale.Date, 18, KnowledgeTheme.InkSoft));
        box.AddChild(Wrapped(_tale.Hook, 23, KnowledgeTheme.GoldDark, wide, KnowledgeTheme.ItalicFont));
        box.AddChild(new Control { CustomMinimumSize = new Vector2(0, 2) });
        foreach (var step in _tale.Steps)
        {
            var part = new VBoxContainer();
            part.AddThemeConstantOverride("separation", 0);
            part.AddChild(KnowledgeTheme.Label(step.Date, 19, KnowledgeTheme.GoldDark, KnowledgeTheme.BoldFont));
            part.AddChild(Wrapped(step.Text, 19, KnowledgeTheme.Ink, wide));
            box.AddChild(part);
        }
        box.AddChild(Wrapped("Sources : " + string.Join(" ; ", _tale.Sources) + ".", 14, KnowledgeTheme.InkSoft, wide));
        var close = KnowledgeTheme.Button(_close, true, 20);
        close.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        close.Pressed += () => Closed?.Invoke();
        box.AddChild(close);
    }

    private static VBoxContainer Padded(Container parent, int across, int down)
    {
        var margin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        foreach (var side in new[] { "left", "right" }) margin.AddThemeConstantOverride($"margin_{side}", across);
        foreach (var side in new[] { "top", "bottom" }) margin.AddThemeConstantOverride($"margin_{side}", down);
        parent.AddChild(margin);
        var box = new VBoxContainer();
        margin.AddChild(box);
        return box;
    }

    private static Label Wrapped(string text, int size, Color color, float width, Font? font = null)
    {
        var l = KnowledgeTheme.Label(text, size, color, font, true);
        l.CustomMinimumSize = new Vector2(width, 0);
        return l;
    }
}
