using Godot;
using Imhotep.Simulation.Story;

namespace Imhotep.Game;

/// <summary>
/// Après la visite : le monument achevé, que l'on regarde à son gré. De là, on voit où se trouve le tombeau, on compare avec aujourd'hui,
/// on recommence, on choisit un chapitre, on lit les informations, le carnet et les photos d'archives.
/// </summary>
public partial class StoryPlayer
{
    private Control? _hub;
    private string _hubStart = "";
    private SiteView _look = SiteView.Outside;
    private float _then = 1;
    private Control _slide = null!;
    private HSlider _slider = null!;
    private readonly Dictionary<SiteView, Button> _looks = new();
    private Button _today = null!;
    private Control? _sheet;
    private KnowledgeLayer? _knowledge;
    private bool _reading;
    private Vector2 _tripFrom;
    private string _tripPlace = "monument";
    // Le cadre laisse le panneau de droite dégagé.
    private Vector2 TripTo => _main.StoryPlace(_tripPlace, 0, -1) + new Vector2(150, 0) / _tripZoomTo * HudFrame.Factor(_main.GetViewportRect().Size);
    private float _tripZoomFrom, _tripZoomTo, _trip = 1;

    private StoryBook.Step Last => _book.Steps[^1];

    private void OpenHub()
    {
        _voice.Stop();
        Sounds.Speaking = false;
        (_ended, _playing, _free, _at) = (true, false, false, _book.Steps.Count - 1);
        _tableau.Set("", _main);
        _tableau.Visible = _paper.Visible = _lamp.Visible = _box.Visible = _title.Visible = _back.Visible = _controls.Visible = _face.Visible = false;
        _night = 0;
        _dark = 1;
        _main.Procession!.Tell(false);
        _head.Text = "Monument achevé";
        _step.Text = _book.Title;
        ((Control)_notebookButton.GetParent()).Visible = false;

        _hub = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        _hub.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _frame.AddChild(_hub);
        var panel = new PanelContainer { Theme = WoodStyle.Theme, AnchorLeft = 1, AnchorRight = 1, GrowHorizontal = Control.GrowDirection.Begin, OffsetRight = -18, OffsetTop = 16, CustomMinimumSize = new Vector2(330, 0) };
        panel.AddThemeStyleboxOverride("panel", WoodStyle.Panel(true, 22));
        _hub.AddChild(panel);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 7);
        panel.AddChild(box);
        WoodStyle.Caption(box, "Regarder", 22);
        Button Add(string text, string tip, Action go)
        {
            var b = WoodStyle.Carve(new Button { Text = text, TooltipText = tip, FocusMode = Control.FocusModeEnum.None, MouseDefaultCursorShape = Control.CursorShape.PointingHand }, false, 14, 7);
            b.AddThemeFontSizeOverride("font_size", 20);
            b.Pressed += go;
            box.AddChild(b);
            return b;
        }
        void Look(SiteView view, string text, string tip) { var b = Add(text, tip, () => SetLook(view)); b.ToggleMode = true; _looks[view] = b; }
        Look(SiteView.Outside, "Le monument", "La pyramide et son enceinte, le jour où elles sont finies");
        Look(SiteView.Cutaway, "Où est le tombeau ?", "La pyramide et, dessous, le caveau du roi");
        Look(SiteView.Inside, "Descendre au tombeau", "Le caveau, les chambres bleues et les galeries de près");
        _today = Add("Avant / aujourd'hui", "Tirer le rideau entre la pyramide neuve et celle d'aujourd'hui", ToggleToday);
        _today.ToggleMode = true;
        WoodStyle.Caption(box, "Découvrir", 22);
        Add("Recommencer la visite", "Reprendre le récit d'Imhotep depuis le début", () => Restart(0));
        Add("Choisir un chapitre", "Aller droit à une étape du récit", ShowChapters);
        Add("Informations", "La fiche du monument : dates, dimensions, histoire", ShowKnowledge);
        Add($"Carnet {_record.Finds.Count}/{_book.Finds.Count}", "Le carnet de découvreur (C)", OpenNotebook);
        if (StoryPhotos.Of(_book.Monument).Count > 0) Add("Photos d'archives", "Les fouilles et les découvreurs, en vraies photographies", () => ShowPhoto(0));
        Add("Réglages", "Volumes, sous-titres, plein écran", OpenSettings);
        Add("Frise du temps", "Revenir à la frise (Échap)", Leave);

        // Le rideau du temps, que l'on tire soi-même.
        var plate = new PanelContainer { AnchorLeft = 0.5f, AnchorRight = 0.5f, AnchorTop = 1, AnchorBottom = 1, GrowHorizontal = Control.GrowDirection.Both, GrowVertical = Control.GrowDirection.Begin, OffsetBottom = -26, Visible = false };
        plate.AddThemeStyleboxOverride("panel", Glass(0.8f, 16, 12));
        _hub.AddChild(_slide = plate);
        var row = new HBoxContainer { Theme = WoodStyle.Theme };
        row.AddThemeConstantOverride("separation", 16);
        plate.AddChild(row);
        row.AddChild(KnowledgeTheme.Label("Autrefois", 20, WoodStyle.Title, KnowledgeTheme.TitleFont));
        row.AddChild(_slider = new HSlider { MinValue = 0, MaxValue = 1, Step = 0.001, Value = 0.5, CustomMinimumSize = new Vector2(620, 34), FocusMode = Control.FocusModeEnum.None, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter });
        row.AddChild(KnowledgeTheme.Label("Aujourd'hui", 20, WoodStyle.Title, KnowledgeTheme.TitleFont));

        _main.Sim.Tell(Last.To, StoryCast.None, Last.Start);
        _main.Cutaway?.Go(SiteView.Outside, true);
        SetLook(SiteView.Outside, true);
        switch (_hubStart)
        {
            case "coupe": SetLook(SiteView.Cutaway, true); break;
            case "tombeau": SetLook(SiteView.Inside, true); break;
            case "rideau": ToggleToday(); break;
            case "chapitres": ShowChapters(); break;
            case "infos": ShowKnowledge(); break;
            case "photos": ShowPhoto(0); break;
        }
        if (StorySession.Trial) GetTree().CreateTimer(1.5).Timeout += Leave;
    }

    /// <summary>Quitte le monument achevé et relance le récit à cette étape.</summary>
    private void Restart(int step)
    {
        if (_hub == null) { Jump(step); return; }
        CloseSheet();
        _hub.QueueFree();
        _hub = null;
        _looks.Clear();
        (_look, _then) = (SiteView.Outside, 1);
        _main.Camera.UserControl = false;
        _free = false;
        _controls.Visible = _face.Visible = true;
        ((Control)_notebookButton.GetParent()).Visible = true;
        _playing = true;
        Begin(step, 0, true);
    }

    private void SetLook(SiteView view, bool instant = false)
    {
        CloseSheet();
        if (view != SiteView.Outside) SetToday(false);
        _look = view;
        foreach (var (v, b) in _looks) b.SetPressedNoSignal(v == view);
        var (place, zoom) = view switch { SiteView.Cutaway => ("coupe", 0.40f), SiteView.Inside => ("salle:puits:1,1", 2.4f), _ => ("monument:0,-2", 0.46f) };
        zoom = _main.Camera.Fitted(zoom);
        _main.Cutaway?.Go(view, instant);
        (_tripFrom, _tripZoomFrom, _tripPlace, _tripZoomTo, _trip) = (_main.Camera.Position, _main.Camera.Zoom.X, place, zoom, instant ? 1 : 0);
        if (instant) Place(TripTo, _tripZoomTo);
    }

    private void ToggleToday() => SetToday(!_slide.Visible);

    private void SetToday(bool on)
    {
        if (on && _look != SiteView.Outside) SetLook(SiteView.Outside);
        _slide.Visible = on;
        _today.SetPressedNoSignal(on);
        if (on) _slider.Value = 0.5;
    }

    private void TellHub(float dt, double delta)
    {
        _then = Mathf.MoveToward(_then, _slide.Visible && _look == SiteView.Outside ? 1 - (float)_slider.Value : 1, dt * 1.6f);
        float clock = Last.Start + (float)_clock;
        _main.TellStory(Last.To, StoryCast.None, clock, "peret", false, _then, true, delta);
        if (_trip < 1)
        {
            _trip = Math.Min(1, _trip + dt / 1.8f);
            float u = _trip * _trip * (3 - 2 * _trip);
            Place(_tripFrom.Lerp(TripTo, u), Mathf.Exp(Mathf.Lerp(Mathf.Log(_tripZoomFrom), Mathf.Log(_tripZoomTo), u)));
        }
        _main.Camera.UserControl = _trip >= 1 && _notebook == null && _sheet == null && !_reading;
        _dark = Mathf.MoveToward(_dark, 0, dt / 0.7f);
        _veil.Color = new Color(0.04f, 0.02f, 0.01f, _dark);
        _marks.QueueRedraw();
    }

    private void HubInput(InputEvent e)
    {
        if (_reading) return;
        if (_sheet != null)
        {
            if (e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape }) { CloseSheet(); GetViewport().SetInputAsHandled(); }
            return;
        }
        switch (e)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } click:
                (_dragging, _pressed) = (click.Pressed, click.Position);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown, Pressed: true } wheel:
                _trip = 1;
                _main.Camera.Step(wheel.ButtonIndex == MouseButton.WheelUp ? 1 : -1);
                break;
            case InputEventMouseMotion move when _dragging:
                _trip = 1;
                _main.Camera.Position -= move.Relative / _main.Camera.Zoom.X;
                break;
            case InputEventKey { Pressed: true, Echo: false, Keycode: Key.C }: OpenNotebook(); break;
            case InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape }: if (_look != SiteView.Outside) SetLook(SiteView.Outside); else Leave(); break;
            default: return;
        }
        GetViewport().SetInputAsHandled();
    }

    // ------------------------------------------------------------------ noms posés sur la scène

    private static readonly StoryBook.Mark[] HubMarks =
    {
        new() { Place = "salle:puits", Text = "Le caveau du roi, 28 m sous la pyramide", Toward = new float[] { -330, 30 } },
        new() { Place = "salle:chambre_bleue", Text = "La chambre bleue", Toward = new float[] { 190, 40 } },
        new() { Place = "salle:descenderie", Text = "Le couloir du nord", Toward = new float[] { 130, -70 } },
    };

    private void DrawMarks()
    {
        bool hub = _hub != null;
        if (hub ? _look == SiteView.Outside || _trip < 1 || _sheet != null : _tableau.Visible || _main.Cutaway == null) return;
        var seen = _main.GetViewport().CanvasTransform;
        float unit = HudFrame.Factor(_marks.Size);
        foreach (var m in hub ? HubMarks : Step.Marks.AsEnumerable())
        {
            float a = hub ? 1 : Mathf.Clamp((Part - m.From) * Step.Seconds / 0.8f, 0, 1) * Mathf.Clamp((m.To - Part) * Step.Seconds / 0.8f + (m.To >= 1 ? 1 : 0), 0, 1);
            if (a <= 0) continue;
            var at = seen * _main.StoryPlace(m.Place, Step.Start + _time, _leader);
            var tag = at + new Vector2(m.Toward[0], m.Toward[1]) * unit;
            int size = (int)(24 * unit);
            var font = KnowledgeTheme.TitleFont;
            float wide = font.GetStringSize(m.Text, HorizontalAlignment.Left, -1, size).X;
            var box = new Rect2(tag - new Vector2(wide / 2 + 16 * unit, size), new Vector2(wide + 32 * unit, size * 1.7f));
            _marks.DrawLine(at, new Vector2(Mathf.Clamp(at.X, box.Position.X, box.End.X), Mathf.Clamp(at.Y, box.Position.Y, box.End.Y)), new Color(WoodStyle.Title, a), 2.5f * unit, true);
            _marks.DrawCircle(at, 7 * unit, new Color(WoodStyle.Dark, a), true, -1, true);
            _marks.DrawCircle(at, 5 * unit, new Color(WoodStyle.Title, a), true, -1, true);
            _marks.DrawStyleBox(KnowledgeTheme.Box(new Color(0.10f, 0.055f, 0.03f, 0.86f * a), new Color(0.90f, 0.71f, 0.30f, 0.6f * a), 1, 0, 8), box);
            _marks.DrawString(font, tag + new Vector2(-wide / 2, size * 0.18f), m.Text, HorizontalAlignment.Left, -1, size, new Color(WoodStyle.Title, a));
        }
    }

    // ------------------------------------------------------------------ chapitres, informations, photos

    private Control OpenSheet()
    {
        CloseSheet();
        _sheet = new Control { Theme = WoodStyle.Theme, MouseFilter = Control.MouseFilterEnum.Stop };
        _sheet.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _frame.AddChild(_sheet);
        var veil = new ColorRect { Color = new Color(0.05f, 0.025f, 0.01f, 0.78f) };
        veil.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        veil.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) CloseSheet(); };
        _sheet.AddChild(veil);
        return _sheet;
    }

    private void CloseSheet()
    {
        _sheet?.QueueFree();
        _sheet = null;
    }

    private void ShowChapters()
    {
        var sheet = OpenSheet();
        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        sheet.AddChild(center);
        var frame = new PanelContainer();
        frame.AddThemeStyleboxOverride("panel", WoodStyle.Panel(true, 28));
        center.AddChild(frame);
        var all = new VBoxContainer();
        all.AddThemeConstantOverride("separation", 14);
        frame.AddChild(all);
        WoodStyle.Caption(all, "Choisir un chapitre", 28);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 16);
        all.AddChild(row);
        // La construction, plus longue, occupe deux colonnes à elle seule.
        VBoxContainer? column = null;
        int room = 0;
        foreach (var c in _book.Chapters)
        {
            for (int k = 0; k < c.Steps.Count; k++)
            {
                if (column == null || room <= 0 || k == 0 && room < c.Steps.Count + 1 && room < 9)
                {
                    row.AddChild(column = new VBoxContainer { CustomMinimumSize = new Vector2(276, 0) });
                    column.AddThemeConstantOverride("separation", 5);
                    room = 11;
                }
                if (k == 0) { column.AddChild(KnowledgeTheme.Label(c.Title, 21, WoodStyle.Title, KnowledgeTheme.TitleFont)); room--; }
                var s = c.Steps[k];
                int step = _book.IndexOf(s.Chapter, s.Index);
                var b = WoodStyle.Carve(new Button { Text = s.Title, Alignment = HorizontalAlignment.Left, FocusMode = Control.FocusModeEnum.None, MouseDefaultCursorShape = Control.CursorShape.PointingHand }, false, 12, 5);
                b.AddThemeFontSizeOverride("font_size", 18);
                b.Pressed += () => Restart(step);
                column.AddChild(b);
                room--;
            }
        }
        var close = Text("Fermer", "Revenir au monument", CloseSheet);
        close.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        all.AddChild(close);
    }

    private void ShowKnowledge()
    {
        if (_knowledge == null)
        {
            _knowledge = new KnowledgeLayer();
            _knowledge.Init(new KnowledgeBrowser(free => _reading = !free), new());
            _main.AddChild(_knowledge);
        }
        _knowledge.OpenPantheon(_book.Monument);
    }

    /// <summary>Une photo à la fois, en grand, avec son auteur ; flèches pour passer de l'une à l'autre.</summary>
    private void ShowPhoto(int k)
    {
        var photos = StoryPhotos.Of(_book.Monument);
        k = (k + photos.Count) % photos.Count;
        var photo = photos[k];
        var sheet = OpenSheet();
        var view = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps };
        view.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        view.Draw += () =>
        {
            var box = new Rect2(120, 40, view.Size.X - 240, view.Size.Y - 200);
            StoryPhotos.Print(view, photo, box, 1, new Vector2(0.5f, 0.5f), 1, 1);
            view.DrawString(KnowledgeTheme.TitleFont, new Vector2(0, box.End.Y + 56), $"{photo.Caption}, {photo.Year}", HorizontalAlignment.Center, view.Size.X, 25, WoodStyle.Title);
            view.DrawString(KnowledgeTheme.BodyFont, new Vector2(0, box.End.Y + 82), photo.Credit, HorizontalAlignment.Center, view.Size.X, 16, WoodStyle.Soft);
        };
        sheet.AddChild(view);
        var row = new HBoxContainer { AnchorLeft = 0.5f, AnchorRight = 0.5f, AnchorTop = 1, AnchorBottom = 1, GrowHorizontal = Control.GrowDirection.Both, GrowVertical = Control.GrowDirection.Begin, OffsetBottom = -16 };
        row.AddThemeConstantOverride("separation", 12);
        sheet.AddChild(row);
        if (photos.Count > 1) row.AddChild(Text("Précédente", "", () => ShowPhoto(k - 1)));
        row.AddChild(Text($"Fermer ({k + 1} sur {photos.Count})", "Revenir au monument", CloseSheet));
        if (photos.Count > 1) row.AddChild(Text("Suivante", "", () => ShowPhoto(k + 1)));
    }
}
