using Godot;

namespace Imhotep.Game;

public enum SiteView { Outside = 0, Cutaway = 1, Inside = 2 }

/// <summary>
/// Passage continu entre l'extérieur, la coupe et l'intérieur. En coupe, le désert s'efface autour d'une dalle qui porte
/// le monument et son chantier toujours en marche ; les appartements apparaissent dessous, reliés par le grand puits.
/// En plongeant, la dalle disparaît et les salles viennent à leur vraie taille.
/// </summary>
public partial class CutawayView : Node2D
{
    /// <summary>Taille des appartements dans la vue en coupe, et distance sous le monument.</summary>
    private const float Small = 0.5f, Drop = 560, Thick = 54;

    private Main _main = null!;
    private Slab _slab = null!;
    private Polygon2D _rock = null!, _clouds = null!;
    private ShaderMaterial _cut = null!;
    private Texture2D _strata = null!;
    private Vector4 _area;
    private float _mix, _from;
    private Vector2 _camFrom, _camTo, _outsidePos;
    private float _zoomFrom, _zoomTo, _outsideZoom = 0.75f, _progress = 1;

    public InteriorRenderer Interior { get; private set; } = null!;
    public SiteView View { get; private set; }
    /// <summary>De 0 (extérieur) à 2 (intérieur).</summary>
    public float Mix => _mix;
    public bool Moving => _progress < 1;

    public void Init(Main main)
    {
        _main = main;
        var sim = main.Sim;
        ZIndex = -40;
        Interior = new InteriorRenderer { Name = "Appartements" };
        _rock = new Polygon2D { Texture = TombArt.Ground(3), Color = new Color(0.30f, 0.23f, 0.21f), TextureRepeat = TextureRepeatEnum.Enabled };
        _clouds = new Polygon2D { Texture = TombArt.Clouds(), TextureScale = new Vector2(0.08f, 0.14f), TextureFilter = TextureFilterEnum.Linear, TextureRepeat = TextureRepeatEnum.Enabled };
        AddChild(_rock); AddChild(_clouds);
        _strata = TombArt.Ground(3);
        _slab = new Slab { Of = this, TextureRepeat = TextureRepeatEnum.Enabled };
        AddChild(_slab);
        AddChild(Interior);
        Interior.Init(sim);
        _cut = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/dalle.gdshader") };
        Apply();
    }

    /// <summary>Change de vue ; la caméra accompagne le mouvement.</summary>
    public void Go(SiteView view, bool instant = false)
    {
        if (view == View && !instant) return;
        var cam = _main.Camera;
        if (View == SiteView.Outside && !Moving) { _outsidePos = cam.Position; _outsideZoom = cam.TargetZoom; }
        View = view;
        _from = _mix;
        _camFrom = cam.Position; _zoomFrom = cam.Zoom.X;
        (_camTo, _zoomTo) = view == SiteView.Outside ? (_outsidePos, _outsideZoom) : Frame(view);
        _progress = instant ? 1 : 0;
        if (instant) { _mix = (int)view; cam.Position = _camTo; cam.Zoom = new Vector2(_zoomTo, _zoomTo); cam.TargetZoom = _zoomTo; Apply(); }
    }

    /// <summary>Cadrage d'une vue, en laissant sa place au panneau de droite.</summary>
    private (Vector2 pos, float zoom) Frame(SiteView view)
    {
        var plan = _main.Sim.Plan;
        var b = Interior.Bounds();
        Rect2 r;
        if (view == SiteView.Inside) r = b.Grow(40);
        else
        {
            r = new Rect2(Interior.Center + new Vector2(0, Drop) + (b.Position - Interior.Center) * Small, b.Size * Small);
            r = r.Expand(Interior.Center - new Vector2(0, plan.Layers * Iso.BlockLayerH + 90)).Grow(30);
        }
        var free = _main.GetViewportRect().Size - new Vector2(410, 30);
        float zoom = Mathf.Clamp(Math.Min(free.X / r.Size.X, free.Y / r.Size.Y), 0.3f, 1f);
        return (r.GetCenter() + new Vector2(200 / zoom, 0), zoom);
    }

    private static float Ease(float t) => t * t * (3 - 2 * t);

    public void Refresh(double delta, float alpha, int gameSpeed)
    {
        var cam = _main.Camera;
        if (Moving)
        {
            float span = Mathf.Abs((int)View - _from);
            _progress = Math.Min(1, _progress + (float)delta / Math.Max(0.5f, 1.15f * span));
            float t = Ease(_progress);
            _mix = Mathf.Lerp(_from, (int)View, t);
            cam.Position = _camFrom.Lerp(_camTo, t);
            float z = Mathf.Exp(Mathf.Lerp(Mathf.Log(_zoomFrom), Mathf.Log(_zoomTo), t));
            cam.Zoom = new Vector2(z, z);
            cam.TargetZoom = z;
        }
        Apply();
        if (_mix <= 0) return;
        var inv = Interior.Transform.AffineInverse();
        var seen = cam.VisibleWorldRect();
        Interior.Refresh(delta, alpha, new Rect2(inv * seen.Position, seen.Size / Interior.Scale), gameSpeed, inv * GetGlobalMousePosition());
    }

    private void Apply()
    {
        Visible = _mix > 0;
        float cut = Mathf.Clamp(_mix * 1.4f, 0, 1), dive = Mathf.Clamp(_mix - 1, 0, 1), above = 1 - Mathf.Clamp(dive * 2.2f, 0, 1);
        _area = SlabArea();
        _main.Cut(_mix > 0 ? _cut : null, _area, Ease(cut), above, dive >= 0.5f);
        if (!Visible) return;
        _cut.SetShaderParameter("dalle", _area);
        _cut.SetShaderParameter("coupe", Ease(cut));
        _cut.SetShaderParameter("opacite", above);

        float s = Mathf.Lerp(Small, 1, dive);
        Interior.Scale = new Vector2(s, s);
        // Pendant la plongée, le centre des salles remonte à sa place réelle.
        Interior.Position = Interior.Center * (1 - s) + new Vector2(0, Mathf.Lerp(Drop, 0, dive));
        Interior.Modulate = new Color(1, 1, 1, Ease(cut));
        Interior.Darkness = Mathf.Lerp(0.62f, 1f, dive);
        _slab.Modulate = new Color(1, 1, 1, Ease(cut) * above);
        _slab.Visible = above > 0;
        _slab.QueueRedraw();
        var v = _main.Camera.VisibleWorldRect().Grow(300);
        _rock.Polygon = _clouds.Polygon = new[] { v.Position, new Vector2(v.End.X, v.Position.Y), v.End, new Vector2(v.Position.X, v.End.Y) };
    }

    /// <summary>Cases que garde la coupe : le monument, ses abords et la rampe tant qu'elle existe.</summary>
    private Vector4 SlabArea()
    {
        var plan = _main.Sim.Plan;
        var site = _main.Sim.Site;
        float x0 = plan.TileX0 - 3, y0 = plan.TileY0 - 6;
        for (int c = 0; c < site.RampColumns; c++)
            if (site.RampTop[c] > site.RampBase[c]) { x0 = Math.Min(x0, (site.RampMinX + c) / 2 - 2); break; }
        return new Vector4(x0, y0, plan.TileX0 + plan.TileW + 3, plan.TileY0 + plan.TileD + 3);
    }

    /// <summary>Tranche de la dalle et puits qui descend jusqu'aux salles.</summary>
    private partial class Slab : Node2D
    {
        public CutawayView Of = null!;

        public override void _Draw()
        {
            var a = Of._area;
            Vector2 west = Iso.ToScreen(a.X, a.W), south = Iso.ToScreen(a.Z, a.W), east = Iso.ToScreen(a.Z, a.Y);
            // Le grand puits : de l'aplomb du monument jusqu'au sol du caveau.
            var pit = Of._main.Sim.Config.Monument.Substructure!.Rooms[0];
            float cx = Of._main.Sim.Plan.TileX0 + Of._main.Sim.Plan.TileW / 2, cy = Of._main.Sim.Plan.TileY0 + Of._main.Sim.Plan.TileD / 2;
            Vector2 At(float x, float y) => Of.Interior.Position + Iso.ToScreen(x, y) * Of.Interior.Scale;
            Vector2 l = At(cx + pit.X, cy + pit.Y + pit.Depth), r = At(cx + pit.X + pit.Width, cy + pit.Y), n = At(cx + pit.X, cy + pit.Y);
            float top = Of.Interior.Center.Y - 40;
            if (top < n.Y - 1)
            {
            Color dark = new("1c1311"), glow = new("6b4c33"), side = new("4a3527");
            DrawPolygon(new[] { new Vector2(l.X, top), new Vector2(n.X, top), n, l }, new[] { dark, dark, side, side });
            DrawPolygon(new[] { new Vector2(n.X, top), new Vector2(r.X, top), r, n }, new[] { dark, dark, glow, glow });
            foreach (var p in new[] { l, r, n }) DrawLine(new Vector2(p.X, top), p, new Color("8a6a4a", 0.7f), 3);
            for (float y = top + 60; y < n.Y; y += 46) DrawPolyline(new[] { new Vector2(l.X, y + (l.Y - n.Y)), new Vector2(n.X, y), new Vector2(r.X, y + (r.Y - n.Y)) }, new Color("8a6a4a", 0.22f), 2);
            }

            Face(west, south, 0.86f);
            Face(south, east, 0.62f);
        }

        private void Face(Vector2 p, Vector2 q, float light)
        {
            Vector2 u = new(0, Thick), lip = new(0, 9);
            Color top = new(light, light * 0.95f, light * 0.88f), low = new(light * 0.45f, light * 0.37f, light * 0.33f);
            Vector2 Uv(Vector2 v) => v / new Vector2(512, 256);
            DrawPolygon(new[] { p, q, q + u, p + u }, new[] { top, top, low, low }, new[] { Uv(p), Uv(q), Uv(q + u), Uv(p + u) }, Of._strata);
            DrawColoredPolygon(new[] { p, q, q + lip, p + lip }, new Color("dcb878").Darkened(1 - light));
            DrawLine(p + lip, q + lip, new Color("6b4a30"), 2);
            DrawLine(p + u, q + u, new Color("2a1c16"), 4);
        }
    }
}
