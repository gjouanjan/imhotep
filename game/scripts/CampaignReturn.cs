using Godot;

namespace Imhotep.Game;

/// <summary>
/// Lien entre un chantier ouvert depuis la carte et la campagne : carte (touche M) et menu principal,
/// et enregistrement du monument dès qu'il est achevé. Utilisable par toute scène de chantier.
/// </summary>
public partial class CampaignReturn : CanvasLayer
{
    private string _monument = "";
    private Func<Simulation.Judgement?> _judgement = () => null;
    private Func<bool> _isComplete = () => false;
    private Action _save = () => { };
    private Func<(Simulation.Campaign.Foreman? Foreman, IEnumerable<string> Skills)> _carried = () => (null, Array.Empty<string>());
    private Button _button = null!;
    private double _timer;
    private bool _done;

    /// <param name="carried">Contremaître, avec les serments prêtés, et savoir-faire acquis, gardés pour les chantiers suivants.</param>
    /// <param name="save">Enregistre le chantier en cours (voir <see cref="CampaignSession.SitePath"/>) avant de quitter la scène.</param>
    public void Init(string monument, Func<bool> isComplete, Func<Simulation.Judgement?> judgement, Func<(Simulation.Campaign.Foreman? Foreman, IEnumerable<string> Skills)> carried, Action save) =>
        (_monument, _isComplete, _judgement, _carried, _save) = (monument, isComplete, judgement, carried, save);

    public override void _Ready()
    {
        _button = MiniMap.Of(GetParent()).AddTool("carte", "Carte d'Égypte (M). Le chantier est enregistré.", Leave);
        var menu = SiteMenu.Of(GetParent());
        menu.Add(10, "Carte d'Égypte", Leave);
        menu.Add(50, "Menu principal", () => { _save(); CampaignSession.ReturnHome(GetTree()); });
    }

    public override void _Process(double delta)
    {
        _timer -= delta;
        if (_timer > 0) return;
        _timer = 0.5;
        if (!_isComplete()) { _done = false; return; } // sauvegarde plus ancienne rechargée : une autre fin aura son propre bilan
        if (_done) return;
        _done = true;
        var (foreman, skills) = _carried();
        CampaignSession.MarkCompleted(_monument, _judgement(), foreman, skills);
        _button.TooltipText = "Monument achevé : revenir à la carte (M)";
        _button.AddThemeStyleboxOverride("normal", WoodStyle.Plate("turquoise"));
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        // Devant une malfaçon ou une roche qui trahit, M donne son ordre au lieu de quitter le chantier.
        if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.M } && GetParent() is not (Main { FlawWaiting: true } or TombScene { RockWaiting: true })) Leave();
    }

    private void Leave()
    {
        _save();
        CampaignSession.ReturnToMap(GetTree());
    }
}
