namespace Imhotep.Game;

/// <summary>Ce que la tombe montre et répond au tutoriel (noms de data/tutoriel.json).</summary>
public partial class TombScene
{
    private Tutorial _tutorial = null!;

    private void AddTutorial(Dictionary<string, string> args) => _tutorial = Tutorial.On(this, new TutorialScene
    {
        Tour = "tombe", Monument = MonumentId, Camera = Camera, Open = page => _hud.ShowPage(page),
        Is = what => what switch
        {
            "vite" => Sim.Speed >= 14,
            "huile_basse" => Sim.Oil < 12 && !Sim.IsComplete,
            "roche_ouverte" => RockShown,
            "decor_choisi" => View.SelectedRoom >= 0 && !RockShown && Sim.CanSketch(View.SelectedRoom) && Sim.RoomReached(View.SelectedRoom, Simulation.Excavation.CellStage.Cut),
            "jugement_rendu" => JudgementShown,
            "acheve" => Sim.IsComplete && !Judging && CampaignSession.CurrentMonument != null,
            _ => false,
        },
        Covered = () => ChoosingForeman || _knowledge.Reading,
        Speed = () => Sim.Speed, SetSpeed = v => Sim.Speed = v,
    }, args);
}
