using Godot;

namespace Imhotep.Game;

/// <summary>
/// Lien entre un chantier ouvert depuis la carte et la campagne : bouton « Carte » (touche M),
/// et enregistrement du monument dès qu'il est achevé. Utilisable par toute scène de chantier.
/// </summary>
public partial class CampaignReturn : CanvasLayer
{
    private string _monument = "";
    private Func<bool> _isComplete = () => false;
    private Action _save = () => { };
    private Button _button = null!;
    private double _timer;
    private bool _done;

    /// <param name="save">Enregistre le chantier en cours (voir <see cref="CampaignSession.SitePath"/>) avant de quitter la scène.</param>
    public void Init(string monument, Func<bool> isComplete, Action save) => (_monument, _isComplete, _save) = (monument, isComplete, save);

    public override void _Ready()
    {
        _button = new Button { Text = "Carte d'Égypte (M)", Position = new Vector2(8, 54), FocusMode = Control.FocusModeEnum.None, Theme = MapStyle.Theme };
        _button.Pressed += Leave;
        AddChild(_button);
        _done = CampaignSession.Progress.IsCompleted(_monument);
    }

    public override void _Process(double delta)
    {
        _timer -= delta;
        if (_done || _timer > 0) return;
        _timer = 0.5;
        if (!_isComplete()) return;
        _done = true;
        CampaignSession.MarkCompleted(_monument);
        _button.Text = "Monument achevé : revenir à la carte (M)";
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.M }) Leave();
    }

    private void Leave()
    {
        _save();
        CampaignSession.ReturnToMap(GetTree());
    }
}
