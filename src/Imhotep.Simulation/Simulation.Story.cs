using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Construction;
using Imhotep.Simulation.Core;
using Imhotep.Simulation.Story;
using Imhotep.Simulation.Supply;
using Imhotep.Simulation.World;

namespace Imhotep.Simulation;

/// <summary>
/// Le chantier raconté. Rien n'est simulé : l'état du monument et la place de chaque homme se déduisent de l'instant du récit.
/// On peut donc avancer, revenir en arrière ou sauter une étape, et rien ne peut se bloquer.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>Date imposée par le récit : elle règle la crue et les champs.</summary>
    public ReignDate? StoryDate { get; set; }
    /// <summary>Ce chantier est raconté, il n'avance pas tout seul.</summary>
    public bool Told => _order.Length > 0;

    private const float StoryBlink = 0.05f; // secondes entre la place d'avant et celle d'à présent
    private const float SledgePace = 1.7f, MenPace = 2f; // tuiles par seconde
    private const int QuayTeams = 5;

    private int[] _order = Array.Empty<int>(), _rank = Array.Empty<int>(), _skin = Array.Empty<int>(), _spots = Array.Empty<int>();
    private int[] _parts = { 0, 0 }; // pierres posées à la fin de chaque tranche
    private int _built, _dressed;
    private float _homeRamp = -1;
    private float[] _homeX = Array.Empty<float>(), _homeY = Array.Empty<float>();
    private int[] _place = Array.Empty<int>(); // rang de chacun dans son métier
    private int[] _load = Array.Empty<int>(), _quarryLoad = Array.Empty<int>(), _yardLoad = Array.Empty<int>();
    private StoryState _now;
    private StoryCast _cast;
    private float[] _measured = Array.Empty<float>();

    /// <summary>Nombre de pierres posées, sur le total.</summary>
    public (int Built, int Total) StoryStones => (_built, _order.Length);
    /// <summary>Part de l'enceinte déjà bâtie.</summary>
    public float StoryWall => _now.Wall;
    public StoryState StoryNow => _now;
    /// <summary>Le récit élève une enceinte autour de ce monument : celle de Djéser.</summary>
    public bool StoryPrecinct => Told && Config.Monument.Id == "djeser";
    /// <summary>Nombre de tranches du récit : arrivé là, toutes les pierres sont posées.</summary>
    public int StoryTop => _parts.Length - 1;
    private bool Topped => _now.Stones >= StoryTop;

    /// <summary>À appeler une fois, sur un chantier neuf.</summary>
    public void BeginStory()
    {
        // Ordre de pose : le mastaba, son élargissement vers l'est au-dessus des onze puits, puis les deux pyramides.
        // Une pyramide lisse se raconte phase par phase, projets successifs compris (la rhomboïdale enveloppe sa première pyramide).
        var phases = Plan.Wrap != null ? (Config.Monument.Phases ?? new()).Where(p => p.Type == "assises" && p.UntilCourse > 0).Select(p => p.UntilCourse).ToList() : new();
        int part(int b)
        {
            if (phases.Count > 0) return Math.Min(phases.Count - 1, phases.Count(to => Blocks.Course[b] > to));
            int stage = Plan.Courses[Blocks.Course[b]].Stage, x = Blocks.BX[b] - Plan.OriginBX, y = Blocks.BY[b] - Plan.OriginBY;
            if (stage != 1) return stage == 0 ? 0 : 3;
            return Plan.Stages.Count > 2 && x >= 22 && y is >= 5 and < 17 && Blocks.Layer[b] < 2 ? 1 : 2;
        }
        var parts = Enumerable.Range(0, Blocks.Count).Select(part).ToArray();
        _order = Enumerable.Range(0, Blocks.Count).OrderBy(b => parts[b]).ThenBy(b => b).ToArray();
        _rank = new int[Blocks.Count];
        for (int k = 0; k < _order.Length; k++) _rank[_order[k]] = k;
        _parts = new int[(phases.Count > 0 ? phases.Count : 4) + 1];
        for (int p = 0; p < StoryTop; p++) _parts[p + 1] = _parts[p] + parts.Count(q => q == p);

        var (cx, cy) = (Plan.OriginBX + Plan.Definition.Base.Width / 2f, Plan.OriginBY + Plan.Definition.Base.Depth / 2f);
        // Seul le dernier projet se voit : son parement se dresse de haut en bas, en tournant.
        _skin = Enumerable.Range(0, Blocks.Count).Where(b => Blocks.Casing[b] && Plan.Material(Blocks.Material[b]).NeedsFinish)
            .OrderByDescending(b => Blocks.Layer[b]).ThenBy(b => MathF.Atan2(Blocks.BY[b] - cy, Blocks.BX[b] - cx)).ToArray();
        _spots = Enumerable.Range(0, GroundSpots.Count).OrderBy(g => Distance(Site.EntryCenterX, Site.EntryCenterY, GroundSpots[g].X, GroundSpots[g].Y)).ToArray();
        for (int b = 0; b < Blocks.Count; b++) Blocks.Quality[b] = (byte)(185 + (uint)b * 2654435761u % 71);

        _homeX = (float[])Workers.X.Clone(); _homeY = (float[])Workers.Y.Clone();
        _place = new int[Workers.Count];
        var count = new int[32];
        for (int i = 0; i < Workers.Count; i++) _place[i] = count[(int)Workers.Role[i]]++;
        for (int i = 0; i < Workers.Count; i++) if (Workers.Role[i] == Role.Digger) (_homeX[i], _homeY[i]) = (ShaftX - 3f + _place[i] % 6 * 0.5f, ShaftY - 2.5f - _place[i] / 6 * 0.5f);

        // Pierres en chemin : les dernières du plan, pour qu'aucune ne manque au monument avant la fin.
        var last = _order.Skip(Math.Max(0, _order.Length - 420)).Reverse().ToList();
        List<int> Take(int n, bool fine)
        {
            var l = last.Where(b => Blocks.Casing[b] == fine).Take(n).ToList();
            foreach (int b in l) last.Remove(b);
            return l;
        }
        _load = Take(Math.Max(0, Sledges.Count - QuayTeams), false).Concat(Take(Math.Min(QuayTeams, Sledges.Count), true)).ToArray();
        _quarryLoad = Take(Site.QuarrySlots.Count, false).ToArray();
        _yardLoad = Take(Math.Min(22, Site.YardSlots.Count / 3), false).Concat(Take(Math.Min(12, Site.YardSlots.Count / 4), true)).ToArray();
        LooseBlocks.Clear();
        _built = _dressed = 0;
        _now = default;
        CrewStory();
    }

    private void CrewStory()
    {
        var sl = Sledges;
        var men = Enumerable.Range(0, Workers.Count).Where(i => Workers.Role[i] == Role.Hauler).ToList();
        int size = Math.Min(sl.CrewSize, men.Count / Math.Max(1, sl.Count));
        for (int s = 0; s < sl.Count; s++)
        {
            sl.Size[s] = size;
            for (int k = 0; k < sl.CrewSize; k++) sl.SetCrew(s, k, k < size ? men[s * size + k] : -1);
        }
    }

    /// <summary>Met le chantier dans l'état voulu, et chacun à sa place à la seconde « clock ».</summary>
    public void Tell(StoryState now, StoryCast cast, float clock)
    {
        bool fresh = _measured.Length == 0;
        (_now, _cast) = (now, cast);
        TellGround(now);
        TellPit(now, clock);
        TellStones(now);
        TellRamp(now);
        TellLoads(now, clock);
        var w = Workers;
        for (int i = 0; i < w.Count; i++)
        {
            byte level = w.Level[i];
            Stand(i, clock - StoryBlink);
            (w.PrevX[i], w.PrevY[i], w.PrevZ[i]) = (w.X[i], w.Y[i], w.Z[i]);
            Stand(i, clock);
            w.PrevLevel[i] = w.Level[i];
            // Changement de poste : on ne traverse pas la carte en une image.
            if (level != w.Level[i] || Distance(w.X[i], w.Y[i], w.PrevX[i], w.PrevY[i]) > 0.5f) (w.PrevX[i], w.PrevY[i], w.PrevZ[i]) = (w.X[i], w.Y[i], w.Z[i]);
        }
        if (fresh) Grid.LevelVersion[Grid.Underground]++;
        _measured = now.Values;
    }

    // ------------------------------------------------------------------ terrain, puits, salles

    private void TellGround(StoryState now)
    {
        bool changed = false;
        Span<int> total = stackalloc int[Plan.Stages.Count], seen = stackalloc int[Plan.Stages.Count];
        foreach (var g in GroundSpots) if (!g.Shaft) total[g.Stage]++;
        foreach (int g in _spots)
        {
            var spot = GroundSpots[g];
            float p = spot.Shaft ? now.Shafts : spot.Stage == 0 ? now.Ground : Math.Clamp(now.Band - (spot.Stage - 1), 0f, 1f);
            // Le travail avance en vague, du pied de la rampe vers l'autre bord.
            float own = spot.Shaft ? p : Math.Clamp(p * 1.35f - 0.35f * seen[spot.Stage]++ / Math.Max(1, total[spot.Stage]), 0f, 1f);
            if (p >= 1) own = 1;
            int baskets = (int)(Math.Min(1f, own * (spot.Shaft ? 1f : 1.5f)) * spot.Baskets + 0.001f);
            bool level = !spot.Shaft && own >= 0.98f;
            if (GroundBaskets[g] == baskets && GroundLevel[g] == level) continue;
            (GroundBaskets[g], GroundLevel[g], _leveled[g], GroundPaved[g]) = (baskets, level, level, level && spot.Paved);
            changed = true;
        }
        if (changed) CountGroundLeft();
    }

    private void TellPit(StoryState now, float clock)
    {
        int loads = (int)(now.Pit * PitLoadsTotal + 0.001f), vault = (int)(now.Vault * VaultStones + 0.001f);
        int first = RoomCells.Count > 0 ? PitCells : 0; // seul le grand puits de Djéser se creuse à part
        int rest = DigPlan.Count - first;
        int dug = first + (int)(now.Rooms * rest + 0.001f), fine = (int)(now.Adorned * FinishPlan.Count + 0.001f);
        if (loads != PitLoads || vault != VaultBuilt || dug != DigPlanNext || fine != FinishNext)
        {
            foreach (int c in DigPlan) Grid.Cells[c] = Terrain.Rock;
            PitLoads = loads;
            VaultNext = VaultBuilt = vault;
            DigPlanNext = dug;
            FinishNext = fine;
            if (RoomCells.Count > 0) OpenPitCells();
            for (int k = first; k < dug; k++) Grid.Cells[DigPlan[k]] = Terrain.Gallery;
            for (int k = 0; k < fine; k++) Grid.Cells[FinishPlan[k]] = Terrain.Adorned;
            Grid.LevelVersion[Grid.Underground]++;
        }
        bool sinking = PitSinking && now.Pit > 0;
        (PitFilled, PitAtRim) = sinking ? (5, 3) : (0, 0);
        float trip = 3f + 5f * PitDepth;
        for (int r = 0; r < PitRopes; r++)
        {
            _rope[r] = sinking ? Turn(clock / trip + r * 0.5f) : 0;
            _ropeLoaded[r] = sinking && _rope[r] < 0.5f;
        }
    }

    // ------------------------------------------------------------------ pierres et rampe

    private int StonesAt(float v)
    {
        v = Math.Clamp(v, 0f, StoryTop);
        int p = Math.Min(StoryTop - 1, (int)v);
        return _parts[p] + (int)((_parts[p + 1] - _parts[p]) * (v - p) + 0.001f);
    }

    private void TellStones(StoryState now)
    {
        int stones = StonesAt(now.Stones), dressed = stones < _order.Length ? 0 : (int)(now.Casing * _skin.Length + 0.001f);
        while (_dressed > dressed) { int b = _skin[--_dressed]; Blocks.Wear(b, Blocks.Quality[b]); }
        if (stones != _built)
        {
            // Une pierre en chemin rejoint sa place : le traîneau repart à vide.
            while (_built < stones) { int b = _order[_built++]; LooseBlocks.Remove(b); Blocks.Place(b); }
            while (_built > stones) Blocks.Lose(_order[--_built]);
            Site.RebuildFromBlocks(Blocks);
            _homeRamp = -1;
        }
        while (_dressed < dressed) Blocks.Finish(_skin[_dressed++]);
    }

    /// <summary>Tranche, assise en cours et part déjà posée de cette assise.</summary>
    private (int Stage, int Course, float Done) StoryCourse()
    {
        bool between = _now.Stones == MathF.Floor(_now.Stones) && _now.Stones > 0 && _now.Ramp > 0; // la rampe sert encore ce qui vient d'être fini
        int k = Math.Clamp(between ? _built - 1 : _built, 0, _order.Length - 1), c = Blocks.Course[_order[k]];
        var course = Plan.Courses[c];
        return (course.Stage, c, Math.Min(1f, Site.PlacedPerCourse[c] / (float)course.Count));
    }

    private void TellRamp(StoryState now)
    {
        var (stage, c, done) = StoryCourse();
        float key = stage * 1000 + c + done + now.Ramp * 0.317f + _dressed * 7.13f;
        if (key == _homeRamp) return;
        _homeRamp = key;
        if (Site.RampStage != stage) Site.SetRampStage(stage);
        int h = Plan.Courses[c].Layer;
        // L'assise d'en dessous est complète : les remblayeurs relèvent la rampe jusqu'à elle, puis les attelages livrent la suite.
        float level = h == 0 ? 0 : (h - 1 + Math.Clamp(done / 0.25f, 0f, 1f)) * now.Ramp;
        bool changed = false;
        if (Plan.Wrap is { } wrap)
        {
            // Au ravalement, la rampe disparaît sous les pieds des tailleurs, au rythme de leur descente.
            float dressing = _dressed > 0 ? PolishLayer : float.MaxValue, reach = _dressed > 0 ? wrap.Columns.Count : StoryWrap() * now.Ramp;
            level = Math.Min(Math.Min(level, Plan.FrontalTop(stage)), dressing);
            for (int k = 0; k < wrap.Columns.Count; k++)
            {
                var col = wrap.Columns[k];
                int load = col.Top > dressing ? 0 : (int)(Math.Clamp(reach - k, 0f, 1f) * col.Need + 0.001f);
                if (Site.WrapLoad[k] == load) continue;
                Site.WrapLoad[k] = (short)load;
                changed = true;
            }
        }
        for (int k = 0; k < Site.RampColumns; k++)
        {
            short to = (short)StoryRamp(Site.RampMinX + k, level, Site.RampBase[k]);
            if (Site.RampTop[k] == to) continue;
            Site.RampTop[k] = to;
            changed = true;
        }
        if (changed) Site.RampVersion++;
    }

    /// <summary>Nombre de tronçons bâtis de la rampe qui tourne ; la partie décimale est le tronçon en cours. Il en faut toujours assez pour l'assise.</summary>
    private float StoryWrap()
    {
        var (_, c, done) = StoryCourse();
        int h = Plan.Courses[c].Layer, from = Plan.Wrap!.LastFor(h - 1) + 1, to = Plan.Wrap.LastFor(h) + 1;
        return from + (to - from) * Math.Clamp(done / 0.25f, 0f, 1f);
    }

    /// <summary>
    /// Sommet de la rampe du récit à cette colonne, pour un niveau qui n'est pas forcément entier. Toujours une seule pente,
    /// du sol jusqu'au monument : pour monter, le pied recule d'une colonne à la fois et le remblai s'épaissit sur toute la longueur.
    /// </summary>
    private int StoryRamp(int x, float level, int ground)
    {
        if (level <= 0) return ground;
        int whole = (int)level, run = Site.RampRun;
        float part = level - whole;
        // Colonne contre le monument, et pied de la pente qui atteint juste cette hauteur.
        int End(int h) => Site.TopColumnFor(Math.Max(1, h));
        int Foot(int h) => End(h) - h * run + 1;
        int next = part > 0 ? whole + 1 : whole;
        int foot = (int)MathF.Round(Foot(whole) + (Foot(next) - Foot(whole)) * part), end = (int)MathF.Round(End(whole) + (End(next) - End(whole)) * part);
        return x < foot || x > end ? ground : Math.Max(ground, (x - foot) / run + 1);
    }

    // ------------------------------------------------------------------ pierres en chemin

    private bool Free(int b) => _rank[b] >= _built;

    private void Loose(int b, bool on, BlockState state, BlockSite where, int slot, int holder, float progress = 0)
    {
        if (!Free(b)) return;
        if (!on) { if (LooseBlocks.Remove(b)) { Blocks.State[b] = BlockState.Planned; Blocks.Holder[b] = -1; Blocks.Slot[b] = -1; } return; }
        LooseBlocks.Add(b);
        (Blocks.State[b], Blocks.Where[b], Blocks.Slot[b], Blocks.Holder[b], Blocks.Progress[b]) = (state, where, (short)slot, holder, progress);
    }

    private void TellLoads(StoryState now, float clock)
    {
        bool work = _cast.HasFlag(StoryCast.Quarry), stock = now.Ground >= 1 && now.Stones < StoryTop;
        for (int q = 0; q < _quarryLoad.Length; q++)
        {
            int b = _quarryLoad[q];
            float t = Turn(clock / 38f + Fuzz(q, 3));
            bool on = work && Free(b);
            Loose(b, on, t < 0.8f ? BlockState.Quarrying : BlockState.Cut, BlockSite.Quarry, q, -1, t / 0.8f);
            Site.QuarrySlotBlock[q] = on ? b : -1;
        }
        for (int y = 0; y < _yardLoad.Length; y++)
        {
            bool on = stock && Free(_yardLoad[y]);
            Loose(_yardLoad[y], on, BlockState.Stored, BlockSite.Yard, y, -1);
            Site.YardSlotBlock[y] = on ? _yardLoad[y] : -1;
        }

        var sl = Sledges;
        bool roll = _cast.HasFlag(StoryCast.Sledges);
        for (int s = 0; s < sl.Count; s++)
        {
            int b = s < _load.Length ? _load[s] : -1;
            if (!roll)
            {
                var (px, py) = ParkSpot(s);
                sl.Teleport(s, px, py);
                (sl.DirX[s], sl.DirY[s], sl.State[s], sl.Block[s]) = (0, 1, SledgeState.Idle, -1);
                sl.Straighten(s, RopeLength(s));
                if (b >= 0) Loose(b, false, default, default, 0, 0);
                continue;
            }
            var road = RoadOf(s);
            float at = SledgeAt(s, clock, road);
            var (x0, y0, _, _) = road.At(SledgeAt(s, clock - StoryBlink, road));
            var (x, y, dx, dy) = road.At(at);
            sl.Teleport(s, x, y);
            sl.Z[s] = Site.SurfaceHeight(x, y);
            (sl.PrevX[s], sl.PrevY[s], sl.PrevZ[s]) = (x0, y0, Site.SurfaceHeight(x0, y0));
            (sl.DirX[s], sl.DirY[s]) = (dx, dy);
            (sl.LeadX[s], sl.LeadY[s], sl.HeadX[s], sl.HeadY[s]) = road.At(at + RopeLength(s));
            sl.State[s] = SledgeState.ToDrop;
            bool full = at < road.Turn && b >= 0 && Free(b);
            sl.Block[s] = full ? b : -1;
            if (b >= 0) Loose(b, full, BlockState.Hauling, BlockSite.None, -1, s);
        }

        Site.Boat = BoatState.Away;
        if (!_cast.HasFlag(StoryCast.Boats)) return;
        // Un bateau descend le fleuve, accoste, se vide et repart.
        const float Cycle = 34f;
        (float x, float y, bool full) Boat(float at)
        {
            float t = Turn(at / Cycle + 0.2f) * Cycle, far = Site.DockY + 40f;
            float Ease(float a, float b2) { float u = Math.Clamp((t - a) / (b2 - a), 0f, 1f); return u * u * (3 - 2 * u); }
            float bx = Site.BoatLaneX + (Site.DockX - Site.BoatLaneX) * (Ease(8, 14) - Ease(22, 28));
            return (bx, Site.DockY - 40f * (1 - Ease(0, 14)) + (far - Site.DockY) * Ease(21, Cycle), t < 21);
        }
        var (bxNow, byNow, loaded) = Boat(clock);
        (Site.PrevBoatX, Site.PrevBoatY, _) = Boat(clock - StoryBlink);
        (Site.BoatX, Site.BoatY, Site.BoatPile) = (bxNow, byNow, loaded ? 24 : 0);
        Site.Boat = Turn(clock / Cycle + 0.2f) * Cycle is > 14 and < 21 ? BoatState.Docked : BoatState.Arriving;
    }

    /// <summary>Boucle d'un attelage : aller chargé jusqu'à « Turn », puis retour à vide par l'autre voie.</summary>
    private sealed class Road
    {
        private readonly List<(float X, float Y, float At)> _points = new();
        public float Length { get; private set; }
        public float Turn { get; set; }

        public Road Add(float x, float y)
        {
            if (_points.Count > 0) Length += Distance(_points[^1].X, _points[^1].Y, x, y);
            _points.Add((x, y, Length));
            return this;
        }

        public (float X, float Y, float DX, float DY) At(float d)
        {
            d = (d % Length + Length) % Length;
            int k = 1;
            while (k < _points.Count - 1 && _points[k].At < d) k++;
            var (a, b) = (_points[k - 1], _points[k]);
            float n = Math.Max(1e-4f, b.At - a.At), t = (d - a.At) / n, dx = (b.X - a.X) / n, dy = (b.Y - a.Y) / n;
            return (a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, dx, dy);
        }
    }

    private Road? _toSite, _toQuay;
    private (float Edge, float Lane, float Wrap) _roadKey;

    /// <summary>Bord de l'assise où arrivent les attelages ; il glisse d'une assise à l'autre au lieu de sauter.</summary>
    private float StoryEdge()
    {
        var (stage, c, done) = StoryCourse();
        var list = Plan.Stages[stage];
        int k = Plan.Courses[c].Layer;
        if (Plan.Wrap is { Columns.Count: 0 } && k > Plan.FrontalTop(stage)) (k, done) = (Plan.FrontalTop(stage), 0); // plus haut, on lève au levier : les attelages s'arrêtent au bout de la rampe
        float x = list[k].X0, next = list[Math.Min(k + 1, list.Count - 1)].X0;
        if (Plan.Wrap is { Columns.Count: > 0 } wrap && k >= Plan.FrontalTop(stage)) { if (k > Plan.FrontalTop(stage)) return wrap.LandingX; next = wrap.LandingX * 2f - 0.9f; }
        return (x + (next - x) * done) / 2f + 0.45f;
    }

    private Road RoadOf(int s)
    {
        float edge = StoryEdge(), lane = Math.Max(0.35f, Site.LaneOffset), axis = Site.BandCenterY, around = Plan.Wrap == null ? 0 : StoryWrap();
        if (_toSite == null || _toQuay == null || _roadKey != (edge, lane, around))
        {
            _roadKey = (edge, lane, around);
            float ex = Site.EntryX + 0.5f, yard = Site.EntryY + 6.5f, front = Config.MapHeight / 2f - 14f;
            var a = new Road().Add(20.8f, front).Add(20.8f, yard + 0.4f).Add(ex + 0.5f, yard + 0.4f).Add(ex + 0.5f, axis + lane).Add(edge, axis + lane);
            if (around > 0) Climb(a, around, -1);
            a.Turn = a.Length;
            if (around > 0) Climb(a, around, 1); else a.Add(edge + 0.2f, axis);
            _toSite = a.Add(edge, axis - lane).Add(ex - 0.5f, axis - lane).Add(ex - 0.5f, yard - 0.4f).Add(20.1f, yard - 0.4f).Add(20.1f, front).Add(20.8f, front);
            var q = Site.QuayTiles;
            float south = Math.Max(Site.EntryY + 6, Plan.TileY0 + Plan.TileD + 2) + 0.5f, end = Site.YardTiles.X1 + 1.5f, port = q.X0 - 1.5f;
            var b = new Road().Add(q.X0 + 1f, Site.PortY + 0.9f).Add(port + 0.4f, Site.PortY + 0.9f).Add(port + 0.4f, south + 0.4f).Add(end, south + 0.4f);
            b.Turn = b.Length;
            _toQuay = b.Add(end, south - 0.4f).Add(port - 0.4f, south - 0.4f).Add(port - 0.4f, Site.PortY + 0.1f).Add(q.X0 + 1f, Site.PortY + 0.1f).Add(q.X0 + 1f, Site.PortY + 0.9f);
        }
        return s < Sledges.Count - QuayTeams ? _toSite : _toQuay;
    }

    /// <summary>
    /// Le long de la rampe qui tourne : montée côté vide jusqu'au seuil de l'assise (« way » = -1), ou redescente côté pyramide (+1).
    /// Le seuil glisse d'un tronçon à l'autre avec la rampe, sans à-coup.
    /// </summary>
    private void Climb(Road road, float around, int way)
    {
        var wrap = Plan.Wrap!;
        int last = Math.Min((int)around, wrap.Columns.Count - 1);
        float part = Math.Clamp(around - last, 0f, 1f);
        (float x, float y) At(int c) => c < 0 ? (wrap.LandingX + wrap.LaneOffset * way, wrap.LandingY - wrap.LaneOffset * way) : WrapPoint(c, way);
        (float x, float y) Mix((float x, float y) a, (float x, float y) b) => (a.x + (b.x - a.x) * part, a.y + (b.y - a.y) * part);
        var points = new List<(float x, float y)> { At(-1) };
        for (int c = 0; c < last; c++) if (wrap.Columns[c].Waypoint) points.Add(At(c));
        var end = Mix(At(last - 1), At(last));
        points.Add(end);
        var (ix, iy) = (wrap.Columns[last].InX, wrap.Columns[last].InY);
        points.Add((end.x + ix * 0.9f, end.y + iy * 0.9f));
        if (way > 0) points.Reverse();
        foreach (var (x, y) in points) road.Add(x, y);
    }

    private float SledgeAt(int s, float clock, Road road)
    {
        int site = Math.Max(1, Sledges.Count - QuayTeams);
        float share = s < site ? s / (float)site : (s - site) / (float)QuayTeams, lap = s < site ? 120f : 190f; // longueur de référence : l'allure ne dépend pas de l'assise
        return Turn(share + clock * SledgePace / lap) * road.Length;
    }

    /// <summary>Attelage qui illustre le chemin d'une pierre : celui que la caméra suit, chargé et en route.</summary>
    public int StoryLeader(float clock, float from = 0.02f)
    {
        int best = -1;
        float nearest = 2;
        for (int s = 0; s < Sledges.Count - QuayTeams; s++)
        {
            var road = RoadOf(s);
            float d = Turn(SledgeAt(s, clock, road) / road.Length - from);
            if (d < nearest) (nearest, best) = (d, s);
        }
        return best;
    }

    // ------------------------------------------------------------------ les hommes

    private static float Turn(float v) => v - MathF.Floor(v);
    private static float Fuzz(int a, int b) { uint h = (uint)a * 2654435761u ^ (uint)b * 2246822519u; h ^= h >> 15; h *= 3266489917u; h ^= h >> 13; return (h & 0xFFFFFF) / 16777216f; }

    private void Set(int i, WorkerState state, float x, float y, int carry = -1, int task = -1)
    {
        var w = Workers;
        (w.State[i], w.X[i], w.Y[i], w.Carry[i], w.Task[i], w.Level[i]) = (state, x, y, carry, task, Grid.Surface);
        w.StepTarget[i] = -1;
        w.Z[i] = Site.SurfaceHeight(x, y);
    }

    private void Below(int i, WorkerState state, int cell, float dx, float dy)
    {
        var w = Workers;
        var (x, y, _) = Grid.Coords(cell);
        (w.State[i], w.X[i], w.Y[i], w.Z[i], w.Carry[i], w.Task[i], w.Level[i], w.StepTarget[i]) = (state, x + dx, y + dy, 0, -1, -1, Grid.Underground, -1);
    }

    private void Home(int i) => Set(i, WorkerState.Idle, _homeX[i], _homeY[i]);

    private void Stand(int i, float clock)
    {
        int k = _place[i];
        switch (Workers.Role[i])
        {
            case Role.Hauler: Haul(i, k, clock); break;
            case Role.Quarryman: Cut(i, k, clock); break;
            case Role.Mason: Lay(i, k, clock); break;
            case Role.RampBuilder: Fill(i, k, clock); break;
            case Role.Digger: Dig(i, k, clock); break;
            default: Home(i); break;
        }
    }

    private void Haul(int i, int k, float clock)
    {
        int size = Math.Max(1, Sledges.Size[0]), s = k / size;
        if (s >= Sledges.Count || !_cast.HasFlag(StoryCast.Sledges)) { Home(i); return; }
        var road = RoadOf(s);
        k %= size;
        float at = SledgeAt(s, clock, road) + ShortRope + RowGap * ((size - 1) / 2 - k / 2);
        var (x, y, dx, dy) = road.At(at);
        float side = k % 2 == 0 ? CrewSide : -CrewSide;
        Set(i, WorkerState.InTeam, x - dy * side, y + dx * side, -1, s);
    }

    private void Cut(int i, int k, float clock)
    {
        if (_now.Casing is > 0 and < 1) { Dress(i, k + 64, clock); return; }
        if (!_cast.HasFlag(StoryCast.Quarry)) { Home(i); return; }
        int q = k % Site.QuarrySlots.Count, n = k / Site.QuarrySlots.Count;
        var slot = Site.QuarrySlots[q];
        float t = Turn(clock / 38f + Fuzz(q, 3));
        // Quatre hommes à la tranchée, les autres taillent.
        var (dx, dy) = n switch { 0 => (-0.16f, -0.1f), 1 => (-0.12f, 0.14f), 2 => (0.05f, -0.2f), 3 => (0.05f, 0.22f), 4 => (0.24f, -0.12f), _ => (0.24f, 0.13f) };
        Set(i, t < 0.55f && n < 4 ? WorkerState.Extracting : WorkerState.Dressing, slot.X + dx, slot.Y + dy);
    }

    private void Lay(int i, int k, float clock)
    {
        if (_now.Casing is > 0 and < 1) { Dress(i, k, clock); return; }
        if (Works(out int stage, out float p)) { Clear(i, k, clock, stage, p, true); return; }
        bool laying = !Topped && _now.Stones > 0 && _cast.HasFlag(StoryCast.Sledges);
        var (_, c, _) = StoryCourse();
        var course = Plan.Courses[c];
        if (!laying || k >= Math.Min(52, 2 + course.Count / 8)) { Home(i); return; } // au sommet, il n'y a de place que pour quelques hommes
        float period = 7f + 4f * Fuzz(k, 1), at = clock / period + Fuzz(k, 2);
        int turn = (int)MathF.Floor(at);
        float t = at - turn;
        (float x, float y) Place(int n)
        {
            float u = Math.Clamp(Fuzz(k, 5) + (Fuzz(k, n * 7 + 11) - 0.5f) * 0.12f, 0.04f, 0.96f), v = Math.Clamp(Fuzz(k, 6) + (Fuzz(k, n * 7 + 12) - 0.5f) * 0.12f, 0.04f, 0.96f);
            float x = course.X0 + u * course.Width, y = course.Y0 + v * course.Depth;
            if (course.HasHole && x > course.HX0 - 0.2f && x < course.HX1 + 0.2f && y > course.HY0 - 0.2f && y < course.HY1 + 0.2f)
            {
                // Autour du projet précédent : dans la bande neuve la plus proche.
                float w = x - course.HX0, e = course.HX1 - x, n2 = y - course.HY0, s = course.HY1 - y, m = Math.Min(Math.Min(w, e), Math.Min(n2, s));
                if (m == w) x = course.X0 + 0.6f; else if (m == e) x = course.X1 - 0.6f; else if (m == n2) y = course.Y0 + 0.6f; else y = course.Y1 - 0.6f;
            }
            return (x / 2f, y / 2f);
        }
        var (a, b) = (Place(turn), Place(turn + 1));
        float go = Math.Clamp(t / 0.25f, 0f, 1f);
        Set(i, go < 1 ? WorkerState.ToBlock : WorkerState.Adjusting, a.x + (b.x - a.x) * go, a.y + (b.y - a.y) * go);
    }

    /// <summary>Parement : les tailleurs descendent de gradin en gradin, chacun sur sa portion du tour.</summary>
    private void Dress(int i, int k, float clock)
    {
        if (k >= 116 || _skin.Length == 0) { Home(i); return; }
        int layer = Blocks.Layer[_skin[Math.Clamp((int)(_now.Casing * _skin.Length), 0, _skin.Length - 1)]];
        var last = Plan.Stages[^1];
        int foot = layer;
        while (foot > 0 && last[foot - 1].X0 == last[layer].X0) foot--;
        var c = last[layer];
        float ledge = 0.7f, x0 = c.X0 - ledge, y0 = c.Y0 - ledge, w = c.Width + 2 * ledge, d = c.Depth + 2 * ledge;
        float at = Turn((k + 0.5f * Fuzz(k, 1)) / 116f + clock * 0.0015f) * 2 * (w + d);
        var (x, y) = at < w ? (x0 + at, y0) : at < w + d ? (x0 + w, y0 + at - w) : at < 2 * w + d ? (x0 + w - (at - w - d), y0 + d) : (x0, y0 + d - (at - 2 * w - d));
        Set(i, WorkerState.Finishing, x / 2f, y / 2f);
        Workers.Z[i] = Math.Min(Workers.Z[i], foot);
    }

    /// <summary>Le terrain se prépare-t-il en ce moment, pour quel projet et où en est-on ?</summary>
    private bool Works(out int stage, out float p)
    {
        (stage, p) = _now.Ground is > 0 and < 1 ? (0, _now.Ground) : (1 + (int)_now.Band, _now.Band - (int)_now.Band);
        return p is > 0 and < 1;
    }

    private void Clear(int i, int k, float clock, int stage, float p, bool level)
    {
        int n = 0;
        foreach (int g in _spots) if (GroundSpots[g].Stage == stage && !GroundSpots[g].Shaft) n++;
        if (n == 0 || k >= 100) { Home(i); return; }
        float at = clock / (6f + 3f * Fuzz(k, 1)) + Fuzz(k, 2), t = Turn(at);
        // Chacun garde un coin du terrain, là où la vague passe.
        float front = Math.Clamp((p * 1.35f - (level ? 0.22f : 0.1f)) / 1.35f * 1.2f, 0f, 1f);
        int want = Math.Clamp((int)((front + (Fuzz(k, 4) - 0.5f) * 0.5f) * n), 0, n - 1), seen = 0;
        var spot = GroundSpots[_spots[0]];
        foreach (int g in _spots) if (GroundSpots[g].Stage == stage && !GroundSpots[g].Shaft && seen++ == want) { spot = GroundSpots[g]; break; }
        float x = spot.X + (Fuzz(k, 7) - 0.5f) * 0.7f, y = spot.Y + (Fuzz(k, 8) - 0.5f) * 0.7f;
        if (level) { Set(i, WorkerState.Leveling, x, y); return; }
        // Remplir, porter au bord, revenir.
        float dump = Plan.TileX0 + Plan.Stages[stage][0].X0 / 2f - Plan.TileX0 - 2.5f - Fuzz(k, 9);
        float go = t < 0.4f ? 0 : t < 0.7f ? (t - 0.4f) / 0.3f : 1 - (t - 0.7f) / 0.3f;
        Set(i, t < 0.4f ? WorkerState.Clearing : t < 0.7f ? WorkerState.ToHeapReturn : WorkerState.ToGround, x + (dump - x) * go, y + 0.3f * go, t is >= 0.4f and < 0.7f ? -2 : -1);
    }

    private void Fill(int i, int k, float clock)
    {
        if (Works(out int stage, out float p)) { Clear(i, k, clock, stage, p, false); return; }
        if (_now.Shafts is > 0 and < 1) { Shaft(i, k, clock); return; }
        bool rising = Site.RampHasFill() && (!Topped || _now.Ramp < 1);
        if (!rising || k >= 96) { Home(i); return; }
        // Aller chargé du tas au remblai, retour à vide ; au démontage, c'est l'inverse.
        var hp = Site.HeapTiles;
        float hx = hp.X1 + 0.5f, hy = hp.Y1 + 0.5f, side = (Fuzz(k, 3) - 0.5f) * 0.5f, axis = Site.BandCenterY;
        int high = 0;
        for (int c = 0; c < Site.RampColumns; c++) if (Site.RampTop[c] > Site.RampTop[high]) high = c;
        float reach = (Site.RampMinX + high * (0.45f + 0.5f * Fuzz(k, 4))) / 2f;
        reach = Math.Max(reach, (Site.RampMinX + high) / 2f - 14f * Fuzz(k, 5));
        float a = Distance(hx, hy, Site.EntryX + 1.5f, axis), b = Math.Max(1f, reach - Site.EntryX - 1.5f), one = a + b, d = Turn(clock * MenPace / (2 * one) + k / 96f) * 2 * one;
        bool back = d > one;
        float at = back ? 2 * one - d : d;
        var (x, y) = at < a ? (hx + (Site.EntryX + 1.5f - hx) * at / a, hy + (axis - hy) * at / a) : (Site.EntryX + 1.5f + at - a, axis);
        bool down = Topped, loaded = back == down;
        Set(i, loaded ? WorkerState.ToRampColumn : WorkerState.Walking, x + (back ? 0.1f : -0.1f), y + side * 0.4f, loaded ? -2 : -1);
    }

    /// <summary>Les onze puits de l'est : quelques hommes à chacun, et une file de paniers.</summary>
    private void Shaft(int i, int k, float clock)
    {
        var holes = GroundSpots.Where(g => g.Shaft).ToList();
        if (holes.Count == 0 || k >= holes.Count * 7) { Home(i); return; }
        var s = holes[k % holes.Count];
        int n = k / holes.Count;
        if (n < 4) { Set(i, n % 2 == 0 ? WorkerState.Clearing : WorkerState.Unloading, s.X + (n < 2 ? 0.18f : -0.18f), s.Y - 0.1f + n % 2 * 0.2f); return; }
        float t = Turn(clock / 12f + n / 3f + Fuzz(k, 2) * 0.2f), go = t < 0.5f ? t * 2 : 2 - t * 2;
        Set(i, WorkerState.ToHeapReturn, s.X + 0.3f + 5f * go, s.Y + 0.05f * n, t < 0.5f ? -2 : -1);
    }

    private void Dig(int i, int k, float clock)
    {
        var w = Workers;
        if (PitSinking && _now.Pit > 0)
        {
            float t = Turn(clock / 16f + Fuzz(k, 1));
            if (k < 10)
            {
                var floor = RoomCells[0];
                int turn = (int)MathF.Floor(clock / 5f + Fuzz(k, 2));
                Below(i, WorkerState.Sinking, floor[(k * 3 + turn * 7) % floor.Count], 0.3f + 0.4f * Fuzz(k, turn), 0.3f + 0.4f * Fuzz(turn, k));
                return;
            }
            if (k < 10 + PitRopes * MenPerRope) { var (hx, hy) = PitPlace(RopePost + k - 10); Set(i, WorkerState.Hoisting, hx, hy, -1, RopePost + k - 10); return; }
            if (k == 16)
            {
                var (fx, fy) = LadderFoot();
                (w.State[i], w.X[i], w.Y[i], w.Z[i], w.Carry[i], w.Task[i], w.Level[i]) = (WorkerState.OnLadder, fx, fy, PitDepth * MathF.Abs(2 * t - 1), -1, 0, Grid.Underground);
                return;
            }
            var (rx, ry) = PitPlace(LoadPost + k % 12);
            float go = t < 0.5f ? t * 2 : 2 - 2 * t;
            Set(i, WorkerState.FromPit, rx + 3.4f * go, ry - 2.2f * go, t < 0.5f ? -2 : -1, LoadPost);
            return;
        }
        if (_now.Vault is > 0 and < 1 && VaultCells.Count > 0)
        {
            int turn = (int)MathF.Floor(clock / 6f + Fuzz(k, 2));
            if (k < 9) Below(i, WorkerState.WallWork, VaultSpot(DigPlan.Count + FinishPlan.Count + (k * 5 + turn) % VaultStones), 0.5f, 0.5f);
            else Home(i);
            return;
        }
        if (_now.Rooms is > 0 and < 1 || _now.Adorned is > 0 and < 1)
        {
            bool digging = _now.Rooms < 1;
            if (k % 3 != 2 || !digging)
            {
                bool wall = !digging || k % 6 == 5;
                int cell = wall ? FinishPlan[Math.Clamp(FinishNext - 1 - k * 2, 0, FinishPlan.Count - 1)] : DigPlan[Math.Clamp(DigPlanNext - 1 - k, 0, DigPlan.Count - 1)];
                Below(i, wall ? WorkerState.WallWork : WorkerState.Digging, cell, 0.3f + 0.4f * Fuzz(k, 3), 0.4f);
            }
            else Below(i, WorkerState.Idle, DigPlan[Math.Clamp(PitCells + (DigPlanNext - PitCells) * k / 24, 0, DigPlan.Count - 1)], 0.5f, 0.5f); // les paniers passent de main en main
            return;
        }
        Home(i);
    }
}
