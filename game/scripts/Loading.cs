using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Godot;

namespace Imhotep.Game;

/// <summary>
/// Écran de chargement, montré entre deux scènes : les rayons tournent derrière le soleil ailé, la pyramide se bâtit assise par assise
/// et la frise turquoise se remplit de gauche à droite. L'avancement est le vrai : images lues, puis étapes de construction.
///
/// Les images se lisent sur un autre fil. La nouvelle scène, elle, se construit d'un trait dans son _Ready : elle appelle
/// <see cref="At"/> ou <see cref="Pulse"/> en chemin, qui redessinent cet écran aussitôt. Sans écran ouvert, ces appels ne font rien.
/// Images : outils/habillage/generer.py (« chargement »).
/// </summary>
public partial class Loading : CanvasLayer
{
    private enum Phase { FadeIn, Reading, Building, FadeOut }

    // Le logo est posé exactement où l'écran de lancement du moteur l'affiche, sur une feuille de 1600 x 900.
    private static readonly Vector2 Sheet = new(1600, 900), Logo = new(253, 176), Sun = new(548, 81);
    private static readonly float[] Courses = { 212, 195, 181, 167, 152, 138, 124, 109, 73 };
    private const int Slices = 32;
    private const float SliceLeft = 70, SliceWidth = 30;
    private const double FadeInSeconds = 0.1, FadeOutSeconds = 0.25, FrameMs = 25;
    /// <summary>Part de l'avancement donnée à la lecture des images ; le reste va à la construction.</summary>
    private const float ReadingShare = 0.4f;

    private static Loading? _current;
    /// <summary>Vrai tant que l'écran de chargement est là.</summary>
    public static bool Busy => _current != null;

    private readonly List<Sprite2D> _stones = new(), _tiles = new();
    private readonly List<Resource> _kept = new(); // garde les images en mémoire jusqu'à ce que la scène les ait prises
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private Control _screen = null!;
    private Node2D _sheet = null!, _rays = null!;
    private Label _label = null!, _story = null!;
    private static Dictionary<string, string[]>? _stories;
    private static string _told = "";
    private Phase _phase;
    private string _scene = "", _caption = "";
    private string[] _files = Array.Empty<string>();
    private Action? _work;
    private float _progress, _shown;
    private double _last, _fade, _pause = FrameMs;
    private int _frames;
    private bool _requested;
    // Pour le journal : durée, images dessinées, plus long moment sans bouger.
    private double _longest, _covered;
    private int _drawn;
    private string _where = "";

    // ------------------------------------------------------------------ appels

    /// <summary>Remplace la scène en cours par celle-ci, derrière l'écran de chargement.</summary>
    /// <param name="files">Images que la scène va demander : lues d'avance, sans bloquer l'affichage.</param>
    public static void Open(SceneTree tree, string scene, string caption, params string[] files)
    {
        var l = Show(tree, caption);
        (l._scene, l._files, l._work, l._requested, l._progress) = (scene, files.Prepend(scene).Distinct().ToArray(), null, false, 0);
        l._kept.Clear();
        // Déjà ouvert (la scène qui se construisait renvoie ailleurs) : on enchaîne sans rouvrir.
        l.Enter(l._covered > 0 ? Phase.Reading : Phase.FadeIn);
        if (l._covered > 0) tree.UnloadCurrentScene();
        else if (tree.CurrentScene is { } old) old.ProcessMode = ProcessModeEnum.Disabled;
    }

    /// <summary>Montre l'écran pendant un travail long qui reste dans la même scène.</summary>
    public static void During(SceneTree tree, string caption, Action work)
    {
        if (_current != null) return;
        var l = Show(tree, caption);
        l._work = work;
        l.Enter(Phase.FadeIn);
    }

    /// <summary>La construction en est là, de 0 à 1.</summary>
    public static void At(float progress, [CallerMemberName] string from = "")
    {
        if (_current is not { _phase: Phase.Building } l) return;
        l._progress = Math.Max(l._progress, l._work != null ? progress : ReadingShare + (1 - ReadingShare) * progress);
        Pulse(from);
    }

    /// <summary>À appeler dans les boucles longues, sur le fil principal : redessine l'écran s'il en est temps, sinon ne coûte rien.</summary>
    public static void Pulse([CallerMemberName] string from = "")
    {
        if (_current is not { _phase: Phase.Building } l || l._clock.Elapsed.TotalMilliseconds - l._last < l._pause) return;
        l.Animate(from);
        RenderingServer.ForceDraw();
        // Sur une carte graphique lente, dessiner moins souvent : l'animation ne doit pas allonger l'attente de plus d'un quart.
        l._pause = Math.Max(FrameMs, 4 * (l._clock.Elapsed.TotalMilliseconds - l._last));
    }

    /// <summary>Calcul sans aucun objet du moteur : fait sur un autre fil tant que l'écran de chargement est là, pour qu'il reste fluide.</summary>
    public static T Compute<T>(Func<T> work, [CallerMemberName] string from = "")
    {
        if (_current is not { _phase: Phase.Building }) return work();
        var task = Task.Run(work);
        while (!task.IsCompleted) { Pulse(from); Thread.Sleep(4); }
        return task.GetAwaiter().GetResult();
    }

    // ------------------------------------------------------------------ déroulement

    private static Loading Show(SceneTree tree, string caption)
    {
        bool fresh = _current == null;
        var l = _current ??= new Loading { Name = "Chargement", Layer = 120, ProcessMode = ProcessModeEnum.Always };
        l._caption = caption;
        // Au lancement du jeu, il prend la suite du logo affiché par le moteur : pas de fondu.
        if (fresh && tree.CurrentScene is not CanvasItem) l._fade = 1;
        if (fresh) tree.Root.CallDeferred(Node.MethodName.AddChild, l);
        else if (l._label != null) l._label.Text = caption;
        return l;
    }

    private void Enter(Phase phase) => (_phase, _frames) = (phase, 0);

    public override void _Ready()
    {
        _screen = new Control { MouseFilter = Control.MouseFilterEnum.Stop, MouseDefaultCursorShape = Control.CursorShape.Wait, Modulate = new Color(1, 1, 1, 0) };
        _screen.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_screen);
        var back = new ColorRect { Color = new Color("1c0f07"), MouseFilter = Control.MouseFilterEnum.Ignore };
        back.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _screen.AddChild(back);
        _sheet = new Node2D { TextureFilter = CanvasItem.TextureFilterEnum.Linear };
        _screen.AddChild(_sheet);
        _rays = new Node2D { Position = Logo + Sun };
        _rays.Draw += DrawRays;
        _sheet.AddChild(_rays);
        _sheet.AddChild(new Sprite2D { Texture = WoodStyle.Art("chargement"), Centered = false, Position = Logo });
        var lit = WoodStyle.Art("chargement_allume");
        for (int k = 0; k + 1 < Courses.Length; k++) _stones.Add(Piece(lit, new Rect2(420, Courses[k + 1], 260, Courses[k] - Courses[k + 1])));
        for (int k = 0; k < Slices; k++) _tiles.Add(Piece(lit, new Rect2(SliceLeft + k * SliceWidth, 434, SliceWidth, 114)));

        _label = new Label { Text = _caption, HorizontalAlignment = HorizontalAlignment.Center, Position = new Vector2(200, 764), Size = new Vector2(1200, 44) };
        _label.AddThemeFontOverride("font", WoodStyle.Plain("Titre"));
        _label.AddThemeFontSizeOverride("font_size", 28);
        _label.AddThemeColorOverride("font_color", WoodStyle.Title);
        _sheet.AddChild(_label);
        _story = new Label { HorizontalAlignment = HorizontalAlignment.Center, Position = new Vector2(200, 812), Size = new Vector2(1200, 40) };
        _story.AddThemeFontOverride("font", WoodStyle.Plain("Italique"));
        _story.AddThemeFontSizeOverride("font_size", 23);
        _story.AddThemeColorOverride("font_color", WoodStyle.Soft);
        _sheet.AddChild(_story);
        _story.Text = Story();
        GetViewport().SizeChanged += Place;
        Place();
    }

    public override void _ExitTree()
    {
        GetViewport().SizeChanged -= Place;
        if (_current == this) _current = null;
    }

    /// <summary>Une ligne d'histoire, sur le monument qu'on ouvre s'il y en a un ; jamais deux fois de suite la même.</summary>
    private static string Story()
    {
        _stories ??= JsonSerializer.Deserialize<Dictionary<string, string[]>>(Godot.FileAccess.GetFileAsString("res://data/savoir/anecdotes.json"))!;
        var choices = _stories.GetValueOrDefault(CampaignSession.CurrentMonument ?? "") ?? _stories["general"];
        if (choices.Length > 1) choices = choices.Where(c => c != _told).ToArray();
        return _told = choices[Random.Shared.Next(choices.Length)];
    }

    private Sprite2D Piece(Texture2D lit, Rect2 region)
    {
        var s = new Sprite2D { Texture = lit, Centered = false, Position = Logo + region.Position, RegionEnabled = true, RegionRect = region, Modulate = new Color(1, 1, 1, 0) };
        _sheet.AddChild(s);
        return s;
    }

    private void Place()
    {
        var window = GetViewport().GetVisibleRect().Size;
        float k = Math.Min(window.X / Sheet.X, window.Y / Sheet.Y);
        (_sheet.Scale, _sheet.Position) = (Vector2.One * k, (window - Sheet * k) / 2);
    }

    private void DrawRays()
    {
        Color warm = new("ffd27a", 0.34f), gone = new("ffd27a", 0);
        for (int k = 0; k < 16; k++)
        {
            float a = k * Mathf.Tau / 16, half = k % 2 == 0 ? 0.105f : 0.05f, reach = k % 2 == 0 ? 520 : 400;
            _rays.DrawPolygon(new[] { Vector2.Zero, Vector2.FromAngle(a - half) * reach, Vector2.FromAngle(a + half) * reach }, new[] { warm, gone, gone });
        }
    }

    /// <summary>
    /// Positions et transparences seulement : elles partent tout de suite au moteur de rendu, même au milieu d'un _Ready,
    /// alors qu'un texte ou un dessin refait attendrait la fin de l'image.
    /// </summary>
    private void Animate(string from)
    {
        double now = _clock.Elapsed.TotalMilliseconds, gap = now - _last;
        if (_drawn++ > 0 && _phase != Phase.FadeOut && gap > _longest) (_longest, _where) = (gap, from);
        _last = now;
        _rays.Rotation = (float)(now / 1000 * 0.6);
        _shown = Mathf.MoveToward(_shown, _phase == Phase.FadeOut ? 1 : _progress, (float)Math.Min(gap, 100) / 1000 * 3.5f);
        for (int k = 0; k < _stones.Count; k++) _stones[k].Modulate = Lit(k, _stones.Count);
        for (int k = 0; k < _tiles.Count; k++) _tiles[k].Modulate = Lit(k, _tiles.Count);
    }

    private Color Lit(int k, int count) => new(1, 1, 1, Mathf.Clamp(_shown * count - k, 0, 1));

    public override void _Process(double delta)
    {
        _frames++;
        Animate($"{_phase}");
        double step = Math.Min(delta, 0.04); // l'image qui suit un long calcul ne doit pas avaler le fondu
        switch (_phase)
        {
            case Phase.FadeIn:
                _fade = Math.Min(1, _fade + step / FadeInSeconds);
                if (_fade < 1 || _frames < 3) break;
                _covered = _last;
                if (_work != null) { Enter(Phase.Building); break; }
                // L'ancienne scène part avant de lire la suivante : les deux ensemble pèseraient trop sur un PC à court de mémoire.
                GetTree().UnloadCurrentScene();
                Enter(Phase.Reading);
                break;
            case Phase.Reading: Read(); break;
            case Phase.Building:
                if (_work is { } work && _frames == 2) work();
                // La scène est là et a dessiné ses premières images, les plus lourdes.
                if (_frames < 4 || _scene.Length > 0 && GetTree().CurrentScene == null) break;
                _kept.Clear();
                GD.Print($"Chargement : {(_last - _covered) / 1000:F2} s, {_drawn} images, au plus {_longest:F0} ms sans bouger ({_where})");
                Enter(Phase.FadeOut);
                break;
            case Phase.FadeOut:
                _fade -= step / FadeOutSeconds;
                if (_fade <= 0) QueueFree();
                break;
        }
        _screen.Modulate = new Color(1, 1, 1, (float)Math.Max(0, _fade));
    }

    /// <summary>
    /// Rend la mémoire du chantier que l'on quitte. Une image reste sur la carte graphique tant qu'un objet C# la tient, même oublié :
    /// sans ce ménage, celles du Sphinx ou d'Abou Simbel (jusqu'à 200 Mo) suivaient le joueur dans les chantiers d'après.
    /// </summary>
    private static void LetGo()
    {
        SpriteBank.Release();
        HallView.Release();
        GateView.Release();
        Furniture.Release();
        Visitors.Release();
        for (int pass = 0; pass < 2; pass++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
    }

    private void Read()
    {
        if (_frames < 2) return; // l'ancienne scène a fini de partir
        if (!_requested)
        {
            _requested = true;
            LetGo();
            _files = _files.Where(f => ResourceLoader.Exists(f)).ToArray();
            foreach (var f in _files) ResourceLoader.LoadThreadedRequest(f);
            return;
        }
        float sum = 0;
        bool ready = true;
        var part = new Godot.Collections.Array();
        foreach (var f in _files)
        {
            var status = ResourceLoader.LoadThreadedGetStatus(f, part);
            if (status == ResourceLoader.ThreadLoadStatus.InProgress) { ready = false; sum += part.Count > 0 ? part[0].AsSingle() : 0; }
            else sum++;
        }
        _progress = Math.Max(_progress, ReadingShare * sum / Math.Max(1, _files.Length));
        if (!ready) return;
        // Une image refusée n'arrête rien ici : la scène la redemandera et réagira à sa façon (voir CampaignMap).
        foreach (var f in _files) if (ResourceLoader.LoadThreadedGet(f) is { } r) _kept.Add(r);
        Enter(Phase.Building);
        if (_kept.OfType<PackedScene>().FirstOrDefault(p => p.ResourcePath == _scene) is { } packed) GetTree().ChangeSceneToPacked(packed);
        else GetTree().ChangeSceneToFile(_scene);
    }

    /// <summary>Rien ne doit atteindre la scène cachée derrière.</summary>
    public override void _Input(InputEvent e)
    {
        if (e is InputEventKey or InputEventMouseButton && _phase != Phase.FadeOut) GetViewport().SetInputAsHandled();
    }
}
