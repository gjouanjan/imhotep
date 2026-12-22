using System.Text;
using Godot;

namespace Imhotep.Game;

/// <summary>Panneau de mesures (§17.2), rafraîchi 4 fois par seconde. F3 pour le masquer.</summary>
public partial class PerfHud : CanvasLayer
{
    private Label _label = null!;
    private double _refresh;
    public Func<string> ExtraLines = () => "";

    public override void _Ready()
    {
        var panel = new PanelContainer { Position = new Vector2(8, 8) };
        var style = new StyleBoxFlat { BgColor = new Color("e6d5b8", 0.92f), BorderColor = new Color("4a3728") };
        style.SetBorderWidthAll(2);
        style.SetContentMarginAll(8);
        panel.AddThemeStyleboxOverride("panel", style);
        _label = new Label();
        _label.AddThemeColorOverride("font_color", new Color("2b1f16"));
        _label.AddThemeFontSizeOverride("font_size", 14);
        panel.AddChild(_label);
        AddChild(panel);
    }

    public override void _Process(double delta)
    {
        _refresh -= delta;
        if (_refresh > 0) return;
        _refresh = 0.25;
        var sb = new StringBuilder();
        sb.AppendLine($"FPS : {Engine.GetFramesPerSecond():F0}   image : {Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000:F2} ms");
        sb.AppendLine($"Appels de dessin : {Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame):F0}   objets : {Performance.GetMonitor(Performance.Monitor.RenderTotalObjectsInFrame):F0}");
        sb.AppendLine($"Mémoire vidéo : {Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed) / 1048576:F0} Mo   mémoire : {Performance.GetMonitor(Performance.Monitor.MemoryStatic) / 1048576:F0} Mo");
        sb.Append(ExtraLines());
        sb.AppendLine();
        sb.Append("Molette : zoom · ZQSD/flèches : caméra · Tab : souterrain · Espace : pause · 1 à 6 : vitesse ×1, ×2, ×3, ×5, ×10, ×20 · F5/F9 : sauver/charger · F3 : mesures");
        _label.Text = sb.ToString();
    }
}
