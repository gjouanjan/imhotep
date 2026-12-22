using System.Globalization;
using Godot;
using Imhotep.Simulation.Excavation;
using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.Save;

namespace Imhotep.Game;

/// <summary>
/// Chantier d'une tombe creusée dans la roche. Ouverte depuis la vallée, ou seule :
/// godot --path game res://scenes/Tombe.tscn -- --monument kv62 [--advance s] [--speed n] [--focus salle] [--zoom z] [--screenshot fichier]
/// </summary>
public partial class TombScene : Node2D, IMonumentScene
{
    public const string ScenePath = "res://scenes/Tombe.tscn";

    public TombSimulation Sim { get; private set; } = null!;
    public TombRenderer View { get; private set; } = null!;
    public IsoCamera Camera { get; private set; } = null!;
    public string Message { get; private set; } = "";

    private WorkerRenderer _workers = null!;
    private Node2D _entities = null!;
    private TombHud _hud = null!;

    // Ce que le panthéon du savoir attend d'un chantier.
    public string MonumentId => Sim.Config.Tomb.Id;
    public bool MonumentComplete => Sim.IsComplete;
    public bool MonumentResumed => Sim.Tick > 0;
    public int GameSpeed { get => Sim.Speed; set => Sim.Speed = value; }
    public bool CameraControl { set => Camera.UserControl = value; }

    public static bool IsTomb(string id)
    {
        string path = DataPath(id);
        return Godot.FileAccess.FileExists(path) && MonumentGenre.Of(Godot.FileAccess.GetFileAsString(path)) == MonumentGenre.Excavation;
    }

    public static string DataPath(string id) => $"res://data/monuments/{id}.json";
    public static TombDefinition LoadDefinition(string id) => TombDefinition.FromJson(Godot.FileAccess.GetFileAsString(DataPath(id)));

    public override void _Ready()
    {
        Iso.UseMonument(false); // une tombe a sa propre échelle
        var args = Main.ParseArgs(OS.GetCmdlineUserArgs());
        string id = CampaignSession.CurrentMonument ?? args.GetValueOrDefault("monument", "kv62");
        Camera = new IsoCamera { Name = "Camera" };
        AddChild(Camera);
        TombSimulation? sim = null;
        if (CampaignSession.CurrentMonument != null && !TombSession.Fresh && CampaignSession.HasSavedSite(id)) sim = TryLoad(id);
        TombSession.Fresh = false;
        Build(sim ?? new TombSimulation(new TombConfig { Tomb = LoadDefinition(id) }));
        Camera.MakeCurrent();
        var back = new CampaignReturn { Name = "RetourCarte" };
        back.Init(id, () => Sim.IsComplete, Save);
        AddChild(back);
        var tabs = SideTabs.Of(this);
        tabs.Add(0, "block_dressed_0", "Chantier", "Montrer ou cacher le panneau du chantier", () => _hud.ToggleDock());
        tabs.Add(35, "rock_large", "Vallée", "Vallée des Rois (V). Le chantier est enregistré.", ToValley);
        var knowledge = new KnowledgeLayer { Name = "Savoir" };
        knowledge.Init(this, args);
        AddChild(knowledge);

        float Num(string k, float d) => args.TryGetValue(k, out var v) ? float.Parse(v, CultureInfo.InvariantCulture) : d;
        if (args.ContainsKey("advance"))
        {
            int ticks = (int)(Num("advance", 0) * Sim.Config.TickRate);
            for (int t = 0; t < ticks && !Sim.IsComplete; t++) Sim.Step();
        }
        if (args.ContainsKey("speed")) Sim.Speed = (int)Num("speed", 1);
        FrameTomb();
        if (args.TryGetValue("focus", out var focus) && Sim.Config.Tomb.Rooms.FindIndex(r => r.Id == focus) is var room and >= 0)
        {
            Camera.Position = View.RoomCenter(room);
            Camera.TargetZoom = 1f;
        }
        if (args.ContainsKey("select") && Sim.Config.Tomb.Rooms.FindIndex(r => r.Id == args["select"]) is var sel and >= 0) View.Select(sel);
        Camera.TargetZoom = Num("zoom", Camera.TargetZoom);
        Camera.Zoom = new Vector2(Camera.TargetZoom, Camera.TargetZoom);
        if (args.ContainsKey("nohud")) { _hud.SetShown(false); tabs.Visible = false; knowledge.HideHud(); }
        if (args.TryGetValue("screenshot", out var shot)) Capture(shot);
    }

    private void Build(TombSimulation sim)
    {
        View?.QueueFree(); _entities?.QueueFree(); _workers?.QueueFree(); _hud?.QueueFree();
        Sim = sim;
        _entities = new Node2D { Name = "Entites", YSortEnabled = true };
        View = new TombRenderer { Name = "Coupe" };
        AddChild(View);
        AddChild(_entities);
        View.Init(sim, _entities);
        _workers = new WorkerRenderer { Name = "Personnages" };
        AddChild(_workers);
        _workers.LayerPx = TombRenderer.DepthPx;
        _workers.Init(sim.Workers, _entities, spread: 0.3f);
        _hud = new TombHud { Name = "Panneau" };
        _hud.Init(this);
        AddChild(_hud);
    }

    /// <summary>Cadre toute la tombe dans la partie de l'écran que l'interface laisse libre.</summary>
    public void FrameTomb()
    {
        var b = View.WorldBounds().Grow(60);
        var window = GetViewportRect().Size;
        var free = HudFrame.Free(window);
        Camera.TargetZoom = Mathf.Clamp(Math.Min(free.Size.X / b.Size.X, free.Size.Y / b.Size.Y), IsoCamera.MinZoom, 1f);
        Camera.Position = b.GetCenter() + (window / 2 - free.GetCenter()) / Camera.TargetZoom;
    }

    public void FocusRoom(int room)
    {
        View.Select(room);
        Camera.TargetZoom = Math.Max(Camera.TargetZoom, 0.7f);
        Camera.Position = View.RoomCenter(room) + (GetViewportRect().Size / 2 - HudFrame.Free(GetViewportRect().Size).GetCenter()) / Camera.TargetZoom;
    }

    public override void _Process(double delta)
    {
        float alpha = Sim.Advance(delta);
        View.Refresh(delta, alpha);
        _workers.UpdateSprites(alpha, delta, Camera.VisibleWorldRect(), Camera.Zoom.X, Sim.Speed);
        _workers.Celebrate = Sim.IsComplete;
        View.TextureFilter = _entities.TextureFilter = SpriteBank.FilterFor(Camera.Zoom.X);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }) { View.Select(View.RoomAt(GetGlobalMousePosition())); return; }
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }) { View.Select(-1); return; }
        if (e is not InputEventKey { Pressed: true, Echo: false } key) return;
        switch (key.Keycode)
        {
            case Key.Space: Sim.Speed = Sim.Speed == 0 ? 1 : 0; break;
            case Key.Key1: Sim.Speed = 1; break;
            case Key.Key2: Sim.Speed = 2; break;
            case Key.Key3: Sim.Speed = 5; break;
            case Key.Key4: Sim.Speed = 10; break;
            case Key.C: FrameTomb(); break;
            case Key.F5: Save(); break;
            case Key.F9: if (TryLoad(MonumentId) is { } s) Build(s); break;
            case Key.V: ToValley(); break;
        }
    }

    public void Save()
    {
        TombSave.SaveToFile(Sim, CampaignSession.SitePath(MonumentId));
        Message = "Chantier sauvegardé.";
    }

    private TombSimulation? TryLoad(string id)
    {
        if (!CampaignSession.HasSavedSite(id)) { Message = "Aucune sauvegarde de cette tombe."; return null; }
        try { var s = TombSave.LoadFromFile(CampaignSession.SitePath(id)); Message = "Chantier repris."; return s; }
        catch (Exception e) when (e is SaveCorruptedException or IOException) { Message = $"Sauvegarde refusée : {e.Message}"; return null; }
    }

    /// <summary>Retour à la vallée ; le chantier en cours est sauvegardé.</summary>
    public void ToValley()
    {
        Save();
        GetTree().ChangeSceneToFile(ValleyScene.ScenePath);
    }

    private async void Capture(string path)
    {
        await ToSignal(GetTree().CreateTimer(1.2), SceneTreeTimer.SignalName.Timeout);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print($"Capture : {path} ({Sim.PhaseLabel}, {Sim.Progress:P0}, {Engine.GetFramesPerSecond()} images/s, tick {Sim.Stats.AvgTickMs:F3} ms)");
        GetTree().Quit();
    }
}
