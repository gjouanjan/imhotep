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
        Wall = new Enclosure { Name = "Enceinte" };
        Wall.Init(sim, _entities, this);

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
        if (args.TryGetValue("screenshot", out var shot)) CaptureStory(shot, GetFloat(args, "shot-delay", 3f));
    }

    /// <summary>Une image du récit : chantier, caméra et rideau, tels que le veut cet instant.</summary>
    internal void TellStory(StoryState state, StoryCast cast, float clock, string season, bool opened, float curtain, bool playing, double delta)
    {
        Sim.StoryDate = new ReignDate(5, season switch { "akhet" => Season.Akhet, "shemou" => Season.Shemu, _ => Season.Peret }, 2, 10);
        Sim.Tell(state, cast, clock);
        int pace = playing ? 1 : 0;
        Opened = opened;
        UpdateOpening((float)delta);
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
        Wall?.Refresh(state.Wall, view, zoom);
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
        float cx = plan.TileX0 + plan.TileW / 2f, cy = plan.TileY0 + plan.TileD / 2f, lift = 0;
        var at = parts[0] switch
        {
            "monument" => new Vector2(cx, cy),
            "sommet" => new Vector2(cx, cy),
            "carriere" => new Vector2(18.6f, site.QuarrySlots[6].Y),
            "entrepot" => new Vector2(site.YardTiles.X1, site.EntryY + 5f),
            "rampe" => new Vector2(plan.TileX0 - 8, site.BandCenterY),
            "quai" => new Vector2(site.DockX - 1, site.DockY),
            "village" => new Vector2(site.EntryX - 3, site.YardTiles.Y1 + 17),
            "vallee" => new Vector2(site.NileX0 - 8, site.EntryY - 6),
            "necropole" => new Vector2(plan.TileX0 - 3, plan.TileY0 - 27),
            "puits_est" => new Vector2(plan.TileX0 + 11.75f, cy),
            "temple" => new Vector2(cx, plan.TileY0 - 2),
            "serdab" => new Vector2(cx + 2.5f, plan.TileY0 - 1.5f),
            "enceinte" => new Vector2(Wall!.MidX, Wall.MidY),
            "mur_est" => new Vector2(Wall!.X1, Wall.GateY),
            "entree" => new Vector2(Wall!.X1, Wall.GateY),
            "colonnade" => new Vector2(Wall!.X1 - 4, Wall.GateY),
            "attelage" => leader >= 0 ? new Vector2(Sim.Sledges.X[leader], Sim.Sledges.Y[leader]) : new Vector2(cx, cy),
            _ => new Vector2(cx, cy),
        } + Shift(1);
        if (parts[0] == "sommet") lift = plan.Layers - 1;
        if (parts[0] == "monument") lift = Math.Max(0, Sim.Site.HeightAt(plan.OriginBX + plan.Definition.Base.Width / 2, plan.OriginBY + plan.Definition.Base.Depth / 2) * 0.4f);
        if (parts[0] == "attelage" && leader >= 0) lift = site.RampSlope(at.X, at.Y) ?? Sim.Sledges.Z[leader];
        return Iso.ToScreen(at.X, at.Y) - new Vector2(0, lift * Iso.BlockLayerH);
    }

    internal static float ParseFloat(string s) => float.Parse(s, CultureInfo.InvariantCulture);

    private async void CaptureStory(string path, float delay)
    {
        await ToSignal(GetTree().CreateTimer(delay), SceneTreeTimer.SignalName.Timeout);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print($"Capture enregistrée : {path} ; récit, étape {Story!.StepName}, {Sim.StoryStones.Built} pierres sur {Sim.StoryStones.Total}, {Workers.VisibleCount} personnages");
        GetTree().Quit();
    }
}
