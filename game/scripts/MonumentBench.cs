using System.Diagnostics;
using System.Globalization;
using System.Text;
using Godot;
using Imhotep.Simulation.Core;

namespace Imhotep.Game;

/// <summary>
/// Mesure d'un vrai monument à plusieurs avancements, de loin et de près, à ×1 et aux vitesses élevées. Chaque ligne dit où part
/// le temps d'une image. Lancement : Imhotep.exe -- --monument kheops --bench-avancements 0.1,0.45,0.7,0.95 --bench-duree 4
/// Écrit un rapport dans user://bench/ puis quitte.
/// </summary>
public partial class MonumentBench : Node
{
    private readonly record struct Shot(string Name, Vector2 At, float Zoom, int Speed);
    private readonly record struct Frame(double Total, double Logic, double Steps, double Blocks, double Workers, double Loads, double Cpu, double Gpu, int Ticks);

    private Main _main = null!;
    private float[] _fractions = Array.Empty<float>();
    private float _seconds;
    private int _stage = -1, _shot;
    private List<Shot> _shots = new();
    private readonly List<Frame> _frames = new();
    private double _time;
    private long _lastTick;
    private Rid _viewport;
    private readonly StringBuilder _report = new();
    private bool _held = true;

    public void Init(Main main, string fractions, float seconds)
    {
        _main = main;
        _fractions = fractions.Split(',').Select(f => float.Parse(f, CultureInfo.InvariantCulture)).ToArray();
        _seconds = seconds;
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        _viewport = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(_viewport, true);
        main.Camera.UserControl = false;
        _report.AppendLine($"# {main.Sim.Plan.Definition.Name} : fluidité\n");
        _report.AppendLine($"- {OS.GetProcessorName()}, {RenderingServer.GetVideoAdapterName()}, fenêtre {DisplayServer.WindowGetSize()}, {(OS.IsDebugBuild() ? "debug" : "release")}");
        NextStage();
    }

    private void NextStage()
    {
        if (++_stage >= _fractions.Length) { Finish(); return; }
        var clock = Stopwatch.StartNew();
        _main.Rebuild(_fractions[_stage]);
        double built = clock.Elapsed.TotalSeconds;
        var sim = _main.Sim;
        clock.Restart();
        // Les équipes se répartissent sur le chantier avant la mesure.
        const int warmUp = 6000;
        for (int t = 0; t < warmUp; t++) sim.Step();
        double tick = clock.Elapsed.TotalMilliseconds / warmUp;
        _main.Blocks.Refresh();
        var inv = CultureInfo.InvariantCulture;
        _report.AppendLine(string.Format(inv, "\n## {0:P0} : {1} blocs posés sur {2}, {3} dessinés en {4} tranches, {5} personnages, {6} traîneaux\n", _fractions[_stage], sim.Blocks.PlacedCount, sim.Blocks.Count, _main.Blocks.DrawnVoxels, _main.Blocks.SliceCount, sim.Workers.Count, sim.Sledges.Count));
        _report.AppendLine(string.Format(inv, "Construction de la scène {0:F1} s, un pas de simulation {1:F3} ms\n", built, tick));
        _report.AppendLine(string.Format(inv, "Mémoire : {0:F0} Mo pour le jeu, {1:F0} Mo de textures, {2:F0} Mo de tampons ; {3} nœuds\n",
            Process.GetCurrentProcess().WorkingSet64 / 1048576.0, Performance.GetMonitor(Performance.Monitor.RenderTextureMemUsed) / 1048576, Performance.GetMonitor(Performance.Monitor.RenderBufferMemUsed) / 1048576,
            Performance.GetMonitor(Performance.Monitor.ObjectNodeCount)));
        _report.AppendLine("| Vue | Vitesse | FPS moyen | FPS 1 % bas | Image max (ms) | C# (ms) | dont simulation | pierres | personnages | charges | Rendu CPU | Rendu GPU | Pas par s (voulu) | Dessins | Visibles |");
        _report.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |");
        int top = sim.SpeedLevels[^1], mid = sim.SpeedLevels[sim.SpeedLevels.Length / 2];
        Vector2 all = Iso.ToScreen(sim.Config.MapWidth / 2f, sim.Config.MapHeight / 2f),
            monument = Iso.ToScreen(sim.Plan.TileX0 + sim.Plan.TileW / 2f, sim.Plan.TileY0 + sim.Plan.TileD / 2f),
            ramp = Iso.ToScreen(sim.Site.CorridorTiles.X0 + 2f, sim.Site.BandCenterY), yard = Iso.ToScreen(sim.Site.YardTiles.X1 - 3f, sim.Site.YardTiles.Y0 + 3f);
        _shots = new()
        {
            new("Ensemble 0,15", all, 0.15f, 1), new("Ensemble 0,15", all, 0.15f, mid), new("Ensemble 0,15", all, 0.15f, top),
            new("Recul permis 0,29", monument, 0.29f, 1), new("Monument 0,5", monument, 0.5f, 1), new("Monument 0,5", monument, 0.5f, top),
            new("Rampe 1,2", ramp, 1.2f, 1), new("Rampe 1,2", ramp, 1.2f, top),
            new("Entrepôt 4", yard, 4f, 1), new("Entrepôt 4", yard, 4f, top),
        };
        _shot = -1;
        NextShot();
    }

    private void NextShot()
    {
        if (_shot >= 0) Report(_shots[_shot]);
        if (++_shot >= _shots.Count) { NextStage(); return; }
        var s = _shots[_shot];
        _main.Camera.Position = s.At;
        _main.Camera.TargetZoom = s.Zoom;
        _main.Camera.Zoom = new Vector2(s.Zoom, s.Zoom);
        _main.Sim.Speed = s.Speed;
        _frames.Clear();
        _time = 0;
        _held = true; // l'image qui suit porte encore le temps de la préparation
    }

    public override void _Process(double delta)
    {
        if (_stage >= _fractions.Length) return;
        if (_held) { _held = false; _lastTick = _main.Sim.Tick; return; }
        _time += delta;
        int ticks = (int)(_main.Sim.Tick - _lastTick);
        _lastTick = _main.Sim.Tick;
        if (_time > 0.7)
        {
            var c = _main.Costs;
            _frames.Add(new(delta * 1000, _main.LogicMs, c.Steps, c.Blocks, c.Workers, c.Loads,
                RenderingServer.ViewportGetMeasuredRenderTimeCpu(_viewport) + RenderingServer.GetFrameSetupTimeCpu(), RenderingServer.ViewportGetMeasuredRenderTimeGpu(_viewport), ticks));
        }
        if (_time >= _seconds + 0.7) NextShot();
    }

    private void Report(Shot s)
    {
        if (_frames.Count == 0) return;
        var sorted = _frames.Select(f => f.Total).OrderBy(f => f).ToList();
        double span = _frames.Sum(f => f.Total), low = sorted[Math.Min(sorted.Count - 1, (int)(sorted.Count * 0.99))];
        _report.AppendLine(string.Format(CultureInfo.InvariantCulture, "| {0} | ×{1} | {2:F0} | {3:F0} | {4:F1} | {5:F2} | {6:F2} | {7:F2} | {8:F2} | {9:F2} | {10:F2} | {11:F2} | {12:F0} ({13:F0}) | {14:F0} | {15} |",
            s.Name, s.Speed, 1000 * _frames.Count / span, 1000 / low, sorted[^1], _frames.Average(f => f.Logic), _frames.Average(f => f.Steps), _frames.Average(f => f.Blocks),
            _frames.Average(f => f.Workers), _frames.Average(f => f.Loads), _frames.Average(f => f.Cpu), _frames.Average(f => f.Gpu),
            1000 * _frames.Sum(f => f.Ticks) / span, _main.Sim.Pace * _main.Sim.Config.TickRate, Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame), _main.Workers.VisibleCount));
    }

    private void Finish()
    {
        string dir = ProjectSettings.GlobalizePath("user://bench");
        Directory.CreateDirectory(dir);
        string file = Path.Combine(dir, $"fluidite_{_main.Sim.Plan.Definition.Id}_{DateTime.Now:yyyyMMdd_HHmmss}.md");
        File.WriteAllText(file, _report.ToString());
        GD.Print(_report.ToString());
        GD.Print($"Rapport écrit dans : {file}");
        GetTree().Quit();
    }
}
