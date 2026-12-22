using System.Diagnostics;
using System.Globalization;
using System.Text;
using Godot;
using Imhotep.Simulation.Save;

namespace Imhotep.Game;

/// <summary>
/// Mode benchmark (§16.3) : parcourt automatiquement 4 plans de caméra, mesure, puis écrit un rapport
/// Markdown dans user://bench/ et quitte. Lancement : Godot --path game -- --bench 40
/// </summary>
public partial class Benchmark : Node
{
    private record Phase(string Name, Vector2 Position, float Zoom, bool Underground);

    private readonly List<Phase> _phases = new();
    private readonly List<(string phase, List<double> frames, List<double> draws, List<double> tick, List<double> script, List<double> cpu, List<double> gpu, int visible)> _results = new();
    private Main _main = null!;
    private float _phaseDuration;
    private int _phaseIndex = -1;
    private double _phaseTime;
    private List<double> _frames = new(), _draws = new(), _ticks = new(), _script = new(), _cpu = new(), _gpu = new();
    private Rid _viewport;
    private int _visibleMax;

    public void Init(Main main, float totalSeconds)
    {
        _main = main;
        _phaseDuration = Mathf.Max(4f, totalSeconds / 4f);
        var sim = main.Sim;
        var mapCenter = Iso.ToScreen(sim.Config.MapWidth / 2f, sim.Config.MapHeight / 2f);
        float mx = sim.Plan.TileX0 + sim.Plan.TileW / 2f, my = sim.Plan.TileY0 + sim.Plan.TileD / 2f;
        var monument = Iso.ToScreen(mx, my);
        var path = Iso.ToScreen(sim.Site.EntryX - 4f, sim.Site.EntryY + 2f);
        var gallery = Iso.ToScreen(sim.ShaftX + 12, sim.ShaftY);
        _phases.Add(new Phase("Vue d'ensemble (zoom 0,15)", mapCenter, 0.15f, false));
        _phases.Add(new Phase("Monument, zoom intermédiaire (0,5)", monument, 0.5f, false));
        _phases.Add(new Phase("Entrepôt et pied de rampe, zoom rapproché (2,0)", path, 2.0f, false));
        _phases.Add(new Phase("Souterrain (0,8)", gallery, 0.8f, true));
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        _viewport = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(_viewport, true);
        main.Camera.UserControl = false;
        NextPhase();
    }

    private void NextPhase()
    {
        if (_phaseIndex >= 0) _results.Add((_phases[_phaseIndex].Name, _frames, _draws, _ticks, _script, _cpu, _gpu, _visibleMax));
        _phaseIndex++;
        if (_phaseIndex >= _phases.Count) { Finish(); return; }
        var p = _phases[_phaseIndex];
        _main.Camera.Position = p.Position;
        _main.Camera.TargetZoom = p.Zoom;
        _main.Camera.Zoom = new Vector2(p.Zoom, p.Zoom);
        _main.SetUnderground(p.Underground);
        _frames = new(); _draws = new(); _ticks = new(); _script = new(); _cpu = new(); _gpu = new(); _visibleMax = 0;
        _phaseTime = 0;
    }

    public override void _Process(double delta)
    {
        if (_phaseIndex < 0 || _phaseIndex >= _phases.Count) return;
        _phaseTime += delta;
        if (_phaseTime > 1.0) // 1 s d'échauffement par plan
        {
            _frames.Add(delta * 1000.0);
            _draws.Add(Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame));
            _ticks.Add(_main.Sim.Stats.LastTickMs);
            _script.Add(_main.LogicMs);
            _cpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeCpu(_viewport) + RenderingServer.GetFrameSetupTimeCpu());
            _gpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(_viewport));
            _visibleMax = Math.Max(_visibleMax, _main.Workers.VisibleCount);
        }
        if (_phaseTime >= _phaseDuration) NextPhase();
    }

    private void Finish()
    {
        var sim = _main.Sim;
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.AppendLine("# Rapport de benchmark Imhotep");
        sb.AppendLine();
        sb.AppendLine($"- Date : {Time.GetDatetimeStringFromSystem()}");
        sb.AppendLine($"- Processeur : {OS.GetProcessorName()} ({OS.GetProcessorCount()} cœurs logiques)");
        sb.AppendLine($"- Carte graphique : {RenderingServer.GetVideoAdapterName()} ({RenderingServer.GetVideoAdapterVendor()})");
        sb.AppendLine($"- Rendu : {ProjectSettings.GetSetting("rendering/renderer/rendering_method")}, fenêtre {DisplayServer.WindowGetSize()}");
        sb.AppendLine($"- Build : {(OS.IsDebugBuild() ? "debug (éditeur)" : "release (exporté)")}, Godot {Engine.GetVersionInfo()["string"]}");
        if (DisplayServer.GetName() == "headless")
            sb.AppendLine("- **Attention : exécution sans écran (headless), les FPS ne sont pas significatifs.**");
        sb.AppendLine($"- Scène : {sim.Workers.Count} personnages, {sim.Sledges.Count} traîneaux, {sim.Blocks.Count} blocs dont {sim.Blocks.PlacedCount} posés, {_main.Blocks.DrawnVoxels} dessinés en {_main.Blocks.SliceCount} tranches, {sim.LooseBlocks.Count} blocs en circulation");
        sb.AppendLine();
        sb.AppendLine();
        sb.AppendLine("| Plan | FPS moyen | FPS 1 % bas | Image moy. (ms) | Image max (ms) | Appels de dessin | Tick simu moy. (ms) | Logique C# (ms) | Rendu CPU (ms) | Rendu GPU (ms) | Persos visibles |");
        sb.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |");
        bool ok = true;
        foreach (var (phase, frames, draws, ticks, script, cpu, gpu, visible) in _results)
        {
            if (frames.Count == 0) continue;
            var sorted = frames.OrderBy(f => f).ToList();
            double avg = frames.Average();
            double p99 = sorted[(int)(sorted.Count * 0.99) - (sorted.Count >= 100 ? 1 : 0)];
            double fpsAvg = 1000.0 / avg, fpsLow = 1000.0 / p99;
            if (fpsLow < 60) ok = false;
            sb.AppendLine(string.Format(inv, "| {0} | {1:F0} | {2:F0} | {3:F2} | {4:F2} | {5:F0} | {6:F3} | {7:F2} | {8:F2} | {9:F2} | {10} |",
                phase, fpsAvg, fpsLow, avg, sorted[^1], draws.Average(), ticks.Average(), script.Average(), cpu.Average(), gpu.Average(), visible));
        }

        // Sauvegarde et chargement chronométrés sur l'état courant.
        var sw = Stopwatch.StartNew();
        byte[] bytes = SaveSystem.Serialize(sim);
        double serializeMs = sw.Elapsed.TotalMilliseconds;
        sw.Restart();
        SaveSystem.Deserialize(bytes);
        double loadMs = sw.Elapsed.TotalMilliseconds;
        sb.AppendLine();
        sb.AppendLine(string.Format(inv, "Sauvegarde : {0:F1} ms pour {1} Ko · chargement : {2:F1} ms · chemins A* calculés : {3}",
            serializeMs, bytes.Length / 1024, loadMs, sim.Stats.PathsTotal));
        sb.AppendLine();
        sb.AppendLine(ok ? "**Résultat : objectif 60 FPS tenu sur tous les plans (1 % bas ≥ 60).**"
                         : "**Résultat : objectif 60 FPS non tenu sur au moins un plan (1 % bas < 60).**");

        string dir = ProjectSettings.GlobalizePath("user://bench");
        Directory.CreateDirectory(dir);
        string file = Path.Combine(dir, $"bench_{sim.Workers.Count}p_{sim.Blocks.Count}b_{DateTime.Now:yyyyMMdd_HHmmss}.md");
        File.WriteAllText(file, sb.ToString());
        GD.Print(sb.ToString());
        GD.Print($"Rapport écrit dans : {file}");
        GetTree().Quit();
    }
}
