using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Supply;
using Imhotep.Simulation.World;

namespace Imhotep.Simulation.Excavation;

/// <summary>
/// Le Ramesséum, temple de millions d'années de Ramsès II. L'entrée se bâtit comme celle de Louxor ; ce fichier porte ce qui n'est qu'ici :
/// une charge sur trois part vers la grande salle, à l'arrière ; un colosse de mille tonnes entre dans la cour avant ses murs, ou par une
/// ouverture qu'on y laisse ; et des maçons de brique élèvent, tout autour, les magasins voûtés où ira le grain du pays.
/// Les magasins, leurs voûtes de brique inclinée, le colosse : attestés. La manière d'amener le colosse : inconnue, trois hypothèses au choix.
/// Voir docs/conception/ramesseum.md.
/// </summary>
public sealed partial class TombSimulation
{
    public bool IsDomain => IsGate && G.IsDomain;

    /// <summary>Rang donné aux pierres de l'arrière, à la suite des seize tranches du pylône.</summary>
    private const int RearRow = GateShape.Rows;
    /// <summary>Bâtir un magasin : à la suite des tâches de la salle.</summary>
    internal const int VaultTask = 5_000_000;
    /// <summary>Lieux des décisions, comptés comme une distance à l'axe : les colosses, puis les magasins.</summary>
    private const float StorePlace = 250;
    private const int MasonsEach = 4, SitesOpen = 6;
    /// <summary>Un magasin : ses murs d'abord, sa voûte ensuite, son enduit de plâtre pour finir.</summary>
    public const float WallsShare = 0.45f, VaultShare = 0.87f;
    /// <summary>Un maçon descend boire et chercher des briques après ce temps.</summary>
    private const float MasonSpell = 40f;

    private float[] _vaults = Array.Empty<float>();
    private int[] _vaultMen = Array.Empty<int>(), _vaultOrder = Array.Empty<int>();
    public Magazine[] Magazines => IsDomain ? G.Magazines : Array.Empty<Magazine>();

    private void SetUpDomain()
    {
        if (!IsDomain) return;
        int n = Magazines.Length, half = n / 2;
        (_vaults, _vaultMen) = (new float[n], new int[n]);
        // Les deux chantiers de brique avancent ensemble, un magasin au nord, un au sud.
        _vaultOrder = Enumerable.Range(0, n).OrderBy(k => k % half).ThenBy(k => k).ToArray();
    }

    // ------------------------------------------------------------------ avancement

    private float DugShare => DugCells / (float)Stage.Length;
    private float DomainShare => 0.02f * DugShare + 0.38f * StonesLaid / _lots.Count + 0.22f * FaceShare(FaceWork.Cut) + 0.3f * MonolithShare + 0.08f * StoreShare;
    /// <summary>Avancement d'un magasin, de 0 à 1.</summary>
    public float MagazineShare(int k) => Math.Clamp(_vaults[k] / Gate!.MagazineSeconds, 0, 1);
    public float StoreShare => _vaults.Length == 0 ? 1 : Enumerable.Range(0, _vaults.Length).Average(MagazineShare);
    public bool StoresDone => _vaults.All(v => v >= Gate!.MagazineSeconds);
    public int MagazinesDone => _vaults.Count(v => v >= Gate!.MagazineSeconds);
    /// <summary>L'arrière du temple, du sanctuaire au second pylône : il monte avec les charges qui y vont.</summary>
    public float RearShare => !IsDomain ? 0 : Math.Min(1, BuiltOf(RearRow) / (float)(GateShape.Rows * (G.High / 2)));

    // ------------------------------------------------------------------ les pierres de l'arrière

    private bool IsRear(int trip) => IsDomain && trip >= 0 && _lots[Math.Min(_lots.Count - 1, trip * Yard!.StonesPerTrip)].Row == RearRow;

    /// <summary>Par la chaussée du nord, jusqu'au flanc de la grande salle ou du second pylône.</summary>
    private (float X, float Y)[] RearLane(int trip, float x)
    {
        float y = trip / 3 % 2 == 0 ? -116 : -66;
        return new[] { (x, 37f), (x, GateShape.RoadY), (GateShape.StreetX, GateShape.RoadY), (GateShape.StreetX, y), (31.5f, y) };
    }

    /// <summary>Sculpter les murs demande que les colosses soient passés ; la cour, que l'ouverture serve encore.</summary>
    private bool DomainOpen(int band) => !IsDomain || !G.Wall(band) || (band - GateShape.Rows) switch { 1 or 2 => MonolithsSet >= 2, 3 or 4 => MonolithsDone, _ => true };

    // ------------------------------------------------------------------ le colosse

    /// <summary>Le roi en blocs : moins lourd à tirer, plus long à dresser.</summary>
    public bool GiantInBlocks => Looks("morceaux");
    public bool GiantCracked => IsDomain && Yielded("colosse");
    public bool VaultFell => IsDomain && Yielded("voute");
    /// <summary>Le joueur a voulu le colosse dans la cour avant les murs : il passe avant la première pierre.</summary>
    private bool GiantFirst => IsDomain && MonolithsSet == 0 && _dispatched == 0 && Trenched && Looks("avant");
    /// <summary>Aucune charge ne part avant que l'on sache par où entrera le colosse, ni avant lui s'il passe le premier.</summary>
    private bool GiantAwaited => IsDomain && MonolithsSet == 0 && (Looks("avant") || FaceIncidents.Any(i => Incidents[i].Yields == null && !Incidents[i].OfStores && _rocks[i].State == RockState.Ahead));
    /// <summary>L'ouverture du mur, encore béante ; il n'en reste ensuite qu'une porte. La seconde sert aux deux rois de la terrasse.</summary>
    public bool GapOpen => IsDomain && MonolithsSet < 2;
    public bool RearGapOpen => IsDomain && !MonolithsDone;

    private float HaulLength { get { Along(G.HaulTo(MonolithsSet), 0, 0, out float length); return length; } }
    private bool GiantStrained => MonolithsSet == 0 && _convoy == HaulPhase.Loaded && _convoyAt > 0.55f * HaulLength;
    private float DomainSpeed(Monolith m) => m.Kind != MonolithKind.Giant ? ConvoySpeed : (GiantInBlocks ? 0.42f : 0.25f) / FaceSlowness(ObeliskPlace);

    private (int, HaulPhase, float, float, float) DomainConvoy(Monolith m)
    {
        var lane = G.HaulTo(MonolithsSet);
        var (x, y, _, _) = Along(lane, _convoyAt, 0, out _);
        if (_convoy == HaulPhase.Setting)
        {
            float t = Math.Clamp(ConvoyShare / 0.55f, 0, 1);
            (x, y) = (lane[^1].X + (m.X - lane[^1].X) * t, lane[^1].Y + (m.Y - lane[^1].Y) * t);
        }
        return (MonolithsSet, _convoy, x, y, ConvoyShare);
    }

    /// <summary>Le sens de la marche du monolithe en route.</summary>
    public (float X, float Y) ConvoyHeading
    {
        get
        {
            var (_, _, dx, dy) = Along(G.HaulTo(MonolithsSet), _convoyAt, 0, out _);
            return (dx, dy);
        }
    }

    /// <summary>Huit files devant la charge, comme sur une peinture de Deir el-Bersheh en un peu plus serré ; puis tous derrière, pour la pousser au levier.</summary>
    private (float X, float Y) DomainPlace(int n, (int Index, HaulPhase Phase, float X, float Y, float Share) c)
    {
        var lane = G.HaulTo(c.Index);
        float room = Hauled.Kind == MonolithKind.Giant ? 7.5f : 4.2f;
        if (c.Phase == HaulPhase.Setting)
        {
            var end = lane[^1];
            float dx = Hauled.X - end.X, dy = Hauled.Y - end.Y, far = MathF.Max(0.1f, MathF.Sqrt(dx * dx + dy * dy));
            (dx, dy) = (dx / far, dy / far);
            float back = room - 1 + n / 14 * 0.95f, side = (n % 14 - 6.5f) * 0.92f;
            return (c.X - dx * back - dy * side, c.Y - dy * back + dx * side);
        }
        var p = Along(lane, _convoyAt + room + n / 8 * 0.95f, (n % 8 - 3.5f) * 0.85f, out _);
        return (p.X, p.Y);
    }

    /// <summary>Les rois en place, les haleurs sortent de la cour à pied jusqu'au passage dallé, puis s'en vont par les rues.</summary>
    private void LeaveCourt(float dt)
    {
        for (int i = HaulersFrom; i < Workers.Count; i++)
        {
            if (Workers.State[i] != WorkerState.InTeam || Workers.Role[i] != Role.Hauler || Grid.Cells[CellOf(i)].IsWalkable()) continue;
            StepTo(i, (Math.Clamp(Workers.X[i] - Plan.FacadeAt.X, -20, 20), -79.5f, 0), 1.4f * dt);
        }
    }

    // ------------------------------------------------------------------ les magasins de brique

    private bool VaultOpen(int k)
    {
        float share = MagazineShare(k);
        if (share >= 1 || Founding || FaceHeld(StorePlace)) return false;
        // Les murs peuvent monter sans attendre que l'on ait choisi la voûte.
        return share < WallsShare || !FaceIncidents.Any(i => Incidents[i].Yields == "voute" && _rocks[i].State == RockState.Ahead);
    }

    private int FreeVault()
    {
        int seen = 0;
        foreach (int k in _vaultOrder)
        {
            if (MagazineShare(k) >= 1) continue;
            if (++seen > SitesOpen + (MagazineShare(k) >= WallsShare ? 2 : 0)) break;
            if (_vaultMen[k] < MasonsEach && VaultOpen(k)) return k;
        }
        return -1;
    }

    private void CountVaults()
    {
        if (!IsDomain) return;
        int seen = 0;
        foreach (int k in _vaultOrder)
        {
            if (MagazineShare(k) >= 1) continue;
            if (++seen > SitesOpen) break;
            if (VaultOpen(k)) _open[(int)Role.Plasterer] += Math.Max(0, MasonsEach - _vaultMen[k]);
        }
    }

    /// <summary>Case de la rue au pied de l'échelle d'un magasin, et place d'un maçon sur ses murs.</summary>
    private (float X, float Y) VaultFoot(int k) => Magazines[k] is var m && m.X > 0 ? (m.X - 0.7f, m.Y + m.Wide / 2) : (m.X + m.Long + 0.7f, m.Y + m.Wide / 2);

    private (float X, float Y, float Z) VaultPost(int k, int worker)
    {
        var m = Magazines[k];
        float share = MagazineShare(k), along, z;
        if (share < WallsShare)
        {
            z = GateShape.MagazineWall * share / WallsShare;
            along = (worker * 7 % 11 + 0.8f) / 12;
            return (m.X + m.Long * along, m.Y + ((worker & 1) == 0 ? 0.35f : m.Wide - 0.35f), z);
        }
        // La voûte avance du mur du fond vers la rue ; les hommes se tiennent sur les murs, à son bord.
        float done = Math.Clamp((share - WallsShare) / (VaultShare - WallsShare), 0, 1), edge = share < VaultShare ? done : (share - VaultShare) / (1 - VaultShare);
        if (m.X > 0) edge = 1 - edge;
        along = Math.Clamp(edge + (worker % 3 - 1) * 0.04f, 0.03f, 0.97f);
        return (m.X + m.Long * along, m.Y + ((worker & 1) == 0 ? 0.35f : m.Wide - 0.35f), GateShape.MagazineWall);
    }

    private bool TakeVault(int i)
    {
        if (!IsDomain || FreeVault() is not (>= 0 and var k)) return false;
        Workers.Task[i] = VaultTask + k;
        _vaultMen[k]++;
        var (x, y) = VaultFoot(k);
        if (!GoTo(i, CellAt(x, y), WorkerState.ToCliff)) { Release(i); Rest(i, 1f); }
        return true;
    }

    /// <summary>L'échelle au bout du magasin, puis le haut du mur jusqu'à son poste ; au retour, l'inverse.</summary>
    private void UpdateMason(int i, float dt)
    {
        var w = Workers;
        int k = w.Task[i] - VaultTask;
        float step = w.Speed[i] * dt, x = w.X[i] - Plan.FacadeAt.X, y = w.Y[i] - Plan.FacadeAt.Y;
        var foot = VaultFoot(k);
        switch (w.State[i])
        {
            case WorkerState.ToCliff:
                if (Follow(i, dt)) (GoingDown[i], w.State[i], w.Timer[i]) = (false, WorkerState.Climbing, MasonSpell * (0.8f + 0.4f * Rng.NextFloat()));
                break;
            case WorkerState.Climbing:
            {
                bool atFoot = MathF.Abs(x - foot.X) + MathF.Abs(y - foot.Y) < 0.9f;
                if (!GoingDown[i])
                {
                    var post = VaultPost(k, i);
                    if (atFoot && w.Z[i] < post.Z - 0.02f) { w.Z[i] = Math.Min(post.Z, w.Z[i] + step * ScaffoldSpeed); break; }
                    if (StepTo(i, post, step * 0.8f)) w.State[i] = WorkerState.CliffWork;
                }
                else if (!atFoot) StepTo(i, (foot.X, foot.Y, w.Z[i]), step * 0.8f);
                else if (w.Z[i] > 0.02f) w.Z[i] = Math.Max(0, w.Z[i] - step * ScaffoldSpeed);
                else { w.Z[i] = 0; Release(i); Rest(i, 0.2f); }
                break;
            }
            default:
                StepTo(i, VaultPost(k, i), step);
                if (!OnStrike && VaultOpen(k))
                {
                    _vaults[k] = Math.Min(Gate!.MagazineSeconds, _vaults[k] + Vigorous(dt) / FaceSlowness(StorePlace));
                    FacadeChanged = true;
                }
                if ((w.Timer[i] -= dt) <= 0 || OnStrike || !VaultOpen(k) || HurtUntil[i] > Tick || w.PendingRole[i] != 255) (GoingDown[i], w.State[i]) = (true, WorkerState.Climbing);
                break;
        }
    }

    /// <summary>Le grain du chantier entre dans les magasins finis : la réserve grandit avec eux.</summary>
    private void StoreGrain()
    {
        if (IsDomain && Supply != null) Supply.ExtraMonths = 4f * MagazinesDone / _vaults.Length;
    }

    // ------------------------------------------------------------------ ce qui cède

    private void DomainFalls(int i)
    {
        string what = Incidents[i].Yields!;
        var (x, y) = what == "colosse" ? (Convoy.X, Convoy.Y) : (0f, 0f);
        if (what == "voute")
        {
            int k = _vaultOrder.Where(v => MagazineShare(v) > WallsShare).DefaultIfEmpty(_vaultOrder[0]).Last();
            _vaults[k] = Math.Min(_vaults[k], WallsShare * 0.7f * Gate!.MagazineSeconds);
            (x, y) = VaultFoot(k);
        }
        (x, y) = (x + Plan.FacadeAt.X, y + Plan.FacadeAt.Y);
        var hurt = Enumerable.Range(0, Workers.Count).Where(w => HurtUntil[w] <= Tick && Workers.State[w] != WorkerState.InTeam).OrderBy(w => MathF.Abs(Workers.X[w] - x) + MathF.Abs(Workers.Y[w] - y)).Take(3 + (int)(Fate(i, 3) * 6f)).ToList();
        foreach (int w in hurt) HurtUntil[w] = Tick + Ticks(HealingSeconds * Led("guerison"));
        Register.Add(new TombEvent(TombEventKind.RockFell, Tick, i, hurt.Count));
        FacadeChanged = true;
        string men = $"{hurt.Count} hommes sont blessés.";
        Supply?.News.Enqueue(what == "colosse"
            ? new SupplyNews("Le colosse se fend", $"Un rondin a éclaté, mille tonnes ont pesé d'un seul côté, et une fente court de l'épaule au coude. {men} On la bride au bronze. Elle se verra.", true, Icon: "ciseau")
            : new SupplyNews("Une voûte s'effondre", $"Les briques étaient encore humides : la voûte a poussé ses murs et s'est couchée. {men} On déblaie et l'on recommence ce magasin.", true, Icon: "ciseau"));
    }

    // ------------------------------------------------------------------ ce qu'on en dit, et ce qu'on en garde

    private (int, string, string) DomainPhase =>
        IsComplete ? (5, "Temple achevé", "La barque d'Amon a traversé les deux cours et la grande salle.") :
        OnStrike ? (!Raised ? 2 : !MonolithsDone ? 3 : 4, "Grève", "Les ouvriers ont posé leurs outils. Ils reprendront quand le grain sera livré.") :
        Founding ? (1, "Fondation", Config.Tomb.Deposits!.Text) :
        ProcessionActive ? (5, "Belle Fête de la Vallée", "Amon a passé le fleuve : les prêtres portent sa barque jusqu'au fond du temple.") :
        !Raised && Convoying ? (2, "Le colosse d'abord", "Avant la première assise, toutes les équipes amènent le roi de granit à la place de la future cour.") :
        !Raising && !Raised ? (1, "Fondations", "Les terrassiers ouvrent les tranchées, du pylône au sanctuaire ; sur les côtés, les maçons moulent déjà la brique.") :
        !Raised ? (2, "Pylône et grande salle", "Une assise de pierre, une hauteur de terre. Deux charges sur trois montent au pylône, la troisième file vers la grande salle.") :
        MonolithsSet == 0 ? (3, "Le roi de granit", "Seize mètres de haut, près de mille tonnes. Toutes les équipes s'attellent au même traîneau.") :
        !MonolithsDone ? (3, "Reine mère et rois assis", "Touy, puis les deux rois de la terrasse, prennent le même chemin que le géant.") :
        !HallEmptied || FaceShare(FaceWork.Paint) < 1 ? (4, "Reliefs et couleurs", "La rampe redescend. Du haut des échafaudages, on grave Qadech sur les deux pylônes.") :
        !StoresDone ? (4, "Magasins", "Les maçons ferment les dernières voûtes de brique crue.") :
        (4, "Dallage", "On pose les dalles des cours et de la grande salle, là où passera la barque.");

    private void WriteDomain(BinaryWriter w)
    {
        foreach (float v in _vaults) w.Write(v);
        foreach (int n in _vaultMen) w.Write(n);
    }

    private void ReadDomain(BinaryReader r)
    {
        for (int k = 0; k < _vaults.Length; k++) _vaults[k] = r.ReadSingle();
        for (int k = 0; k < _vaultMen.Length; k++) _vaultMen[k] = r.ReadInt32();
        StoreGrain();
    }
}
