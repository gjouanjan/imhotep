using Godot;
using Imhotep.Simulation.Supply;

namespace Imhotep.Game;

/// <summary>Les trois boutons de rations du panneau « Vivres ».</summary>
public sealed class RationChoice
{
    private readonly List<Button> _buttons = new();

    public RationChoice(Control parent, SupplyState supply, Action changed)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 4);
        parent.AddChild(row);
        string[] names = { "Maigres", "Ordinaires", "Larges" };
        string[] tips = { "Trois quarts de ration : le grain dure plus longtemps, mais le travail ralentit.", "Dix pains et deux cruches de bière par jour.", "Un quart de plus : les ouvriers vont un peu plus vite, le grain part plus vite aussi." };
        for (int k = 0; k < 3; k++)
        {
            var level = (RationLevel)k;
            var b = TombUi.Button(row, names[k], () => { supply.Ration = level; changed(); }, 15);
            b.TooltipText = $"Rations {names[k].ToLower()}. {tips[k]}";
            b.ToggleMode = true;
            b.CustomMinimumSize = new Vector2(0, 27);
            b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            _buttons.Add(b);
        }
    }

    public void Mark(RationLevel now)
    {
        for (int r = 0; r < _buttons.Count; r++) _buttons[r].SetPressedNoSignal(r == (int)now);
    }
}
