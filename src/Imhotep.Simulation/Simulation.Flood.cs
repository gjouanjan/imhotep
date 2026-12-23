using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Pathfinding;
using Imhotep.Simulation.Supply;
using Imhotep.Simulation.World;

namespace Imhotep.Simulation;

/// <summary>
/// Quatrième décision du joueur : la crue. Le Nil haut porte les bateaux chargés du calcaire fin de Tourah pendant les
/// quatre mois d'Akhet. Le joueur choisit combien il en envoie ; leurs équipages sont pris sur les haleurs. La pierre
/// s'entasse au quai et doit durer jusqu'à la crue suivante. Le reste de l'année, un bateau léger en apporte très peu.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>Jours laissés au joueur au début d'Akhet ; ensuite la flotte part avec l'ordre en cours.</summary>
    private const int DaysToDecide = 10;
    private int _floodYear = -1, _lightMonth = -1, _usedBefore, _used;

    public bool HasFlood => Supply != null && Config.Monument.Flood != null;
    /// <summary>Bateaux à envoyer à chaque crue : l'ordre vaut jusqu'à ce que le joueur en change.</summary>
    public int Fleet { get; private set; }
    /// <summary>Bateaux partis cette saison ; 0 hors de la crue.</summary>
    public int FleetOut { get; private set; }
    /// <summary>Pierres de Tourah entassées au quai, et pierres encore attendues par bateau.</summary>
    public int StoneStock { get; private set; }
    public int StoneExpected { get; private set; }
    /// <summary>Pierres de Tourah prises au tas pendant l'année écoulée, et depuis la dernière crue.</summary>
    public int StoneUsedLastYear => _usedBefore;
    public int StoneUsedSince => _used;

    private bool InFlood => Supply!.Date.Season == Season.Akhet;
    /// <summary>La crue est là et la flotte n'est pas encore partie.</summary>
    public bool FleetAwaitsOrders => HasFlood && !Site.AllPlaced && InFlood && _floodYear != Supply!.Date.Year;

    /// <summary>Pierres de Tourah que ce nombre de bateaux rapporte par une crue ordinaire.</summary>
    public int FleetLoad(int boats) => boats * Config.Monument.Flood!.StonesPerBoat;
    public int FleetCrew(int boats) => boats * Config.Monument.Flood!.Crew;

    /// <summary>Pierres de Tourah encore à livrer sur l'assise pour ce projet du roi, tas non déduit.</summary>
    public int StoneToCome(bool wholePlan = false)
    {
        int n = 0;
        for (int b = Math.Max(0, _nextBoatBlock); b < Blocks.Count; b++)
        {
            if (!wholePlan && Plan.Courses[Blocks.Course[b]].Stage > Site.CurrentStage) break;
            if (Blocks.State[b] == BlockState.Planned && IsBoatMaterial(b)) n++;
        }
        return n;
    }

    public bool OrderFleet(int boats)
    {
        if (!HasFlood || boats < 1 || boats > Config.Monument.Flood!.MostBoats) return false;
        Fleet = boats;
        if (FleetAwaitsOrders) SendFleet();
        return true;
    }

    private void StartFlood()
    {
        if (!HasFlood) return;
        Fleet = Config.Monument.Flood!.Boats;
        if (InFlood) return;
        // Chantier déjà avancé, hors de la crue : la dernière flotte a laissé un tas à moitié entamé.
        _floodYear = Supply!.Date.Year;
        StoneStock = FleetLoad(Fleet) / 2;
        _usedBefore = FleetLoad(Fleet);
    }

    private void SendFleet()
    {
        int year = Supply!.Date.Year;
        _floodYear = year;
        (_usedBefore, _used) = (_used, 0);
        StoneExpected += Math.Clamp((int)MathF.Round(FleetLoad(Fleet) * Supply.Flood(year)), 0, Math.Max(0, StoneToCome(true) - StoneStock - StoneExpected));
        // Il reste toujours de quoi tirer un traîneau.
        int crew = Math.Min(FleetCrew(Fleet), CountRole(Role.Hauler) - Sledges.CrewSize);
        for (int k = 0; k < crew && RequestRoleChange(Role.Hauler, Role.Boatman); k++) { }
        FleetOut = Fleet;
        Supply.News.Enqueue(new SupplyNews("Le Nil monte", $"{(Fleet == 1 ? "Un bateau part" : $"{Fleet} bateaux partent")} pour Tourah avec {Math.Max(0, crew)} de tes haleurs. Ils reviendront à la décrue.", false, Icon: "bateau"));
    }

    private void UpdateFlood()
    {
        if (!HasFlood) return;
        var date = Supply!.Date;
        if (InFlood)
        {
            if (FleetAwaitsOrders && (!PlayerDecides || date.Month > 1 || date.Day > DaysToDecide)) SendFleet();
        }
        else
        {
            if (FleetOut > 0)
            {
                FleetOut = 0;
                while (RequestRoleChange(Role.Boatman, Role.Hauler)) { }
            }
            int month = date.Year * 16 + (int)date.Season * 4 + date.Month;
            if (month != _lightMonth && date.Season != Season.Epagomenal)
            {
                _lightMonth = month;
                StoneExpected += Math.Clamp(Config.Monument.Flood!.LowWaterStones, 0, Math.Max(0, StoneToCome(true) - StoneStock - StoneExpected));
            }
        }
        LandStone();
    }

    /// <summary>Le tas alimente les places du quai, où les traîneaux viennent charger.</summary>
    private void LandStone()
    {
        if (StoneStock <= 0) return;
        int slot = Array.IndexOf(Site.QuaySlotBlock, -1);
        if (slot < 0) return;
        int future = CountFutureProduced();
        int b = NextProducible(true, ref _nextBoatBlock, ref future);
        if (b < 0) return;
        _nextBoatBlock = b + 1;
        StoneStock--;
        _used++;
        PutOnQuay(b, slot);
    }

    /// <summary>Pierres que le prochain bateau peut charger, et secondes avant son arrivée : les voyages se partagent la saison.</summary>
    private float NextVoyage()
    {
        if (!InFlood) return Config.Monument.Techniques.BoatPeriod;
        double days = 120 - ((Supply!.Date.Month - 1) * ReignDate.DaysPerMonth + Supply.Date.Day);
        int voyages = Math.Max(1, (StoneExpected + Config.Monument.Techniques.BoatCapacity - 1) / Config.Monument.Techniques.BoatCapacity);
        return Math.Max(Config.Monument.Techniques.BoatPeriod, (float)(days / Supply.DaysPerSecond / voyages) - 90f);
    }

    private void UpdateBoatman(int i, float dt)
    {
        var w = Workers;
        if (!InFlood && w.PendingRole[i] == NoPendingRole) w.PendingRole[i] = (byte)Role.Hauler;
        switch (w.State[i])
        {
            case WorkerState.Aboard:
                UpdateHeight(w, i, dt);
                if (w.PendingRole[i] == NoPendingRole) break;
                // Ils débarquent un par un, pas tous sur la même dalle.
                if ((w.Timer[i] -= dt) <= 0) BecomeIdle(i);
                break;
            case WorkerState.ToBoat:
                if (Move(w, i, w.Speed[i], dt)) { w.State[i] = WorkerState.Aboard; w.Timer[i] = i % 97 * 0.6f; }
                break;
            default:
                if (w.PendingRole[i] != NoPendingRole) { BecomeIdle(i); break; }
                w.State[i] = WorkerState.ToBoat;
                GoTo(w, i, Site.QuayTiles.X1 + 0.6f, Site.QuayTiles.Y0 + 0.5f + i % 8, Station.Quay);
                break;
        }
    }

    private void DiagnoseFlood(List<string> into)
    {
        if (!HasFlood || Site.AllPlaced) return;
        if (StoneStock > 0 || Site.BoatPile > 0) return;
        int waiting = 0, course = Site.CurrentCourse;
        for (int b = Plan.CourseStart[course]; b < Plan.CourseStart[course + 1]; b++)
            if (Blocks.State[b] == BlockState.Planned && IsBoatMaterial(b)) waiting++;
        if (waiting == 0) return;
        if (GraniteHeightAwaitsOrders && Plan.Courses[course].Layer >= Granite!.Check) return; // ce n'est pas le bateau qu'on attend
        bool granite = Plan.Courses[course].Layer < GraniteCourses;
        if (InFlood) { into.Add($"{(granite ? "Granit d'Assouan" : "Calcaire de Tourah")} : {waiting} blocs de cette assise attendent le prochain bateau."); return; }
        var d = Supply!.Date;
        int months = d.Season == Season.Epagomenal ? 1 : (3 - (int)d.Season) * 4 - d.Month + 1;
        into.Insert(0, $"Plus de {(granite ? "granit d'Assouan" : "calcaire de Tourah")} : {waiting} blocs manquent à cette assise, et la crue revient dans {months} mois.");
    }

    private void WriteFlood(BinaryWriter w)
    {
        w.Write(Fleet); w.Write(FleetOut); w.Write(StoneStock); w.Write(StoneExpected);
        w.Write(_floodYear); w.Write(_lightMonth); w.Write(_usedBefore); w.Write(_used); w.Write(Site.BoatPile);
    }

    private void ReadFlood(BinaryReader r)
    {
        Fleet = r.ReadInt32(); FleetOut = r.ReadInt32(); StoneStock = r.ReadInt32(); StoneExpected = r.ReadInt32();
        _floodYear = r.ReadInt32(); _lightMonth = r.ReadInt32(); _usedBefore = r.ReadInt32(); _used = r.ReadInt32(); Site.BoatPile = r.ReadInt32();
    }
}
