using Godot;
using Imhotep.Simulation.Campaign;
using Imhotep.Simulation.Supply;

namespace Imhotep.Game;

/// <summary>Suit les serments prêtés : une annonce discrète quand l'un d'eux ne peut plus être tenu. Le chantier, lui, continue.</summary>
public partial class OathWatch : Node
{
    private string _monument = "";
    private Func<Foreman?> _foreman = () => null;
    private Func<Simulation.Judgement?> _facts = () => null;
    private Func<SupplyState?> _supply = () => null;
    private Func<bool> _complete = () => false;
    private readonly HashSet<string> _broken = new();
    private SupplyState? _known;
    private double _timer;

    /// <param name="facts">Bilan du chantier tel qu'il est aujourd'hui, achevé ou non.</param>
    public void Init(string monument, Func<Foreman?> foreman, Func<Simulation.Judgement?> facts, Func<SupplyState?> supply, Func<bool> complete) =>
        (_monument, _foreman, _facts, _supply, _complete) = (monument, foreman, facts, supply, complete);

    public override void _Process(double delta)
    {
        if ((_timer -= delta) > 0) return;
        _timer = 2;
        if (_foreman() is not { Oaths.Count: > 0 } man || _complete() || _supply() is not { } supply || _facts() is not { } facts) return;
        bool silent = !ReferenceEquals(supply, _known); // partie que l'on vient d'ouvrir : le passé est déjà connu
        if (silent) { _known = supply; _broken.Clear(); }
        foreach (var o in CampaignSession.Oaths.SwornWith(man))
            if (OathBook.Broken(o, _monument, facts, false) && _broken.Add(o.Id) && !silent)
                supply.News.Enqueue(new SupplyNews("Un serment est rompu", $"« {o.Name} » ne peut plus être tenu. Le chantier continue comme avant.", true, Icon: "calendrier"));
    }
}
