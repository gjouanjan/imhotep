using Godot;

namespace Imhotep.Game;

/// <summary>
/// Moments à voir de près : quand un travail commence, la caméra s'en approche, une légende dit ce qui se passe, puis la vue
/// revient où elle était. Le joueur reprend la main dès qu'il touche à la caméra, et peut tout couper dans les réglages.
/// Un moment déjà passé à l'ouverture du chantier ne se rejoue pas.
/// </summary>
public partial class AutoZoom : CanvasLayer
{
    /// <summary>« Begun » : le travail a commencé ; « At » : où regarder, suivi à chaque image ; « Zoom » : pour une fenêtre de 1600 × 900.</summary>
    public sealed record Shot(string Id, string Title, string Text, Func<bool> Begun, Func<Vector2> At, float Zoom, float Seconds = 9)
    {
        /// <summary>Se voit dans les appartements : c'est la vue en coupe qui conduit la caméra.</summary>
        public bool Inside { get; init; }
    }

    /// <summary>Ce que les moments ont besoin de savoir d'une scène. « Slow » : vitesse la plus forte où l'on voit encore travailler les hommes.</summary>
    public sealed record Stage(IsoCamera Camera, Func<bool> Busy, Func<int> Speed, Action<int> SetSpeed, int Slow, List<Shot> Shots, Action<bool>? Dive = null);

    private const float Travel = 1.6f, Rest = 4f;
    private Stage _stage = null!;
    private readonly HashSet<string> _done = new();
    private readonly Queue<(Shot Shot, ulong Since)> _waiting = new();
    private Shot? _now;
    private Vector2 _from, _homeAt;
    private float _zoomFrom, _homeZoom, _age, _pause;
    private int _speedBefore, _speedSet;
    private bool _leaving, _forced;
    private PanelContainer _card = null!;
    private Label _title = null!, _text = null!;

    /// <summary>Ce moment se regarde de l'intérieur.</summary>
    public bool Diving => _now is { Inside: true };

    public void Init(Stage stage, bool forced = false)
    {
        (_stage, _forced, Layer, ProcessPriority) = (stage, forced, 30, -1); // avant la scène, qui dessine ce que la caméra découvre
        foreach (var s in stage.Shots) if (s.Begun()) _done.Add(s.Id);
    }

    public override void _Ready()
    {
        var frame = HudFrame.On(this);
        _card = new PanelContainer { Theme = WoodStyle.Theme, AnchorLeft = 0.5f, AnchorRight = 0.5f, AnchorTop = 1, AnchorBottom = 1, OffsetTop = -SiteDock.Tall - 34, OffsetBottom = -SiteDock.Tall - 34, GrowHorizontal = Control.GrowDirection.Both, GrowVertical = Control.GrowDirection.Begin, Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        _card.AddThemeStyleboxOverride("panel", WoodStyle.Panel(true, 18));
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(560, 0) };
        _card.AddChild(box);
        _title = WoodStyle.Caption(box, "", 24);
        _title.HorizontalAlignment = HorizontalAlignment.Center;
        _text = TombUi.Label(box, 18, "", true);
        _text.HorizontalAlignment = HorizontalAlignment.Center;
        frame.AddChild(_card);
    }

    /// <summary>Joue ce moment tout de suite (captures).</summary>
    public void Play(string id) { if (_stage.Shots.Find(s => s.Id == id) is { } s) { _done.Add(id); Start(s); } }

    public override void _Process(double delta)
    {
        foreach (var s in _stage.Shots)
            if (!_done.Contains(s.Id) && s.Begun()) { _done.Add(s.Id); _waiting.Enqueue((s, Time.GetTicksMsec())); }
        if (_now == null)
        {
            _pause -= (float)delta;
            if (_waiting.Count == 0) return;
            if (!GameSettings.AutoZoom && !_forced) { _waiting.Clear(); return; }
            if (_pause > 0 || _stage.Busy() || _stage.Speed() == 0) return;
            var (next, since) = _waiting.Dequeue();
            if (Time.GetTicksMsec() - since < 45_000) Start(next); // trop tard : le travail est déjà loin
            return;
        }
        if (_stage.Busy()) { Release(); return; } // une décision à prendre passe avant
        _age += (float)delta;
        if (_now.Inside)
        {
            if (_age >= Travel + _now.Seconds) { _stage.Dive?.Invoke(false); Release(); }
            return;
        }
        var cam = _stage.Camera;
        float close = cam.Fitted(_now.Zoom);
        if (!_leaving)
        {
            float t = Ease(_age / Travel);
            Look(_from.Lerp(Centered(_now.At(), close), t), _zoomFrom, close, t);
            if (_age >= Travel + _now.Seconds) { _leaving = true; _age = 0; (_from, _zoomFrom) = (cam.Position, cam.Zoom.X); _card.Visible = false; RestoreSpeed(); }
            return;
        }
        float back = Ease(_age / Travel);
        Look(_from.Lerp(_homeAt, back), _zoomFrom, _homeZoom, back);
        if (_age >= Travel) End();
    }

    private void Start(Shot s)
    {
        var cam = _stage.Camera;
        (_now, _age, _leaving) = (s, 0, false);
        (_from, _homeAt) = (cam.Position, cam.Position);
        (_zoomFrom, _homeZoom) = (cam.Zoom.X, cam.TargetZoom);
        (_title.Text, _text.Text) = (s.Title, s.Text);
        _card.Visible = true;
        _speedBefore = _speedSet = _stage.Speed();
        if (_speedBefore > _stage.Slow) { _speedSet = _stage.Slow; _stage.SetSpeed(_speedSet); }
        if (s.Inside) _stage.Dive?.Invoke(true);
    }

    private void Look(Vector2 at, float zoomFrom, float zoomTo, float t)
    {
        var cam = _stage.Camera;
        float z = Mathf.Exp(Mathf.Lerp(Mathf.Log(zoomFrom), Mathf.Log(zoomTo), t));
        (cam.Position, cam.TargetZoom, cam.Zoom) = (at, z, new Vector2(z, z));
    }

    /// <summary>Le sujet au milieu de ce que les panneaux laissent voir.</summary>
    private Vector2 Centered(Vector2 at, float zoom)
    {
        var window = _stage.Camera.GetViewportRect().Size;
        return at + (window / 2 - HudFrame.Free(window).GetCenter()) / zoom;
    }

    private static float Ease(float t) => Mathf.SmoothStep(0, 1, Mathf.Clamp(t, 0, 1));

    /// <summary>Le chantier reprend son allure, sauf si le joueur l'a changée entre-temps.</summary>
    private void RestoreSpeed()
    {
        if (_speedSet != _speedBefore && _stage.Speed() == _speedSet) _stage.SetSpeed(_speedBefore);
        _speedSet = _speedBefore;
    }

    private void End() { _now = null; _pause = Rest; _card.Visible = false; }
    /// <summary>La vue reste là où elle est : le joueur, ou un autre écran, la conduit.</summary>
    private void Release() { RestoreSpeed(); End(); }

    public override void _Input(InputEvent e)
    {
        if (_now == null) return;
        bool camera = e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown or MouseButton.Middle }
            || e is InputEventKey { Pressed: true, Keycode: Key.W or Key.Z or Key.A or Key.Q or Key.S or Key.D or Key.Up or Key.Down or Key.Left or Key.Right or Key.Tab or Key.C };
        if (camera) Release();
        else if (e is InputEventKey { Pressed: true, Keycode: Key.Escape } && !_leaving)
        {
            // Échap : retour immédiat à la vue d'avant, sans ouvrir le menu.
            GetViewport().SetInputAsHandled();
            if (_now.Inside) { _stage.Dive?.Invoke(false); Release(); return; }
            (_leaving, _age, _from, _zoomFrom, _card.Visible) = (true, 0, _stage.Camera.Position, _stage.Camera.Zoom.X, false);
            RestoreSpeed();
        }
    }
}
