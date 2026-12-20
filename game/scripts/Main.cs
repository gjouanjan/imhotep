using System.Diagnostics;
using System.Globalization;
using Godot;
using Imhotep.Simulation.Core;
using Imhotep.Simulation.Save;

namespace Imhotep.Game;

/// <summary>
/// Point d'entrée du prototype. Construit la simulation, puis les couches de rendu :
/// sol (TileMapLayer), entités triées en Y (blocs par lots + personnages), caméra et HUD.
///
/// Arguments (après « -- ») : --workers 500 --blocks 15000 --placed 0.8 --seed 1234 --bench 40
/// </summary>
public partial class Main : Node2D
{
    public Simulation.Simulation Sim { get; private set; } = null!;
    public IsoCamera Camera { get; private set; } = null!;
    public BlockRenderer Blocks { get; private set; } = null!;
    public WorkerRenderer Workers { get; private set; } = null!;

    private GroundRenderer _ground = null!;
    private Node2D _entities = null!;
    private PerfHud _hud = null!;
    private bool _underground;
    private float _alpha;
    private string _lastSaveInfo = "";
    private double _autosaveTimer = 120;
    private int _autosaveSlot;
    private Task? _autosaveTask;

    private string SaveDir => ProjectSettings.GlobalizePath("user://saves");

    public override void _Ready()
    {
        var args = ParseArgs(OS.GetCmdlineUserArgs());
        var config = new SimConfig
        {
            Workers = GetInt(args, "workers", 500),
            Blocks = GetInt(args, "blocks", 15000),
            PlacedFraction = GetFloat(args, "placed", 0.8f),
            Seed = (uint)GetInt(args, "seed", 1234),
        };
        GD.Print($"Imhotep prototype : {config.Workers} personnages, {config.Blocks} blocs, graine {config.Seed}");
        var sw = Stopwatch.StartNew();
        Build(new Simulation.Simulation(config));
        GD.Print($"Scène construite en {sw.ElapsedMilliseconds} ms");

        Camera = new IsoCamera { Name = "Camera" };
        AddChild(Camera);
        Camera.Position = Iso.ToScreen(Sim.MonumentTileX0 + Sim.MonumentTileSide / 2f, Sim.MonumentTileY0 + Sim.MonumentTileSide / 2f);
        Camera.MakeCurrent();

        _hud = new PerfHud { Name = "Hud", ExtraLines = HudLines };
        AddChild(_hud);

        if (args.TryGetValue("focus", out var focus))
            Camera.Position = focus switch
            {
                "carriere" => Iso.ToScreen(20, Sim.Config.MapHeight / 2f),
                "galerie" => Iso.ToScreen(Sim.ShaftX + 6, Sim.ShaftY + 2),
                "ensemble" => Iso.ToScreen(Sim.Config.MapWidth / 2f, Sim.Config.MapHeight / 2f),
                _ => Camera.Position,
            };

        if (args.ContainsKey("nohud")) _hud.Visible = false;

        if (args.TryGetValue("screenshot", out var shotPath)) CaptureLater(shotPath, GetFloat(args, "shot-delay", 3f), GetFloat(args, "zoom", 0.5f), args.ContainsKey("underground"));

        if (args.TryGetValue("bench", out var benchSeconds))
        {
            var bench = new Benchmark { Name = "Benchmark" };
            AddChild(bench);
            bench.Init(this, float.Parse(benchSeconds, CultureInfo.InvariantCulture));
        }
    }

    /// <summary>(Re)construit les couches de rendu pour une simulation (au démarrage et au chargement).</summary>
    private void Build(Simulation.Simulation sim)
    {
        _ground?.QueueFree();
        _entities?.QueueFree();
        Blocks?.QueueFree();
        Workers?.QueueFree();

        Sim = sim;
        _ground = new GroundRenderer { Name = "Sol", ZIndex = -10 };
        AddChild(_ground);
        _ground.Init(sim);

        _entities = new Node2D { Name = "Entites", YSortEnabled = true };
        AddChild(_entities);
        Blocks = new BlockRenderer { Name = "Blocs" };
        AddChild(Blocks);
        Blocks.Init(sim.Blocks, _entities);
        Workers = new WorkerRenderer { Name = "Personnages" };
        AddChild(Workers);
        Workers.Init(sim.Workers, _entities);
        SetUnderground(_underground);
    }

    public void SetUnderground(bool on)
    {
        _underground = on;
        _ground.SurfaceLayer.Visible = !on;
        _ground.UndergroundLayer.Visible = on;
        Blocks.SetVisible(!on);
        Workers.Underground = on;
    }

    public override void _Process(double delta)
    {
        _alpha = Sim.Advance(delta);
        Blocks.Refresh();
        Workers.UpdateSprites(_alpha, delta, Camera.VisibleWorldRect(), Camera.Zoom.X);

        _autosaveTimer -= delta;
        if (_autosaveTimer <= 0 && (_autosaveTask == null || _autosaveTask.IsCompleted))
        {
            _autosaveTimer = 120;
            // Sérialisation entre deux ticks sur le thread principal (rapide), écriture disque en arrière-plan.
            byte[] bytes = SaveSystem.Serialize(Sim);
            string path = Path.Combine(SaveDir, $"autosave_{_autosaveSlot}.imhsave");
            _autosaveSlot = (_autosaveSlot + 1) % 3;
            _autosaveTask = Task.Run(() => SaveSystem.WriteAtomic(bytes, path));
            _lastSaveInfo = $"Sauvegarde auto : {Path.GetFileName(path)}";
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;
        switch (key.Keycode)
        {
            case Key.Tab: SetUnderground(!_underground); break;
            case Key.Space: Sim.Speed = Sim.Speed == 0 ? 1 : 0; break;
            case Key.Key1: Sim.Speed = 1; break;
            case Key.Key2: Sim.Speed = 2; break;
            case Key.Key3: Sim.Speed = 3; break;
            case Key.F3: _hud.Visible = !_hud.Visible; break;
            case Key.F5: QuickSave(); break;
            case Key.F9: QuickLoad(); break;
        }
    }

    private void QuickSave()
    {
        var sw = Stopwatch.StartNew();
        string path = Path.Combine(SaveDir, "quicksave.imhsave");
        SaveSystem.SaveToFile(Sim, path);
        _lastSaveInfo = $"Sauvegardé en {sw.Elapsed.TotalMilliseconds:F1} ms ({new FileInfo(path).Length / 1024} Ko)";
    }

    private void QuickLoad()
    {
        string path = Path.Combine(SaveDir, "quicksave.imhsave");
        if (!File.Exists(path)) { _lastSaveInfo = "Aucune sauvegarde rapide (F5 d'abord)."; return; }
        var sw = Stopwatch.StartNew();
        try
        {
            var loaded = SaveSystem.LoadFromFile(path);
            double loadMs = sw.Elapsed.TotalMilliseconds;
            Build(loaded);
            _lastSaveInfo = $"Chargé en {loadMs:F1} ms (+ {sw.Elapsed.TotalMilliseconds - loadMs:F0} ms de reconstruction de la scène)";
        }
        catch (SaveCorruptedException e)
        {
            _lastSaveInfo = $"Sauvegarde refusée : {e.Message}";
        }
    }

    private string HudLines()
    {
        var st = Sim.Stats;
        string speed = Sim.Speed == 0 ? "pause" : $"×{Sim.Speed}";
        return
            $"Simulation : tick {st.AvgTickMs:F3} ms (max {st.MaxTickMs:F2})   jeu {speed}   tick n° {Sim.Tick}\n" +
            $"Pathfinding : {st.LastPathCount} chemins ce tick, {st.PendingPaths} en attente, {st.PathsTotal} au total\n" +
            $"Personnages : {Sim.Workers.Count} simulés, {Workers.VisibleCount} visibles, {Workers.AnimatedCount} animés cette image\n" +
            $"Blocs : {Sim.Blocks.PlacedCount} posés / {Sim.Blocks.Count}, {Blocks.ChunkCount} chunks, {Blocks.LastRebuiltChunks} reconstruits\n" +
            $"Galerie : {Sim.DugCells}/{Sim.DigPlan.Count} cases creusées   vue : {(_underground ? "souterrain" : "surface")}   zoom {Camera.Zoom.X:F2}\n" +
            (_lastSaveInfo.Length > 0 ? _lastSaveInfo + "\n" : "");
    }

    /// <summary>Capture d'écran automatique (documentation, comparaison visuelle) puis fermeture.</summary>
    private async void CaptureLater(string path, float delay, float zoom, bool underground)
    {
        Camera.TargetZoom = zoom;
        Camera.Zoom = new Vector2(zoom, zoom);
        if (underground) SetUnderground(true);
        await ToSignal(GetTree().CreateTimer(delay), SceneTreeTimer.SignalName.Timeout);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print($"Capture enregistrée : {path}");
        GetTree().Quit();
    }

    // ------------------------------------------------------------------ arguments

    private static Dictionary<string, string> ParseArgs(string[] args)
    {
        var d = new Dictionary<string, string>();
        for (int i = 0; i < args.Length; i++)
        {
            if (!args[i].StartsWith("--")) continue;
            string key = args[i][2..];
            d[key] = i + 1 < args.Length && !args[i + 1].StartsWith("--") ? args[++i] : "1";
        }
        return d;
    }

    private static int GetInt(Dictionary<string, string> a, string k, int def) =>
        a.TryGetValue(k, out var v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int r) ? r : def;

    private static float GetFloat(Dictionary<string, string> a, string k, float def) =>
        a.TryGetValue(k, out var v) && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float r) ? r : def;
}
