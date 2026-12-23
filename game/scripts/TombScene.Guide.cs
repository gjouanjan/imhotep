namespace Imhotep.Game;

/// <summary>Ce que la tombe montre et répond au tutoriel (noms de data/tutoriel.json).</summary>
public partial class TombScene
{
    private void AddTutorial(Dictionary<string, string> args) => Tutorial.On(this, new TutorialScene
    {
        Tour = "tombe", Monument = MonumentId, Camera = Camera, Open = page => _hud.ShowPage(page),
        Is = what => what switch
        {
            "vite" => Sim.Speed >= 14,
            "huile_basse" => Sim.Oil < 12 && !Sim.IsComplete,
            "jugement_rendu" => JudgementShown,
            "acheve" => Sim.IsComplete && !Judging && CampaignSession.CurrentMonument != null,
            _ => false,
        },
        Covered = () => _knowledge.Reading,
        Speed = () => Sim.Speed, SetSpeed = v => Sim.Speed = v,
    }, args);
}
