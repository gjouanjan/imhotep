using Godot;

namespace Imhotep.Game;

/// <summary>
/// Coupe d'un monument aux appartements souterrains. Le désert s'efface autour d'une dalle qui porte
/// le monument et son chantier toujours en marche ; les appartements apparaissent dessous, reliés par le grand puits.
/// En plongeant, la dalle disparaît et les salles viennent à leur vraie taille.
/// </summary>
public partial class CutawayView : SectionView
{
    /// <summary>Taille des appartements dans la vue en coupe, et distance sous le monument.</summary>
    private const float Small = 0.5f, Drop = 700, Thick = 54;

    private Slab _slab = null!;
    private Backdrop _backdrop = null!;
    private ShaderMaterial _cut = null!;
    private Texture2D _strata = null!;
    private Vector4 _area;

    public InteriorRenderer Interior { get; private set; } = null!;

    public override int SelectedRoom { get => Interior.SelectedRoom; set => Interior.SelectedRoom = value; }
    public override int RoomUnder(Vector2 world) => Interior.RoomAt(Interior.Transform.AffineInverse() * world);
    public override int FindRoom(string id) => Main.Sim.Config.Monument.Substructure!.Rooms.FindIndex(r => r.Id == id);
    public override Vector2 RoomCenter(int room) => Interior.RoomCenter(room);
    public override (string, string, string) Tips => ("Le monument et ses appartements, l'un au-dessus de l'autre", "Les appartements souterrains à leur vraie taille",
        "Retire la moitié avant pour voir les projets emboîtés");

    public override RoomCard Card(int r)
    {
        var sim = Main.Sim;
        var def = sim.Config.Monument.Substructure!;
        bool ramp = r == def.Rooms.Count;
        var (dug, adorned) = sim.RoomState(r);
        bool fine = !ramp && def.Rooms[r].Adorned;
        string id = ramp ? "" : def.Rooms[r].Requires;
        int k = id.Length > 0 && sim.Skills != null ? sim.Skills.Catalogue.IndexOf(id) : -1;
        string state = dug < 1 ? $"Creusement : {dug * 100:F0} % de la roche enlevée."
            : k >= 0 && !sim.Skills!.Has(k) ? $"Creusée. Pour la parer, le chantier doit d'abord maîtriser : {sim.Skills.Catalogue.Skills[k].Name}."
            : !fine ? "Creusée ; ce passage reste en roche nue."
            : adorned < 1 ? $"Creusée. Décor posé à {adorned * 100:F0} %." : "Creusée et parée.";
        return new RoomCard(ramp ? def.Entrance.Name : def.Rooms[r].Name, ramp ? def.Entrance.Text : def.Rooms[r].Text, fine ? (dug + adorned) / 2 : dug, state);
    }

    public override void Init(Main main)
    {
        base.Init(main);
        var sim = main.Sim;
        ZIndex = -40;
        Interior = new InteriorRenderer { Name = "Appartements" };
        _backdrop = new Backdrop(this);
        _strata = TombArt.Ground(3);
        _slab = new Slab { Of = this, TextureRepeat = TextureRepeatEnum.Enabled };
        AddChild(_slab);
        AddChild(Interior);
        Interior.Init(sim);
        _cut = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/dalle.gdshader") };
        Apply();
    }

    protected override (Vector2 pos, float zoom) Frame(SiteView view)
    {
        var plan = Main.Sim.Plan;
        var b = Interior.Bounds();
        Rect2 r;
        if (view == SiteView.Inside) r = b.Grow(40);
        else
        {
            r = new Rect2(Interior.Center + new Vector2(0, Drop) + (b.Position - Interior.Center) * Small, b.Size * Small);
            r = r.Expand(Interior.Center - new Vector2(0, plan.Layers * Iso.BlockLayerH + 90)).Grow(30);
        }
        return Fit(r, 0.3f, 1f);
    }

    protected override void RefreshRooms(double delta, float alpha, int gameSpeed)
    {
        if (Mix <= 0) return;
        var inv = Interior.Transform.AffineInverse();
        var seen = Main.Camera.VisibleWorldRect();
        Interior.Refresh(delta, alpha, new Rect2(inv * seen.Position, seen.Size / Interior.Scale), gameSpeed, inv * GetGlobalMousePosition());
    }

    protected override void Apply()
    {
        Visible = Mix > 0;
        float cut = Mathf.Clamp(Mix * 1.4f, 0, 1), dive = Mathf.Clamp(Mix - 1, 0, 1), above = 1 - Mathf.Clamp(dive * 2.2f, 0, 1);
        _area = SlabArea();
        Main.Cut(Mix > 0 ? _cut : null, _area, Ease(cut), above, dive >= 0.5f);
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
        _backdrop.Cover(Main.Camera.VisibleWorldRect().Grow(300));
    }

    /// <summary>Cases que garde la coupe : le monument, ses abords et la rampe tant qu'elle existe.</summary>
    private Vector4 SlabArea()
    {
        var plan = Main.Sim.Plan;
        var site = Main.Sim.Site;
        float x0 = plan.TileX0 - 3, y0 = plan.TileY0 - 6;
        for (int c = 0; c < site.RampColumns; c++)
            if (site.RampTop[c] > site.RampBase[c]) { x0 = Math.Min(x0, (site.RampMinX + c) / 2 - 2); break; }
        return new Vector4(x0, y0, plan.TileX0 + plan.TileW + 3, plan.TileY0 + plan.TileD + 2);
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
            var pit = Of.Main.Sim.Config.Monument.Substructure!.Rooms[0];
            float cx = Of.Main.Sim.Plan.TileX0 + Of.Main.Sim.Plan.TileW / 2, cy = Of.Main.Sim.Plan.TileY0 + Of.Main.Sim.Plan.TileD / 2;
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

            DrawSlabFace(this, west, south, 0.86f, Thick, Of._strata);
            DrawSlabFace(this, south, east, 0.62f, Thick, Of._strata);
        }
    }
}
