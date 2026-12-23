using Godot;

namespace Imhotep.Game;

/// <summary>Ce qu'une scène montre sur la mini-carte.</summary>
public interface IMiniMapScene
{
    /// <summary>Partie du monde montrée, en pixels de la scène ; adaptée aux proportions du cadre.</summary>
    Rect2 MiniMapBounds { get; }
    /// <summary>Sol, posé dans un petit monde à part ; null pour un fond uni.</summary>
    Node2D? MiniMapGround(Rect2 shown);
    /// <summary>Dessine le monument et les gens ; <paramref name="at"/> passe du monde au cadre.</summary>
    void DrawMiniMap(CanvasItem canvas, Func<Vector2, Vector2> at, float scale);
    IsoCamera MiniMapCamera { get; }
}

/// <summary>
/// Mini-carte en haut à droite, d'après le rendu de référence : vues dans la colonne de gauche, outils dessous.
/// Le rectangle blanc montre la partie visible ; cliquer ou glisser y déplace la caméra.
/// </summary>
public partial class MiniMap : CanvasLayer
{
    private const string NodeName = "MiniCarte";
    private static readonly Vector2 Map = new(196, 178);
    /// <summary>Place prise en haut à droite, barre du haut comprise.</summary>
    public const int Bottom = TopBar.Height + 226, Wide = 256;

    private readonly VBoxContainer _views;
    private readonly HBoxContainer _tools;
    private readonly View _view;
    private SubViewport? _world;
    private IMiniMapScene _scene = null!;
    private double _refresh;

    public MiniMap()
    {
        Name = NodeName;
        var panel = new PanelContainer { Theme = WoodStyle.Theme, AnchorLeft = 1, AnchorRight = 1, GrowHorizontal = Control.GrowDirection.Begin, OffsetTop = TopBar.Height - 3 };
        panel.AddThemeStyleboxOverride("panel", WoodStyle.Piece("corps_droit", 7, 7, new Vector4(9, 3, 0, 10)));
        HudFrame.On(this).AddChild(panel);
        var rows = new VBoxContainer();
        rows.AddThemeConstantOverride("separation", 6);
        panel.AddChild(rows);
        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", 5);
        rows.AddChild(top);
        _views = new VBoxContainer();
        _views.AddThemeConstantOverride("separation", 2);
        top.AddChild(_views);
        var frame = new PanelContainer();
        frame.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = WoodStyle.Border, BorderColor = new Color("3d2010"), BorderWidthLeft = 2, BorderWidthBottom = 2, ContentMarginLeft = 4, ContentMarginBottom = 4 });
        top.AddChild(frame);
        _view = new View { Host = this, CustomMinimumSize = Map, ClipContents = true, MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        frame.AddChild(_view);
        _tools = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        _tools.AddThemeConstantOverride("separation", 7);
        rows.AddChild(_tools);
    }

    public static MiniMap Of(Node scene)
    {
        if (scene.GetNodeOrNull<MiniMap>(NodeName) is { } map) return map;
        map = new MiniMap();
        scene.AddChild(map);
        return map;
    }

    /// <summary>Bouton de la colonne de gauche (vues) ; le premier est en haut.</summary>
    public Button AddView(string icon, string tip, Action pressed)
    {
        var b = Tutorial.Mark(WoodStyle.Sign(icon, tip, pressed, 28), "outil:" + icon);
        _views.AddChild(b);
        return b;
    }

    /// <summary>Bouton de la rangée du bas (outils).</summary>
    public Button AddTool(string icon, string tip, Action pressed)
    {
        var b = Tutorial.Mark(WoodStyle.Sign(icon, tip, pressed, 34), "outil:" + icon);
        _tools.AddChild(b);
        return b;
    }

    /// <summary>À rappeler quand la scène reconstruit son chantier.</summary>
    public void Init(IMiniMapScene scene)
    {
        _scene = scene;
        _world?.QueueFree();
        _world = null;
        var b = scene.MiniMapBounds;
        float k = Math.Min(Map.X / b.Size.X, Map.Y / b.Size.Y);
        _view.Reach = b;
        _view.Shown = new Rect2(b.GetCenter() - Map / k / 2, Map / k);
        if (scene.MiniMapGround(_view.Shown) is { } ground)
        {
            // Le fond n'est dessiné qu'une fois, scène finie : l'écran de chargement (Loading.Pulse) redessine pendant la construction et l'épuiserait à vide.
            var world = _world = new SubViewport { Size = (Vector2I)(Map * 2), Disable3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled };
            Callable.From(() => { if (IsInstanceValid(world)) world.RenderTargetUpdateMode = SubViewport.UpdateMode.Once; }).CallDeferred();
            _world.AddChild(ground);
            AddChild(_world);
            _world.CanvasTransform = Transform2D.Identity.Scaled(Vector2.One * 2 * k).TranslatedLocal(-_view.Shown.Position);
        }
        _view.Ground = _world?.GetTexture();
        _refresh = 0;
    }

    public override void _Process(double delta)
    {
        if (!Visible || (_refresh -= delta) > 0) return;
        _refresh = 0.25;
        _view.QueueRedraw();
    }

    private partial class View : Control
    {
        public MiniMap Host = null!;
        public Rect2 Shown;
        /// <summary>Partie demandée par la scène ; le reste, ajouté pour remplir le cadre, est voilé.</summary>
        public Rect2 Reach;
        public Texture2D? Ground;
        private bool _held;

        public override void _Draw()
        {
            var area = new Rect2(Vector2.Zero, Size);
            if (Ground != null) DrawTextureRect(Ground, area, false); else DrawRect(area, new Color("2c1d13"));
            float k = Size.X / Shown.Size.X;
            Vector2 At(Vector2 world) => (world - Shown.Position) * k;
            Host._scene.DrawMiniMap(this, At, k);
            var reach = new Rect2(At(Reach.Position), Reach.Size * k);
            var veil = new Color("2c1d13", 0.62f);
            if (reach.Position.Y > 1) { DrawRect(new Rect2(0, 0, Size.X, reach.Position.Y), veil); DrawRect(new Rect2(0, reach.End.Y, Size.X, Size.Y - reach.End.Y), veil); }
            if (reach.Position.X > 1) { DrawRect(new Rect2(0, 0, reach.Position.X, Size.Y), veil); DrawRect(new Rect2(reach.End.X, 0, Size.X - reach.End.X, Size.Y), veil); }
            var seen = Host._scene.MiniMapCamera.VisibleWorldRect();
            var r = new Rect2(At(seen.Position), seen.Size * k).Intersection(area.Grow(-2));
            if (!r.HasArea()) return;
            DrawRect(r.Grow(1), new Color("4a2a14", 0.8f), false, 1);
            DrawRect(r, new Color("fff3d6"), false, 1.6f);
        }

        public override void _GuiInput(InputEvent e)
        {
            if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } b) { _held = b.Pressed; if (_held) Go(b.Position); AcceptEvent(); }
            else if (e is InputEventMouseMotion m && _held) { Go(m.Position); AcceptEvent(); }
        }

        private void Go(Vector2 at)
        {
            var cam = Host._scene.MiniMapCamera;
            if (!cam.UserControl) return;
            cam.Position = Shown.Position + at / Size * Shown.Size;
            QueueRedraw();
        }
    }
}

/// <summary>Lieux du chantier que la mini-carte sait montrer.</summary>
public enum MainPlace { Monument, Quay }
