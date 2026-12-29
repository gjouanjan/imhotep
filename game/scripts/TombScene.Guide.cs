namespace Imhotep.Game;

/// <summary>Ce que la tombe montre et répond au tutoriel (noms de data/tutoriel.json).</summary>
public partial class TombScene
{
    private Tutorial _tutorial = null!;

    private void AddTutorial(Dictionary<string, string> args) => _tutorial = Tutorial.On(this, new TutorialScene
    {
        Tour = Kind, Monument = MonumentId, Camera = Camera, Open = page => _hud.ShowPage(page),
        Is = what => what switch
        {
            "vite" => Sim.Speed >= 14,
            "huile_basse" => Sim.Oil < 12 && !Sim.IsComplete,
            "visee_ouverte" => _rock is { AboutAxis: true },
            "temple_ouvert" => Sim.IsTemple && !Sim.IsBuilt && Sim.TempleOpen && !Sim.IsComplete,
            "salle_monte" => Sim.Raising && Sim.StonesLaid > 0,
            "salle_couverte" => Sim.Raised && !Sim.HallEmptied,
            "porte_rampe" => Sim.IsGate && !Sim.IsDomain && Sim.Raised && !Sim.HallEmptied,
            "porte_convoi" => Sim.IsGate && !Sim.IsDomain && Sim.Convoying && Sim.MonolithsSet < 6,
            "porte_obelisque" => Sim.IsGate && !Sim.IsDomain && Sim.Convoying && Sim.MonolithsSet >= 6,
            "domaine_voute" => Sim.IsDomain && Sim.MagazinesDone > 0,
            "domaine_geant" => Sim.IsDomain && Sim.Convoying && Sim.MonolithsSet == 0,
            "roche_ouverte" => RockShown && _rock is { AboutDecor: false, AboutAxis: false },
            "cartouches_lisibles" => View.NamesShown && !Sim.IsComplete,
            "decor_ouvert" => _rock is { AboutDecor: true },
            "serment_avance" => Sim.Foreman?.Oaths.Contains("avance") == true && Sim.Progress > 0.08f && !Sim.IsComplete,
            "decor_choisi" => View.SelectedRoom >= 0 && !RockShown && Sim.CanSketch(View.SelectedRoom) && Sim.RoomReached(View.SelectedRoom, Simulation.Excavation.CellStage.Cut),
            "jugement_rendu" => JudgementShown,
            "acheve" => Sim.IsComplete && !Judging && CampaignSession.CurrentMonument != null,
            _ => false,
        },
        Covered = () => ChoosingForeman || _knowledge.Reading,
        Speed = () => Sim.Speed, SetSpeed = v => Sim.Speed = v,
    }, args);
}
