using System.Globalization;
using Godot;

namespace Imhotep.Game;

/// <summary>
/// Ouvre l'un après l'autre des chantiers de la campagne, comme un joueur qui passe de l'un à l'autre, et note la mémoire à chaque fois :
/// ce qu'un monument coûte, et ce qu'il laisse derrière lui. Le premier chantier est rouvert à la fin.
/// Lancement : « -- --memoire » (tous) ou « -- --memoire kheops,sphinx,kheops ». Rien n'est enregistré.
/// </summary>
public partial class MemoryBench : Node
{
    private readonly List<string> _ids;
    private int _next;
    private double _wait;
    private double _peakVideo;

    public MemoryBench() : this("1") { }
    public MemoryBench(string ids) => _ids = ids == "1" ? CampaignSession.Definition.Monuments.Select(m => m.Id).Where(CampaignSession.IsPlayable).ToList() : ids.Split(',').ToList();

    public override void _Ready()
    {
        Name = "Mémoire";
        ProcessMode = ProcessModeEnum.Always;
        if (_ids.Count > 1 && _ids[0] != _ids[^1]) _ids.Add(_ids[0]);
        GD.Print("| Chantier | Mémoire vidéo (Mo) | dont textures (Mo) | Mémoire du moteur (Mo) | Programme (Mo) | Objets |");
        GD.Print("| --- | --- | --- | --- | --- | --- |");
        CampaignSession.Visit(GetTree(), _ids[0]);
    }

    public override void _Process(double delta)
    {
        double video = Mega(Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed));
        _peakVideo = Math.Max(_peakVideo, video);
        if (Loading.Busy || GetTree().CurrentScene is not (Main or TombScene)) { _wait = 0; return; }
        if ((_wait += delta) < 1.5) return;
        _wait = 0;
        GD.Print(string.Format(CultureInfo.InvariantCulture, "| {0} | {1:F0} | {2:F0} | {3:F0} | {4:F0} | {5:F0} |", _ids[_next], video,
            Mega(Performance.GetMonitor(Performance.Monitor.RenderTextureMemUsed)), Mega(Performance.GetMonitor(Performance.Monitor.MemoryStatic)),
            Mega(System.Diagnostics.Process.GetCurrentProcess().WorkingSet64), Performance.GetMonitor(Performance.Monitor.ObjectCount)));
        if (++_next < _ids.Count) CampaignSession.Visit(GetTree(), _ids[_next]);
        else
        {
            GD.Print($"Pointe de mémoire vidéo, changements de chantier compris : {_peakVideo:F0} Mo.");
            GetTree().Quit();
        }
    }

    private static double Mega(double bytes) => bytes / 1048576;
}
