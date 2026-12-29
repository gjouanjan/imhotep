using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Supply;

namespace Imhotep.Simulation.Excavation;

/// <summary>Une pierre du temple bâti devant une statue : coin nord-ouest et dessous, puis dimensions, en mètres depuis le pied de la statue.</summary>
public readonly record struct TempleStone(float X, float Y, float Z, float Wide, float Deep, float High, bool Pillar);

/// <summary>Où en est un traîneau : il attend sa pierre, il la tire, il la pose, il revient.</summary>
public enum HaulPhase : byte { Waiting = 0, Loaded = 1, Setting = 2, Back = 3 }

/// <summary>
/// Une statue taillée d'un seul tenant dans la roche du plateau : le Sphinx. Elle se travaille comme la façade d'un temple rupestre, du haut
/// vers le bas, mais elle est dégagée de tous côtés, et ce que l'on ôte sert : le fossé donne les pierres du temple dressé devant ses pattes.
/// Origine des pierres : attestée par les couches de la roche, les mêmes dans le fossé et dans les murs. Une pierre tirée ici en vaut
/// plusieurs vraies ; trajets, équipes et cadence : réglages du jeu.
/// </summary>
public sealed partial class TombSimulation
{
    public TombDefinition.StatueDef? Carved => Front?.Statue;
    /// <summary>Les traîneaux et leurs hommes, autour d'une statue ou d'une salle à colonnes.</summary>
    public TombDefinition.StatueDef? Yard => Front?.Yard;
    public bool IsStatue => Carved != null;
    /// <summary>Un temple creusé dans la falaise, avec sa façade : Abou Simbel.</summary>
    public bool IsRockTemple => IsTemple && Yard == null;

    // La butte d'origine : les mêmes nombres que outils/sphinx/statue.py (crete et butte).
    private static readonly float[] RidgeX = { -60, -50, -38, -20, 0, 6, 13, 20, 25, 32, 38, 46, 54 };
    private static readonly float[] RidgeZ = { 9f, 10.5f, 13.4f, 15.2f, 15.6f, 19f, 21f, 20.6f, 14f, 8.8f, 6.8f, 2.2f, 0f };

    private static float Ridge(float x)
    {
        for (int k = 0; k + 1 < RidgeX.Length; k++)
            if (x >= RidgeX[k] && x < RidgeX[k + 1]) return RidgeZ[k] + (RidgeZ[k + 1] - RidgeZ[k]) * (x - RidgeX[k]) / (RidgeX[k + 1] - RidgeX[k]);
        return 0;
    }

    /// <summary>Demi-largeur de la butte à cette hauteur, avant tout travail ; 0 au-dessus de sa crête.</summary>
    private static float HillHalf(float x, float z) => Ridge(x) is var top && top <= z + 0.05f ? 0 : 10.5f * MathF.Cbrt(MathF.Log(top / Math.Max(z, 0.02f)));

    /// <summary>Demi-largeur du dégrossi à cette hauteur ; 0 quand la statue n'y monte pas. Les mêmes blocs que « masse » dans statue.py.</summary>
    private static float StatueHalf(float x, float z)
    {
        float half = 0;
        void Box(float from, float to, float wide, float top) { if (x > from && x < to && z < top) half = Math.Max(half, wide); }
        Box(-36.3f, -12.7f, 10.6f, 5.4f);
        Box(-35.6f, -12.4f, 8.2f, 11.4f);
        Box(-22, 6, 9.7f, 2.9f);
        Box(-32, 20, 6.9f, 12.8f);
        Box(5, 21, 8.6f, 10.9f);
        Box(5.8f, 20.2f, 7f, 17.2f);
        Box(6.6f, 19.4f, 5.4f, 20.4f);
        Box(17, 37, 9.4f, 5.5f);
        return half;
    }

    /// <summary>Les rangs où il n'y a rien à ôter ni à sculpter, au-dessus de la crête ou du dos, sont comptés d'avance.</summary>
    private void SkipEmptyRows()
    {
        _bare = new int[Bands];
        for (int b = 0; b < Bands; b++)
        {
            float x = BandX(b);
            int cut = 0, statue = 0;
            while (cut < Front!.Height && HillHalf(x, Front.Height - cut - 1) <= 0) cut++;
            while (statue < Front.Height && StatueHalf(x, Front.Height - statue - 1 + 0.05f) <= 0) statue++;
            _bare[b] = cut;
            (FaceRows[b * 3], FaceRows[b * 3 + 1], FaceRows[b * 3 + 2]) = ((byte)cut, (byte)Math.Max(cut, statue), (byte)Math.Max(cut, statue));
        }
        for (int j = 0; j < FaceRows.Length; j++) _emptyByKind[j % 3] += FaceRows[j];
        EmptyRows = _emptyByKind.Sum();
    }

    private int[] _bare = Array.Empty<int>();
    /// <summary>On a commencé à abattre cette colonne.</summary>
    public bool Started(int band) => Front != null && RowsDone(band, FaceWork.Cut) > (IsStatue ? _bare[band] : 0);
    /// <summary>La colonne où l'échelle rejoint la terrasse.</summary>
    public int LadderBand => IsStatue ? (int)((StairX + Bands) / 2) : Bands - 1;

    /// <summary>Rangs comptés d'avance : ils ne sont pas du travail.</summary>
    internal int EmptyRows { get; private set; }

    /// <summary>L'escalier de bois est au droit de la tête : c'est là que la butte est la plus haute.</summary>
    private const float StairX = 14f, StairFoot = 20.4f;

    /// <summary>Le joueur a donné un ordre qui change l'aspect de l'ouvrage : « barbe », « habille », « nu », « granit »…</summary>
    public bool Looks(string aspect) => Given.Any(g => g.Order.Look == aspect);

    // ------------------------------------------------------------------ les pierres du temple

    /// <summary>Toutes les pierres du temple, dans l'ordre où on les pose : les murs du fond, ceux de devant, puis les piliers de la cour.</summary>
    public IReadOnlyList<TempleStone> Stones => _stones;
    private readonly List<TempleStone> _stones = new();
    public int StonesLaid { get; private set; }
    private int _dispatched;
    /// <summary>Pierres du temple, ou rangs de colonnes d'une salle hypostyle.</summary>
    public int StonesInAll => IsBuilt ? _lots.Count : _stones.Count;
    private int Trips => Yard is { } y ? (StonesInAll + y.StonesPerTrip - 1) / y.StonesPerTrip : 0;
    public bool StonesDone => Yard == null || StonesLaid >= StonesInAll;

    /// <summary>Voie des traîneaux, en mètres depuis le pied de la statue : le long du fossé, puis vers la pierre à poser.</summary>
    private const float LaneY = 24.6f;
    /// <summary>Chaque équipe a sa place dans la carrière : deux files, à bonne distance l'une de l'autre.</summary>
    private static (float X, float Y) Quarry(int team) => (-5f - 15f * (team / 2) - 6f * (team % 2), team % 2 == 0 ? 23f : 30f);
    /// <summary>Le retour se fait à côté des traîneaux chargés ; on s'écarte et on se rabat en quelques mètres.</summary>
    private float Aside(float at, float length) => (IsBuilt ? -5.9f : 3.6f) * Math.Clamp(Math.Min(at, length - at) / 5f, 0, 1);
    private const float Spacing = 34f;

    internal sealed class Team { public HaulPhase Phase; public int Trip = -1; public float At, Timer; }
    internal readonly List<Team> Teams = new();
    /// <summary>Rang du premier haleur : ils sont à part, le contremaître ne les prête pas.</summary>
    internal int HaulersFrom => Workers.Count - (Yard is { } s ? s.Teams * s.Men : 0);

    private void SetUpStatue()
    {
        if (Carved is not { } def) return;
        SkipEmptyRows();
        for (int k = 0; k < def.Teams; k++) Teams.Add(new Team { Timer = k * 6 });
        const float high = 1.2f;
        void Row(float x0, float y0, float x1, float y1, bool alongX, int course, Func<float, bool>? gap = null)
        {
            float length = alongX ? x1 - x0 : y1 - y0;
            int n = (int)MathF.Round(length / 3f);
            float each = length / n, shift = course % 2 == 0 ? 0 : each / 2;
            for (int k = 0; k <= n; k++)
            {
                float a = Math.Max(0, k * each - shift), b = Math.Min(length, (k + 1) * each - shift);
                if (b - a < 0.3f || gap != null && gap((alongX ? x0 : y0) + (a + b) / 2)) continue;
                _stones.Add(alongX ? new(x0 + a, y0, course * high, b - a, y1 - y0, high, false) : new(x0, y0 + a, course * high, x1 - x0, b - a, high, false));
            }
        }
        for (int c = 0; c < 4; c++)
        {
            Row(46, -21, 48, 23, false, c);
            Row(48, -21, 90, -19, true, c);
        }
        for (int c = 0; c < 2; c++)
        {
            Row(48, 21, 90, 23, true, c, x => x is > 64 and < 70);   // la rampe du chantier passe là
            Row(88, -19, 90, 21, false, c, y => y is > 12.9f and < 17.1f or < -9.9f and > -14.1f);  // les deux portes de l'est
        }
        foreach (int c in Plan.Pillars.Keys.Order())
        {
            // Un pilier de deux cases : on garde celle du coin nord-ouest.
            if (Plan.Pillars.ContainsKey(c - 1) || Plan.Pillars.ContainsKey(c - Plan.Width)) continue;
            _stones.Add(new(c % Plan.Width - Plan.FacadeAt.X + 0.2f, c / Plan.Width - Plan.FacadeAt.Y + 0.2f, 0, 1.6f, 1.6f, 3f, true));
        }
    }

    /// <summary>Trajets que la roche déjà abattue permet : les pierres sortent du fossé au rythme de la taille.</summary>
    private int TripsReady => (int)(Trips * Math.Clamp((FaceShare(FaceWork.Cut) - Carved!.FirstStoneAt) / (0.96f - Carved.FirstStoneAt), 0, 1));

    /// <summary>Les murs sont sur le bord du roc ; un pilier attend que la cour soit creusée et dressée.</summary>
    private bool CanSet(int trip)
    {
        int last = Math.Min(_stones.Count, (trip + 1) * Carved!.StonesPerTrip) - 1;
        return !_stones[last].Pillar || RoomReached(Plan.Pillars.Values.First(), CellStage.Dressed);
    }

    /// <summary>Le chemin d'un trajet : quatre points, de la carrière à la pierre.</summary>
    private (float X, float Y)[] Lane(int trip, int team)
    {
        if (IsBuilt) return HallLane(trip, team);
        var s = _stones[Math.Clamp(trip * Carved!.StonesPerTrip, 0, _stones.Count - 1)];
        float x = s.X + s.Wide / 2, y = s.Y + s.Deep / 2;
        if (s.Pillar) return new[] { Quarry(team), (4f, LaneY), (62f, 28.5f), (Math.Max(58f, x - 3), 28.5f) };           // de là, on les descend à bras et au levier
        if (x < 48.1f || y < -18.9f) return new[] { Quarry(team), (4f, LaneY), (39f, LaneY), (42f, 20f), (42f, Math.Clamp(y, -11f, 19.9f)) };
        return new[] { Quarry(team), (4f, LaneY), (45f, 28.5f), (y > 20.9f ? Math.Max(46f, x) : 89f, 28.5f) };
    }

    /// <summary>Un point de la voie à « at » mètres du départ, décalé de « side » mètres sur sa droite, et le sens de la marche. Le décalage tourne peu à peu dans un coude : ni l'homme ni le traîneau n'y sautent.</summary>
    private static (float X, float Y, float Dx, float Dy) Along((float X, float Y)[] lane, float at, float side, out float length)
    {
        length = 0;
        (float, float, float, float)? found = null;
        for (int k = 1; k < lane.Length; k++)
        {
            float dx = lane[k].X - lane[k - 1].X, dy = lane[k].Y - lane[k - 1].Y, leg = MathF.Sqrt(dx * dx + dy * dy);
            if (leg < 0.01f) continue;
            (dx, dy) = (dx / leg, dy / leg);
            if (found == null && (at <= length + leg || k == lane.Length - 1))
            {
                float into = at - length, bend = Math.Min(4f, leg / 2), nx = dx, ny = dy;
                int other = into < bend ? k - 1 : into > leg - bend ? k + 1 : 0;
                if (other > 0 && other < lane.Length)
                {
                    float ox = lane[other].X - lane[other - 1].X, oy = lane[other].Y - lane[other - 1].Y, size = MathF.Sqrt(ox * ox + oy * oy);
                    if (size > 0.01f)
                    {
                        float share = 0.5f - 0.5f * Math.Clamp((other < k ? into : leg - into) / bend, 0, 1);
                        (nx, ny) = (dx + (ox / size - dx) * share, dy + (oy / size - dy) * share);
                    }
                }
                found = (lane[k - 1].X + dx * into - ny * side, lane[k - 1].Y + dy * into + nx * side, dx, dy);
            }
            length += leg;
        }
        return found ?? (lane[0].X, lane[0].Y, 1, 0);
    }

    /// <summary>Place d'un traîneau, son sens et sa charge ; en mètres depuis le pied de la statue.</summary>
    public (float X, float Y, float Dx, float Dy, bool Loaded, bool Moving) SledgeOf(int team)
    {
        var t = Teams[team];
        bool back = t.Phase == HaulPhase.Back;
        var lane = Lane(Math.Max(0, t.Trip), team);
        var p = Along(lane, t.At, 0, out float length);
        if (back) p = Along(lane, t.At, Aside(t.At, length), out _);
        return (p.X, p.Y, back ? -p.Dx : p.Dx, back ? -p.Dy : p.Dy, t.Phase == HaulPhase.Loaded || t.Phase == HaulPhase.Setting && t.Timer > 0.4f * SettingSeconds, t.Phase is HaulPhase.Loaded or HaulPhase.Back);
    }

    public int SledgeCount => Teams.Count;
    /// <summary>Les hommes d'un traîneau, de l'avant vers l'arrière.</summary>
    public IEnumerable<int> MenOf(int team) => Enumerable.Range(HaulersFrom + team * Yard!.Men, Yard.Men);

    private const float SettingSeconds = 26f, LoadedSpeed = 0.5f, PackedSpeed = 0.6f, EmptySpeed = 1.15f;

    private void UpdateTeams(float dt)
    {
        if (Yard == null || IsComplete) return;
        if (Convoying) { UpdateConvoy(dt); return; }
        if (IsDomain && MonolithsDone) LeaveCourt(dt);
        for (int k = 0; k < Teams.Count; k++)
        {
            var t = Teams[k];
            if (!OnStrike)
                switch (t.Phase)
                {
                    case HaulPhase.Waiting:
                        if ((t.Timer -= dt) > 0 || (IsBuilt ? !HallTripReady(k) : _dispatched >= Math.Min(Trips, TripsReady) || !CanSet(_dispatched) || Teams.Any(o => o.Phase == HaulPhase.Loaded && o.At < Spacing))) break;
                        (t.Trip, t.At, t.Phase) = (_dispatched++, 0, HaulPhase.Loaded);
                        break;
                    case HaulPhase.Loaded when AtTrench(k):
                        break;
                    case HaulPhase.Loaded:
                        t.At += (IsBuilt ? PackedSpeed : LoadedSpeed) * dt * (Supply?.Vigor ?? 1);
                        Along(Lane(t.Trip, k), t.At, 0, out float length);
                        if (t.At >= length) (t.At, t.Phase, t.Timer) = (length, HaulPhase.Setting, SettingSeconds * SettingSlowness(t.Trip));
                        break;
                    case HaulPhase.Setting:
                        if (!CanLay(t.Trip) || (t.Timer -= dt) > 0) break;
                        StonesLaid = Math.Min(StonesInAll, StonesLaid + Yard!.StonesPerTrip);
                        FacadeChanged = true;
                        t.Phase = HaulPhase.Back;
                        break;
                    case HaulPhase.Back:
                        if ((t.At -= EmptySpeed * dt) <= 0) (t.At, t.Phase, t.Timer) = (0, HaulPhase.Waiting, 8f);
                        break;
                }
            Row(k, t, dt);
        }
    }

    /// <summary>Deux files devant le traîneau ; chacun rejoint sa place à pied, sans jamais y sauter.</summary>
    private void Row(int k, Team t, float dt)
    {
        var lane = Lane(Math.Max(0, t.Trip), k);
        Along(lane, 0, 0, out float length);
        bool back = t.Phase == HaulPhase.Back;
        int n = 0;
        foreach (int i in MenOf(k))
        {
            if (Workers.State[i] != WorkerState.InTeam) continue;
            float ahead = 2.6f + n / 2 * 0.95f, side = n % 2 == 0 ? 0.55f : -0.55f;
            n++;
            // La file suit la voie : dans un tournant, les premiers sont déjà engagés.
            float at = t.At + (back ? -ahead : ahead);
            var (x, y, _, _) = Along(lane, at, (back ? Aside(at, length) : 0) + side, out _);
            float dx = x + Plan.FacadeAt.X - Workers.X[i], dy = y + Plan.FacadeAt.Y - Workers.Y[i], far = MathF.Sqrt(dx * dx + dy * dy), step = 1.7f * dt;
            if (far < 0.002f) continue;
            float share = Math.Min(1, step / far);
            (Workers.X[i], Workers.Y[i]) = (Workers.X[i] + dx * share, Workers.Y[i] + dy * share);
            if (MathF.Abs(dx - dy) > 0.01f) Workers.Facing[i] = (sbyte)(dx - dy > 0 ? 1 : -1);
        }
    }

    private void SpawnHaulers()
    {
        for (int k = 0; k < Teams.Count; k++)
        {
            var s = SledgeOf(k);
            int n = 0;
            foreach (int i in MenOf(k))
            {
                Workers.Teleport(i, s.X + 2.6f + n / 2 * 0.95f + Plan.FacadeAt.X, s.Y + (n % 2 == 0 ? 0.55f : -0.55f) + Plan.FacadeAt.Y);
                (Workers.Role[i], Workers.State[i], Workers.Speed[i]) = (Role.Hauler, WorkerState.InTeam, WalkMin);
                n++;
            }
        }
    }

    internal void WriteStatue(BinaryWriter w)
    {
        if (Yard == null) return;
        w.Write(StonesLaid); w.Write(_dispatched);
        foreach (var t in Teams) { w.Write((byte)t.Phase); w.Write(t.Trip); w.Write(t.At); w.Write(t.Timer); }
        WriteHall(w);
    }

    internal void ReadStatue(BinaryReader r)
    {
        if (Yard == null) return;
        (StonesLaid, _dispatched) = (r.ReadInt32(), r.ReadInt32());
        foreach (var t in Teams) (t.Phase, t.Trip, t.At, t.Timer) = ((HaulPhase)r.ReadByte(), r.ReadInt32(), r.ReadSingle(), r.ReadSingle());
        ReadHall(r);
    }

    // ------------------------------------------------------------------ ce qu'on en dit

    private (int, string, string) StatuePhase =>
        IsComplete ? (4, "Sphinx achevé", "Il regarde l'horizon où le soleil se lève.") :
        OnStrike ? (FaceShare(FaceWork.Cut) < 0.999f ? 1 : 3, "Grève", "Les ouvriers ont posé leurs outils. Ils reprendront quand le grain sera livré.") :
        Founding ? (1, "Dépôts de fondation", Config.Tomb.Deposits!.Text) :
        ProcessionActive ? (4, "Entrée du roi", "La statue de Khéphren est tirée jusqu'au sanctuaire de l'ouest.") :
        !TempleOpen ? (1, "Dégagement de la butte", "On descend du sommet vers le sol : les terrassiers abattent la roche, les tailleurs dégagent la tête derrière eux.") :
        FaceShare(FaceWork.Cut) < 0.999f ? (2, "Taille du corps et des pattes", "Le fossé descend autour du lion. Ses pierres partent sur les traîneaux, vers le temple.") :
        !StonesDone ? (3, "Le temple devant les pattes", "Les dernières pierres du fossé montent les murs et les piliers.") :
        (3, "Finitions", "Les tailleurs et les peintres achèvent le corps ; on dresse les murs du temple.");
}
