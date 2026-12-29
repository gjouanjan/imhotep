using Godot;
using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Construction;
using Imhotep.Simulation.World;

namespace Imhotep.Game;

/// <summary>Ce que ce chantier montre de près quand cela commence, et les écriteaux qui disent où en sont les travaux.</summary>
public partial class Main
{
    private AutoZoom? _zooms;
    private WorkSigns? _signs;

    /// <summary>Neufs à chaque chantier ouvert ou rechargé : ce qui est déjà commencé ne se rejoue pas. « --zoom-auto ID » : ce moment tout de suite.</summary>
    private void AddZooms(Dictionary<string, string> args)
    {
        _zooms?.QueueFree();
        _signs?.QueueFree();
        _signs = new WorkSigns { Name = "Écriteaux" };
        _signs.Init(Camera, () => HudShown && !Occupied && !_measuring && !_underground && Cutaway is not { Moving: true } && (Cutaway is not { View: not SiteView.Outside } || Sim.PitSinking), Signs());
        AddChild(_signs);
        // Mesures et captures : la caméra ne bouge que si on le demande.
        string? shown = args.GetValueOrDefault("zoom-auto");
        if (shown == null && args.Keys.Any(k => k is "screenshot" or "advance" or "nohud" or "mesures" || k.StartsWith("bench"))) { _zooms = null; return; }
        _zooms = new AutoZoom { Name = "Zooms" };
        _zooms.Init(new AutoZoom.Stage(Camera, () => Occupied || !HudShown || _underground || Judging || !_zooms!.Diving && Cutaway is { View: not SiteView.Outside } or { Moving: true, View: SiteView.Outside },
            () => Sim.Speed, v => Sim.Speed = v, Sim.SpeedLevels[2], Shots(), Cutaway == null ? null : inside => Show(inside ? SiteView.Inside : SiteView.Outside)), shown != null);
        AddChild(_zooms);
        if (shown is not null and not "1") _zooms.Play(shown);
    }

    private Vector2 WorkerAt(int i) => Iso.ToScreen(Sim.Workers.X[i], Sim.Workers.Y[i]);

    private List<AutoZoom.Shot> Shots()
    {
        var sim = Sim;
        var list = new List<AutoZoom.Shot>();
        var site = sim.Site;
        // Le sujet est retenu au moment où le travail commence : un homme, un traîneau, une pierre.
        AutoZoom.Shot Follow(string id, string title, string text, Func<int> find, Func<int, Vector2> at, float zoom, float seconds = 9)
        {
            int who = -1;
            return new AutoZoom.Shot(id, title, text, () => (who = find()) >= 0, () => at(who >= 0 ? who : Math.Max(0, find())), zoom, seconds);
        }
        int FirstMan(WorkerState state) { for (int i = 0; i < sim.Workers.Count; i++) if (sim.Workers.State[i] == state) return i; return -1; }

        for (int s = 0; s < sim.Plan.Stages.Count; s++)
        {
            int stage = s;
            if (!sim.GroundSpots.Any(g => g.Stage == stage)) continue;
            list.Add(Follow(stage == 0 ? "sol" : $"sol_{stage}", stage == 0 ? "Le sol se prépare" : "Le terrain s'agrandit",
                "Les remblayeurs emportent le sable au panier ; les maçons nivellent ensuite la roche.",
                () => site.CurrentStage == stage && !site.AllPlaced && !sim.GroundReady(stage) ? FirstMan(WorkerState.Clearing) : -1, WorkerAt, 3.6f));
            if (sim.GroundSpots.Any(g => g.Stage == stage && g.Shaft))
                list.Add(Follow("puits_est", "Les puits de l'est", "Onze puits s'ouvrent au pied du mastaba. Chaque panier remonte à la corde, sous un trépied.",
                    () => site.CurrentStage == stage ? sim.GroundSpots.FindIndex(g => g.Stage == stage && g.Shaft && sim.GroundBaskets[sim.GroundSpots.IndexOf(g)] > 0) : -1, g => Iso.ToScreen(sim.GroundSpots[g].X, sim.GroundSpots[g].Y), 4f));
        }
        if (sim.HasPitGang)
        {
            list.Add(new AutoZoom.Shot("puits", "Le grand puits commence", "Les piqueurs descendent par l'échelle ; au bord, deux équipes remontent les paniers à la corde.",
                () => sim.PitSinking && FirstMan(WorkerState.Sinking) >= 0, () => PlaceOf("puits"), 5f, 12));
            list.Add(new AutoZoom.Shot("caveau", "Le caveau du roi", "Au fond du puits, les terrassiers assemblent les blocs de granit d'Assouan.",
                () => sim.VaultBuilt > 0, () => PlaceOf("puits"), 4f, 9) { Inside = true });
        }
        if (sim.HasShaft && Cutaway != null)
            list.Add(new AutoZoom.Shot("galeries", sim.HasPitGang ? "Les galeries s'ouvrent" : "Le creusement commence", "Un ou deux hommes taillent la roche ; derrière eux, les paniers passent de main en main.",
                () => sim.DugCells > (sim.HasPitGang ? sim.PitCells : 0), () => PlaceOf("entree"), 4f, 9) { Inside = true });
        list.Add(Follow("livraison", "Les premières pierres arrivent", "Un traîneau quitte la carrière, tiré jusqu'à l'entrepôt.",
            () => { var sl = sim.Sledges; for (int k = 0; k < sl.Count; k++) if (sl.Block[k] >= 0 && sim.Blocks.State[sl.Block[k]] == BlockState.Hauling && sl.HasRoute(k)) return k; return -1; }, k => Iso.ToScreen(sim.Sledges.X[k], sim.Sledges.Y[k]), 4f));
        if (sim.Plan.Definition.Materials.Values.Any(m => m.Origin == "bateau"))
            list.Add(new AutoZoom.Shot("bateau", "Le premier bateau accoste", "Il apporte la pierre des carrières lointaines ; les hommes la déchargent au quai.",
                () => site.Boat == BoatState.Docked && site.BoatLoad > 0, () => Iso.ToScreen(site.BoatX, site.BoatY), 2.4f));
        list.Add(Follow("pose", "La première pierre est posée", "Le monument sort de terre.",
            () => sim.Blocks.PlacedCount == 0 ? -1 : Enumerable.Range(0, sim.Blocks.Count).FirstOrDefault(b => sim.Blocks.State[b] is BlockState.Placed or BlockState.Finished, -1), b => { var (x, y, _) = sim.BlockPosition(b); return Iso.ToScreen(x, y); }, 3.6f));
        return list;
    }

    private List<WorkSigns.Sign> Signs()
    {
        var sim = Sim;
        static string Percent(float done) => $"{Math.Floor(done * 100):0} %";
        Vector2 Above(Vector2 at, float meters) => at - new Vector2(0, meters * (Iso.PxPerMeter ?? 8f));
        bool Outside() => Cutaway is not { Mix: > 0 };
        Vector2 Ground() { var c = sim.Plan.Stages[sim.Site.CurrentStage][0]; return Iso.ToScreen(c.X0 / 2f, c.Y0 / 2f); }
        return new List<WorkSigns.Sign>
        {
            new(Ground, () =>
            {
                int stage = sim.Site.CurrentStage;
                if (!Outside() || sim.Site.AllPlaced || sim.GroundReady(stage)) return null;
                if (sim.GroundProgress(stage) is var ground and < 1) return ("Préparation du sol", ground, Percent(ground));
                int all = sim.GroundSpots.Count(g => g.Stage == stage && g.Shaft), done = Enumerable.Range(0, sim.GroundSpots.Count).Count(g => sim.GroundSpots[g] is { Shaft: true } s && s.Stage == stage && sim.GroundBaskets[g] >= s.Baskets);
                return ("Puits de l'est", sim.ShaftProgress(stage), $"{done} sur {all} achevés");
            }),
            new(() => Cutaway is CutawayView { Mix: > 0 } cut ? cut.PitTop : Above(PlaceOf("puits"), 5), () =>
            {
                if (!sim.HasPitGang || !sim.GroundReady(0) || sim.PitReady) return null;
                if (sim.PitDepth < 1) return ("Grand puits", sim.PitDepth, $"{sim.PitMeters:0} m sur {Simulation.Simulation.PitMetersTotal:0}");
                return sim.PitDug ? ("Caveau de granit", sim.VaultBuilt / (float)Math.Max(1, sim.VaultStones), $"{sim.VaultBuilt} pierres sur {sim.VaultStones}") : ("Descenderie", sim.RampOpened, Percent(sim.RampOpened));
            }),
            new(() => Above(PlaceOf("entree"), 4), () =>
            {
                if (!Outside() || !sim.HasShaft || Cutaway == null || !sim.GroundReady(0) || sim.HasPitGang && !sim.PitReady) return null;
                int from = sim.HasPitGang ? sim.PitCells : 0, all = sim.DigPlan.Count - from, dug = sim.DugCells - from;
                return dug >= all || all <= 0 ? null : (sim.HasPitGang ? "Galeries" : "Descenderie et chambre", dug / (float)all, Percent(dug / (float)all));
            }),
            new(Ground, () =>
            {
                // Seulement la première assise d'un projet : ensuite, c'est le monument lui-même qui montre où il en est.
                var site = sim.Site;
                if (!Outside() || site.AllPlaced || !sim.FoundationsReady || sim.Plan.Courses[site.CurrentCourse].Layer > 0) return null;
                int placed = site.PlacedPerCourse[site.CurrentCourse], all = sim.Plan.Courses[site.CurrentCourse].Count;
                return ("Première assise", placed / (float)all, $"{placed} pierres sur {all}");
            }),
        };
    }
}
