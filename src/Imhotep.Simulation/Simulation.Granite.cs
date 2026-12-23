using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Core;
using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.World;

namespace Imhotep.Simulation;

/// <summary>
/// Le granit du pied (« granit » du monument). Sa hauteur se choisit pendant que les premières assises montent : la pierre d'Assouan est
/// lourde à tirer et très longue à polir. L'état de ses faces se choisit bien plus tard, quand les maçons redescendent jusqu'à lui.
/// Les ordres sont gardés dans la définition du monument, copiée pour cette partie : le plan, le rendu et la sauvegarde les y lisent.
/// </summary>
public sealed partial class Simulation
{
    /// <summary>Ticks où le contremaître tranchera, ou 0 tant que la question n'est pas posée.</summary>
    private long _graniteTick, _graniteFaceTick;

    private GraniteDef? Granite => Config.Monument.Granite;
    public bool HasGranite => Granite != null;

    /// <summary>Le joueur doit dire jusqu'où monte le granit. Le reste du chantier continue.</summary>
    public bool GraniteHeightAwaitsOrders => Granite is { Decided: false } g && !Site.AllPlaced && Plan.Courses[Site.CurrentCourse].Layer >= g.Check - 1;
    /// <summary>Le ravalement arrive au granit : le joueur doit dire s'il faut le polir.</summary>
    public bool GraniteFaceAwaitsOrders => Granite is { Face: GraniteFace.None } && Polishing && PolishLayer < Config.Monument.Stones.LowCasing!.Courses + PolishDepth;
    public bool GraniteAwaitsOrders => GraniteHeightAwaitsOrders || GraniteFaceAwaitsOrders;
    public double GraniteForemanDecidesIn
    {
        get
        {
            long at = GraniteHeightAwaitsOrders ? _graniteTick : _graniteFaceTick;
            return !GraniteAwaitsOrders ? 0 : at == 0 ? SiteTime(Granite!.DelayMinutes * 60f) * RealTimeRatio : Math.Max(0, at - Tick) / (double)Config.TickRate * RealTimeRatio;
        }
    }

    /// <summary>Assises de granit prévues ou choisies.</summary>
    public int GraniteCourses => Config.Monument.Stones.LowCasing?.Courses ?? 0;

    /// <summary>Blocs de parement, assise par assise, jusqu'à cette hauteur ; et leur poids moyen.</summary>
    public (int Blocks, float Tons) GraniteLoad(int courses)
    {
        var m = Config.Monument.Materials[Config.Monument.Stones.LowCasing!.Material];
        return (Enumerable.Range(0, courses).Sum(k => Casing[k].Count), (m.WeightMin + m.WeightMax) / 2f);
    }

    /// <summary>Pierres que cet ordre demande de polir.</summary>
    public int GraniteToPolish(GraniteFace face, int? courses = null) => Enumerable.Range(0, courses ?? GraniteCourses).Sum(k => Casing[k].Count(b => !Plan.LeavesRough(Blocks, b, face)));

    /// <summary>Jours que les maçons d'aujourd'hui passeraient sur le granit avec cet ordre, marche comprise.</summary>
    public double GraniteDays(GraniteFace face, int? courses = null)
    {
        int all = Enumerable.Range(0, courses ?? GraniteCourses).Sum(k => Casing[k].Count), smooth = GraniteToPolish(face, courses);
        int masons = Math.Max(1, CountRole(Role.Mason) * (PhyleCount - RestingPhyles) / PhyleCount);
        double seconds = (smooth * Granite!.PolishFactor + (all - smooth) * Granite.RoughFactor) * PolishTime / Boost("dressage") + all * 6;
        return seconds / masons * (Supply?.DaysPerSecond ?? 0);
    }

    public bool OrderGraniteHeight(int courses) => OrderGraniteHeight(courses, false);
    public bool OrderGraniteFace(GraniteFace face) => OrderGraniteFace(face, false);

    private bool OrderGraniteHeight(int courses, bool foreman)
    {
        if (!GraniteHeightAwaitsOrders || !Granite!.Heights.Contains(courses)) return false;
        SetGraniteHeight(courses);
        Register.Add(new SiteEvent(SiteEventKind.GraniteOrdered, Tick, courses, foreman ? ByForeman : 0));
        return true;
    }

    private bool OrderGraniteFace(GraniteFace face, bool foreman)
    {
        if (!GraniteFaceAwaitsOrders || face == GraniteFace.None) return false;
        Granite!.Face = face;
        Register.Add(new SiteEvent(SiteEventKind.GraniteOrdered, Tick, 0, (int)face + (foreman ? ByForeman : 0)));
        return true;
    }

    /// <summary>Au-dessus de la hauteur choisie, le parement prévu en granit redevient du calcaire : aucune de ces pierres n'a encore été taillée.</summary>
    private void SetGraniteHeight(int courses)
    {
        Granite!.Decided = true;
        Config.Monument.Stones.LowCasing!.Courses = courses;
        var rng = new Rng(Config.Seed ^ (uint)(courses * 7919 + 3));
        for (int b = 0; b < Blocks.Count; b++)
            if (Blocks.Casing[b] && Blocks.Layer[b] >= courses) Plan.Recase(Blocks, b, rng);
    }

    /// <summary>Granit dont la hauteur n'est pas encore décidée : il ne quitte pas Assouan.</summary>
    private bool GraniteHeld(int b) => Granite is { Decided: false } g && Blocks.Casing[b] && Blocks.Layer[b] >= g.Check && Blocks.Layer[b] < GraniteCourses;

    /// <summary>Parement de granit que les maçons n'entament pas avant l'ordre du joueur.</summary>
    private bool GraniteFaceHeld(int layer) => Granite is { Face: GraniteFace.None } && layer < GraniteCourses;

    /// <summary>Temps de taille de ce bloc, comparé à un bloc de calcaire.</summary>
    private float FaceWork(int b) => Granite is not { } g || !Blocks.Casing[b] || Blocks.Layer[b] >= GraniteCourses ? 1f : Plan.LeavesRough(Blocks, b, g.Face) ? g.RoughFactor : g.PolishFactor;

    private void UpdateGranite()
    {
        if (Granite is not { } g) return;
        long delay = Tick + (long)(SiteTime(g.DelayMinutes * 60f) * Config.TickRate);
        // Sans joueur, l'histoire suit son cours : seize assises réelles de granit, polies seulement à l'entrée et derrière le temple.
        if (GraniteHeightAwaitsOrders)
        {
            if (_graniteTick == 0) _graniteTick = delay;
            if (!PlayerDecides || Tick >= _graniteTick) OrderGraniteHeight(g.Heights[0], PlayerDecides);
        }
        else if (GraniteFaceAwaitsOrders)
        {
            if (_graniteFaceTick == 0) _graniteFaceTick = delay;
            if (!PlayerDecides || Tick >= _graniteFaceTick) OrderGraniteFace(GraniteFace.Zones, PlayerDecides);
        }
    }

    /// <summary>Monument déjà en partie bâti (mesures, captures) : la hauteur est celle de l'histoire, et l'état des faces aussi s'il est achevé.</summary>
    private void SkipGranite()
    {
        if (Granite is not { } g || Site.CurrentCourse < g.Check && !Site.AllPlaced) return;
        g.Decided = true;
        if (Site.AllPlaced && PolishLayer < 0) g.Face = g.Face == GraniteFace.None ? GraniteFace.Zones : g.Face;
    }

    private void DiagnoseGranite(List<string> into)
    {
        if (GraniteHeightAwaitsOrders) into.Insert(0, "Granit : dis jusqu'où il doit monter (M). Rien de plus ne quitte Assouan d'ici là.");
        else if (GraniteFaceAwaitsOrders) into.Insert(0, "Granit : faut-il le polir ? Les maçons attendent ton ordre avant de l'entamer (M).");
    }

    private void WriteGranite(BinaryWriter w) { w.Write(_graniteTick); w.Write(_graniteFaceTick); }
    private void ReadGranite(BinaryReader r) => (_graniteTick, _graniteFaceTick) = (r.ReadInt64(), r.ReadInt64());
}
