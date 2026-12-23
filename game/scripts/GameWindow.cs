using Godot;

namespace Imhotep.Game;

/// <summary>
/// La fenêtre du jeu : plein écran (F11 ou Alt + Entrée, partout et à tout moment), et une fenêtre de départ qui tient dans l'écran.
///
/// Le jeu travaille en vrais pixels, quelle que soit la mise à l'échelle de Windows ; c'est <see cref="HudFrame"/> qui garde les textes lisibles.
/// Essai de tous les formats : variable IMHOTEP_TAILLES, voir <see cref="SizeTour"/>.
/// </summary>
public partial class GameWindow : Node
{
    /// <summary>En dessous, les panneaux ne tiennent plus : <see cref="HudFrame.Factor"/> est à son minimum.</summary>
    private static readonly Vector2I Smallest = new(1200, 675), Sheet = new(1600, 900);

    /// <summary>Le mode a changé, par une touche, une case cochée ou le système.</summary>
    public static event Action? Changed;
    public static bool Fullscreen { get; private set; }
    /// <summary>Fenêtre agrandie quand on n'est pas en plein écran.</summary>
    public static bool Maximized { get; private set; }

    // Fenêtre à retrouver en quittant le plein écran.
    private static Rect2I? _windowed;

    public override void _EnterTree()
    {
        ProcessMode = ProcessModeEnum.Always;
        // Avant tous les écrans : le guide, les menus et le chargement gardent les autres touches pour eux.
        GetTree().Root.WindowInput += OnInput;
        GetTree().Root.SizeChanged += Follow;
    }

    public override void _ExitTree()
    {
        GetTree().Root.WindowInput -= OnInput;
        GetTree().Root.SizeChanged -= Follow;
    }

    private static void OnInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (key.Keycode != Key.F11 && !(key.AltPressed && key.Keycode is (Key.Enter or Key.KpEnter))) return;
        SetFullscreen(!Fullscreen);
    }

    // Toujours par la fenêtre racine : réglée dans son dos par DisplayServer, elle reprend sa propre taille.
    private static Window Root => ((SceneTree)Engine.GetMainLoop()).Root;

    /// <summary>Première fenêtre : 1600 × 900 à l'échelle de l'écran, sans dépasser la place que laisse la barre des tâches.</summary>
    public static void Start(bool fullscreen, bool maximized)
    {
        if (DisplayServer.GetName() == "headless" || Root.Mode != Window.ModeEnum.Windowed) return;
        var room = DisplayServer.ScreenGetUsableRect(Root.CurrentScreen);
        var border = Root.GetSizeWithDecorations() - Root.Size;
        var most = room.Size - border;
        // Windows compte 96 points par pouce à 100 %, 144 à 150 %.
        float scale = OS.HasFeature("windows") ? Mathf.Clamp(DisplayServer.ScreenGetDpi(Root.CurrentScreen) / 96f, 1f, 3f) : 1f;
        scale = Math.Min(scale, Math.Min(most.X / (float)Sheet.X, most.Y / (float)Sheet.Y));
        var size = new Vector2I((int)(Sheet.X * scale), (int)(Sheet.Y * scale));
        Root.MinSize = Smallest.Min(most);
        var corner = Root.Position - Root.GetPositionWithDecorations();
        _windowed = new Rect2I(room.Position + (room.Size - size - border) / 2 + corner, size);
        Restore();
        Maximized = maximized;
        if (fullscreen) SetFullscreen(true);
        else if (maximized) Root.Mode = Window.ModeEnum.Maximized;
    }

    public static void SetFullscreen(bool on)
    {
        if (on == Fullscreen) return;
        if (on && Root.Mode == Window.ModeEnum.Windowed) _windowed = new Rect2I(Root.Position, Root.Size);
        Fullscreen = on;
        // « Exclusive » : sous Windows, l'autre mode laisse une ligne d'un pixel au bord de l'écran.
        Root.Mode = on ? Window.ModeEnum.ExclusiveFullscreen : Maximized ? Window.ModeEnum.Maximized : Window.ModeEnum.Windowed;
        if (!on)
        {
            Root.Borderless = false;
            if (!Maximized) Restore();
        }
        Changed?.Invoke();
    }

    /// <summary>Taille redonnée explicitement : le moteur garde sinon parfois celle de l'écran entier.</summary>
    private static void Restore()
    {
        if (_windowed is { } r) (Root.Size, Root.Position) = (r.Size, r.Position);
    }

    /// <summary>Le joueur peut aussi agrandir la fenêtre, ou le système quitter le plein écran : le réglage suit.</summary>
    private static void Follow()
    {
        var mode = Root.Mode;
        if (mode == Window.ModeEnum.Minimized) return;
        bool full = mode is Window.ModeEnum.Fullscreen or Window.ModeEnum.ExclusiveFullscreen;
        bool maximized = full ? Maximized : mode == Window.ModeEnum.Maximized;
        if (full == Fullscreen && maximized == Maximized) return;
        (Fullscreen, Maximized) = (full, maximized);
        Changed?.Invoke();
    }
}

/// <summary>
/// Contrôle des écrans : la même scène, redimensionnée en direct, et une image par format.
/// IMHOTEP_TAILLES="dossier/nom;1280x720;1920x1080" godot --path game -- (arguments habituels de l'écran voulu)
/// IMHOTEP_SCENE ouvre une scène que ces arguments n'atteignent pas (res://scenes/ValleeDesRois.tscn) ; IMHOTEP_ATTENTE allonge les 2 s de départ.
/// </summary>
public partial class SizeTour : Node
{
    public static void On(Window root)
    {
        if (OS.GetEnvironment("IMHOTEP_TAILLES") is { Length: > 0 } plan) root.CallDeferred(Node.MethodName.AddChild, new SizeTour { _plan = plan.Split(';') });
    }

    private string[] _plan = Array.Empty<string>();

    public override async void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        if (OS.GetEnvironment("IMHOTEP_SCENE") is { Length: > 0 } scene) { await Wait(0.5); GetTree().ChangeSceneToFile(scene); }
        await Wait(OS.GetEnvironment("IMHOTEP_ATTENTE") is { Length: > 0 } s ? s.ToFloat() : 2);
        while (GetTree().CurrentScene == null || GetTree().Root.HasNode("Chargement")) await Wait(0.2);
        foreach (var size in _plan.Skip(1))
        {
            var (x, y) = (size.Split('x')[0].ToInt(), size.Split('x')[1].ToInt());
            GetWindow().Size = new Vector2I(x, y);
            await Wait(1.2);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            var image = GetViewport().GetTexture().GetImage();
            image.SavePng($"{_plan[0]}_{size}.png");
            GD.Print($"Format {size} : image de {image.GetSize()}");
        }
        GetTree().Quit();
    }

    private SignalAwaiter Wait(double seconds) => ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);
}
