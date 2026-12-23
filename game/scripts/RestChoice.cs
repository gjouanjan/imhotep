using Godot;
using Imhotep.Simulation;

namespace Imhotep.Game;

/// <summary>
/// Repos des cinq équipes, dans l'onglet des ouvriers : une colonne de fatigue par équipe, et trois boutons pour en laisser
/// zéro, une ou deux souffler à chaque décade. Le choix se change à tout moment ; il vaut pour les décades suivantes.
/// </summary>
public sealed class RestChoice
{
    public static readonly string[] Names = { "La première équipe", "La deuxième équipe", "La troisième équipe", "La quatrième équipe", "La cinquième équipe" };
    private readonly Func<Simulation.Simulation> _sim;
    private readonly List<Button> _buttons = new();
    private readonly List<(Control Cell, ColorRect Bar, Label Off)> _bars = new();
    private const int Tall = 44;

    public RestChoice(Control parent, Func<Simulation.Simulation> sim, Action changed)
    {
        _sim = sim;
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 5);
        parent.AddChild(row);
        for (int p = 0; p < Simulation.Simulation.PhyleCount; p++)
        {
            var cell = new PanelContainer { CustomMinimumSize = new Vector2(0, Tall + 4), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Stop };
            cell.AddThemeStyleboxOverride("panel", MapStyle.Box(new Color("38200f"), WoodStyle.Border, 2, 2));
            row.AddChild(cell);
            var bar = new ColorRect { SizeFlagsVertical = Control.SizeFlags.ShrinkEnd, MouseFilter = Control.MouseFilterEnum.Ignore };
            cell.AddChild(bar);
            var rest = TombUi.Label(cell, 12, "repos");
            rest.HorizontalAlignment = HorizontalAlignment.Center;
            rest.VerticalAlignment = VerticalAlignment.Center;
            rest.MouseFilter = Control.MouseFilterEnum.Ignore;
            _bars.Add((cell, bar, rest));
        }
        var choice = new HBoxContainer();
        choice.AddThemeConstantOverride("separation", 4);
        parent.AddChild(choice);
        string[] names = { "Aucune", "Une", "Deux" };
        string[] tips =
        {
            "Tout le monde travaille. De quoi donner un coup de collier pendant quelques décades ; ensuite les hommes ralentissent et se blessent.",
            "Une équipe sur cinq souffle à chaque décade. La fatigue ne monte plus, mais elle ne redescend guère.",
            "Deux équipes sur cinq soufflent. Les hommes récupèrent vite, et le chantier a moins de bras.",
        };
        for (int k = 0; k < 3; k++)
        {
            int teams = k;
            var b = TombUi.Button(choice, names[k], () => { _sim().SetResting(teams); changed(); }, 15);
            b.TooltipText = tips[k];
            b.ToggleMode = true;
            b.CustomMinimumSize = new Vector2(0, 27);
            b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            _buttons.Add(b);
        }
    }

    public void Refresh()
    {
        var sim = _sim();
        if (sim.Config.Monument.Phyles is not { } def) return;
        for (int k = 0; k < _buttons.Count; k++) _buttons[k].SetPressedNoSignal(k == sim.RestingPhyles);
        for (int p = 0; p < _bars.Count; p++)
        {
            float f = sim.Fatigue(p);
            var (cell, bar, rest) = _bars[p];
            bar.CustomMinimumSize = new Vector2(0, Mathf.Max(2, Tall * f / def.Worst));
            bar.Color = f > def.AccidentFrom ? new Color("b5402a") : f > def.Margin ? new Color("d07a2c") : new Color("3f9d8f");
            rest.Visible = sim.IsResting(p);
            string state = f > def.AccidentFrom ? "à bout : les accidents menacent" : f > def.Margin ? "fatiguée : elle ralentit" : "en forme";
            cell.TooltipText = $"{Names[p]} : {state}{(rest.Visible ? ", au repos cette décade" : "")}.\nFatigue {f / def.Worst * 100:0} %, allure {sim.PhylePace(p) * 100:0} %.";
        }
    }
}
