using Godot;
using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Construction;

namespace Imhotep.Game;

/// <summary>Ce que le chantier montre et répond au tutoriel (noms de data/tutoriel.json).</summary>
public partial class Main
{
    private Tutorial _tutorial = null!;
    private string _crewsBefore = "";

    /// <summary>Une assise, la pente ou le roi attend un ordre : M ouvre alors cet ordre au lieu de la carte.</summary>
    internal bool FlawWaiting => _flaw != null && Sim.FlawedCourse >= 0 || _slope != null && Sim.SlopeAwaitsOrders || _edge != null && Sim.EdgesAwaitOrders || _granite != null && Sim.GraniteAwaitsOrders || _demand != null && Sim.PendingDemand >= 0;

    private void AddTutorial(Dictionary<string, string> args) => _tutorial = Tutorial.On(this, new TutorialScene
    {
        Tour = "pyramide", Monument = Sim.Plan.Definition.Id, Camera = Camera, Is = GuideIs, Open = GuideOpen,
        Look = (place, zoom) => { Camera.TargetZoom = Camera.Fitted(zoom); Look(PlaceOf(place)); },
        Covered = () => ChoosingForeman || _workshop != null || _tools.SkillsOpen || _knowledge.Reading,
        Speed = () => Sim.Speed, SetSpeed = v => Sim.Speed = v,
    }, args);

    /// <summary>Ce que fait cet homme, et à quoi sert son métier.</summary>
    internal string DescribeWorker(int i)
    {
        var trade = Tutorial.Book.Trades[Tutorial.TradeOf(Sim.Workers.Role[i], false)];
        return $"{trade.Name}\nEn ce moment : {WorkerStore.StateLabel(Sim.Workers.State[i])}\n\n{trade.Purpose}\n{trade.When}";
    }

    /// <summary>Lieu du chantier par son nom, au sol.</summary>
    private Vector2 PlaceOf(string name) => name switch
    {
        "carriere" => Iso.ToScreen(20, Sim.Config.MapHeight / 2f),
        "quai" => Iso.ToScreen(Sim.Site.NileX0 - 2f, Sim.Site.EntryY),
        "puits" => Iso.ToScreen(Sim.PitCenter.X, Sim.PitCenter.Y),
        "entree" => Iso.ToScreen(Sim.ShaftX + 0.5f, Sim.ShaftY + 0.5f),
        _ => MonumentCenter,
    };

    private string Crews() => string.Join(',', Enum.GetValues<Role>().Select(r => Sim.CountRole(r) - Sim.PendingFor(r)));

    private void GuideOpen(string what)
    {
        if (what == "crue") { if (_flood is { Shown: false }) _flood.Open(); return; }
        _construction.ShowPage(what);
        if (what == "ouvriers") _crewsBefore = Crews();
    }

    private bool GuideIs(string what) => what switch
    {
        "parement_par_bateau" => Sim.Plan.Definition.Materials.Values.Any(m => m.Origin == "bateau"),
        "reserve" => Sim.CountRole(Role.Reserve) > 0,
        "affectation" => Crews() != _crewsBefore,
        "page:ouvriers" => _construction.Page == "ouvriers",
        "crue_attend" => PlayerWaits(Sim.FleetAwaitsOrders),
        "crue_decidee" => Sim.HasFlood && !Sim.FleetAwaitsOrders,
        "vite" => Sim.Speed >= 14,
        "crue_ouverte" => _flood is { Shown: true },
        "rampe_ouverte" => _ramp is { Shown: true } && Sim.RampAwaitsOrders,
        "malfacon_ouverte" => _flaw is { Shown: true },
        "pente_ouverte" => _slope is { Shown: true },
        "aretes_ouvertes" => _edge is { Shown: true },
        "granit_ouvert" => _granite is { Shown: true },
        "demande_ouverte" => _demand is { Shown: true },
        "savoir_manque" => Sim.BlockingSkill >= 0,
        "nouveau_projet" => Sim.Site.CurrentStage > 0,
        "jugement_rendu" => JudgementShown,
        "acheve" => Sim.IsComplete && !Judging && CampaignSession.CurrentMonument != null,
        "terrain_pret" => Sim.GroundReady(0),
        "caveau_bati" => Sim.GroundReady(0) && Sim.PitReady,
        "pierre" => Sim.Blocks.PlacedCount > 0,
        "assise" => Sim.Site.CurrentCourse > 0,
        "rampe_dessinee" => Sim.Site.CurrentStage > 0 || Sim.Site.DesignOf(0).Decided,
        "place_prise" => !HudShown || Opened || Cutaway is { View: not SiteView.Outside } || Logistics.SelectedBlock >= 0 || Workers.Selected >= 0
            || JudgementShown || _ramp is { Shown: true } || _flaw is { Shown: true } || _flood is { Shown: true } || _slope is { Shown: true } || _edge is { Shown: true } || _granite is { Shown: true } || _demand is { Shown: true },
        _ => false,
    };

    private bool PlayerWaits(bool waiting) => waiting && Sim.PlayerDecides;
}
