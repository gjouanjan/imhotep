using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Pathfinding;
using Imhotep.Simulation.Supply;
using Imhotep.Simulation.World;

namespace Imhotep.Simulation;

/// <summary>
/// Ravitaillement et calendrier de règne. Les vivres sont comptés dans <see cref="SupplyState"/> ; ici, le chantier
/// leur prête des bras (boulangers et brasseurs au village) et en reçoit son allure.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>Null si le chantier se joue sans vivres (mesures de performance, monument sans règne).</summary>
    public SupplyState? Supply { get; internal set; }

    /// <summary>Un boulanger ou brasseur pour vingt personnes au départ : de quoi nourrir tout le monde, avec un peu de marge.</summary>
    private const int PeoplePerBaker = 20;

    /// <summary>Date du calendrier de règne ; null sans calendrier.</summary>
    public ReignDate? Date => StoryDate ?? Supply?.Date;

    /// <summary>Le temps utile d'un pas pour ceux qui travaillent : des ouvriers mal nourris vont moins vite.</summary>
    private float Vigorous(float dt) => Supply == null ? dt : dt * Supply.Vigor;

    /// <summary>Place devant la boulangerie et la brasserie du village, en tuiles.</summary>
    private readonly List<(float X, float Y)> _ovens = new();

    /// <summary>À la fin de la carte : le chemin qui mène aux fours.</summary>
    private void MapSupply()
    {
        _ovens.Clear();
        var near = new List<int>();
        foreach (var b in Camp)
        {
            if (b.Kind is not ("bakery" or "brewery" or "kitchen")) continue;
            for (int y = b.Y - 1; y <= b.Y + b.Depth; y++)
                for (int x = b.X - 1; x <= b.X + b.Width; x++)
                    if (Grid.Walkable(x, y, Grid.Surface) && !near.Contains(Grid.Index(x, y, Grid.Surface)))
                    {
                        near.Add(Grid.Index(x, y, Grid.Surface));
                        _ovens.Add((x + 0.5f, y + 0.5f));
                    }
        }
        if (near.Count > 0) _flows[Station.Village] = new FlowField(Grid, Grid.Surface, near, "village");
    }

    /// <summary>
    /// Donne des vivres et un calendrier au chantier. Une partie commencée sans eux les reçoit à la date qu'elle aurait
    /// atteinte, d'après sa durée ou les blocs déjà posés.
    /// </summary>
    public void AttachSupply()
    {
        if (Supply != null || Config.Monument.Reign is not { } reign) return;
        Supply = new SupplyState(reign.FirstYear, reign.Years * ReignDate.DaysPerYear / Math.Max(1.0, reign.SiteSeconds), Config.Seed);
        double built = (double)Blocks.PlacedCount / Math.Max(1, Blocks.Count) * reign.SiteSeconds;
        Supply.Days = Math.Max(GameSeconds, built) * Supply.DaysPerSecond;
        Supply.Fill(Workers.Count);
        for (int k = CountRole(Role.Baker); k < (Workers.Count + PeoplePerBaker - 1) / PeoplePerBaker; k++)
            if (!RequestRoleChange(Role.Reserve, Role.Baker)) break;
        if (Tick > 0 || _ovens.Count == 0) return;
        // Au premier jour, le village cuit déjà.
        for (int i = 0; i < Workers.Count; i++)
        {
            if (Workers.Role[i] != Role.Baker) continue;
            var (x, y) = OvenSpot(i);
            Workers.Teleport(i, x, y);
            Workers.State[i] = WorkerState.Baking;
        }
    }

    /// <summary>Boulangers et brasseurs devant leurs fours.</summary>
    public int BakersAtWork
    {
        get
        {
            int n = 0;
            for (int i = 0; i < Workers.Count; i++) if (Workers.State[i] == WorkerState.Baking) n++;
            return n;
        }
    }

    /// <summary>Place d'un boulanger ; à plusieurs sur la même, chacun se décale un peu.</summary>
    private (float X, float Y) OvenSpot(int i)
    {
        var (x, y) = _ovens[i % _ovens.Count];
        return (x + (i / 7 % 3 - 1) * 0.28f, y + (i / 3 % 3 - 1) * 0.28f);
    }

    private void UpdateBaker(int i, float dt)
    {
        var w = Workers;
        if (w.PendingRole[i] != NoPendingRole) { BecomeIdle(i); return; }
        switch (w.State[i])
        {
            case WorkerState.ToBakery:
                if (Move(w, i, w.Speed[i], dt)) w.State[i] = WorkerState.Baking;
                break;
            case WorkerState.Baking:
                UpdateHeight(w, i, dt);
                break;
            default:
                w.State[i] = WorkerState.ToBakery;
                if (_ovens.Count == 0) { GoTo(w, i, w.X[i], w.Y[i], Station.None); break; } // carte sans village : on cuit sur place
                var (x, y) = OvenSpot(i);
                GoTo(w, i, x, y, Station.Village);
                break;
        }
    }

    private void UpdateSupply(float dt)
    {
        // Monument achevé : la date reste celle de la fin du chantier.
        if (Supply == null || IsComplete) return;
        int year = Supply.Date.Year;
        Supply.Advance(dt, Workers.Count, BakersAtWork);
        if (Supply.Date.Year != year) Judgement.TellYear(Supply, Config.Monument.Reign);
    }

    /// <summary>Ce qui manque à table, en tête des ralentissements quand c'est grave.</summary>
    private void DiagnoseSupply(List<string> into)
    {
        if (Supply is not { } s) return;
        int needed = s.BakersNeeded(Workers.Count), bakers = CountRole(Role.Baker);
        if (s.Fed < 0.9f && s.Grain <= s.Diet.SacksPerMonth) into.Insert(0, "Le grenier est vide : les ouvriers ont faim et travaillent moins vite.");
        else if (bakers < needed) into.Insert(0, $"Trop peu de boulangers : il en faut {needed} pour nourrir le chantier.");
        else if (s.Fed < 0.9f) into.Add("Rations maigres : les ouvriers se fatiguent et travaillent moins vite.");
    }
}
