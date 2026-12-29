using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Supply;
using Imhotep.Simulation.World;

namespace Imhotep.Simulation.Excavation;

/// <summary>Où en est le passage du pylône : ouvert le temps des fondations, muré dans la maçonnerie qui monte, vidé d'hommes, puis rendu à la porte.</summary>
public enum GateDoors : byte { Trench = 0, Raising = 1, Shut = 2, Open = 3 }

/// <summary>
/// L'entrée du temple de Louxor. Le pylône monte comme la salle de Karnak : une assise de pierre, une hauteur de terre. Le dessus de la
/// maçonnerie sert de route, une seule rampe y mène. Le pylône fini, on retire la rampe du haut vers le bas, on sculpte et l'on peint la façade
/// depuis des échafaudages, et les cent soixante haleurs, réunis sur quatre cordes, amènent du quai les colosses puis les deux obélisques.
/// Rampe contre un pylône : attestée à Karnak. Levage des obélisques : trois hypothèses, au choix du joueur. La cour, derrière, monte au même
/// rythme sans être jouée. Voir docs/conception/louxor.md.
/// </summary>
public sealed partial class TombSimulation
{
    public TombDefinition.GateDef? Gate => Front?.Gate;
    public bool IsGate => Gate != null;
    /// <summary>Le plan de l'ouvrage : l'entrée de Louxor, ou le Ramesséum entier.</summary>
    public GateShape G => Gate!.Shape;

    private GateDoors _doors;
    /// <summary>Monolithes déjà debout, dans l'ordre de <see cref="GateShape.Monoliths"/>, et ceux dont la place est interdite aux passants.</summary>
    public int MonolithsSet { get; private set; }
    private int _fenced;
    private HaulPhase _convoy;
    private float _convoyAt, _convoyTimer;
    public bool MonolithsDone => !IsGate || MonolithsSet >= G.Monoliths.Length;

    /// <summary>Les pierres sont posées et les traîneaux rentrés : les huit équipes n'en font plus qu'une.</summary>
    public bool Convoying => IsGate && (StonesLaid >= _lots.Count || GiantFirst) && !MonolithsDone && Teams.All(t => t.Phase == HaulPhase.Waiting);

    private void SetUpGate()
    {
        if (Gate is not { } def) return;
        // On pose toujours de l'ouest vers l'est, en reculant vers la rampe.
        for (int level = 0; level < G.High; level++)
        {
            for (int k = GateShape.Rows - 1; k >= 0; k--) _lots.Add(new(k, level));
            // Une charge sur trois part vers la grande salle et le second pylône.
            if (IsDomain && level % 2 == 1) for (int k = 0; k < GateShape.Rows; k++) _lots.Add(new(RearRow, 0));
        }
        for (int b = 0; b < Bands; b++)
        {
            FaceRows[b * 3] = (byte)(G.High - G.SliceTop(b));
            FaceRows[b * 3 + 1] = FaceRows[b * 3 + 2] = (byte)(G.High - G.TopOf(b));
            for (int k = 0; k < 3; k++) _emptyByKind[k] += FaceRows[b * 3 + k];
        }
        EmptyRows = _emptyByKind.Sum();
        for (int m = 6; m < G.Monoliths.Length; m++) Stock(m, Terrain.Rock);
        SetUpDomain();
        for (int k = 0; k < def.Teams; k++) Teams.Add(new Team { Timer = k * 4 });
    }

    private float MonolithShare => MonolithsDone ? 1 : (Enumerable.Range(0, MonolithsSet).Sum(m => G.Monoliths[m].Weight) + 0f) / G.MonolithWeight;
    /// <summary>Avancement du gros œuvre : les pierres, puis la rampe qui redescend et les monolithes qui se dressent.</summary>
    private float GateShare => IsDomain ? DomainShare : 0.4f * StonesLaid / _lots.Count + 0.25f * FaceShare(FaceWork.Cut) + 0.35f * MonolithShare;

    // ------------------------------------------------------------------ la terre de la rampe

    /// <summary>Une rampe deux fois plus haute demande bien plus de deux fois plus de terre : elle s'allonge et s'élargit.</summary>
    private float GateBaskets(float metres) => metres <= SteepFrom ? FullBaskets(metres) : FullBaskets(SteepFrom) + TopShare * (FullBaskets(metres) - FullBaskets(SteepFrom));
    private float FullBaskets(float metres) => metres / G.High is var u ? Works!.BasketsPerMetre * G.High * (0.3f * u + 0.7f * u * u) : 0;
    /// <summary>Au-delà de cette hauteur, le joueur a pu choisir de ne pas élargir la rampe.</summary>
    private const float SteepFrom = 18;
    private float TopShare => Looks("raide") || Looks("leviers") ? 0.3f : 1;

    private float GateFill
    {
        get
        {
            float b = EarthBaskets, knee = FullBaskets(SteepFrom);
            if (b > knee) b = knee + (b - knee) / TopShare;
            return G.High * (-0.3f + MathF.Sqrt(0.09f + 2.8f * b / (Works!.BasketsPerMetre * G.High))) / 1.4f;
        }
    }

    /// <summary>Le sol sous les pieds : la rampe, le dessus du pylône tant qu'il sert de route, ou la tranchée de l'allée.</summary>
    private float GateGround(float x, float y)
    {
        if (_doors == GateDoors.Trench && x > -G.Half)
        {
            float half = y > -GateShape.Deep - 1 ? GateShape.GateHalf : 4;
            if (MathF.Abs(x) >= half || y >= 0 || y <= G.TrenchEnd) return 0;
            int c = CellAt(x, y);
            if (IsDomain && Plan.CellAt[c] is var room and >= 0) half = Config.Tomb.Rooms[Plan.Cells[room].Room].Width / 2;
            return Plan.CellAt[c] is var k and >= 0 && Stage[k] != CellStage.Rock ? -TrenchDeep * Math.Clamp(Math.Min(half - MathF.Abs(x), Math.Min(-y, y - G.TrenchEnd)), 0, 1) : 0;
        }
        if (y >= 0 || y <= -GateShape.Deep || x <= G.RampFoot || x >= G.Half) return 0;
        if (x <= -G.Half) return RampAt(x);
        if (_doors != GateDoors.Raising) return 0;
        // Une marche d'une assise entre deux tranches s'efface sous un talus de planches.
        int near = 0;
        while (near + 1 < GateShape.Rows && G.BandX(near + 1) <= x) near++;
        int next = Math.Min(GateShape.Rows - 1, near + 1);
        float a = G.BandX(near), b = G.BandX(next), t = b > a ? Math.Clamp((x - (a + b) / 2) / 1.4f + 0.5f, 0, 1) : 0;
        float top = BuiltOf(near) + (BuiltOf(next) - BuiltOf(near)) * t;
        return RampAt(-G.Half) + (top - RampAt(-G.Half)) * Math.Clamp((x + G.Half) / 3, 0, 1);
    }

    /// <summary>Hauteur de la rampe à cette distance du pylône.</summary>
    public float RampAt(float x)
    {
        float t = Math.Clamp((x - G.RampFoot) / (-G.Half - G.RampFoot), 0, 1);
        if (!Raised) return Math.Min(FillZ, FillTop) * t;
        // Les tranches descendent l'une après l'autre ; entre deux, la pente continue.
        float s = (-G.Half - x) / G.SliceWide - 0.5f;
        int a = Math.Clamp((int)MathF.Floor(s), 0, GateShape.Slices - 1), b = Math.Min(GateShape.Slices - 1, a + 1);
        float line = LineAt(a, FaceWork.Cut) + (LineAt(b, FaceWork.Cut) - LineAt(a, FaceWork.Cut)) * Math.Clamp(s - a, 0, 1);
        return Math.Max(0, Math.Min(FillTop * t, line));
    }

    /// <summary>Hauteur bâtie du mur de la cour et de ses colonnes : elle suit le pylône.</summary>
    public float CourtBuilt => IsGate ? Math.Min(G.WallHigh, G.WallHigh * 1.15f * StonesLaid / _lots.Count) : 0;
    /// <summary>La terre qui remplit les portiques de la cour, tant qu'on ne l'a pas retirée.</summary>
    public float CourtFill => !IsGate ? 0 : Raised ? CourtBuilt * (1 - Math.Min(1, 1.4f * FaceShare(FaceWork.Cut))) : Math.Max(0, CourtBuilt - 0.6f);

    private bool GateDump(float x, float y) => x is > -94 and < -35 && y is > -6.7f and < -3.9f;
    private bool OnGate(int i)
    {
        float x = Workers.X[i] - Plan.FacadeAt.X, y = Workers.Y[i] - Plan.FacadeAt.Y;
        return G.Pylon(x, y) || G.Ramp(x, y);
    }

    // ------------------------------------------------------------------ les portes du chantier

    private void SetTerrain(Func<float, float, bool> where, Terrain ground, bool rooms = true)
    {
        IEnumerable<int> cells = Plan.HallFloor;
        if (rooms) cells = cells.Concat(Plan.Cells.Select(c => c.Cell));
        foreach (int c in cells) if (where(c % Grid.Width + 0.5f - Plan.FacadeAt.X, c / Grid.Width + 0.5f - Plan.FacadeAt.Y)) Grid.Cells[c] = ground;
    }

    /// <summary>Personne dans ces cases, et personne qui doive y passer.</summary>
    private bool Clear(Func<float, float, bool> where)
    {
        bool In(int c) => where(c % Grid.Width + 0.5f - Plan.FacadeAt.X, c / Grid.Width + 0.5f - Plan.FacadeAt.Y);
        for (int i = 0; i < Workers.Count; i++)
        {
            if (In(CellOf(i))) return false;
            for (int p = Workers.PathPos[i]; p < Workers.Path[i].Count; p++) if (In(Workers.Path[i][p])) return false;
        }
        return true;
    }

    /// <summary>Les deux bouts du passage, vers le parvis et vers la cour : fermés, ils séparent la route d'en haut du sol.</summary>
    private static bool Threshold(float x, float y) => MathF.Abs(x) < GateShape.GateHalf && (y is < 0 and > -1 || y is < -GateShape.Deep and > -GateShape.Deep - 1);

    private void SetDoors(GateDoors to)
    {
        _doors = to;
        FacadeChanged = true;
        if (to == GateDoors.Raising) SetTerrain(Threshold, Terrain.Rock);
        else if (to == GateDoors.Shut) SetTerrain((x, y) => G.Pylon(x, y) || Threshold(x, y), Terrain.Rock);
        else if (to == GateDoors.Open)
        {
            SetTerrain(G.Pylon, Terrain.Rock);
            SetTerrain((x, y) => MathF.Abs(x) < GateShape.GateHalf && y > -GateShape.Deep - 1, Terrain.Gallery);
        }
    }

    /// <summary>Les obélisques, couchés près du quai depuis le premier jour : on les contourne, jusqu'à ce qu'ils partent.</summary>
    private void Stock(int m, Terrain ground)
    {
        float y = GateShape.StockY(m);
        foreach (int c in Plan.Apron)
            if (c % Grid.Width + 0.5f - Plan.FacadeAt.X is > GateShape.StockX - 1 and < GateShape.StockX + GateShape.ObeliskHigh + 2 && MathF.Abs(c / Grid.Width + 0.5f - Plan.FacadeAt.Y - y) < 1.8f) Grid.Cells[c] = ground;
    }

    private void Fence(int m)
    {
        var s = G.Monoliths[m];
        var (wide, deep) = s.Kind == MonolithKind.Seated ? (3.2f, 4f) : (2f, 2f);
        foreach (int c in Plan.Apron)
            if (MathF.Abs(c % Grid.Width + 0.5f - Plan.FacadeAt.X - s.X) < wide && MathF.Abs(c / Grid.Width + 0.5f - Plan.FacadeAt.Y - s.Y) < deep) Grid.Cells[c] = Terrain.Rock;
    }

    private void TurnGateDoors()
    {
        if (_doors == GateDoors.Trench && Trenched && Clear((x, y) => Threshold(x, y) || y < 0 && y > (IsDomain ? -12 : -46) && MathF.Abs(x) < 20)) SetDoors(GateDoors.Raising);
        if (_doors == GateDoors.Raising && Raised && Teams.All(t => t.Phase == HaulPhase.Waiting) && Clear(G.Pylon)) SetDoors(GateDoors.Shut);
        if (_doors == GateDoors.Shut && FaceShare(FaceWork.Cut) >= 1) SetDoors(GateDoors.Open);
        if (_fenced < MonolithsSet)
        {
            var s = G.Monoliths[_fenced];
            if (Clear((x, y) => MathF.Abs(x - s.X) < 3.2f && MathF.Abs(y - s.Y) < 4)) Fence(_fenced++);
        }
        if (MonolithsDone) Unhitch();
    }

    /// <summary>Les obélisques debout, les haleurs lâchent les cordes et dégagent l'allée avant que le dieu ne passe.</summary>
    private void Unhitch()
    {
        for (int i = HaulersFrom; i < Workers.Count; i++)
        {
            if (Workers.State[i] != WorkerState.InTeam || Workers.Role[i] != Role.Hauler || !Grid.Cells[CellOf(i)].IsWalkable()) continue;
            Workers.Role[i] = Role.RubblePorter;
            // Moitié à l'est, moitié à l'ouest de l'allée, au large des statues.
            int to = CellAt((i % 2 == 0 ? -1 : 1) * (9 + 36 * Rng.NextFloat()), 19 + 18 * Rng.NextFloat());
            if (Grid.Cells[to] == Terrain.Rock || !GoTo(i, to, WorkerState.Walking)) Rest(i, Rng.NextFloat() * 4);
        }
    }

    // ------------------------------------------------------------------ les pierres du pylône

    /// <summary>Du dépôt au bout du parvis, autour du pied de la rampe, puis tout en haut, sur l'assise en cours.</summary>
    private (float X, float Y)[] GateLane(int trip, int team)
    {
        var c = _lots[Math.Clamp(trip * Yard!.StonesPerTrip, 0, _lots.Count - 1)];
        float x = G.DepotX - 7.5f * team;
        if (IsRear(trip)) return RearLane(trip, x);
        float to = Math.Clamp(G.BandX(c.Row) - 4, -20f, 17f);
        return new[] { (x, 37f), (x, GateShape.RoadY), (G.RoadEnd, GateShape.RoadY), (G.RoadEnd, GateShape.LaneY), (to, GateShape.LaneY) };
    }

    /// <summary>Les premières charges partent avant la fin des tranchées ; elles attendent alors au pied du pylône.</summary>
    private bool AtTrench(int team) => IsGate && _doors == GateDoors.Trench && !IsRear(Teams[team].Trip) && SledgeOf(team) is { Y: < 0, X: > -48 };

    /// <summary>Les dernières assises se posent plus lentement au levier, et l'on contourne la vieille chapelle si elle est restée debout.</summary>
    private float SettingSlowness(int trip) => !IsGate ? 1 : (Looks("debout") ? 1.3f : 1) * (Looks("leviers") && LevelOf(trip) >= SteepFrom ? 5f : 1);

    // ------------------------------------------------------------------ rampe à retirer, façade à sculpter

    private bool GateOpen(int band, FaceWork kind)
    {
        if (!Raised || !DomainOpen(band)) return false;
        int done = FaceRows[band * 3 + (int)kind];
        if (kind != FaceWork.Cut) return kind == FaceWork.Carve || FaceRows[band * 3 + 1] >= Math.Min(G.High, done + 1);
        if (_doors < GateDoors.Shut || Chips[band] >= ChipLimit) return false;
        // Toujours la tranche la plus haute : le dessus de la rampe reste une route.
        int least = G.High;
        for (int s = 0; s < GateShape.Slices; s++) least = Math.Min(least, FaceRows[s * 3]);
        return done <= least + 1;
    }

    private float GateRowSeconds(int band, FaceWork kind, float slow)
    {
        var f = Front!;
        int z = G.High - FaceRows[band * 3 + (int)kind] - 1;
        if (kind == FaceWork.Cut) return f.CutSeconds * BandWidth * (z >= SteepFrom ? 0.4f + 0.6f * TopShare : 1) / Led("creusement");
        // Vingt-huit mètres de mur par rang dans la cour ; la corniche du pylône n'a que ses palmes.
        float size = G.Wall(band) ? 2.4f * G.WallLong / 28.5f : G.Inner(band) ? 1.6f : z >= G.High - 2 ? 0.7f : 1f;
        return kind == FaceWork.Carve ? f.CarveSeconds * size * (G.Wall(band) ? 1 : slow) : f.PaintSeconds * size;
    }

    private (float X, float Y, float Z) GatePost(int job, int worker)
    {
        int band = job / 3;
        var kind = (FaceWork)(job % 3);
        if (kind == FaceWork.Cut)
        {
            float x = G.SliceX(band) + (worker % 3 - 1) * 1.2f, y = -1.6f - 1.7f * (worker % 5);
            return (x, y, RampAt(x));
        }
        float z = Math.Max(0, LineAt(band, kind) - 1.3f);
        if (G.Inner(band)) return (G.BandX(band) + ((worker * 3 + FaceRows[job]) % 7 - 3) * 1.3f, G.CourtEnd + (kind == FaceWork.Carve ? 1.15f : 1.75f) - GateShape.Lean * z, z);
        if (!G.Wall(band)) return (G.BandX(band) + (worker % 5 - 2) * 0.7f, (kind == FaceWork.Carve ? 1.15f : 1.75f) - GateShape.Lean * z, z);
        float along = ((worker * 5 + FaceRows[job] * 2) % 9 - 4) * 2.9f * G.WallLong / 28.5f;
        return (G.WallOut + (kind == FaceWork.Carve ? 0.85f : 1.45f), G.WallY(band) + along, z);
    }

    private int GateFoot(int i, int job)
    {
        var p = GatePost(job, i);
        if (G.Inner(job / 3)) return CellAt(p.X < 0 ? -3 : 3, G.CourtEnd + 1.6f); // par l'allée de la cour
        if (IsDomain && G.Wall(job / 3) && (FaceWork)(job % 3) != FaceWork.Cut) return CellAt(G.WallOut + 1.4f, p.Y);
        // Le mur penche en arrière : le pied de l'échafaudage reste devant lui.
        return (FaceWork)(job % 3) != FaceWork.Cut && !G.Wall(job / 3) ? CellAt(p.X, 1.15f) : CellAt(p.X, p.Y);
    }

    /// <summary>La terre ôtée d'une tranche tombe devant la rampe, au bord du parvis.</summary>
    private int GateHeap(int band) => G.Wall(band) ? CellAt(G.WallOut + 2, G.WallY(band)) : CellAt(G.SliceX(band), 1.5f);

    // ------------------------------------------------------------------ colosses et obélisques

    private const float ObeliskPlace = 150;
    private bool IsObelisk(int incident) => IsGate && Incidents[incident].Yields is "obelisque" or "colosse";
    /// <summary>On demande comment lever les obélisques quand le dernier colosse assis est en place.</summary>
    private bool ObeliskDue => IsDomain ? Convoying : MonolithsSet >= 4;
    /// <summary>C'est le second obélisque qui souffre : celui de l'ouest porte bien une vieille fente.</summary>
    private bool ObeliskStrained => IsDomain ? GiantStrained : MonolithsSet == G.Monoliths.Length - 1 && _convoy == HaulPhase.Setting && ConvoyShare > 0.5f;
    public bool ObeliskCracked => IsGate && Yielded("obelisque");

    private const float ConvoySpeed = 0.5f, ObeliskSpeed = 0.4f, ConvoyFrom = 90, ObeliskFrom = GateShape.StockX;

    private Monolith Hauled => G.Monoliths[Math.Min(MonolithsSet, G.Monoliths.Length - 1)];
    private float RaiseSecondsOf(Monolith m) => Gate!.RaiseSeconds[(int)m.Kind] * (Heavy(m) ? FaceSlowness(ObeliskPlace) : 1);
    private static bool Heavy(Monolith m) => m.Kind is MonolithKind.Obelisk or MonolithKind.Giant;
    private float ConvoyShare => _convoy == HaulPhase.Setting ? Math.Clamp(1 - _convoyTimer / RaiseSecondsOf(Hauled), 0, 1) : 0;

    /// <summary>Le monolithe en route : sa place, puis la part du dressage déjà faite.</summary>
    public (int Index, HaulPhase Phase, float X, float Y, float Share) Convoy
    {
        get
        {
            var m = Hauled;
            if (IsDomain) return DomainConvoy(m);
            bool obelisk = m.Kind == MonolithKind.Obelisk;
            float x = (obelisk ? ObeliskFrom : ConvoyFrom) - _convoyAt, y = obelisk ? m.Y : GateShape.StatueLane;
            // Le second obélisque attendait à côté du premier : il rejoint l'axe en chemin.
            if (MonolithsSet == G.Monoliths.Length - 1) y = GateShape.StockY(MonolithsSet) + (y - GateShape.StockY(MonolithsSet)) * Math.Clamp(_convoyAt / 14, 0, 1);
            // Un colosse arrivé devant sa place y est poussé de côté, au levier.
            if (_convoy == HaulPhase.Setting && !obelisk) y += (m.Y - y) * Math.Clamp(ConvoyShare / 0.55f, 0, 1);
            return (MonolithsSet, _convoy, x, y, ConvoyShare);
        }
    }

    /// <summary>Place d'un haleur : quatre files devant la charge, ou un bloc d'hommes derrière elle quand on la pousse.</summary>
    private (float X, float Y) ConvoyPlace(int n)
    {
        var c = Convoy;
        if (IsDomain) return DomainPlace(n, c);
        bool obelisk = Hauled.Kind == MonolithKind.Obelisk;
        if (c.Phase == HaulPhase.Setting && !obelisk) return (c.X + (n % 14 - 6.5f) * 0.92f, c.Y + (Hauled.Kind == MonolithKind.Seated ? 5.2f : 3.2f) + n / 14 * 0.95f);
        if (obelisk) return ObeliskHauler(n);
        float side = (n % 4) switch { 0 => -1, 1 => 1, 2 => -2, _ => 2 };
        return (c.X - 4.5f - n / 4 * 0.95f, c.Y + side * 0.85f - MathF.Sign(side) * 0.3f);
    }

    /// <summary>Haleurs d'un obélisque : huit cordes devant, et quatre derrière pour le retenir.</summary>
    public const int ObeliskRopes = 8, HoldingRopes = 4, Holders = 24;
    /// <summary>Le joueur a choisi l'une des deux rampes : l'obélisque monte, puis bascule par-dessus l'arête.</summary>
    public bool ObeliskClimbs => IsGate && !Looks("chevre");

    /// <summary>
    /// Sur une rampe, on tire depuis l'autre côté de la fosse : les cordes passent par-dessus l'arête et redescendent vers les hommes, qui
    /// reprennent leur prise à mesure. Le dernier groupe suit la pointe et freine.
    /// </summary>
    private (float X, float Y) ObeliskHauler(int n)
    {
        var c = Convoy;
        float place = Hauled.X, far = c.X - place, pull = c.Phase == HaulPhase.Setting ? 6 * c.Share : 0;
        int front = Workers.Count - HaulersFrom - Holders;
        if (n >= front)
        {
            int k = n - front;
            float behind = c.X + GateShape.ObeliskHigh + 4;
            return ((ObeliskClimbs ? Math.Max(behind, place + GateShape.HoistFoot + 2) : behind) + k / HoldingRopes * 0.95f, c.Y + (k % HoldingRopes - 1.5f) * 1.1f);
        }
        float side = (n % 2 == 0 ? -1 : 1) * (2.4f + 0.8f * (n % ObeliskRopes / 2)), row = n / ObeliskRopes * 0.95f, near = c.X - 9;
        if (!ObeliskClimbs) return (near - row - pull, c.Y + side);
        const float from = 45;
        float across = place + GateShape.HoistEnd - 1 - 12 * Math.Clamp(1 - far / from, 0, 1);
        float u = Math.Clamp((GateShape.StockX - c.X) / Math.Max(0.1f, GateShape.StockX - place - from), 0, 1);
        return (near + (across - near) * u - row - pull, c.Y + side);
    }

    private void UpdateConvoy(float dt)
    {
        int n = 0, late = 0;
        for (int i = HaulersFrom; i < Workers.Count; i++)
        {
            if (Workers.State[i] != WorkerState.InTeam) continue;
            var (x, y) = ConvoyPlace(n++);
            float dx = x + Plan.FacadeAt.X - Workers.X[i], dy = y + Plan.FacadeAt.Y - Workers.Y[i], far = MathF.Sqrt(dx * dx + dy * dy);
            if (far > 1.2f) late++;
            if (far < 0.002f) continue;
            float share = Math.Min(1, 1.7f * dt / far);
            (Workers.X[i], Workers.Y[i]) = (Workers.X[i] + dx * share, Workers.Y[i] + dy * share);
            if (MathF.Abs(dx - dy) > 0.01f) Workers.Facing[i] = (sbyte)(dx - dy > 0 ? 1 : -1);
        }
        var m = Hauled;
        bool obelisk = m.Kind == MonolithKind.Obelisk, held = FaceHeld(Heavy(m) ? ObeliskPlace : 0) || Heavy(m) && _rocks.Where((r, i) => IsObelisk(i) && r.State == RockState.Ahead).Any();
        if (OnStrike || late > n / 10 || held) return;
        switch (_convoy)
        {
            case HaulPhase.Waiting:
                (_convoyAt, _convoy) = (0, HaulPhase.Loaded);
                if (obelisk) Stock(MonolithsSet, Terrain.Sand);
                break;
            case HaulPhase.Loaded:
                float length = IsDomain ? HaulLength : (obelisk ? ObeliskFrom : ConvoyFrom) - m.X;
                _convoyAt = Math.Min(length, _convoyAt + (IsDomain ? DomainSpeed(m) : obelisk ? ObeliskSpeed : ConvoySpeed) * dt * (Supply?.Vigor ?? 1));
                if (_convoyAt >= length) (_convoy, _convoyTimer) = (HaulPhase.Setting, RaiseSecondsOf(m));
                break;
            case HaulPhase.Setting:
                if ((_convoyTimer -= dt) > 0) break;
                MonolithsSet++;
                (_convoy, _convoyAt, _convoyTimer) = (HaulPhase.Waiting, 0, 0);
                FacadeChanged = true;
                if (MonolithsDone) Unhitch();
                break;
        }
    }

    // ------------------------------------------------------------------ ce qui cède

    private void GateFalls(int i)
    {
        if (IsDomain) { DomainFalls(i); return; }
        bool ramp = Incidents[i].Yields == "rampe";
        float x = Plan.FacadeAt.X + (ramp ? -58 : 13.5f), y = Plan.FacadeAt.Y + (ramp ? -5 : GateShape.ObeliskY);
        var hurt = Enumerable.Range(0, Workers.Count).Where(w => HurtUntil[w] <= Tick && Workers.State[w] != WorkerState.InTeam).OrderBy(w => MathF.Abs(Workers.X[w] - x) + MathF.Abs(Workers.Y[w] - y)).Take(3 + (int)(Fate(i, 3) * 6f)).ToList();
        foreach (int w in hurt) HurtUntil[w] = Tick + Ticks(HealingSeconds * Led("guerison"));
        Register.Add(new TombEvent(TombEventKind.RockFell, Tick, i, hurt.Count));
        FacadeChanged = true;
        string men = $"{hurt.Count} hommes sont blessés.";
        Supply?.News.Enqueue(ramp
            ? new SupplyNews("La rampe a glissé", $"Trop raide, le haut de la rampe s'est ouvert sous un traîneau. {men} On la reprend en briques avant de haler de nouveau.", true, Icon: "ciseau")
            : new SupplyNews("L'obélisque se fend", $"Le granit a crié, et une fente court depuis la base. {men} On la bride avec deux queues-d'aronde en bois avant de finir de le dresser.", true, Icon: "ciseau"));
    }

    // ------------------------------------------------------------------ ce qu'on en dit, et ce qu'on en garde

    private string GateRoomStatus(int room) =>
        RoomDone(room) && HallEmptied ? "dallée" :
        HallEmptied ? "sol à daller" :
        !RoomReached(room, CellStage.Cut) ? _roomBelow[room * 6 + 1] == Plan.RoomCells[room].Count ? "sol intact" : "tranchée de fondation" :
        Raised ? "la rampe redescend d'abord" : StonesLaid > 0 ? "fermée par le chantier" : "fondations ouvertes";

    private (int, string, string) GatePhase => IsDomain ? DomainPhase :
        IsComplete ? (5, "Porte achevée", "La barque d'Amon est entrée entre les colosses.") :
        OnStrike ? (!Raised ? 2 : !HallEmptied ? 3 : 4, "Grève", "Les ouvriers ont posé leurs outils. Ils reprendront quand le grain sera livré.") :
        Founding ? (1, "Fondation", Config.Tomb.Deposits!.Text) :
        ProcessionActive ? (5, "Entrée d'Amon", "Les prêtres portent la barque sacrée jusqu'à sa chapelle, dans la cour.") :
        !Raising && !Raised ? (1, "Fondations", "Les terrassiers ouvrent les tranchées ; près du quai, on équarrit déjà les premiers blocs.") :
        !Raised ? (2, "Montée du pylône", "Une assise de pierre, une hauteur de terre : le dessus du pylône sert de route, et la rampe grandit avec lui.") :
        MonolithsSet < 6 ? (3, "Colosses et rampe", "Huit équipes tirent ensemble : les colosses quittent le quai un par un, pendant que la rampe redescend.") :
        !MonolithsDone ? (4, "Les deux obélisques", "Vingt-trois mètres de granit d'un seul morceau. On les couche devant leur socle, puis on les dresse.") :
        FaceShare(FaceWork.Paint) < 1 ? (4, "Reliefs et couleurs", "Du haut des échafaudages, les sculpteurs et les peintres couvrent les deux tours.") :
        (4, "Dallage", "On ôte la dernière terre et l'on pose les dalles, là où passera la barque.");

    private void WriteGate(BinaryWriter w)
    {
        if (!IsGate) return;
        w.Write((byte)_doors); w.Write(MonolithsSet); w.Write(_fenced); w.Write((byte)_convoy); w.Write(_convoyAt); w.Write(_convoyTimer);
        WriteDomain(w);
    }

    private void ReadGate(BinaryReader r)
    {
        if (!IsGate) return;
        var doors = (GateDoors)r.ReadByte();
        (MonolithsSet, int fenced, _convoy, _convoyAt, _convoyTimer) = (r.ReadInt32(), r.ReadInt32(), (HaulPhase)r.ReadByte(), r.ReadSingle(), r.ReadSingle());
        if (doors != GateDoors.Trench) SetDoors(doors);
        for (_fenced = 0; _fenced < fenced; _fenced++) Fence(_fenced);
        for (int m = 6; m < MonolithsSet + (_convoy == HaulPhase.Waiting ? 0 : 1); m++) if (m < G.Monoliths.Length) Stock(m, Terrain.Sand);
        ReadDomain(r);
    }
}
