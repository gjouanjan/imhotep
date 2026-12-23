using Godot;
using Imhotep.Simulation.Campaign;

namespace Imhotep.Game;

/// <summary>
/// Interface de la carte : titre et avancement, fiche du site choisi (contexte avant chantier), régions,
/// frise des six époques, et noms des lieux dessinés à taille constante par-dessus la carte.
/// </summary>
public partial class CampaignMapHud : CanvasLayer
{
    private const float PanelWidth = 420, InnerWidth = 340;      // rouleau de papyrus, et sa colonne de texte
    private const int PictureHeight = 132, RowHeight = 35, MaxRows = 4;

    private CampaignMap _map = null!;
    private HudFrame _frame = null!;
    private Control _names = null!;
    private Label _progress = null!, _site = null!, _monument = null!, _facts = null!, _context = null!, _status = null!, _announce = null!;
    private PanelContainer _sitePanel = null!, _announcePanel = null!;
    private VBoxContainer _list = null!;
    private ScrollContainer _scroll = null!;
    private AtlasTexture _picture = null!;
    private TextureRect _image = null!;
    private Label _region = null!;
    private Button _action = null!, _restart = null!, _enter = null!, _colorButton = null!;
    private readonly Dictionary<string, EraTile> _eras = new();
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
        _frame = HudFrame.On(this);
        _names = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, Theme = MapStyle.Theme };
        _names.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _names.Draw += DrawNames;
        _frame.AddChild(_names);
        BuildLeftColumn();
        BuildRegions();
        BuildEras();

        _announcePanel = Panel();
        _announcePanel.AnchorLeft = _announcePanel.AnchorRight = 0.5f;
        _announcePanel.GrowHorizontal = Control.GrowDirection.Both;
        _announcePanel.OffsetTop = 18;
        _announcePanel.AddThemeStyleboxOverride("panel", MapStyle.Framed("bouton_or_survol", 10, 10, 26, 14, 14, tiled: false));
        _announce = Text(_announcePanel, 24);
        _announcePanel.Visible = false;
        _panels.Remove(_announcePanel);
    }

    private PanelContainer Panel()
    {
        var p = new PanelContainer { Theme = MapStyle.Theme };
        _frame.AddChild(p);
        _panels.Add(p);
        return p;
    }

    private static Label Text(Node parent, int size, Color? color = null, bool wrap = false)
    {
        var l = new Label();
        l.AddThemeFontSizeOverride("font_size", size);
        if (color is { } c) l.AddThemeColorOverride("font_color", c);
        if (wrap) { l.AutowrapMode = TextServer.AutowrapMode.WordSmart; l.CustomMinimumSize = new Vector2(InnerWidth, 0); }
        parent.AddChild(l);
        return l;
    }

    private void BuildLeftColumn()
    {
        _sitePanel = Tutorial.Mark(Panel(), "fiche");
        _sitePanel.Position = new Vector2(10, 10);
        _sitePanel.CustomMinimumSize = new Vector2(PanelWidth, 0);
        _sitePanel.AddThemeStyleboxOverride("panel", MapStyle.Framed("rouleau", 40, 44, (int)(PanelWidth - InnerWidth) / 2, 46, 44));
        var site = new VBoxContainer();
        site.AddThemeConstantOverride("separation", 6);
        _sitePanel.AddChild(site);
        _site = Text(site, 28);
        _site.AddThemeFontOverride("font", MapStyle.TitleFont);
        _site.HorizontalAlignment = HorizontalAlignment.Center;
        BuildPicture(site);
        _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        site.AddChild(_scroll);
        _list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _list.AddThemeConstantOverride("separation", 3);
        _scroll.AddChild(_list);
        site.AddChild(new HSeparator());
        _monument = Text(site, 24, null, wrap: true);
        _facts = Text(site, 18, MapStyle.Faded, wrap: true);
        _context = Text(site, 20, null, wrap: true);
        _status = Text(site, 18, null, wrap: true);
        _action = new Button { CustomMinimumSize = new Vector2(260, 44), SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
        MapStyle.Carve(_action, gold: true);
        _action.AddThemeFontSizeOverride("font_size", 23);
        _action.Pressed += () => { if (_chosen != null) _map.Launch(_chosen); };
        site.AddChild(Tutorial.Mark(_action, "ouvrir"));
        _restart = AddButton(site, "Recommencer depuis le début", () => { if (_chosen != null) _map.Launch(_chosen, restart: true); });
        _restart.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        _restart.TooltipText = "Ouvre un chantier neuf. L'ancien est mis de côté dans le dossier des sauvegardes.";
        MapStyle.Carve(_restart);
        _enter = AddButton(site, "Entrer sur le site", () => { if (_scene == ValleyScene.ScenePath) CampaignSession.OpenValley(GetTree()); else if (_scene.Length > 0) Loading.Open(GetTree(), _scene, "En route"); });
        MapStyle.Carve(_enter);
    }

    /// <summary>Le monument dans son paysage, cerclé d'or, avec le nom de la région en légende.</summary>
    private void BuildPicture(Node parent)
    {
        var frame = new PanelContainer();
        frame.AddThemeStyleboxOverride("panel", MapStyle.Box(MapStyle.Gold, MapStyle.Ink, 2, 4));
        parent.AddChild(frame);
        _picture = new AtlasTexture { Atlas = MapStyle.Art("illustrations") };
        var image = _image = new TextureRect { Texture = _picture, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, ClipContents = true, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, CustomMinimumSize = new Vector2(0, PictureHeight) };
        frame.AddChild(image);
        var tag = new PanelContainer();
        tag.AddThemeStyleboxOverride("panel", MapStyle.Box(new Color(MapStyle.PapyrusLight, 0.92f), MapStyle.Ink, 1, 4));
        image.AddChild(tag);
        _region = Text(tag, 17);
    }

    private void BuildRegions()
    {
        var panel = Panel();
        panel.AnchorLeft = panel.AnchorRight = 1;
        panel.GrowHorizontal = Control.GrowDirection.Begin;
        panel.OffsetRight = -12;
        panel.OffsetTop = 12;
        panel.AddThemeStyleboxOverride("panel", MapStyle.Framed("mosaique", 24, 24, 28, 28, 28));
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 4);
        panel.AddChild(box);
        MapStyle.Carve(AddButton(box, "Toute l'Égypte", () => _map.Camera.Overview()));
        foreach (var r in _map.Definition.Regions)
        {
            var sites = _map.Definition.Sites.Where(s => s.Region == r.Id).Select(s => s.Id).ToHashSet();
            MapStyle.Carve(AddButton(box, r.Name, () => _map.FrameSites(p => sites.Contains(p.Id))));
        }
        box.AddChild(new HSeparator());
        MapStyle.Carve(AddButton(box, "Panthéon du savoir (P)", () => _map.OpenPantheon()));
        MapStyle.Carve(AddButton(box, "Guide du bâtisseur (H)", () => GuideScreen.Open(GetTree())));
        _colorButton = AddButton(box, "", _map.ToggleColor);
        MapStyle.Carve(_colorButton);
        MapStyle.Carve(AddButton(box, "Menu principal", () => CampaignSession.ReturnHome(GetTree())));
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

    /// <summary>Barre sombre à montants dorés : une case par époque sur la ligne du temps, et l'onglet du titre au-dessus.</summary>
    private void BuildEras()
    {
        var stack = new VBoxContainer { Theme = MapStyle.Theme, MouseFilter = Control.MouseFilterEnum.Ignore };
        stack.AnchorLeft = stack.AnchorRight = 0.5f;
        stack.AnchorTop = stack.AnchorBottom = 1;
        stack.GrowHorizontal = Control.GrowDirection.Both;
        stack.GrowVertical = Control.GrowDirection.Begin;
        stack.OffsetBottom = -10;
        stack.AddThemeConstantOverride("separation", -8);          // l'onglet s'emboîte dans le bord doré
        _frame.AddChild(stack);

        var tab = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
        tab.AddThemeStyleboxOverride("panel", MapStyle.Framed("onglet", 22, 8, 36, 8, 4, tiled: false));
        stack.AddChild(tab);
        _panels.Add(tab);
        var title = new HBoxContainer();
        title.AddThemeConstantOverride("separation", 16);
        tab.AddChild(title);
        var name = Text(title, 24, MapStyle.GoldLight);
        name.Text = "Kemet, la Terre noire";
        name.AddThemeFontOverride("font", MapStyle.TitleFont);
        _progress = Text(title, 20, MapStyle.PapyrusLight);

        var bar = new PanelContainer { CustomMinimumSize = new Vector2(0, 104) };
        bar.AddThemeStyleboxOverride("panel", MapStyle.Framed("frise", 28, 16, 30, 16, 14, tiled: false));
        stack.AddChild(bar);
        _panels.Add(bar);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 0);
        bar.AddChild(row);
        foreach (var era in _map.Definition.Eras)
        {
            var tile = new EraTile(era);
            tile.Pressed += () => _map.ToggleEra(era.Id);
            row.AddChild(tile);
            _eras[era.Id] = tile;
        }
        RefreshEras();
    }

    public void RefreshEras()
    {
        var progress = _map.Progress;
        foreach (var era in _map.Definition.Eras)
        {
            var all = _map.Definition.Monuments.Where(m => m.Era == era.Id).ToList();
            bool open = all.Any(m => progress.StateOf(m.Id) is MonumentState.Available or MonumentState.Completed);
            _eras[era.Id].Show(all.Count(m => progress.IsCompleted(m.Id)), all.Count, open, _map.EraFilter == era.Id);
        }
        int n = progress.Completed.Count, ready = _map.Definition.Monuments.Count(m => CampaignSession.IsPlayable(m.Id));
        int renown = Renown.Of(progress);
        string next = CampaignSession.Foremen.TitleAfter(renown) is { } t ? $"{renown} sur {t.Renown} pour le titre suivant" : renown.ToString();
        _progress.Text = $"{CampaignSession.Foremen.TitleOf(progress)}  ·  renom {next}  ·  {n} monument{(n > 1 ? "s" : "")} achevé{(n > 1 ? "s" : "")} sur {ready} jouables, {_map.Definition.Monuments.Count} à terme";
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
        _picture.Region = new Rect2(0, place.Column * PictureHeight, InnerWidth, PictureHeight);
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
            else if (!CampaignSession.IsPlayable(m.Id))
            {
                b.AddThemeColorOverride("font_color", MapStyle.Faded);
                b.TooltipText = "À venir : ce chantier n'existe pas encore dans le jeu.";
            }
            b.ToggleMode = true;
            b.ButtonGroup = group;
            b.Alignment = HorizontalAlignment.Left;
            b.ClipText = true;
            b.AddThemeFontSizeOverride("font_size", 19);
            b.SetPressedNoSignal(m == first);
        }
        _scroll.Visible = monuments.Count > 1;
        _scroll.ScrollVertical = 0;
        // La liste a pu changer entre-temps, si l'on passe vite d'un site à l'autre.
        if (monuments.IndexOf(first) is var row and >= MaxRows && _list.GetChild<Control>(row) is var line)
            Callable.From(() => { if (IsInstanceValid(line) && line.GetParent() == _list) _scroll.EnsureControlVisible(line); }).CallDeferred();
        ShowMonument(first);
    }

    private string LedBy(string id) => CampaignSession.Foremen.Houses.Find(h => h.Id == _map.Progress.ForemanOf(id)) is { } house ? $" Avec la {char.ToLower(house.Name[0])}{house.Name[1..]}." : "";

    private string RenownOf(string id) => _map.Progress.JudgementOf(id) is { } j ? $" Renom {RenownMark.Signed(Renown.Of(j))} : {string.Join(", ", Renown.Marks(j).Select(m => $"{m.Name.ToLower()} {m.Sign}"))}." : "";

    private string OathsOf(string id) => CampaignSession.Oaths.Oaths.Where(o => _map.Progress.OathsKept(id).Contains(o.Id)).Select(o => o.Name).ToList() is { Count: > 0 } kept
        ? $" {kept.Count} serment{(kept.Count > 1 ? "s" : "")} tenu{(kept.Count > 1 ? "s" : "")}." : "";

    private void ShowMonument(CampaignMonument m)
    {
        _chosen = m.Id;
        _monument.Text = m.Name;
        _facts.Text = $"{CampaignSession.SpanOf(m)} · {m.Pharaoh}";
        _context.Text = m.Context;
        _image.Texture = MapStyle.MonumentPicture(m.Id) ?? _picture;   // à défaut, l'illustration du site
        bool playable = CampaignSession.IsPlayable(m.Id);
        var state = _map.Progress.StateOf(m.Id) is var s && s == MonumentState.Locked && !playable ? MonumentState.ComingSoon : s;
        (_status.Text, var color) = state switch
        {
            MonumentState.Completed => ((_map.Progress.JudgementOf(m.Id)?.Summary ?? "Monument achevé.") + RenownOf(m.Id) + LedBy(m.Id) + OathsOf(m.Id), MapStyle.Green),
            MonumentState.Available => ("Chantier ouvert.", MapStyle.Green),
            MonumentState.ComingSoon => ("Ce chantier arrivera dans une prochaine version.", MapStyle.Faded),
            _ => ("À achever avant : " + string.Join(", ", _map.Progress.MissingFor(m.Id).Select(i => _map.Definition.Monument(i).Name)) + ".", MapStyle.Red),
        };
        _status.AddThemeColorOverride("font_color", color);
        _action.Visible = playable;
        _action.TooltipText = state == MonumentState.Locked ? "Pour découvrir le chantier dès maintenant. L'achever ainsi ne compte pas dans la campagne." : "";
        _action.Text = state == MonumentState.Completed ? "Revoir le chantier" : CampaignSession.HasSavedSite(m.Id) ? "Reprendre le chantier" : state == MonumentState.Locked ? "Essayer hors campagne" : "Ouvrir le chantier";
        _restart.Visible = _action.Visible && CampaignSession.CanRestart(m.Id);
        _scroll.CustomMinimumSize = new Vector2(0, Math.Min(_list.GetChildCount(), MaxRows + 0.5f) * RowHeight);   // une demi-ligne visible invite à défiler
        // Le conteneur ne rétrécit pas seul quand le nouveau texte est plus court.
        _sitePanel.ResetSize();
    }

    // ------------------------------------------------------------------ noms des lieux

    public override void _Process(double delta)
    {
        _names.QueueRedraw();
        // Une fiche longue raccourcit sa liste plutôt que de passer sous le bandeau du bas, qui cacherait les boutons.
        float over = _sitePanel.Position.Y + _sitePanel.Size.Y - (_frame.Size.Y - 102);
        if (_sitePanel.Visible && over > 0 && _scroll.CustomMinimumSize.Y > 1.5f * RowHeight)
        {
            _scroll.CustomMinimumSize = new Vector2(0, Math.Max(1.5f * RowHeight, _scroll.CustomMinimumSize.Y - over));
            _sitePanel.ResetSize();
            if (_list.GetChildren().OfType<Button>().FirstOrDefault(b => b.ButtonPressed) is { } line) Callable.From(() => { if (IsInstanceValid(line) && line.GetParent() == _list) _scroll.EnsureControlVisible(line); }).CallDeferred();
        }
        if (_announceTime > 0 && (_announceTime -= delta) <= 0) _announcePanel.Visible = false;
    }

    private void DrawNames()
    {
        // Positions dans le cadre de l'interface, lui-même agrandi avec la fenêtre.
        var xf = _map.GetViewport().CanvasTransform.Scaled(Vector2.One / _frame.Scale);
        float zoom = _map.Camera.Zoom.X / _frame.Scale.X;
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
