using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.Pathfinding;
using Imhotep.Simulation.Supply;

namespace Imhotep.Simulation;

/// <summary>
/// Demandes du roi (« demandes » du monument). Le chantier continue pendant que le joueur réfléchit ; passé le délai, le
/// contremaître obéit à sa façon. Les hommes prêtés quittent vraiment le chantier, puis reviennent à leur métier, parfois avec
/// un savoir-faire de plus. Ceux du temple restent sous les yeux du joueur, et le monument n'est achevé qu'avec lui.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>Annexe qui se bâtit sur ordre du joueur.</summary>
    public const string TempleKind = "temple_est";

    /// <summary>Hommes partis pour une demande. Masons et Haulers : ceux qui n'ont pas encore quitté leur travail.</summary>
    private sealed class Mission { public int Demand, Masons, Haulers; public double From, Until; }

    private readonly List<Mission> _missions = new();
    private int[] _answers = Array.Empty<int>();
    private double[] _askedOn = Array.Empty<double>();

    public bool HasDemands => Supply != null && Config.Monument.Demands is { Count: > 0 };
    public IReadOnlyList<RoyalDemandDef> Demands => Config.Monument.Demands ?? (IReadOnlyList<RoyalDemandDef>)Array.Empty<RoyalDemandDef>();

    /// <summary>Ordre donné à une demande, ou -1.</summary>
    public int AnswerTo(int demand) => demand < _answers.Length ? _answers[demand] : -1;

    /// <summary>Demande qui attend la réponse du joueur, ou -1.</summary>
    public int PendingDemand
    {
        get
        {
            if (!HasDemands) return -1;
            for (int d = 0; d < _answers.Length; d++) if (_answers[d] < 0 && Raised(Demands[d])) return d;
            return -1;
        }
    }

    private int DemandLayer => Site.CurrentStage < Plan.Stages.Count - 1 ? -1 : Plan.Courses[Math.Min(Site.CurrentCourse, Plan.Courses.Count - 1)].Layer;
    private bool Raised(RoyalDemandDef d) => Site.AllPlaced || d.Course >= 0 && DemandLayer >= d.Course;

    /// <summary>Jours avant que le contremaître ne réponde à la place du joueur.</summary>
    public int DemandDaysLeft(int demand) => _askedOn[demand] < 0 ? Demands[demand].Days : Math.Max(0, (int)Math.Ceiling(_askedOn[demand] + Demands[demand].Days - Supply!.Days));

    /// <summary>Hommes prêtés à un autre ouvrage en ce moment, ou occupés au temple.</summary>
    public int MenAway => Workers.Role.Count(r => r == Role.Envoy);
    /// <summary>Mois avant le retour des hommes partis pour cette demande ; 0 s'ils sont là.</summary>
    public int MonthsLeft(int demand) => _missions.Find(m => m.Demand == demand) is { } m ? Math.Max(1, (int)Math.Round((m.Until - Supply!.Days) * 12 / ReignDate.DaysPerYear)) : 0;

    // ------------------------------------------------------------------ temple

    private int TempleDemand => Config.Monument.Demands?.FindIndex(d => d.Orders.Any(o => o.Place == "temple")) ?? -1;
    /// <summary>Le temple reste à décider ou à finir : le monument n'est pas achevé sans lui.</summary>
    public bool TemplePending => HasDemands && TempleDemand is >= 0 and var d && (_answers[d] < 0 || _missions.Any(m => m.Demand == d));
    /// <summary>Avancement du temple, de 0 à 1 ; 0 s'il ne se bâtira pas.</summary>
    public float TempleProgress
    {
        get
        {
            if (Told) return Math.Clamp(_now.Wall, 0f, 1f); // le récit le bâtit lui-même
            if (!HasDemands || TempleDemand is not (>= 0 and var d) || _answers[d] < 0 || Demands[d].Orders[_answers[d]].Place != "temple") return 0f;
            return _missions.Find(m => m.Demand == d) is { } m ? Math.Clamp((float)((Supply!.Days - m.From) / (m.Until - m.From)), 0f, 0.999f) : 1f;
        }
    }
    public bool TempleInBrick => Told || HasDemands && TempleDemand is >= 0 and var d && _answers[d] >= 0 && Demands[d].Orders[_answers[d]].Brick;

    // ------------------------------------------------------------------ ordres

    /// <summary>Répond à une demande. Les hommes partent dès qu'ils ont fini leur tâche.</summary>
    public bool AnswerDemand(int demand, int order) => AnswerDemand(demand, order, false);

    private bool AnswerDemand(int demand, int order, bool byForeman)
    {
        if (demand < 0 || demand != PendingDemand || order < 0 || order >= Demands[demand].Orders.Count) return false;
        var (d, o) = (Demands[demand], Demands[demand].Orders[order]);
        _answers[demand] = order;
        Register.Add(new SiteEvent(SiteEventKind.DemandAnswered, Tick, demand, byForeman ? order + ByForeman : order));
        if (o.Men == 0) return true;
        int Send(Role from, int wanted)
        {
            // Il reste toujours de quoi tirer une pierre et la poser.
            int n = Math.Clamp(CountRole(from) - PendingFor(from) - (from == Role.Hauler ? Sledges.CrewSize : 4), 0, wanted), sent = 0;
            while (sent < n && RequestRoleChange(from, Role.Envoy)) sent++;
            return sent;
        }
        var mission = new Mission { Demand = demand, Masons = Send(Role.Mason, o.Masons), Haulers = Send(Role.Hauler, o.Haulers), From = Supply!.Days, Until = Supply.Days + o.Years * ReignDate.DaysPerYear };
        _missions.Add(mission);
        Supply.News.Enqueue(new SupplyNews(d.Name, $"{(byForeman ? "Ton ordre s'est fait attendre : le contremaître a répondu pour toi. " : "")}{mission.Masons + mission.Haulers} hommes {(o.Place == "temple" ? "commencent le temple" : "quittent le chantier")}, pour {Span(o.Years)}.", false, Icon: "ouvriers"));
        return true;
    }

    /// <summary>« 6 mois », « 1 an et demi », « 2 ans ».</summary>
    public static string Span(float years)
    {
        int months = (int)MathF.Round(years * 12), whole = months / 12, rest = months % 12;
        if (whole == 0) return $"{rest} mois";
        return $"{whole} an{(whole > 1 ? "s" : "")}" + (rest == 0 ? "" : rest == 6 ? " et demi" : $" et {rest} mois");
    }

    private void StartDemands()
    {
        _answers = new int[Demands.Count];
        _askedOn = new double[Demands.Count];
        Array.Fill(_answers, -1);
        Array.Fill(_askedOn, -1);
        if (!HasDemands) return;
        // Monument commencé d'avance (mesures, captures) : ce qui a été demandé plus bas est réglé, et les hommes sont revenus.
        for (int d = 0; d < _answers.Length; d++)
            if (Demands[d].Course >= 0 && (Site.AllPlaced || DemandLayer > Demands[d].Course)) _answers[d] = Demands[d].Default;
    }

    private void UpdateDemands()
    {
        if (!HasDemands) return;
        for (int k = _missions.Count - 1; k >= 0; k--) if (Supply!.Days >= _missions[k].Until) ComeBack(_missions[k]);
        if (PendingDemand is not (>= 0 and var d)) return;
        if (_askedOn[d] < 0) _askedOn[d] = Supply!.Days;
        if (!PlayerDecides || DemandDaysLeft(d) == 0) AnswerDemand(d, Demands[d].Default, PlayerDecides);
    }

    private void ComeBack(Mission m)
    {
        _missions.Remove(m);
        var w = Workers;
        for (int i = 0; i < w.Count; i++)
            if (w.Role[i] == Role.Envoy && (w.Task[i] < 0 || w.Task[i] / 2 == m.Demand)) w.PendingRole[i] = (byte)(w.Task[i] >= 0 && w.Task[i] % 2 == 1 ? Role.Mason : Role.Hauler);
            else if (w.PendingRole[i] == (byte)Role.Envoy) w.PendingRole[i] = NoPendingRole; // jamais parti
        var (d, o) = (Demands[m.Demand], Demands[m.Demand].Orders[_answers[m.Demand]]);
        string learnt = "";
        foreach (var (id, part) in o.Teaches ?? new())
            if (Skills != null && Skills.Catalogue.IndexOf(id) is >= 0 and var k && !Skills.Has(k))
            {
                Skills.Learn(k, part, $"Les hommes revenus d'ailleurs l'ont appris là-bas : {d.Name}.");
                learnt = $" Ils rapportent un savoir-faire : « {Skills.Catalogue.Skills[k].Name} ».";
            }
        Supply!.News.Enqueue(o.Place == "temple"
            ? new SupplyNews("Le temple est debout", o.Brick ? "Ses murs de brique sont enduits et blanchis. Les offrandes peuvent commencer." : "Ses murs de calcaire sont dressés. Les offrandes peuvent commencer.", false, Icon: "ciseau")
            : new SupplyNews("Tes hommes reviennent", $"{d.Name} : le travail est fait.{learnt}", false, Icon: "ouvriers"));
    }

    /// <summary>Homme prêté : il gagne le quai, la piste du sud ou le temple, et y reste jusqu'à la fin.</summary>
    private void UpdateEnvoy(int i, float dt)
    {
        var w = Workers;
        switch (w.State[i])
        {
            case WorkerState.Aboard: // parti : plus personne à montrer
                UpdateHeight(w, i, dt);
                if (w.PendingRole[i] != NoPendingRole && (w.Timer[i] -= dt) <= 0) BecomeIdle(i);
                break;
            case WorkerState.Leveling: // au temple
                UpdateHeight(w, i, dt);
                if (w.PendingRole[i] != NoPendingRole) BecomeIdle(i);
                break;
            case WorkerState.ToBoat:
                if (!Move(w, i, w.Speed[i], dt)) break;
                bool here = w.Task[i] >= 0 && Demands[w.Task[i] / 2].Orders[_answers[w.Task[i] / 2]].Place == "temple";
                w.State[i] = here ? WorkerState.Leveling : WorkerState.Aboard;
                w.Timer[i] = i % 97 * 0.6f;
                break;
            default:
                if (w.PendingRole[i] != NoPendingRole) { BecomeIdle(i); break; }
                if (_missions.Find(m => m.Masons + m.Haulers > 0) is not { } mission) { w.PendingRole[i] = (byte)Role.Hauler; break; }
                bool mason = mission.Masons > 0;
                if (mason) mission.Masons--; else mission.Haulers--;
                w.Task[i] = mission.Demand * 2 + (mason ? 1 : 0);
                w.State[i] = WorkerState.ToBoat;
                Depart(i, Demands[mission.Demand].Orders[_answers[mission.Demand]].Place);
                break;
        }
    }

    private void Depart(int i, string place)
    {
        var q = Site.QuayTiles;
        int south = Math.Max(Site.EntryY + 9, Plan.TileY0 + Plan.TileD + 3);
        if (place == "temple" && Camp.FindIndex(b => b.Kind == TempleKind) is >= 0 and var t)
        {
            // Autour des murs, du côté du Nil : on y arrive par le quai, sans longer la pyramide.
            var b = Camp[t];
            int n = i % 14;
            var (x, y) = n < 6 ? (b.X + b.Width + 0.3f, b.Y + 0.2f + n * (b.Depth - 0.4f) / 5) : n < 10 ? (b.X + 0.3f + (n - 6) * (b.Width - 0.4f) / 3, b.Y - 0.35f) : (b.X + 0.3f + (n - 10) * (b.Width - 0.4f) / 3, b.Y + b.Depth + 0.35f);
            GoTo(Workers, i, x, y, Station.Quay);
        }
        else if (place == "sud") GoTo(Workers, i, Plan.TileX0 + Plan.TileW + 1.5f + i % 3 * 0.5f, south + 12 + i % 5, Station.Quay);
        else GoTo(Workers, i, q.X1 + 0.6f, q.Y0 + 0.5f + i % 8, Station.Quay);
    }

    private void DiagnoseDemands(List<string> into)
    {
        if (!HasDemands) return;
        if (PendingDemand is >= 0 and var d) into.Insert(0, $"{Demands[d].Title} : le roi attend ta réponse (M). Il reste {DemandDaysLeft(d)} jours.");
        foreach (var m in _missions)
            into.Add(Demands[m.Demand].Orders[_answers[m.Demand]].Place == "temple" ? $"Le temple se bâtit : encore {MonthsLeft(m.Demand)} mois." : $"{Demands[m.Demand].Name} : les hommes prêtés reviennent dans {MonthsLeft(m.Demand)} mois.");
    }

    private void WriteDemands(BinaryWriter w)
    {
        w.Write(_answers.Length);
        for (int d = 0; d < _answers.Length; d++) { w.Write(_answers[d]); w.Write(_askedOn[d]); }
        w.Write(_missions.Count);
        foreach (var m in _missions) { w.Write(m.Demand); w.Write(m.Masons); w.Write(m.Haulers); w.Write(m.From); w.Write(m.Until); }
    }

    private void ReadDemands(BinaryReader r)
    {
        int n = r.ReadInt32();
        if (n != Demands.Count) throw new Save.SaveCorruptedException("Demandes du roi incohérentes avec le monument.");
        for (int d = 0; d < n; d++) (_answers[d], _askedOn[d]) = (r.ReadInt32(), r.ReadDouble());
        for (int k = r.ReadInt32(); k > 0; k--) _missions.Add(new Mission { Demand = r.ReadInt32(), Masons = r.ReadInt32(), Haulers = r.ReadInt32(), From = r.ReadDouble(), Until = r.ReadDouble() });
    }
}
