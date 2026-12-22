using Godot;
using Imhotep.Simulation.Campaign;

namespace Imhotep.Game;

/// <summary>
/// Interface de la carte : titre et avancement, fiche du site choisi (contexte avant chantier), régions,
/// frise des six époques, et noms des lieux dessinés à taille constante par-dessus la carte.
/// </summary>
public partial class CampaignMapHud : CanvasLayer
{
    private const float PanelWidth = 400;

    private CampaignMap _map = null!;
    private Control _names = null!;
    private Label _progress = null!, _site = null!, _region = null!, _monument = null!, _facts = null!, _context = null!, _status = null!, _announce = null!;
    private PanelContainer _sitePanel = null!, _announcePanel = null!;
    private VBoxContainer _list = null!;
    private Button _action = null!, _enter = null!, _colorButton = null!;
    private readonly Dictionary<string, Button> _eraButtons = new();
    private readonly List<Control> _panels = new();
    private string? _chosen;
    private string _scene = "";
    private double _announceTime;

    public void Init(CampaignMap map) => _map = map;

    public bool MouseOverPanel
    {
        get
        {
            var m = GetViewport().GetMousePosition();
            return _panels.Any(p => p.Visible && p.GetGlobalRect().HasPoint(m));
        }
    }

    public override void _Ready()
    {
        _names = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, Theme = MapStyle.Theme };
        _names.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _names.Draw += DrawNames;
        AddChild(_names);
        BuildLeftColumn();
        BuildRegions();
        BuildEras();

        _announcePanel = Panel();
        _announcePanel.AnchorLeft = _announcePanel.AnchorRight = 0.5f;
        _announcePanel.GrowHorizontal = Control.GrowDirection.Both;
        _announcePanel.OffsetTop = 18;
        _announcePanel.AddThemeStyleboxOverride("panel", MapStyle.Box(MapStyle.Gold, MapStyle.Ink, 3, 14));
        _announce = Text(_announcePanel, 24);
        _announcePanel.Visible = false;
        _panels.Remove(_announcePanel);
    }

    private PanelContainer Panel()
    {
        var p = new PanelContainer { Theme = MapStyle.Theme };
        AddChild(p);
        _panels.Add(p);
        return p;
    }

    private static Label Text(Node parent, int size, Color? color = null, bool wrap = false)
    {
        var l = new Label();
        l.AddThemeFontSizeOverride("font_size", size);
        if (color is { } c) l.AddThemeColorOverride("font_color", c);
        if (wrap) { l.AutowrapMode = TextServer.AutowrapMode.WordSmart; l.CustomMinimumSize = new Vector2(PanelWidth - 28, 0); }
        parent.AddChild(l);
        return l;
    }

    private void BuildLeftColumn()
    {
        var column = new VBoxContainer { Position = new Vector2(12, 12), CustomMinimumSize = new Vector2(PanelWidth, 0), Theme = MapStyle.Theme, MouseFilter = Control.MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", 8);
        AddChild(column);

        var title = new PanelContainer();
        column.AddChild(title);
        _panels.Add(title);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 2);
        title.AddChild(box);
        var name = Text(box, 34, MapStyle.Lapis);
        name.Text = "Kemet, la Terre noire";
        name.AddThemeFontOverride("font", MapStyle.TitleFont);
        _progress = Text(box, 20, MapStyle.Faded);

        _sitePanel = new PanelContainer();
        column.AddChild(_sitePanel);
        _panels.Add(_sitePanel);
        var site = new VBoxContainer();
        site.AddThemeConstantOverride("separation", 6);
        _sitePanel.AddChild(site);
        _site = Text(site, 28);
        _site.AddThemeFontOverride("font", MapStyle.TitleFont);
        _region = Text(site, 18, MapStyle.Faded);
        _list = new VBoxContainer();
        _list.AddThemeConstantOverride("separation", 3);
        site.AddChild(_list);
        site.AddChild(new HSeparator());
        _monument = Text(site, 24, null, wrap: true);
        _facts = Text(site, 18, MapStyle.Faded, wrap: true);
        _context = Text(site, 20, null, wrap: true);
        _status = Text(site, 18, null, wrap: true);
        _action = new Button { CustomMinimumSize = new Vector2(0, 42) };
        _action.AddThemeStyleboxOverride("normal", MapStyle.Box(MapStyle.Gold, MapStyle.Ink, 2, 8));
        _action.AddThemeStyleboxOverride("hover", MapStyle.Box(new Color("f4c869"), MapStyle.Ink, 2, 8));
        _action.AddThemeFontSizeOverride("font_size", 23);
        _action.Pressed += () => { if (_chosen != null) _map.Launch(_chosen); };
        site.AddChild(_action);
        _enter = AddButton(site, "Entrer sur le site", () => { if (_scene.Length > 0) GetTree().ChangeSceneToFile(_scene); });
    }

    private void BuildRegions()
    {
        var panel = Panel();
        panel.AnchorLeft = panel.AnchorRight = 1;
        panel.GrowHorizontal = Control.GrowDirection.Begin;
        panel.OffsetRight = -12;
        panel.OffsetTop = 12;
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 4);
        panel.AddChild(box);
        AddButton(box, "Toute l'Égypte", () => _map.Camera.Overview());
        foreach (var r in _map.Definition.Regions)
        {
            var sites = _map.Definition.Sites.Where(s => s.Region == r.Id).Select(s => s.Id).ToHashSet();
            AddButton(box, r.Name, () => _map.FrameSites(p => sites.Contains(p.Id)));
        }
        box.AddChild(new HSeparator());
        _colorButton = AddButton(box, "", _map.ToggleColor);
        RefreshColorButton();
    }

    private static Button AddButton(Node parent, string text, Action onPress)
    {
        var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None };
        b.Pressed += onPress;
        parent.AddChild(b);
        return b;
    }

    public void RefreshColorButton() => _colorButton.Text = _map.FullColor ? "Voir ma progression (C)" : "Tout en couleur (C)";

    private void BuildEras()
    {
        var panel = Panel();
        panel.AnchorLeft = panel.AnchorRight = 0.5f;
        panel.AnchorTop = panel.AnchorBottom = 1;
        panel.GrowHorizontal = Control.GrowDirection.Both;
        panel.GrowVertical = Control.GrowDirection.Begin;
        panel.OffsetBottom = -12;
        panel.AddThemeStyleboxOverride("panel", MapStyle.Box(new Color(MapStyle.Papyrus, 0.95f), MapStyle.Ink, 2, 8));
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        panel.AddChild(row);
        foreach (var era in _map.Definition.Eras)
        {
            var b = AddButton(row, "", () => _map.ToggleEra(era.Id));
            b.ToggleMode = true;
            b.AddThemeFontSizeOverride("font_size", 18);
            _eraButtons[era.Id] = b;
        }
        RefreshEras();
    }

    public void RefreshEras()
    {
        var done = _map.Progress;
        foreach (var era in _map.Definition.Eras)
        {
            var all = _map.Definition.Monuments.Where(m => m.Era == era.Id).ToList();
            var b = _eraButtons[era.Id];
            b.Text = $"{era.Name}\n{era.Dates}\n{all.Count(m => done.IsCompleted(m.Id))} / {all.Count}";
            b.SetPressedNoSignal(_map.EraFilter == era.Id);
        }
        int n = done.Completed.Count;
        _progress.Text = $"{n} monument{(n > 1 ? "s" : "")} achevé{(n > 1 ? "s" : "")} sur {_map.Definition.Monuments.Count}";
    }

    public void Announce(string text)
    {
        _announce.Text = text;
        _announcePanel.Visible = true;
        _announceTime = 6;
    }

    // ------------------------------------------------------------------ fiche du site

    public void ShowSite(CampaignMap.Place? place)
    {
        _sitePanel.Visible = place != null;
        if (place == null) return;
        var site = _map.Definition.Sites.First(s => s.Id == place.Id);
        _site.Text = site.Name;
        _region.Text = _map.Definition.Regions.First(r => r.Id == site.Region).Name;
        foreach (var c in _list.GetChildren()) { _list.RemoveChild(c); c.QueueFree(); }

        // Certains sites ont leur propre scène à explorer (Vallée des Rois). Le bouton n'apparaît que si elle existe.
        _scene = site.Scene.Length > 0 && ResourceLoader.Exists(site.Scene) ? site.Scene : "";
        _enter.Visible = _scene.Length > 0;

        var monuments = _map.Definition.MonumentsAt(place.Id).ToList();
        var group = new ButtonGroup();
        // Choix par défaut : le chantier ouvert, sinon le dernier monument achevé ici, sinon le premier.
        var first = monuments.FirstOrDefault(m => _map.Progress.StateOf(m.Id) == MonumentState.Available)
                    ?? monuments.LastOrDefault(m => _map.Progress.IsCompleted(m.Id)) ?? monuments[0];
        foreach (var m in monuments)
        {
            var state = _map.Progress.StateOf(m.Id);
            string mark = state is MonumentState.Completed or MonumentState.Available ? "» " : "· ";
            var b = AddButton(_list, mark + m.Name + (state == MonumentState.Completed ? " (achevé)" : ""), () => ShowMonument(m));
            if (state is MonumentState.Completed or MonumentState.Available)
                foreach (var c in new[] { "font_color", "font_hover_color" }) b.AddThemeColorOverride(c, MapStyle.Green);
            b.ToggleMode = true;
            b.ButtonGroup = group;
            b.Alignment = HorizontalAlignment.Left;
            b.ClipText = true;
            b.AddThemeFontSizeOverride("font_size", 19);
            b.SetPressedNoSignal(m == first);
        }
        _list.Visible = monuments.Count > 1;
        ShowMonument(first);
    }

    private void ShowMonument(CampaignMonument m)
    {
        _chosen = m.Id;
        _monument.Text = m.Name;
        _facts.Text = $"{m.DateText} · {m.Pharaoh}";
        _context.Text = m.Context;
        var state = _map.Progress.StateOf(m.Id);
        bool playable = CampaignSession.IsPlayable(m.Id);
        (_status.Text, var color) = state switch
        {
            MonumentState.Completed => ("Monument achevé.", MapStyle.Green),
            MonumentState.Available => ("Chantier ouvert.", MapStyle.Green),
            MonumentState.ComingSoon => ("Ce chantier arrivera dans une prochaine version.", MapStyle.Faded),
            _ => ("À achever avant : " + string.Join(", ", _map.Progress.MissingFor(m.Id).Select(i => _map.Definition.Monument(i).Name)) + ".", MapStyle.Red),
        };
        _status.AddThemeColorOverride("font_color", color);
        _action.Visible = playable && state != MonumentState.Locked;
        _action.Text = state == MonumentState.Completed ? "Revoir le chantier" : CampaignSession.HasSavedSite(m.Id) ? "Reprendre le chantier" : "Ouvrir le chantier";
        // Le conteneur ne rétrécit pas seul quand le nouveau texte est plus court.
        _sitePanel.ResetSize();
    }

    // ------------------------------------------------------------------ noms des lieux

    public override void _Process(double delta)
    {
        _names.QueueRedraw();
        if (_announceTime > 0 && (_announceTime -= delta) <= 0) _announcePanel.Visible = false;
    }

    private void DrawNames()
    {
        var xf = _map.GetViewport().CanvasTransform;
        float zoom = _map.Camera.Zoom.X;
        var font = MapStyle.Theme.DefaultFont;
        // Les noms utiles d'abord ; un nom qui en recouvrirait un autre est omis (il revient au survol ou en zoomant).
        var taken = new List<Rect2>();
        foreach (var p in _map.Places.OrderByDescending(Priority))
        {
            int prio = Priority(p);
            if (prio == 0 || p.Sprite.Modulate.A < 1 && prio < 4) continue;
            var at = xf * (p.Position + new Vector2(0, p.IsSite ? 14 : 9));
            bool strong = prio >= 4;
            DrawTag(font, at, p.Name, strong ? 21 : 18, strong ? MapStyle.Gold : MapStyle.PapyrusLight, taken, strong);
        }
        if (_map.Hovered is { IsSite: false } h)
        {
            var size = font.GetMultilineStringSize(h.Text, HorizontalAlignment.Left, 300, 18);
            var at = (xf * h.Position + new Vector2(24, -size.Y / 2)).Min(_names.Size - size - new Vector2(24, 24)).Round();
            _names.DrawStyleBox(MapStyle.Box(MapStyle.PapyrusLight, MapStyle.Ink), new Rect2(at - new Vector2(10, 8), size + new Vector2(20, 16)));
            _names.DrawMultilineString(font, at + new Vector2(0, font.GetAscent(18)), h.Text, HorizontalAlignment.Left, 300, 18, -1, MapStyle.Text);
        }

        int Priority(CampaignMap.Place p)
        {
            if (p == _map.Hovered) return 6;
            if (p == _map.Selected) return 5;
            if (p.State == MonumentState.Available && p.IsSite) return 3;
            if (p.IsSite) return zoom >= 1.1f ? 2 : 0;
            return zoom >= 1.9f ? 1 : 0;
        }
    }

    private void DrawTag(Font font, Vector2 top, string text, int size, Color back, List<Rect2> taken, bool force)
    {
        var s = font.GetStringSize(text, HorizontalAlignment.Left, -1, size);
        var r = new Rect2((top - new Vector2(s.X / 2 + 6, 0)).Round(), new Vector2(s.X + 12, s.Y + 2).Round());
        if (!force && taken.Any(t => t.Intersects(r))) return;
        taken.Add(r);
        _names.DrawRect(r.Grow(1.5f), new Color(MapStyle.Ink, 0.9f));
        _names.DrawRect(r, new Color(back, 0.94f));
        _names.DrawString(font, r.Position + new Vector2(6, font.GetAscent(size) + 1), text, HorizontalAlignment.Left, -1, size, MapStyle.Text);
    }
}
