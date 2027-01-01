using System.Globalization;
using Godot;
using Imhotep.Simulation.Core;
using Imhotep.Simulation.Story;
using Imhotep.Simulation.Supply;

namespace Imhotep.Game;

/// <summary>Le chantier raconté par Imhotep : la même scène, sans rien à commander. Le récit dit où l'on en est, la scène le montre.</summary>
public partial class Main
{
    public StoryPlayer? Story { get; private set; }
    internal Enclosure? Wall { get; private set; }
    internal Funeral? Procession { get; private set; }
    private TodayPyramid? _present;
    private SubViewport? _presentView;
    private TextureRect? _presentPicture;
    private ShaderMaterial? _presentCurtain;

    private void OpenStory(string id, Dictionary<string, string> args)
    {
        _measuring = true; // rien à sauvegarder ici
        var config = new SimConfig { Monument = LoadMonument(id), Seed = 1234, PrebuiltFraction = 0 }.WithMonumentCrew();
        var sim = Loading.Compute(() => new Simulation.Simulation(config));
        sim.BeginStory();
        Build(sim);
        Loading.At(0.8f);
        GD.Print($"Visite ouverte : {id}");
        if (sim.StoryPrecinct)
        {
            Wall = new Enclosure { Name = "Enceinte" };
            AddChild(Wall);
            Wall.Init(_entities, _ground, sim.Grid);
        }
        Procession = new Funeral { Name = "Cortège" };
        AddChild(Procession);
        Procession.Init(_entities, id);

        Camera = new IsoCamera { Name = "Camera", UserControl = false, Closest = 10, Farthest = 0.08f };
        AddChild(Camera);
        Camera.MakeCurrent();

        // Le même lieu de nos jours, dans sa propre vue : le rideau du temps passe de l'une à l'autre.
        var built = Loading.Compute(() => new Simulation.Simulation(config with { PrebuiltFraction = 1 }));
        _presentView = new SubViewport { Name = "DeNosJours", World2D = new World2D(), HandleInputLocally = false, GuiDisableInput = true, Size = (Vector2I)GetViewportRect().Size,
            CanvasItemDefaultTextureFilter = GetViewport().CanvasItemDefaultTextureFilter, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled };
        AddChild(_presentView);
        _present = new TodayPyramid();
        _present.Init(built, _around);
        _presentView.AddChild(_present);
        var layer = new CanvasLayer { Name = "RideauDuTemps", Layer = 2 };
        AddChild(layer);
        _presentCurtain = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/rideau.gdshader") };
        _presentPicture = new TextureRect { Material = _presentCurtain, MouseFilter = Control.MouseFilterEnum.Ignore, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Visible = false, Texture = _presentView.GetTexture() };
        _presentPicture.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(_presentPicture);
        Loading.At(0.95f);

        Story = new StoryPlayer { Name = "Récit" };
        Story.Init(this, StorySession.Book(id), StorySession.OpenAt >= 0 ? StorySession.OpenAt : StorySession.Of(id).Step, args);
        AddChild(Story);
        Loading.At(1);
        if (args.TryGetValue("planche", out var folder)) CaptureTour(folder, args.GetValueOrDefault("etapes", ""));
        else if (args.TryGetValue("screenshot", out var shot)) CaptureStory(shot, GetFloat(args, "shot-delay", 3f));
    }

    /// <summary>Une image du récit : chantier, caméra et rideau, tels que le veut cet instant.</summary>
    internal void TellStory(StoryState state, StoryCast cast, float clock, string season, bool opened, float curtain, bool playing, double delta)
    {
        Sim.StoryDate = new ReignDate(5, season switch { "akhet" => Season.Akhet, "shemou" => Season.Shemu, _ => Season.Peret }, 2, 10);
        Sim.Tell(state, cast, clock);
        int pace = playing ? 1 : 0;
        Opened = opened;
        UpdateOpening((float)delta);
        Blocks.Bedrock = Mathf.SmoothStep(0, 1, Mathf.Clamp((Sim.StoryNow.Ground - 0.12f) / 0.5f, 0, 1));
        Blocks.Refresh();
        var view = Camera.VisibleWorldRect();
        float zoom = Camera.Zoom.X;
        _entities.TextureFilter = SpriteBank.FilterFor(zoom * Iso.Figure);
        Workers.Celebrate = cast.HasFlag(StoryCast.Party);
        Workers.UpdateSprites(1, delta, view, zoom, pace, pace);
        Logistics.UpdateSprites(1, view, zoom);
        _water.UpdateSprites(1, delta, view, !_underground, pace);
        Scenery.Refresh(delta, view, pace, pace);
        _ground.Refresh(delta, view, zoom, pace);
        _works?.Refresh(delta, 1, zoom);
        Wall?.Refresh(state.Wall, Cutaway == null ? 1 : 1 - Mathf.Clamp(Cutaway.Mix * 1.6f, 0, 1), view, zoom);
        Cutaway?.Refresh(delta, 1, pace);

        bool present = curtain < 0.999f;
        _presentPicture!.Visible = present;
        _presentView!.RenderTargetUpdateMode = present ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
        _entities.Visible = _entities.Visible && curtain > 0.001f;
        if (!present) return;
        var size = GetViewportRect().Size;
        if (_presentView.Size != (Vector2I)size) _presentView.Size = (Vector2I)size;
        Camera.ForceUpdateScroll();
        _presentView.CanvasTransform = GetViewport().CanvasTransform;
        _present!.Refresh((float)delta, view, zoom);
        _presentCurtain!.SetShaderParameter("ecran", size);
        _presentCurtain.SetShaderParameter("part", curtain);
    }

    /// <summary>Un lieu du récit dans le monde : « monument », « quai:2,-1 », « salle:chambre_bleue:1,0 »…</summary>
    internal Vector2 StoryPlace(string place, float clock, int leader)
    {
        var parts = place.Split(':');
        var (site, plan) = (Sim.Site, Sim.Plan);
        Vector2 Shift(int k) => parts.Length > k && parts[k].Split(',') is { Length: 2 } d ? new Vector2(float.Parse(d[0], CultureInfo.InvariantCulture), float.Parse(d[1], CultureInfo.InvariantCulture)) : Vector2.Zero;
        if (parts[0] == "salle" && Cutaway is CutawayView cut)
        {
            int room = parts[1] == "descenderie" ? Sim.RoomCells.Count - 1 : cut.FindRoom(parts[1]);
            var o = Shift(2);
            if (parts[1] == "puits" && Sim.PitSinking) return cut.PitTop.Lerp(cut.RoomCenter(room), Mathf.Clamp(Sim.PitDepth, 0.25f, 0.9f));
            return cut.RoomCenter(room) + Iso.ToScreen(o.X, o.Y) * cut.Interior.Scale;
        }
        if (parts[0] == "salle" && Cutaway is ProfileView section) { var o = Shift(2); return section.RoomPlace(parts[1], o.X, o.Y); }
        if (parts[0] == "coupe" && Cutaway is ProfileView whole) return whole.Middle;
        // À mi-chemin de la pyramide et de son caveau : les deux tiennent dans l'image.
        if (parts[0] == "coupe") return StoryPlace("monument", clock, leader).Lerp(StoryPlace("salle:puits", clock, leader), 0.52f);
        if (parts[0] == "cortege") { var o = Shift(1); return Procession!.Here + Iso.ToScreen(o.X, o.Y); }
        float cx = plan.TileX0 + plan.TileW / 2f, cy = plan.TileY0 + plan.TileD / 2f, lift = 0;
        var at = parts[0] switch
        {
            "monument" => new Vector2(cx, cy),
            "puits" => new Vector2(Sim.PitCenter.X, Sim.PitCenter.Y),
            "bateau" => new Vector2(site.BoatX, site.BoatY),
            "sommet" => new Vector2(cx, cy),
            "carriere" => new Vector2(18.6f, site.QuarrySlots[6].Y),
            "entrepot" => new Vector2(site.YardTiles.X1, site.EntryY + 5f),
            "rampe" => new Vector2(plan.TileX0 - 8, site.BandCenterY),
            "quai" => new Vector2(site.DockX - 1, site.DockY),
            "village" => new Vector2(site.EntryX - 3, site.YardTiles.Y1 + 17),
            "vallee" => new Vector2(site.NileX0 - 8, site.PortY - 6),
            "necropole" => new Vector2(plan.TileX0 - 3, plan.TileY0 - 27),
            "puits_est" => new Vector2(plan.TileX0 + 11.75f, cy),
            "temple" => new Vector2(cx, plan.TileY0 - 2),
            "serdab" => new Vector2(cx + 2.5f, plan.TileY0 - 1.5f),
            "entree_nord" => new Vector2(cx, plan.TileY0 - 0.5f),
            "ville" => Town(),
            "satellite" => Satellite(),
            "temple_est" when plan.Definition.Annexes?.FirstOrDefault(a => a.Kind == "temple_est") is { } a => new Vector2(plan.TileX0 + a.X + a.Width / 2f, plan.TileY0 + a.Y + a.Depth / 2f),
            "temple_bas" when site.Forecourt is { } f => new Vector2(f.X0 - 1, f.Y0 - 2),
            "chaussee" => new Vector2(plan.TileX0 + plan.TileW + 3, plan.TileY0 + 3),
            "enceinte" => new Vector2(Wall!.MidX, Wall.MidY),
            "mur_est" => new Vector2(Wall!.X1, Wall.GateY),
            "entree" => new Vector2(Wall!.X1, Wall.GateY),
            "colonnade" => new Vector2(Wall!.X1 - 4, Wall.GateY),
            "attelage" => leader >= 0 ? new Vector2(Sim.Sledges.X[leader], Sim.Sledges.Y[leader]) : new Vector2(cx, cy),
            _ => new Vector2(cx, cy),
        } + Shift(1);
        if (parts[0] == "sommet") lift = plan.Layers - 1;
        if (parts[0] == "monument") lift = Math.Max(0, Sim.Site.HeightAt(plan.OriginBX + plan.Definition.Base.Width / 2, plan.OriginBY + plan.Definition.Base.Depth / 2) * 0.4f);
        if (parts[0] == "rampe") lift = site.RampSlope(at.X, at.Y) ?? 0;
        if (parts[0] == "attelage" && leader >= 0) lift = site.RampSlope(at.X, at.Y) ?? Sim.Sledges.Z[leader];
        return Iso.ToScreen(at.X, at.Y) - new Vector2(0, lift * Iso.BlockLayerH);
    }

    /// <summary>Milieu de la petite pyramide qui accompagne la grande.</summary>
    private Vector2 Satellite()
    {
        var plan = Sim.Plan;
        return plan.Definition.Annexes?.FirstOrDefault(a => a.Kind == "pyramide") is { } a ? new Vector2(plan.TileX0 + a.X + a.Width / 2f, plan.TileY0 + a.Y + a.Depth / 2f) : new Vector2(plan.TileX0, plan.TileY0);
    }

    /// <summary>Milieu de la ville des bâtisseurs : le plus grand quartier de maisons au sud du chantier.</summary>
    private Vector2 Town()
    {
        var p = _around.Places.Where(p => p.District.Kind is "baraquements" or "boulangeries" or "maisons" && p.X0 < Sim.Site.NileX0).OrderBy(p => p.District.Kind == "boulangeries" ? 0 : 1).First();
        return new Vector2((p.X0 + p.X1) / 2f, (p.Y0 + p.Y1) / 2f);
    }

    internal static float ParseFloat(string s) => float.Parse(s, CultureInfo.InvariantCulture);

    /// <summary>Images de contrôle : « --planche dossier --etapes 2.3@0.5,2.7@0.9 » ; sans liste, le milieu de chaque étape.</summary>
    private async void CaptureTour(string folder, string steps)
    {
        var book = StorySession.Book(StorySession.Current!);
        var list = steps.Length > 0 ? steps.Split(',') : book.Steps.Select(s => $"{s.Chapter}.{s.Index}@0.5").ToArray();
        foreach (string at in list)
        {
            RenderingServer.RenderLoopEnabled = false;
            var p = at.Split('@', '.');
            float part = at.Contains('@') ? ParseFloat(at[(at.IndexOf('@') + 1)..]) : 0.5f;
            Story!.Show(book.IndexOf(int.Parse(p[0]), int.Parse(p[1])), part);
            for (int k = 0; k < 40; k++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            RenderingServer.RenderLoopEnabled = true;
            for (int k = 0; k < 3; k++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            var image = GetViewport().GetTexture().GetImage();
            image.SavePng($"{folder}/{p[0]}_{int.Parse(p[1]):00}_{part * 100:000}.png");
            GD.Print($"{at} {Story.StepName} : {Sim.StoryStones.Built} pierres, {Workers.VisibleCount} personnages");
        }
        GetTree().Quit();
    }

    private async void CaptureStory(string path, float delay)
    {
        RenderingServer.RenderLoopEnabled = false; // rien à dessiner pendant l'attente
        await ToSignal(GetTree().CreateTimer(delay), SceneTreeTimer.SignalName.Timeout);
        RenderingServer.RenderLoopEnabled = true;
        for (int k = 0; k < 4; k++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print($"Capture enregistrée : {path} ; récit, étape {Story!.StepName}, {Sim.StoryStones.Built} pierres sur {Sim.StoryStones.Total}, {Workers.VisibleCount} personnages");
        GetTree().Quit();
    }
}
