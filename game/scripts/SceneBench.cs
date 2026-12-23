using System.Globalization;
using System.Text;
using Godot;

namespace Imhotep.Game;

/// <summary>
/// Mesure la fluidité des écrans que <see cref="Benchmark"/> ne couvre pas : carte de campagne, Vallée des Rois, pyramide ouverte,
/// coupe, appartements et mini-jeu. Placé à la racine, il survit aux changements de scène, écrit un rapport puis quitte.
/// Lancement : « -- --mesures 5 » (secondes par plan).
/// </summary>
public partial class SceneBench : Node
{
    private readonly float _seconds;
    private readonly List<(string Name, string Scene, Action Setup, Action<float>? Move)> _phases = new();
    private readonly List<(string Name, List<double> Frames, List<double> Gpu, List<double> Draws)> _results = new();
    private int _index = -1, _settle;
    private double _time;
    private string _scene = "";
    private bool _ready;
    private Rid _viewport;

    public SceneBench() : this(5) { }
    public SceneBench(float seconds) => _seconds = Math.Max(2, seconds);

    private CampaignMap Map => (CampaignMap)GetTree().CurrentScene;
    private ValleyScene Valley => (ValleyScene)GetTree().CurrentScene;
    private Main Site => (Main)GetTree().CurrentScene;

    public override void _Ready()
    {
        Name = "Mesures";
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        _viewport = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(_viewport, true);

        const string map = CampaignSession.MapScene, valley = "res://scenes/ValleeDesRois.tscn", site = CampaignSession.SiteScene;
        _phases.Add(("Carte d'Égypte, vue de départ", map, () => { }, null));
        _phases.Add(("Carte d'Égypte, tout le pays en couleur", map, () => { Map.ToggleColor(); Map.Camera.Overview(); }, null));
        _phases.Add(("Carte d'Égypte, zoom maximal en mouvement", map, () => Map.Camera.TargetZoom = 4, t => Map.Camera.Focus(Map.Camera.MapSize * (0.5f + 0.25f * Mathf.Sin(t)))));
        _phases.Add(("Vallée des Rois, vue de départ", valley, () => { }, null));
        _phases.Add(("Vallée des Rois, ensemble et plans souterrains", valley, () => Valley.BenchOverview(), null));
        _phases.Add(("Djéser, extérieur", site, () => Focus(0.75f), null));
        _phases.Add(("Djéser, pyramide ouverte", site, () => { Focus(0.75f); Site.Opened = true; }, null));
        _phases.Add(("Djéser, coupe", site, () => Site.Show(SiteView.Cutaway), null));
        _phases.Add(("Djéser, appartements", site, () => Site.Show(SiteView.Inside), null));
        _phases.Add(("Djéser, passages d'une vue à l'autre", site, () => { }, t => { if (Site.Cutaway is { Moving: false } c) Site.Show((SiteView)(((int)c.View + 1) % 3)); }));
        const string kheops = "kheops";
        _phases.Add(("Khéops, chantier", kheops, () => Focus(0.5f), null));
        _phases.Add(("Khéops, coupe", kheops, () => Site.Show(SiteView.Cutaway), null));
        _phases.Add(("Khéops, chambres", kheops, () => Site.Show(SiteView.Inside), null));
        _phases.Add(("Atelier du tailleur, polissage", site, () => { Site.ToggleWorkshop(); Site.Workshop!.Play(2, 20, false, true, false); }, t => Site.Workshop!.BenchPolish(t)));
        Next();
    }

    private void Focus(float zoom)
    {
        var p = Site.Sim.Plan;
        Site.Camera.Position = Iso.ToScreen(p.TileX0 + p.TileW / 2f, p.TileY0 + p.TileD / 2f);
        Site.Camera.TargetZoom = zoom;
    }

    private void Next()
    {
        if (++_index >= _phases.Count) { Finish(); return; }
        var p = _phases[_index];
        _results.Add((p.Name, new(), new(), new()));
        _time = 0;
        _ready = false;
        _settle = 0;
        if (p.Scene == _scene) return;
        _scene = p.Scene;
        _settle = -3; // la nouvelle scène arrive à la fin de l'image
        bool built = p.Scene == "kheops";
        Main.Forced = built ? ("kheops", 0.9f) : null;
        GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, built ? CampaignSession.SiteScene : p.Scene);
    }

    public override void _Process(double delta)
    {
        if (_index >= _phases.Count || GetTree().CurrentScene == null || _settle++ < 0) return;
        var p = _phases[_index];
        if (!_ready) { _ready = true; p.Setup(); return; }
        _time += delta;
        p.Move?.Invoke((float)_time);
        if (_time > 1.5) // échauffement, et fin du mouvement de caméra
        {
            var r = _results[_index];
            r.Frames.Add(delta * 1000);
            r.Gpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(_viewport));
            r.Draws.Add(Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame));
        }
        if (_time >= _seconds + 1.5) Next();
    }

    private void Finish()
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.AppendLine("# Fluidité des écrans\n");
        sb.AppendLine($"- {OS.GetProcessorName()}, {RenderingServer.GetVideoAdapterName()}, fenêtre {DisplayServer.WindowGetSize()}, {(OS.IsDebugBuild() ? "debug" : "release")}\n");
        sb.AppendLine("| Écran | FPS moyen | FPS 1 % bas | Image max (ms) | Rendu GPU (ms) | Appels de dessin |");
        sb.AppendLine("| --- | --- | --- | --- | --- | --- |");
        foreach (var (name, frames, gpu, draws) in _results)
        {
            if (frames.Count == 0) continue;
            var sorted = frames.OrderBy(f => f).ToList();
            sb.AppendLine(string.Format(inv, "| {0} | {1:F0} | {2:F0} | {3:F1} | {4:F2} | {5:F0} |", name, 1000 / frames.Average(), 1000 / sorted[Math.Min(sorted.Count - 1, (int)(sorted.Count * 0.99))], sorted[^1], gpu.Average(), draws.Average()));
        }
        string dir = ProjectSettings.GlobalizePath("user://bench");
        Directory.CreateDirectory(dir);
        string file = Path.Combine(dir, $"ecrans_{DateTime.Now:yyyyMMdd_HHmmss}.md");
        File.WriteAllText(file, sb.ToString());
        GD.Print(sb.ToString());
        GD.Print($"Rapport écrit dans : {file}");
        GetTree().Quit();
    }
}
