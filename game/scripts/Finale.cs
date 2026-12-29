using Godot;
using Imhotep.Simulation;
using Imhotep.Simulation.World;

namespace Imhotep.Game;

/// <summary>
/// La fin d'un chantier, avant le jugement du roi. Une pyramide : le soir tombe, les équipes fêtent l'ouvrage à son pied, puis la vue recule.
/// Une tombe : les lampes s'éteignent de la chambre funéraire à l'entrée, et l'équipe se retrouve dehors.
/// Une statue : les feux devant ses pattes, son visage, puis le plateau et ses pyramides au couchant.
/// Un temple : le soleil levant entre jusqu'où l'axe creusé le lui permet, puis éclaire la façade. Tout dépend du seul temps écoulé :
/// rien n'agit sur la simulation. Un clic, Entrée, Espace ou Échap passe la scène. Capture : « --finale 12 » (instant, en secondes).
/// </summary>
public partial class Finale : Node2D
{
    /// <summary>Ce que la scène prête à la fin.</summary>
    /// <param name="Busy">Un autre écran retient le joueur : la fin attend.</param>
    /// <param name="Judging">Le jugement n'est pas refermé : la lumière du soir reste.</param>
    /// <param name="ShowHud">Cache ou rend les panneaux.</param>
    /// <param name="Whole">Position et zoom qui montrent tout l'ouvrage.</param>
    /// <param name="Foot">Pied du monument, en cases du monde ; absent dans une tombe.</param>
    /// <param name="Hidden">Ce point du sol est pris ou caché par une annexe : un feu y luirait au travers.</param>
    public sealed record Stage(string Kind, string Name, string King, IsoCamera Camera, Func<Node2D> Entities, Func<bool> Complete, Func<bool> Busy, Func<bool> Judging,
        Action<bool> ShowHud, Action Calm, Func<Judgement?> Judge, Func<string> Work, Func<(Vector2 At, float Zoom)> Whole, Func<Rect2>? Foot = null, Func<Vector2, bool>? Hidden = null);

    private const float TitleSeconds = 8, DawnAfter = 5, DawnSeconds = 5;
    private Stage _stage = null!;
    private Action<float, float> _play = (_, _) => { };
    private readonly List<Node> _props = new();
    private Node2D _scene = new();
    private SiteMoments.Ending _end = null!;
    private Control? _words;
    private Label _line = null!;
    private VBoxContainer _title = null!;
    private float _age, _time, _dawn;
    private bool _seen, _lit;
    private (Vector2 At, float Zoom) _from;

    /// <summary>Vrai du début de la scène à l'ouverture du jugement.</summary>
    public bool Playing { get; private set; }
    /// <summary>La lumière du soir est encore là : on contemple, les annonces attendent.</summary>
    public bool Lit => _lit;
    /// <summary>La scène doit encore passer : le jugement attend.</summary>
    public bool Holding => Playing || !_seen && _stage.Complete();

    /// <summary>« , 24 ans de travaux », du premier jour du chantier à aujourd'hui.</summary>
    public static string Span(Simulation.Supply.SupplyState? supply) => supply == null ? "" : (int)Math.Round(supply.Days / 365.0) is var years and > 1 ? $", {years} ans de travaux" : ", un an de travaux";

    public void Init(Stage stage) => (_stage, _end) = (stage, Moments.Book.EndingFor(stage.Kind));

    /// <summary>Un chantier rouvert déjà fini ne rejoue pas sa fin.</summary>
    public void Skip() => _seen = true;

    public override void _Ready() => ZIndex = 60;

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _time += dt;
        if (Playing)
        {
            _age += dt;
            if (_age >= _end.Seconds) Finish(); else Show(_age);
            return;
        }
        if (_lit) Fade(dt);
        if (!_stage.Complete()) { _seen = false; if (_lit) Clear(); return; } // partie plus ancienne rechargée
        if (!_seen && !_stage.Busy()) Play();
    }

    /// <param name="age">Instant où commencer, pour les captures.</param>
    public void Play(float age = 0)
    {
        Clear();
        (_seen, Playing, _lit, _age, _dawn) = (true, true, true, age, 0);
        _stage.Calm();
        _stage.ShowHud(false);
        _stage.Camera.UserControl = false;
        _from = (_stage.Camera.Position, _stage.Camera.Zoom.X);
        AddChild(_scene = new Node2D());
        _play = _stage.Kind switch { SiteMoments.Tomb => LampsOut(), SiteMoments.Temple => Sunrise(), SiteMoments.Statue => Sunset(), SiteMoments.Hall => Procession(), SiteMoments.Gate => Entrance(), SiteMoments.Domain => ValleyFeast(), _ => Evening() };
        Write();
        Show(age);
    }

    private void Finish()
    {
        Show(_end.Seconds); // passée en route, la scène laisse la même vue qu'à son terme
        Playing = false;
        _words?.GetParent().QueueFree();
        _words = null;
        _stage.Camera.UserControl = true;
        _stage.ShowHud(true);
    }

    /// <summary>La lumière du soir reste jusqu'au jugement refermé, puis le jour revient.</summary>
    private void Fade(float dt)
    {
        if (!_stage.Judging()) _dawn += dt;
        if (_dawn >= DawnAfter + DawnSeconds) { Clear(); return; }
        _play(_end.Seconds, 1 - Smooth(_dawn - DawnAfter, DawnSeconds));
    }

    private void Clear()
    {
        foreach (var n in _props) if (IsInstanceValid(n)) n.QueueFree();
        _props.Clear();
        _scene.QueueFree();
        _scene = new Node2D();
        _words?.GetParent().QueueFree();
        _words = null;
        _lit = false;
        Gone();
        Gone = () => { };
    }

    /// <summary>Remet en place ce que la scène a changé chez les autres.</summary>
    private Action Gone = () => { };

    public override void _Input(InputEvent e)
    {
        if (!Playing || e is not (InputEventKey or InputEventMouseButton)) return;
        if (e is InputEventKey { Keycode: Key.F10 or Key.F11 }) return; // son et plein écran restent au joueur
        GetViewport().SetInputAsHandled();
        // La première seconde ne compte pas : un clic destiné au chantier ne doit pas faire manquer la fin.
        if (_age > 1 && e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } or InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape or Key.Enter or Key.KpEnter or Key.Space }) Finish();
    }

    private void Show(float age)
    {
        _play(age, 1);
        if (_words == null) return;
        float each = (_end.Seconds - TitleSeconds) / _end.Lines.Count;
        int k = Math.Min((int)(age / each), _end.Lines.Count - 1);
        float t = age - k * each;
        _line.Text = _stage.Kind == SiteMoments.Temple ? string.Format(_end.Lines[k], Capital(_tomb.Sim.Mornings ?? "ce matin"), Sunlit(_tomb.Sim.LitStatues)) : _end.Lines[k];
        _line.Modulate = new Color(1, 1, 1, Math.Min(Smooth(t - 0.6f, 0.9f), 1 - Smooth(t - each + 1.1f, 0.9f)));
        _title.Modulate = new Color(1, 1, 1, Smooth(age - (_end.Seconds - TitleSeconds) - 0.4f, 1.4f));
    }

    private static float Smooth(float t, float length) => Mathf.SmoothStep(0, 1, Mathf.Clamp(t / length, 0, 1));

    // ------------------------------------------------------------------ les mots

    private void Write()
    {
        var layer = new CanvasLayer { Layer = 11 };
        AddChild(layer);
        var frame = HudFrame.On(layer);
        _words = frame;
        Label Text(string text, int size, Color color, Font font)
        {
            var l = KnowledgeTheme.Label(text, size, color, font);
            l.AddThemeColorOverride("font_outline_color", new Color(0.1f, 0.05f, 0.03f, 0.9f));
            l.AddThemeConstantOverride("outline_size", size / 3);
            l.HorizontalAlignment = HorizontalAlignment.Center;
            return l;
        }
        void Put(Control c, float bottom)
        {
            (c.AnchorLeft, c.AnchorRight, c.AnchorTop, c.AnchorBottom, c.OffsetTop, c.OffsetBottom) = (0.5f, 0.5f, 1, 1, -bottom, -bottom);
            (c.GrowHorizontal, c.GrowVertical, c.MouseFilter) = (Control.GrowDirection.Both, Control.GrowDirection.Begin, Control.MouseFilterEnum.Ignore);
            frame.AddChild(c);
        }
        Put(_line = Text("", 27, KnowledgeTheme.PapyrusLight, KnowledgeTheme.ItalicFont), 84);
        _title = new VBoxContainer();
        _title.AddThemeConstantOverride("separation", 2);
        _title.AddChild(Text(_stage.Name, 46, new Color("f3c969"), KnowledgeTheme.TitleFont));
        string year = _stage.Judge() is not { } j ? "Chantier achevé" : j.Successor.Length > 0 ? $"Ouvrage achevé en l'an {j.SuccessorYear} de {j.Successor}, commencé pour {_stage.King}" : $"Ouvrage achevé en l'an {j.Year} du règne";
        _title.AddChild(Text(year, 25, KnowledgeTheme.PapyrusLight, KnowledgeTheme.BoldFont));
        _title.AddChild(Text(_stage.Work(), 21, KnowledgeTheme.PapyrusLight, KnowledgeTheme.ItalicFont));
        Put(_title, 64);
        var pass = Text("Passer : Échap ou clic", 16, new Color(KnowledgeTheme.PapyrusLight, 0.7f), KnowledgeTheme.ItalicFont);
        (pass.AnchorLeft, pass.AnchorRight, pass.OffsetTop, pass.OffsetRight, pass.GrowHorizontal, pass.MouseFilter) = (1, 1, 18, -24, Control.GrowDirection.Begin, Control.MouseFilterEnum.Ignore);
        frame.AddChild(pass);
    }

    // ------------------------------------------------------------------ la caméra et la lumière

    /// <summary>Une vue du parcours. Le zoom suit une échelle régulière à l'œil : le même temps pour doubler, de près ou de loin.</summary>
    private void Look((Vector2 At, float Zoom) a, (Vector2 At, float Zoom) b, float t)
    {
        float zoom = a.Zoom * Mathf.Pow(b.Zoom / a.Zoom, t);
        // Ce que l'on quitte et ce que l'on rejoint glissent à la même allure sur l'écran.
        float way = Mathf.Abs(b.Zoom / a.Zoom - 1) < 0.02f ? t : (1 / zoom - 1 / a.Zoom) / (1 / b.Zoom - 1 / a.Zoom);
        var camera = _stage.Camera;
        camera.Position = a.At.Lerp(b.At, way);
        camera.TargetZoom = zoom;
        camera.Zoom = new Vector2(zoom, zoom);
    }

    private T Prop<T>(T node, Node? parent = null) where T : Node
    {
        (parent ?? _scene).AddChild(node);
        _props.Add(node);
        return node;
    }

    private (Polygon2D Veil, ShaderMaterial Material) Veil(string shader)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>($"res://shaders/{shader}.gdshader") };
        return (Prop(new Polygon2D { Material = material }), material);
    }

    private void Cover(params Polygon2D[] veils)
    {
        var r = _stage.Camera.VisibleWorldRect().Grow(600);
        foreach (var v in veils) v.Polygon = new[] { r.Position, new Vector2(r.End.X, r.Position.Y), r.End, new Vector2(r.Position.X, r.End.Y) };
    }

    /// <summary>Des hommes autour d'un feu : on mange, on parle, on lève les bras. « place » donne le point au sol et la hauteur d'un homme.</summary>
    private Action<float, float> Gathering(Vector2 fire, int men, float ring, int seed, Func<Vector2, (Vector2 Ground, float Lift)> place)
    {
        // Devant une tombe que l'on vient de fermer, personne ne lève les bras.
        string[] doing = _stage.Kind == SiteMoments.Tomb ? new[] { "ouvrier_eat", "peintre_stand", "contremaitre_stand", "ouvrier_idle", "tailleur_stand", "ouvrier_eat", "sculpteur_stand" }
            : new[] { "ouvrier_celebrate", "ouvrier_eat", "ouvrier_idle", "ouvrier_celebrate", "ouvrier_eat", "contremaitre_stand", "ouvrier_celebrate", "porteur_stand" };
        var add = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        var (ground, high) = place(fire);
        var glow = Prop(new Sprite2D { Texture = TombArt.Glow(), Material = add, Position = ground - new Vector2(0, high), Scale = Vector2.One * Mathf.Max(0.6f, 2.6f * Iso.Figure) });
        var frames = SpriteBank.Frames("fx_campfire");
        var flame = Prop(SpriteBank.NewSprite("fx_campfire_0", ground), _stage.Entities());
        flame.Scale = Vector2.One * Scenery.SizeOf("fx_campfire") * 1.5f;
        var folk = Enumerable.Range(0, men).Select(k =>
        {
            float turn = (k + 0.35f * Mathf.Sin(seed * 3.7f + k * 5.1f)) / men * Mathf.Tau, far = ring * (1 + 0.45f * (k * 7 + seed) % 1f + (k % 3) * 0.3f);
            var way = new Vector2(Mathf.Cos(turn), Mathf.Sin(turn));
            var (at, lift) = place(fire + way * far);
            var clip = SpriteBank.Clip(doing[(k * 3 + seed) % doing.Length]);
            bool cheers = doing[(k * 3 + seed) % doing.Length] == "ouvrier_celebrate";
            var s = Prop(SpriteBank.NewSprite(), _stage.Entities());
            s.Position = at;
            if (cheers) s.Scale *= 0.84f; // ce dessin a une plus grosse tête que les autres : à côté d'eux, il paraîtrait géant
            return (Sprite: s, Clip: clip, Dir: Clip.Direction(-way.X, -way.Y), Lift: lift, Phase: k * 1.7f + seed);
        }).ToList();
        float size = glow.Scale.X;
        return (shown, spread) => // « spread » : de loin, la lueur s'étale pour rester visible
        {
            glow.Scale = Vector2.One * size * spread;
            glow.Modulate = new Color(1, 0.72f, 0.42f, shown * (0.62f + 0.07f * Mathf.Sin(_time * 9 + seed)));
            flame.Modulate = new Color(1, 1, 1, shown);
            SpriteBank.Show(flame, frames[(int)(_time * 8 + seed) % frames.Length], false, high);
            foreach (var f in folk)
            {
                f.Sprite.Modulate = new Color(1, 1, 1, shown);
                SpriteBank.Show(f.Sprite, f.Clip.Frame(f.Dir, (int)(_time * 5 + f.Phase) % f.Clip.Length), Clip.Mirrored(f.Dir), f.Lift);
            }
        };
    }

    // ------------------------------------------------------------------ une pyramide

    private Action<float, float> Evening()
    {
        var (veil, dusk) = Veil("couchant");
        var (halo, glow) = Veil("lueur");
        var foot = _stage.Foot!();
        // Les feux longent les deux faces que l'on voit, au sud et à l'est.
        var fires = new List<Vector2>();
        int along = Math.Clamp((int)(foot.Size.X / 1.6f), 5, 14);
        for (int k = 0; k < along; k++) fires.Add(new Vector2(foot.Position.X + foot.Size.X * (k + 0.5f) / along, foot.End.Y + 1.5f + 0.5f * Mathf.Sin(k * 2.3f)));
        for (int k = 0; k < along; k++) fires.Add(new Vector2(foot.End.X + 1.5f + 0.5f * Mathf.Sin(k * 1.9f + 1), foot.Position.Y + foot.Size.Y * (k + 0.5f) / along));
        // La caméra suit la face sud ; seuls les feux de l'est peuvent disparaître derrière une annexe.
        if (_stage.Hidden is { } hidden) for (int k = fires.Count - 1; k >= along; k--) if (hidden(fires[k])) fires.RemoveAt(k);
        var groups = fires.Select((f, k) => Gathering(f, 11, 0.6f * Iso.Figure * 1.6f, k, p => (Iso.ToScreen(p.X, p.Y), 0))).ToList();
        // On commence près des hommes, assez pour voir leurs gestes, et l'on suit la face sud jusqu'à l'arête.
        float near = Math.Min(_stage.Camera.Fitted(0.72f / Iso.Figure), IsoCamera.Nearest * 1.2f);
        var first = (At: Iso.ToScreen(fires[along / 2].X, fires[along / 2].Y) - new Vector2(0, 24 * Iso.Figure), Zoom: near);
        var second = (At: Iso.ToScreen(fires[along - 1].X, fires[along - 1].Y) - new Vector2(0, 24 * Iso.Figure), Zoom: near * 0.8f);
        var whole = _stage.Whole();
        float total = _end.Seconds, reveal = total - TitleSeconds;
        return (age, shown) =>
        {
            if (Playing)
            {
                if (age < 3) Look(_from, first, Smooth(age, 3));
                else if (age < 10) Look(first, second, Smooth(age - 3, 7));
                else Look(second, whole, Smooth(age - 10, reveal + 1.5f - 10));
            }
            Cover(veil, halo);
            float soir = Mathf.Lerp(0.38f, 0.97f, Smooth(age - 3, total - 3)) * Smooth(age, 2.5f) * shown;
            dusk.SetShaderParameter("soir", soir);
            glow.SetShaderParameter("force", 0.75f * Mathf.Exp(-Mathf.Pow((soir - 0.6f) / 0.28f, 2)) * shown);
            for (int k = 0; k < groups.Count; k++) groups[k](shown * Smooth(age - 0.4f, 1.5f), 1 + 1.6f * Smooth(age - 11, 8));
        };
    }

    // ------------------------------------------------------------------ une tombe

    private TombScene _tomb = null!;
    public void InTomb(TombScene tomb) => _tomb = tomb;

    private Action<float, float> LampsOut()
    {
        const int most = 48; // MAX de lampes.gdshader
        var (sim, view) = (_tomb.Sim, _tomb.View);
        var plan = sim.Plan;
        var (veil, night) = Veil("lampes");
        // Le chemin du cortège funèbre donne l'ordre des salles ; on le remonte.
        float length = sim.ProcessionPos;
        Vector2 At(float p) { var (x, y) = sim.ProcessionPoint(Mathf.Clamp(p, 0, length)); return Iso.ToScreen(x, y) + new Vector2(0, sim.DepthAt(x, y) * TombRenderer.DepthPx); }
        var path = Enumerable.Range(0, (int)length + 1).Select(p => At(p)).ToArray();
        float Rank(Vector2 p) => Enumerable.Range(0, path.Length).MinBy(k => path[k].DistanceSquaredTo(p));
        var ranks = Enumerable.Range(0, plan.RoomCells.Length).Select(r => Rank(view.RoomCenter(r))).ToArray();
        ranks[plan.BurialRoom] = length; // la chambre funéraire s'éteint la première
        float front = float.MaxValue, lit = 1;
        // Une salle s'éteint sur deux mètres de marche.
        float Light(int room) => Math.Max(1 - lit, Mathf.Clamp((front - ranks[room]) / 2f + 1, 0, 1));
        view.Lit = Light;
        _tomb.HideFolk((x, y, _) => plan.CellAt[(int)y * plan.Width + (int)x] is var c and >= 0 && Light(plan.Cells[c].Room) < 0.5f);
        Gone = () => { view.Lit = null; _tomb.HideFolk(null); };

        var apron = plan.Apron.Select(view.CellCenter).ToArray();
        var door = apron.Aggregate((a, b) => a + b) / apron.Length;
        float wide = apron.Max(p => p.DistanceTo(door));
        var gate = view.CellCenter(plan.Cells[plan.RoomCells[0][0]].Cell); // haut de la descente
        // Entre l'abri et l'escalier, là où le parvis est dégagé.
        var spot = plan.Apron.Select(c => new Vector2(c % plan.Width + 0.5f, c / plan.Width + 0.5f)).MinBy(p => Iso.ToScreen(p.X, p.Y).DistanceSquaredTo(door.Lerp(gate, 0.55f)));
        var team = Gathering(spot, 7, 1.5f, 3, p => (Iso.ToScreen(p.X, p.Y), 0));
        var whole = _stage.Whole();
        float close = Math.Max(whole.Zoom, _stage.Camera.Fitted(0.62f)), total = _end.Seconds, reveal = total - TitleSeconds, walk = reveal - 8;
        var burial = view.RoomCenter(plan.BurialRoom);
        return (age, shown) =>
        {
            float gone = Mathf.Clamp((age - 3) / walk, 0, 1);
            (front, lit) = (length + 1 - gone * (length + 4), shown * Smooth(age, 1));
            if (Playing)
            {
                var here = (At: age < 3 ? burial : At(front).Lerp(burial, 1 - Smooth(age - 3, 2)), Zoom: close);
                if (age < 3) Look(_from, here, Smooth(age, 3));
                else if (gone < 1) Look(here, here, 0);
                else Look((At(-3), close), (door, close), Smooth(age - 3 - walk, 2));
                if (age > reveal - 0.5f) Look((door, close), whole, Smooth(age - reveal + 0.5f, 4.5f));
            }
            Cover(veil);
            var lamps = view.Lamps.Select(l => (l.At, Light: Light(l.Room))).Where(l => l.Light > 0.02f).OrderBy(l => l.At.DistanceSquaredTo(_stage.Camera.Position)).Take(most - 1)
                .Select(l => new Vector3(l.At.X, l.At.Y, 430 * l.Light)).Prepend(new Vector3(door.X, door.Y, wide * 2.4f)).ToList();
            int count = lamps.Count;
            while (lamps.Count < most) lamps.Add(Vector3.Zero);
            night.SetShaderParameter("lampes", lamps.ToArray());
            night.SetShaderParameter("nombre", count);
            night.SetShaderParameter("temps", _time);
            night.SetShaderParameter("penombre", Smooth(age, 2.5f) * shown);
            team(shown * Smooth(age - 1, 2), 1);
        };
    }

    // ------------------------------------------------------------------ une statue

    private Action<float, float> Sunset()
    {
        var (veil, dusk) = Veil("couchant");
        var (halo, glow) = Veil("lueur");
        var lion = _tomb.View.Statue!;
        var foot = new Vector2(_tomb.Sim.Plan.FacadeAt.X, _tomb.Sim.Plan.FacadeAt.Y);
        // Les équipes se retrouvent sur l'esplanade du sud et devant les pattes.
        var fires = new[] { (-24f, 24f), (-13f, 26f), (-2f, 24.5f), (8f, 26.5f), (18f, 24f), (28f, 26f), (37f, 22.5f), (42f, 12f), (41f, 2f), (42f, -7f) };
        var groups = fires.Select((f, k) => Gathering(foot + new Vector2(f.Item1, f.Item2), 9, 1.7f, k, p => (Iso.ToScreen(p.X, p.Y), 0))).ToList();
        float near = _stage.Camera.Fitted(0.62f), total = _end.Seconds, reveal = total - TitleSeconds;
        var first = (At: lion.At(8, 26, 1), Zoom: near);
        var face = (At: lion.At(17, 0, 13), Zoom: near * 0.62f);
        var whole = _stage.Whole();
        return (age, shown) =>
        {
            if (Playing)
            {
                if (age < 3) Look(_from, first, Smooth(age, 3));
                else if (age < 9) Look(first, face, Smooth(age - 4.5f, 4.5f));
                else if (age < 12) Look(face, face, 0);
                else Look(face, whole, Smooth(age - 12, reveal + 2 - 12));
            }
            Cover(veil, halo);
            float soir = Mathf.Lerp(0.34f, 0.86f, Smooth(age - 3, total - 3)) * Smooth(age, 2.5f) * shown;
            dusk.SetShaderParameter("soir", soir);
            glow.SetShaderParameter("force", 0.75f * Mathf.Exp(-Mathf.Pow((soir - 0.6f) / 0.28f, 2)) * shown);
            for (int k = 0; k < groups.Count; k++) groups[k](shown * Smooth(age - 0.4f, 1.5f), 1 + 1.4f * Smooth(age - 12, 6));
        };
    }

    // ------------------------------------------------------------------ une salle à colonnes

    /// <summary>La barque d'Amon suit la nef dans la lumière des fenêtres hautes ; puis le temple entier, au soir, devant ses pylônes.</summary>
    private Action<float, float> Procession()
    {
        var (veil, dusk) = Veil("couchant");
        var hall = _tomb.View.Hall!;
        var foot = new Vector2(_tomb.Sim.Plan.FacadeAt.X, _tomb.Sim.Plan.FacadeAt.Y);
        var before = hall.Look;
        _tomb.ShowHall(HallLook.Nave);
        Gone = () => { _tomb.HideBarque = false; _tomb.ShowHall(before); };
        _tomb.HideBarque = true;
        var god = Prop(new Sprite2D { TextureFilter = TextureFilterEnum.LinearWithMipmaps });
        FacadeView.Show(god, "barque_y");
        var men = Enumerable.Range(0, 8).Select(_ => Prop(SpriteBank.NewSprite())).ToArray();
        var walk = SpriteBank.Clip("tireur_pull");
        var add = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        float shine = 0;
        var light = Prop(new Beam { Material = add, ZIndex = 3 });
        light.Paint = d =>
        {
            // Une lame de jour par fenêtre, de la claustra du nord au dallage de la nef.
            for (int k = 0; k < 7; k++)
            {
                float y = -3.6f - 5.6f * k, force = shine * (0.10f + 0.03f * Mathf.Sin(_time * 0.7f + k * 1.7f));
                Vector2 A(float x, float dy, float z) => hall.At(x, y + dy, z);
                Color high = new(1, 0.9f, 0.62f, force * 1.7f), low = new(1, 0.82f, 0.5f, force * 0.4f);
                d.DrawPolygon(new[] { A(-11.6f, 1.2f, 22), A(-11.6f, -1.2f, 22), A(2.6f, -2.6f, 0), A(2.6f, 0.4f, 0) }, new[] { high, high, low, low });
                d.DrawPolygon(new[] { A(-2.2f, 0.5f, 0), A(-2.2f, -2.5f, 0), A(3.4f, -3.0f, 0), A(3.4f, 0.6f, 0) }, new[] { low, low, new Color(1, 0.86f, 0.55f, force * 2.2f), new Color(1, 0.86f, 0.55f, force * 2.2f) });
            }
        };
        var fires = new[] { (-26f, 26f), (-15f, 28f), (-9f, 42f), (9f, 42f), (15f, 28f), (26f, 27f), (37f, 29f), (48f, 27f), (-37f, 28f), (-20f, 40f), (21f, 41f) };
        var groups = fires.Select((f, k) => Gathering(foot + new Vector2(f.Item1, f.Item2), 9, 1.7f, k, p => (Iso.ToScreen(p.X, p.Y), 0))).ToList();
        float total = _end.Seconds, reveal = total - TitleSeconds - 3;
        var whole = _stage.Whole();
        float near = Math.Max(whole.Zoom * 2.1f, _stage.Camera.Fitted(0.24f));
        return (age, shown) =>
        {
            bool outside = age >= reveal;
            if (Playing && (hall.Look == HallLook.Outside) != outside) _tomb.ShowHall(outside ? HallLook.Outside : HallLook.Nave);
            shine = Smooth(age - 3, 4) * (1 - Smooth(age - reveal + 0.8f, 0.8f)) * shown;
            light.QueueRedraw();
            float y = Mathf.Lerp(9, -41, Mathf.Clamp((age - 2) / (reveal - 1), 0, 1));
            god.Visible = !outside;
            god.Position = Iso.ToScreen(foot.X, foot.Y + y);
            for (int k = 0; k < men.Length; k++)
            {
                float back = -3.6f - k / 2 * 1.2f, x = k % 2 == 0 ? -0.6f : 0.6f;
                men[k].Visible = !outside;
                men[k].Position = Iso.ToScreen(foot.X + x, foot.Y + y + back);
                int dir = Clip.Direction(0, -1);
                SpriteBank.Show(men[k], walk.Frame(dir, (int)(age * 7 + k) % walk.Length), Clip.Mirrored(dir));
            }
            if (Playing)
            {
                var gate = (At: hall.At(0, -6, 6), Zoom: near);
                var god2 = (At: hall.At(0, y - 6, 6), Zoom: near);
                if (age < 4) Look(_from, gate, Smooth(age, 4));
                else if (!outside) Look(gate, god2, Smooth(age - 4, 4));
                else Look((hall.At(0, 6, 12), near * 0.8f), whole, Smooth(age - reveal, 6));
            }
            Cover(veil);
            dusk.SetShaderParameter("soir", (outside ? 0.62f * Smooth(age - reveal + 1, 5) + 0.12f : 0.12f * Smooth(age, 3)) * shown);
            for (int k = 0; k < groups.Count; k++) groups[k](shown * (outside ? Smooth(age - reveal, 1.5f) : 0), 1 + 1.4f * Smooth(age - reveal - 1, 5));
        };
    }

    // ------------------------------------------------------------------ l'entrée d'un temple

    /// <summary>La barque d'Amon vient de l'allée du nord, passe entre les obélisques et les colosses, et disparaît sous la porte ; puis le temple au soir.</summary>
    private Action<float, float> Entrance()
    {
        var (veil, dusk) = Veil("couchant");
        var gate = _tomb.View.Gate!;
        var foot = new Vector2(_tomb.Sim.Plan.FacadeAt.X, _tomb.Sim.Plan.FacadeAt.Y);
        var before = gate.Look;
        _tomb.ShowGate(GateLook.Front);
        Gone = () => { _tomb.HideBarque = false; _tomb.ShowGate(before); };
        _tomb.HideBarque = true;
        var god = Prop(new Sprite2D { TextureFilter = TextureFilterEnum.LinearWithMipmaps });
        FacadeView.Show(god, "barque_y");
        var men = Enumerable.Range(0, 8).Select(_ => Prop(SpriteBank.NewSprite())).ToArray();
        var walk = SpriteBank.Clip("tireur_pull");
        // La foule borde l'allée des deux côtés, hors du passage.
        var fires = new[] { (-20f, 25f), (20f, 25f), (-31f, 30f), (31f, 30f), (-17f, 38f), (18f, 38f), (-43f, 26f), (44f, 27f), (-55f, 31f), (57f, 32f) };
        var groups = fires.Select((f, k) => Gathering(foot + new Vector2(f.Item1, f.Item2), 9, 1.7f, k, p => (Iso.ToScreen(p.X, p.Y), 0))).ToList();
        float reveal = _end.Seconds - TitleSeconds - 3;
        var whole = _stage.Whole();
        float near = Math.Max(whole.Zoom * 1.7f, _stage.Camera.Fitted(0.2f));
        return (age, shown) =>
        {
            float y = Mathf.Lerp(44, -5, Mathf.Clamp((age - 1) / (reveal - 1), 0, 1));
            god.Visible = y > -0.5f;                    // l'ombre de la porte la prend
            god.Position = Iso.ToScreen(foot.X, foot.Y + y);
            for (int k = 0; k < men.Length; k++)
            {
                float back = -3.6f - k / 2 * 1.2f, x = k % 2 == 0 ? -0.6f : 0.6f;
                men[k].Visible = y + back > -0.5f;
                men[k].Position = Iso.ToScreen(foot.X + x, foot.Y + y + back);
                int dir = Clip.Direction(0, -1);
                SpriteBank.Show(men[k], walk.Frame(dir, (int)(age * 7 + k) % walk.Length), Clip.Mirrored(dir));
            }
            if (Playing)
            {
                var follow = (At: gate.At(0, y * 0.75f + 2, 8), Zoom: near);
                if (age < 4) Look(_from, follow, Smooth(age, 4));
                else if (age < reveal) Look(follow, follow, 1);
                else Look((gate.At(0, -1.75f, 8), near), whole, Smooth(age - reveal, 6));
            }
            Cover(veil);
            dusk.SetShaderParameter("soir", (0.14f * Smooth(age, 3) + 0.48f * Smooth(age - reveal + 4, 8)) * shown);
            for (int k = 0; k < groups.Count; k++) groups[k](shown * Smooth(age - 0.4f, 1.5f), 1 + 1.4f * Smooth(age - reveal - 1, 5));
        };
    }

    // ------------------------------------------------------------------ le Ramesséum

    /// <summary>La Belle Fête de la Vallée : la barque d'Amon remonte du canal, passe le pylône et s'arrête dans la cour, aux pieds du géant ; puis le domaine au soir.</summary>
    private Action<float, float> ValleyFeast()
    {
        var (veil, dusk) = Veil("couchant");
        var gate = _tomb.View.Gate!;
        var foot = new Vector2(_tomb.Sim.Plan.FacadeAt.X, _tomb.Sim.Plan.FacadeAt.Y);
        var before = gate.Look;
        _tomb.ShowGate(GateLook.Front);
        Gone = () => { _tomb.HideBarque = false; _tomb.ShowGate(before); };
        _tomb.HideBarque = true;
        var god = Prop(new Sprite2D { TextureFilter = TextureFilterEnum.LinearWithMipmaps });
        FacadeView.Show(god, "barque_y");
        var men = Enumerable.Range(0, 8).Select(_ => Prop(SpriteBank.NewSprite())).ToArray();
        var walk = SpriteBank.Clip("tireur_pull");
        var fires = new[] { (-9f, 16f), (9f, 17f), (-12f, 29f), (12f, 30f), (-23f, 14f), (24f, 15f), (-38f, 20f), (40f, 12f), (-55f, 26f), (52f, 26f) };
        var groups = fires.Select((f, k) => Gathering(foot + new Vector2(f.Item1, f.Item2), 9, 1.7f, k, p => (Iso.ToScreen(p.X, p.Y), 0))).ToList();
        float reveal = _end.Seconds - TitleSeconds - 3, enter = reveal * 0.56f;
        const float first = -38, last = -48; // dans la cour, au-delà de ce que le pylône cache
        var whole = _stage.Whole();
        float near = Math.Max(whole.Zoom * 2.1f, _stage.Camera.Fitted(0.24f));
        return (age, shown) =>
        {
            bool inside = age >= enter;
            float y = inside ? Mathf.Lerp(first, last, Smooth(age - enter - 1, reveal - enter - 2)) : Mathf.Lerp(36, -6, Mathf.Clamp((age - 1) / (enter - 2), 0, 1));
            float light = inside ? Smooth(age - enter, 1.6f) : 1;
            bool Seen(float at) => inside ? at < -36 : at > -0.5f;
            god.Visible = Seen(y);
            god.Modulate = new Color(1, 1, 1, light);
            god.Position = Iso.ToScreen(foot.X, foot.Y + y);
            for (int k = 0; k < men.Length; k++)
            {
                float back = -3.6f - k / 2 * 1.2f, x = k % 2 == 0 ? -0.6f : 0.6f;
                men[k].Visible = Seen(y + back) && y + back > -52.5f;
                men[k].Modulate = new Color(1, 1, 1, light);
                men[k].Position = Iso.ToScreen(foot.X + x, foot.Y + y + back);
                int dir = Clip.Direction(0, -1);
                bool halted = inside && age > reveal - 1.2f;
                SpriteBank.Show(men[k], walk.Frame(dir, halted ? 0 : (int)(age * 7 + k) % walk.Length), Clip.Mirrored(dir));
            }
            if (Playing)
            {
                var court = (At: gate.At(-6, -44, 6), Zoom: near * 1.15f);
                if (age < 4) Look(_from, (gate.At(0, y * 0.75f + 2, 6), near), Smooth(age, 4));
                else if (age < enter - 1.5f) { var follow = (At: gate.At(0, Math.Max(0, y * 0.75f + 2), 6), Zoom: near); Look(follow, follow, 1); }
                else if (age < reveal) Look((gate.At(0, 0, 6), near), court, Smooth(age - enter + 1.5f, 3.5f));
                else Look(court, whole, Smooth(age - reveal, 6));
            }
            Cover(veil);
            dusk.SetShaderParameter("soir", (0.14f * Smooth(age, 3) + 0.48f * Smooth(age - reveal + 4, 8)) * shown);
            for (int k = 0; k < groups.Count; k++) groups[k](shown * Smooth(age - 0.4f, 1.5f), 1 + 1.4f * Smooth(age - reveal - 1, 5));
        };
    }

    // ------------------------------------------------------------------ un temple

    private static string Capital(string s) => char.ToUpper(s[0]) + s[1..];
    private static string Sunlit(int statues) => statues switch
    {
        3 => "Amon, Ramsès et Rê s'éclairent. Ptah reste dans l'ombre, où est sa place.",
        2 => "Deux dieux s'éclairent. Le rayon frôle le troisième et glisse sur le mur.",
        1 => "Un seul dieu reçoit le jour. L'axe a dévié, quelque part sous la montagne.",
        _ => "Le rayon se perd contre une porte. Dans le sanctuaire, il fait encore nuit.",
    };

    /// <summary>Bandes de lumière au sol, refaites à chaque image.</summary>
    private sealed partial class Beam : Node2D
    {
        public Action<Beam> Paint = _ => { };
        public override void _Draw() => Paint(this);
    }

    private Action<float, float> Sunrise()
    {
        const int most = 48; // MAX de lampes.gdshader
        var (sim, view) = (_tomb.Sim, _tomb.View);
        var plan = sim.Plan;
        var front = view.Facade!;
        _tomb.ShowInside(false);
        var whole = _stage.Whole();
        _tomb.ShowInside(true);
        if (_age > 1) front.Jump(); // capture prise en cours de scène
        bool outside = false;
        _tomb.HideFolk((_, _, _) => !outside);
        Gone = () => _tomb.HideFolk(null);

        var (veil, night) = Veil("lampes");
        var (sky, dawn) = Veil("couchant");
        var add = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        // Le rayon suit l'axe, du parvis au mur du fond ; son bord se décale quand l'axe creusé dévie, et une porte finit par l'arrêter.
        int lit = sim.LitStatues, side = sim.AxisDrift >= 0 ? 1 : -1;
        float deep = plan.RoomCells[plan.BurialRoom].Min(k => plan.Cells[k].Y) + 0.9f, start = plan.FacadeAt.Y + 13, sill = plan.RoomCells[plan.BurialRoom].Max(k => plan.Cells[k].Y) + 1.4f;
        float end = lit == 0 ? sill : deep, veer = lit switch { 3 => 0, 2 => 0.5f, 1 => 0.95f, _ => 1.3f } * side;
        float axis = plan.FacadeAt.X;
        float X(float y) => axis + veer * Mathf.Clamp((start - y) / (start - deep), 0, 1);
        // Ptah est au sud, à gauche de qui entre ; puis Amon, le roi et Rê-Horakhty.
        int[] gods = (lit, side) switch { (3, _) => new[] { 1, 2, 3 }, (2, 1) => new[] { 2, 3 }, (2, _) => new[] { 1, 2 }, (1, 1) => new[] { 3 }, (1, _) => new[] { 1 }, _ => Array.Empty<int>() };
        var halos = gods.Select(g => Prop(new Sprite2D { Texture = TombArt.Glow(), Material = add, Position = Iso.ToScreen(axis + (g - 1.5f) * 1.15f, deep) - new Vector2(0, 1.2f * TombRenderer.DepthPx), Scale = new Vector2(0.85f, 1.35f) })).ToList();
        float reach = start;
        float shine = 0;
        var beam = Prop(new Beam { Material = add });
        beam.Paint = d =>
        {
            if (shine <= 0.01f || start - reach < 0.2f) return;
            // Trois nappes, de la plus large à la plus vive : le bord du rayon reste doux.
            foreach (var (half, force) in new[] { (1.5f, 0.10f), (1.1f, 0.14f), (0.65f, 0.18f) })
            {
                var far = new Color(1, 0.78f, 0.42f, force * shine);
                var near = new Color(1, 0.86f, 0.55f, force * 1.5f * shine);
                d.DrawPolygon(new[] { Iso.ToScreen(X(start) - half, start), Iso.ToScreen(X(start) + half, start), Iso.ToScreen(X(reach) + half, reach), Iso.ToScreen(X(reach) - half, reach) }, new[] { near, near, far, far });
            }
        };
        float zoom = Math.Max(whole.Zoom, _stage.Camera.Fitted(0.5f)), total = _end.Seconds, reveal = total - TitleSeconds - 2, enter = 6, walk = reveal - enter - 6;
        Vector2 On(float y) => Iso.ToScreen(axis, y);
        var gate = plan.FacadeAt.Y + 2;
        return (age, shown) =>
        {
            float gone = Smooth(age - enter, walk);
            reach = Mathf.Lerp(start, end, gone);
            outside = age >= reveal;
            shine = Smooth(age - enter + 1, 2) * (1 - Smooth(age - reveal + 0.6f, 1.2f)) * shown;
            beam.QueueRedraw();
            if (front.Cut == outside && Playing) _tomb.ShowInside(!outside);
            if (Playing)
            {
                var sanctuary = (At: On(deep + 2) - new Vector2(0, 60), Zoom: zoom * 1.35f);
                var door = (At: On(gate), Zoom: zoom);
                if (age < 3) Look(_from, sanctuary, Smooth(age, 3));
                else if (age < enter + 0.5f) Look(sanctuary, door, Smooth(age - 3, enter - 2.5f));
                else if (!outside) Look(door, sanctuary, Smooth(age - enter - 0.5f, walk + 1));
                else Look(sanctuary, whole, Smooth(age - reveal, 6));
            }
            Cover(veil, sky);
            for (int k = 0; k < halos.Count; k++) halos[k].Modulate = new Color(1, 0.82f, 0.5f, 0.8f * shine * Smooth(age - enter - walk + 0.4f - k * 0.9f, 1.6f));
            // La lumière rend ses couleurs à ce qu'elle touche ; au fond, une seule lampe veille devant les dieux.
            var lamps = new List<Vector3> { new(On(deep + 3).X, On(deep + 3).Y, 300) };
            for (float y = start; y > reach && lamps.Count < most; y -= 1.6f) lamps.Add(new Vector3(Iso.ToScreen(X(y), y).X, Iso.ToScreen(X(y), y).Y, 330 * Mathf.Sqrt(shine)));
            int count = lamps.Count;
            while (lamps.Count < most) lamps.Add(Vector3.Zero);
            night.SetShaderParameter("lampes", lamps.ToArray());
            night.SetShaderParameter("nombre", count);
            night.SetShaderParameter("temps", _time);
            night.SetShaderParameter("penombre", Smooth(age, 2.5f) * (1 - Smooth(age - reveal, 3.5f)) * shown);
            dawn.SetShaderParameter("soir", 0.5f * Smooth(age - reveal + 1, 1) * (1 - 0.6f * Smooth(age - reveal - 1, 7)) * shown);
        };
    }
}
