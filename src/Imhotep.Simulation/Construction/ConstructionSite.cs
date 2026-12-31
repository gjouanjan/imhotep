using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.World;

namespace Imhotep.Simulation.Construction;

/// <summary>Emplacement où un bloc peut attendre (front de carrière, entrepôt, quai), en coordonnées de tuiles.</summary>
public readonly record struct BlockSlot(float X, float Y, float WorkerX, float WorkerY);

public enum BoatState : byte { Away = 0, Arriving = 1, Docked = 2, Leaving = 3 }

/// <summary>
/// Chantier de construction : implantation des lieux (carrière, entrepôt, quai, rampe, tas de gravats),
/// état de la rampe, hauteur du monument case par case, avancement par assise et stocks.
/// Ne contient que des données et des règles géométriques ; la logique des ouvriers est dans <see cref="Simulation"/>.
/// </summary>
public sealed partial class ConstructionSite
{
    public MonumentPlan Plan { get; }

    // ----- implantation (tuiles, sauf mention contraire)
    public int EntryX { get; }
    public int EntryY { get; }
    /// <summary>Axe de la rampe (y en tuiles, flottant).</summary>
    public float BandCenterY => Plan.OriginBY / 2f + Plan.Definition.Base.Depth / 2 / 2f;
    /// <summary>Première ligne de blocs de la bande de rampe, et largeur en blocs.</summary>
    public int BandY0 => Plan.OriginBY + Plan.Definition.Base.Depth / 2 - BandWidth / 2;
    public int BandWidth => Design.Width;
    /// <summary>Blocs parcourus pour monter d'une assise.</summary>
    public int RampRun => Design.Run;
    /// <summary>Écart de chaque voie (montante, descendante) à l'axe de la rampe, en tuiles.</summary>
    public float LaneOffset => BandWidth >= 4 || Plan.Definition.BlockMeters.HasValue ? BandWidth / 8f : 0f;
    /// <summary>Colonnes de rampe (x en blocs) : [RampMinX, RampMaxX]. Vide s'il n'y a qu'une assise.</summary>
    public int RampMinX { get; }
    public int RampMaxX { get; }
    public int RampColumns => Math.Max(0, RampMaxX - RampMinX + 1);
    public (int X0, int Y0, int X1, int Y1) CorridorTiles { get; }
    public (int X0, int Y0, int X1, int Y1) HeapTiles { get; }
    public (int X0, int Y0, int X1, int Y1) YardTiles { get; }
    public (int X0, int Y0, int X1, int Y1) QuayTiles { get; }
    /// <summary>Eau du bassin, entre le quai et le fleuve ; null quand le quai borde le Nil.</summary>
    public (int X0, int Y0, int X1, int Y1)? BasinTiles { get; }
    /// <summary>Murs du bassin : leur colonne à l'ouest, leurs rangées au nord et au sud ; la porte s'ouvre sur deux cases.</summary>
    /// <summary>Rangée du milieu du quai : celle de l'entrée du chantier, ou plus au nord quand le port l'est.</summary>
    public int PortY { get; }
    public int BasinWallX => QuayTiles.X0 - 1;
    public (int First, int Last) BasinGate => (PortY, PortY + 1);
    /// <summary>Chaussée du temple bas : une rangée de cases, jusqu'au mur ouest.</summary>
    public (int X0, int Y, int X1)? Causeway { get; }
    /// <summary>Enclos de brique au nord du temple bas, 56 m sur 80 ; le temple déborde sur son angle sud-est.</summary>
    public (int X0, int Y0, int X1, int Y1)? LowerEnclosure => Causeway is { } c ? (c.X0 - 6, c.Y - 9, c.X0 - 1, c.Y - 2) : null;
    /// <summary>Avant-cour du temple bas, au bout des deux chaussées : largeur du temple, en cases.</summary>
    public (float X0, float Y0, float X1, float Y1)? Forecourt => Causeway is { } c ? (c.X0 - 2.62f, c.Y - 0.2f, c.X0, c.Y + 1.2f) : null;
    /// <summary>Axe de la chaussée haute, de l'avant-cour au mur d'enceinte de la pyramide ; vide si le port est en face d'elle.</summary>
    public IReadOnlyList<(float X, float Y)> UpperCauseway { get; } = Array.Empty<(float, float)>();
    public float DockX { get; }
    /// <summary>Rive ouest du Nil (x en tuiles) ; le fleuve fait 10 tuiles de large.</summary>
    public int NileX0 { get; }
    public float BoatLaneX => NileX0 + 5.5f;
    public float DockY { get; }

    public readonly List<BlockSlot> QuarrySlots = new();
    public readonly List<BlockSlot> YardSlots = new();
    public readonly List<BlockSlot> QuaySlots = new();
    /// <summary>Bloc présent ou attendu sur chaque emplacement, -1 = libre.</summary>
    public int[] QuarrySlotBlock = Array.Empty<int>();
    public int[] YardSlotBlock = Array.Empty<int>();
    public int[] QuaySlotBlock = Array.Empty<int>();

    // ----- rampe
    /// <summary>Sommet de chaque colonne de rampe (en assises, hauteur absolue).</summary>
    public readonly short[] RampTop;
    /// <summary>Paniers déjà versés (ou retirés) sur la colonne pour l'assise en cours.</summary>
    public readonly byte[] RampProgress;
    /// <summary>Projet que la rampe actuelle dessert : elle est démontée et rebâtie plus loin quand le roi en change.</summary>
    public int RampStage { get; private set; }
    /// <summary>Socle de chaque colonne : hauteur du projet achevé sous la rampe.</summary>
    public readonly short[] RampBase;
    /// <summary>Remblayeurs en route vers chaque colonne (non sauvegardé : recalculé).</summary>
    public readonly short[] RampAssigned;
    /// <summary>Paniers versés sur chaque tronçon de la rampe enveloppante.</summary>
    public readonly short[] WrapLoad;
    /// <summary>Incrémenté à chaque changement de la rampe (le rendu ne redessine qu'alors).</summary>
    public int RampVersion;

    // ----- monument
    /// <summary>Hauteur posée (en assises) de chaque case bloc de l'emprise.</summary>
    public readonly short[] Height;
    public int[] PlacedPerCourse { get; private set; }
    public int CurrentCourse { get; private set; }
    public bool AllPlaced => CurrentCourse >= Plan.Courses.Count;

    // ----- stocks et bateau
    public int Rubble;
    public BoatState Boat;
    public float BoatX, BoatY, PrevBoatX, PrevBoatY, BoatTimer;
    public readonly List<int> BoatCargo = new();
    /// <summary>Pierres à bord destinées au tas du quai (chantier livré par la crue).</summary>
    public int BoatPile;
    public int BoatLoad => BoatCargo.Count + BoatPile;

    public ConstructionSite(MonumentPlan plan, int mapW, int mapH, int nileX0)
    {
        Plan = plan;
        var def = plan.Definition;
        _designs = new RampChoice[plan.Stages.Count];
        Array.Fill(_designs, new RampChoice(def.Ramp.Run, def.Ramp.Width, false, true));

        RampMinX = plan.OriginBX;
        RampMaxX = plan.OriginBX - 1;
        foreach (var stage in plan.Stages)
            for (int h = 1; h <= plan.FrontalTop(stage[0].Stage); h++)
            {
                int top = stage[h - 1].X0 - 1, first = top;
                // La place réservée ne dépend pas de la pente que le joueur choisira en route.
                if (def.Faces is { } faces && stage == plan.Stages[^1])
                    (first, top) = (plan.OriginBX + faces.RecessAt(h - 1, 0) / faces.Grain - 1, plan.OriginBX + faces.RecessAt(h - 1, faces.Checks.FirstOrDefault()) / faces.Grain - 1);
                RampMaxX = Math.Max(RampMaxX, top);
                RampMinX = Math.Min(RampMinX, first - def.Ramp.LongestRun * h + 1);
            }
        RampTop = new short[RampColumns];
        RampProgress = new byte[RampColumns];
        RampBase = new short[RampColumns];
        RampAssigned = new short[RampColumns + (plan.Wrap?.Columns.Count ?? 0)];
        WrapLoad = new short[plan.Wrap?.Columns.Count ?? 0];
        SetRampStage(0);

        int widest = def.Ramp.WidestWidth, axis = plan.OriginBY + def.Base.Depth / 2;
        int footTileX = Math.Min(RampMinX, plan.OriginBX) / 2;
        EntryX = footTileX - 1;
        EntryY = (int)MathF.Floor(BandCenterY);
        CorridorTiles = (footTileX, (axis - widest / 2) / 2, plan.TileX0 - 1, (axis + widest / 2 - 1) / 2);
        HeapTiles = (EntryX - 7, EntryY - 9, EntryX - 3, EntryY - 5);
        YardTiles = (EntryX - 12, EntryY + 3, EntryX - 3, EntryY + 8);
        NileX0 = nileX0;
        int shore = nileX0 - (def.Basin?.Length ?? 0); // au pied du quai : le fleuve, ou le fond du bassin
        PortY = EntryY - (def.Basin?.North ?? 0);
        QuayTiles = (shore - 6, PortY - 4, shore - 1, PortY + 4);
        if (def.Basin is { } basin)
        {
            BasinTiles = (shore, QuayTiles.Y0, nileX0 - 1, QuayTiles.Y1);
            Causeway = (BasinWallX - basin.Causeway, PortY - 3, BasinWallX - 1);
            if (basin.North > 0) UpperCauseway = Climb(plan, basin.Precinct);
        }
        DockX = shore + (def.Basin != null ? 0.9f : 1.4f); // eau calme : le chaland touche le quai
        DockY = PortY + 0.5f;

        // Emplacements de l'entrepôt : les plus proches du pied de rampe d'abord.
        var yard = new List<(int x, int y)>();
        for (int y = YardTiles.Y0; y <= YardTiles.Y1; y++)
            for (int x = YardTiles.X0; x <= YardTiles.X1; x++) yard.Add((x, y));
        yard.Sort((a, b) => (Math.Abs(a.x - EntryX) + Math.Abs(a.y - EntryY)).CompareTo(Math.Abs(b.x - EntryX) + Math.Abs(b.y - EntryY)));
        foreach (var (x, y) in yard)
        {
            // Les rangs vont par deux, écartés pour laisser passer un attelage entre eux.
            float row = y + ((y - YardTiles.Y0) % 2 == 0 ? 0.28f : 0.72f);
            YardSlots.Add(new BlockSlot(x + 0.5f, row, x + 0.5f, row));
        }

        // Front de carrière : un emplacement toutes les 3 tuiles le long de la colonne x = 18.
        for (int k = 0; k < 13; k++)
        {
            int y = mapH / 2 - 18 + 3 * k;
            QuarrySlots.Add(new BlockSlot(18.5f, y + 0.5f, 17.55f, y + 0.5f));
        }
        for (int col = 0; col < 2; col++)
            for (int y = QuayTiles.Y0 + 1; y < QuayTiles.Y1; y++)
                QuaySlots.Add(new BlockSlot(QuayTiles.X1 - 0.5f - col * 1.5f, y + 0.5f, QuayTiles.X1 - 0.5f, y + 0.85f));

        QuarrySlotBlock = Filled(QuarrySlots.Count);
        YardSlotBlock = Filled(YardSlots.Count);
        QuaySlotBlock = Filled(QuaySlots.Count);

        Height = new short[def.Base.Width * def.Base.Depth];
        PlacedPerCourse = new int[plan.Courses.Count];
        LayBedrock();
        BoatX = PrevBoatX = BoatLaneX;
        BoatY = PrevBoatY = -3f;
    }

    /// <summary>La chaussée part du temple bas vers le sud-ouest ; à 75 m du mur, elle tourne un peu vers le sud et finit d'équerre, face à l'est de la pyramide.</summary>
    private (float, float)[] Climb(MonumentPlan plan, float precinct)
    {
        const float Last = 7.5f, Bend = 0.2f;
        var from = (X: Forecourt!.Value.X0, Y: Causeway!.Value.Y + 0.5f);
        var gate = (X: plan.TileX0 + plan.TileW / 2f + precinct / 2f - 5.15f, Y: plan.TileY0 + plan.TileD / 2f - precinct / 2f);
        float way = MathF.Atan2(from.Y - gate.Y, from.X - gate.X) - Bend;
        return new[] { from, (gate.X + Last * MathF.Cos(way), gate.Y - 1f + Last * MathF.Sin(way)), (gate.X, gate.Y - 1f), gate };
    }

    /// <summary>La pente a changé au-dessus de l'assise en cours : l'avancement garde ce qui est posé, et la rampe son remblai.</summary>
    internal void OnRearranged()
    {
        var placed = new int[Plan.Courses.Count];
        Array.Copy(PlacedPerCourse, placed, Math.Min(placed.Length, PlacedPerCourse.Length));
        PlacedPerCourse = placed;
        for (int c = 0; c < RampColumns; c++)
            if (RampTop[c] == RampBase[c] && RampProgress[c] == 0) RampTop[c] = RampBase[c] = (short)Plan.FinishedHeightAt(RampMinX + c, BandY0, RampStage);
        RampVersion++;
    }

    private static int[] Filled(int n)
    {
        var a = new int[n];
        Array.Fill(a, -1);
        return a;
    }

    /// <summary>Prépare l'emplacement (vide) de la rampe d'un projet.</summary>
    public void SetRampStage(int stage)
    {
        RampStage = stage;
        SlumpChecked = 0;
        SlumpPending = false;
        LayRampBase();
        Array.Clear(RampProgress);
        RampVersion++;
    }

    /// <summary>Assises (hauteurs) du projet que dessert la rampe.</summary>
    private IReadOnlyList<Course> RampCourses => Plan.Stages[RampStage];

    /// <summary>Colonne la plus haute de la rampe qui dessert la hauteur h (juste à l'ouest de l'assise inférieure).</summary>
    public int TopColumnFor(int h) => RampCourses[h - 1].X0 - 1;

    /// <summary>Projet en cours (le dernier une fois tout posé).</summary>
    public int CurrentStage => Plan.Courses[Math.Min(CurrentCourse, Plan.Courses.Count - 1)].Stage;

    /// <summary>La rampe doit disparaître : tout est posé, ou le projet suivant va recouvrir son emplacement.</summary>
    public bool RampRemoval => AllPlaced || CurrentStage != RampStage;

    /// <summary>Peut-on amener des blocs à l'assise en cours ?</summary>
    public bool CurrentCourseServed => !RampRemoval && RampReaches(Plan.Courses[CurrentCourse].Layer);

    // ------------------------------------------------------------------ monument

    public bool InFootprint(int bx, int by) =>
        bx >= Plan.OriginBX && by >= Plan.OriginBY && bx < Plan.OriginBX + Plan.Definition.Base.Width && by < Plan.OriginBY + Plan.Definition.Base.Depth;

    public int HeightAt(int bx, int by) =>
        InFootprint(bx, by) ? Height[(by - Plan.OriginBY) * Plan.Definition.Base.Width + (bx - Plan.OriginBX)] : 0;

    /// <summary>Enregistre la pose d'un bloc : hauteur de la case et avancement de l'assise.</summary>
    public void OnPlaced(int bx, int by, int layer, int course)
    {
        int idx = (by - Plan.OriginBY) * Plan.Definition.Base.Width + (bx - Plan.OriginBX);
        Height[idx] = (short)Math.Max(Height[idx], layer + 1);
        PlacedPerCourse[course]++;
        while (CurrentCourse < Plan.Courses.Count && PlacedPerCourse[CurrentCourse] >= Plan.Courses[CurrentCourse].Count) CurrentCourse++;
    }

    /// <summary>Relit la hauteur de chaque case d'après les pierres encore en place (vue « aujourd'hui »).</summary>
    internal void Measure(BlockStore blocks)
    {
        Array.Clear(Height);
        for (int id = 0; id < blocks.Count; id++)
        {
            if (!blocks.IsInMonument(id)) continue;
            int k = (blocks.BY[id] - Plan.OriginBY) * Plan.Definition.Base.Width + (blocks.BX[id] - Plan.OriginBX);
            Height[k] = (short)Math.Max(Height[k], blocks.Layer[id] + 1);
        }
    }

    /// <summary>Un bloc de la dernière assise a été descellé : elle redevient l'assise en cours.</summary>
    public void OnRemoved(int bx, int by, int layer, int course)
    {
        Height[(by - Plan.OriginBY) * Plan.Definition.Base.Width + (bx - Plan.OriginBX)] = (short)layer;
        PlacedPerCourse[course]--;
        CurrentCourse = Math.Min(CurrentCourse, course);
    }

    private void LayBedrock()
    {
        int w = Plan.Definition.Base.Width;
        for (int k = 0; k < Height.Length; k++) Height[k] = (short)Plan.BedrockAt(Plan.OriginBX + k % w, Plan.OriginBY + k / w);
    }

    /// <summary>Recalcule hauteurs et avancement à partir des blocs (chargement d'une sauvegarde).</summary>
    public void RebuildFromBlocks(BlockStore blocks)
    {
        LayBedrock();
        Array.Clear(PlacedPerCourse);
        CurrentCourse = 0;
        for (int i = 0; i < blocks.Count; i++)
            if (blocks.IsInMonument(i)) OnPlaced(blocks.BX[i], blocks.BY[i], blocks.Layer[i], blocks.Course[i]);
        while (CurrentCourse < Plan.Courses.Count && PlacedPerCourse[CurrentCourse] >= Plan.Courses[CurrentCourse].Count) CurrentCourse++;
    }

    // ------------------------------------------------------------------ rampe

    /// <summary>Profil voulu de la rampe pour desservir l'assise h : hauteur visée de la colonne x (en blocs).</summary>
    public int RampProfile(int h, int bx)
    {
        int c = bx - RampMinX;
        int b = c >= 0 && c < RampColumns ? RampBase[c] : 0;
        if (h <= 0) return b;
        int xt = TopColumnFor(h);
        if (bx > xt) return b;
        return Math.Max(b, h - (xt - bx) / RampRun);
    }

    /// <summary>La rampe permet-elle d'amener des blocs à l'assise h ?</summary>
    public bool RampReaches(int h)
    {
        if (h <= 0) return true;
        if (h > RampCourses.Count - 1 || SlumpPending && h >= SlumpChecked) return false;
        if (Plan.Wrap is { } wrap && h > Plan.FrontalTop(RampStage))
        {
            for (int c = wrap.LastFor(h); c >= 0; c--) if (!WrapDone(c)) return false;
            return RampReaches(Plan.FrontalTop(RampStage));
        }
        int xt = TopColumnFor(h);
        for (int x = RampMinX; x <= xt; x++)
            if (RampTop[x - RampMinX] < RampProfile(h, x)) return false;
        return true;
    }

    /// <summary>
    /// Hauteur que les remblayeurs doivent atteindre : celle de l'assise en cours, pour que les traîneaux arrivent de
    /// plain-pied. La rampe ne monte pour l'assise suivante qu'une fois tous les blocs de celle-ci livrés.
    /// </summary>
    public int RampTarget => RampRemoval || !Design.Decided ? 0 : Math.Min(Plan.Courses[CurrentCourse].Layer + (CourseDelivered ? 1 : 0), Plan.FrontalTop(RampStage));

    /// <summary>Tous les blocs de l'assise en cours sont à leur place ou aux mains des maçons (recalculé à chaque tick).</summary>
    public bool CourseDelivered { get; internal set; }

    /// <summary>Hauteur desservie actuellement (plus grande assise atteinte).</summary>
    public int RampServedCourse()
    {
        int best = 0;
        for (int h = 1; h < RampCourses.Count; h++)
            if (RampReaches(h)) best = h; else break;
        return best;
    }

    public bool RampHasFill()
    {
        for (int c = 0; c < RampColumns; c++) if (RampTop[c] > RampBase[c]) return true;
        return WrapLoad.Any(l => l > 0);
    }

    public int RampFillUnits()
    {
        int n = 0;
        for (int c = 0; c < RampColumns; c++) n += RampTop[c] - RampBase[c];
        foreach (short l in WrapLoad) n += l;
        return n;
    }

    // ------------------------------------------------------------------ rampe enveloppante

    public bool WrapDone(int c) => WrapLoad[c] >= Plan.Wrap!.Columns[c].Need;

    /// <summary>Sommet actuel (en assises) d'une case de la rampe enveloppante ; 0 s'il n'y a rien.</summary>
    public int WrapTopAt(int bx, int by)
    {
        if (Plan.Wrap is not { } wrap || wrap.ColumnAt(bx, by) is var c && c < 0 || WrapLoad[c] == 0) return 0;
        var col = wrap.Columns[c];
        int ground = wrap.BaseAt(bx, by);
        return WrapDone(c) ? col.Top : ground + (col.Top - ground) * WrapLoad[c] / col.Need;
    }

    /// <summary>Un remblai cache-t-il encore cette case à cette hauteur ?</summary>
    public bool RampCovers(int bx, int by, int layer)
    {
        int c = bx - RampMinX;
        if (c >= 0 && c < RampColumns && by >= BandY0 && by < BandY0 + BandWidth && layer >= RampBase[c] && layer < RampTop[c]) return true;
        return Plan.Wrap is { } wrap && wrap.ColumnAt(bx, by) is var k && k >= 0 && WrapLoad[k] > 0 && layer >= wrap.BaseAt(bx, by) && layer < wrap.Columns[k].Top;
    }

    /// <summary>Sol de la rampe enveloppante au point (x, y) en tuiles, ou null.</summary>
    private float? WrapSlope(float x, float y)
    {
        if (Plan.Wrap is not { } wrap) return null;
        int c = wrap.ColumnAt((int)MathF.Floor(x * 2f), (int)MathF.Floor(y * 2f));
        return c >= 0 && WrapDone(c) ? wrap.SurfaceAt(c, x, y) : null;
    }

    // ------------------------------------------------------------------ géométrie

    /// <summary>Le point (en tuiles) est-il sur la rampe ou sur le monument (zone sans champ de flux) ?</summary>
    public bool InElevatedZone(float x, float y)
    {
        int tx = (int)MathF.Floor(x), ty = (int)MathF.Floor(y);
        var c = CorridorTiles;
        if (tx >= c.X0 && tx <= c.X1 && ty >= c.Y0 && ty <= c.Y1) return true;
        return tx >= Plan.TileX0 && ty >= Plan.TileY0 && tx < Plan.TileX0 + Plan.TileW && ty < Plan.TileY0 + Plan.TileD;
    }

    /// <summary>Hauteur du sol praticable (en assises) au point (x, y) en tuiles : sable, rampe ou monument.</summary>
    public float SurfaceHeight(float x, float y)
    {
        int bx = (int)MathF.Floor(x * 2f), by = (int)MathF.Floor(y * 2f);
        float h = HeightAt(bx, by);
        if (by >= BandY0 && by < BandY0 + BandWidth && RampColumns > 0 && bx >= RampMinX - 1 && bx <= RampMaxX + 1)
        {
            float fx = x * 2f - 0.5f;
            int i0 = (int)MathF.Floor(fx);
            float t = fx - i0;
            float r = RampTopOrGround(i0, by) * (1 - t) + RampTopOrGround(i0 + 1, by) * t;
            h = MathF.Max(h, r);
        }
        return WrapSlope(x, y) is { } w ? MathF.Max(h, w) : h;
    }

    /// <summary>
    /// Position d'une colonne dans la pente : sa hauteur monte de (i / run) à ((i + 1) / run) d'assise sous son sommet.
    /// Retourne false pour un palier. Sert au dessin en pente douce ; la simulation, elle, compte en assises.
    /// </summary>
    public bool RampWedge(int bx, out int i)
    {
        int c = bx - RampMinX, run = RampRun;
        i = 0;
        if (c < 0 || c >= RampColumns || RampTop[c] <= RampBase[c]) return false;
        while (c - i - 1 >= 0 && RampTop[c - i - 1] == RampTop[c] && i < run) i++;
        return i < run;
    }

    /// <summary>Hauteur dessinée du sol de la rampe au point (x, y), ou null hors de la rampe.</summary>
    public float? RampSlope(float x, float y)
    {
        int bx = (int)MathF.Floor(x * 2f), by = (int)MathF.Floor(y * 2f), c = bx - RampMinX;
        if (by < BandY0 || by >= BandY0 + BandWidth || c < 0 || c >= RampColumns || RampTop[c] <= RampBase[c]) return WrapSlope(x, y) is { } w && w >= HeightAt(bx, by) ? w : null;
        if (!RampWedge(bx, out int i)) return RampTop[c];
        return RampTop[c] - 1 + (i + x * 2f - bx) / RampRun;
    }

    private float RampTopOrGround(int bx, int by)
    {
        int c = bx - RampMinX;
        if (c >= 0 && c < RampColumns && RampTop[c] > RampBase[c]) return Math.Max(RampTop[c], HeightAt(bx, by));
        return HeightAt(bx, by);
    }

    /// <summary>x (en tuiles) où l'on prend pied sur l'assise en cours depuis la rampe.</summary>
    public float PlatformEdgeX()
    {
        int k = Math.Min(CurrentCourse, Plan.Courses.Count - 1);
        return (Plan.Courses[k].X0 + 0.5f) / 2f;
    }

    /// <summary>x (en tuiles) du bord de l'assise où s'arrêtent les attelages : au-dessus de la rampe, celle qu'elle atteint encore.</summary>
    public float BerthEdgeX()
    {
        var c = Plan.Courses[Math.Min(CurrentCourse, Plan.Courses.Count - 1)];
        if (Plan.Wrap is not { Columns.Count: 0 } || c.Layer <= Plan.FrontalTop(c.Stage)) return PlatformEdgeX();
        return (Plan.Stages[c.Stage][Plan.FrontalTop(c.Stage)].X0 + 0.5f) / 2f;
    }

    public float EntryCenterX => EntryX + 0.5f;
    public float EntryCenterY => EntryY + 0.5f;
}
