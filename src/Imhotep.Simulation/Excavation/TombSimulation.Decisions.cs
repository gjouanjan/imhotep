using System.Text.Json;
using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Supply;

namespace Imhotep.Simulation.Excavation;

/// <summary>Où en est un incident : pas encore rencontré, en attente d'un ordre, ordre donné, puis roche tombée.</summary>
public enum RockState : byte { Ahead = 0, Waiting = 1, Ordered = 2, Collapsed = 3 }

public enum TombEventKind : byte { RockFound = 0, RockOrdered = 1, RockFell = 2 }

/// <summary>Ligne du registre du scribe : l'incident (rang dans le fichier), puis l'ordre donné ou le nombre de blessés.</summary>
public readonly record struct TombEvent(TombEventKind Kind, long Tick, int Incident, int B);

/// <summary>
/// Décisions propres aux tombes. La première : la roche qui trahit. En un point connu de la tombe, le front rencontre une
/// fissure, du schiste ou une autre tombe ; on ne creuse plus dans cette salle avant un ordre, les autres métiers continuent.
/// La seconde : laisser le décor d'une salle à l'état de dessin, comme les anciens l'ont fait quand le temps manquait.
///
/// La troisième : une question sur le décor arrête les peintres d'une salle. La quatrième, sans écran : renoncer aux jours de repos.
///
/// Rien n'est tiré au fil du jeu : la chute d'un plafond est fixée par la graine et l'incident (voir <see cref="Fate"/>).
/// </summary>
public sealed partial class TombSimulation
{
    /// <summary>Un blessé reste au repos sur le parvis, en secondes de simulation.</summary>
    private const float HealingSeconds = 120f;
    /// <summary>Rayon de la chute, en cases, et paniers de pierre qui tombent sur chacune.</summary>
    private const int FallRadius = 2, FallBaskets = 3;

    private sealed class Rock { public RockState State; public int Order = -1; public long Until; }

    private readonly Rock[] _rocks;
    internal readonly long[] HurtUntil;
    private readonly bool[] _sketched;
    /// <summary>Registre du scribe, du plus ancien au plus récent.</summary>
    public readonly List<TombEvent> Register = new();

    private List<TombDefinition.IncidentDef> Incidents => Config.Tomb.Incidents ?? NoIncidents;
    private static readonly List<TombDefinition.IncidentDef> NoIncidents = new();

    /// <summary>Contremaître choisi au début du chantier, ou null.</summary>
    public Campaign.Foreman? Foreman { get; private set; }

    /// <summary>Place un contremaître à la tête du chantier, une fois pour toutes, avant la première heure de travail.</summary>
    public bool Lead(Campaign.Foreman foreman)
    {
        if (Foreman != null || Tick > 0) return false;
        Foreman = foreman;
        return true;
    }

    private float Led(string effect) => Foreman?.Factor(effect) ?? 1f;
    /// <summary>Chance que le plafond tombe après cet ordre, avec ce contremaître.</summary>
    public float RiskOf(TombDefinition.RockOrderDef order) => MathF.Min(0.95f, order.Risk * Led("danger") * Known(order, k => k.Risk) * (1f + Fatigue));

    /// <summary>Arrêt du front que demande cet ordre, en secondes de simulation, avec ce contremaître.</summary>
    public float HaltOf(TombDefinition.RockOrderDef order) => order.HaltSeconds * Led("arret") * Known(order, k => k.Halt);
    /// <summary>Lenteur du travail qui reste dans la salle après cet ordre : 1 = rien ne change.</summary>
    public float SlownessOf(TombDefinition.RockOrderDef order) => 1f + (order.Slowness - 1f) * Known(order, k => k.Slowness);
    public int PlasterOf(TombDefinition.RockOrderDef order) => (int)MathF.Round(order.Plaster * Known(order, k => k.Plaster));

    // ------------------------------------------------------------------ savoirs de l'équipe

    /// <summary>Ce que l'équipe a appris dans d'autres tombes, dans l'état où le joueur l'a apporté.</summary>
    public IReadOnlyList<TombLore> Lore => _lore;
    private readonly List<TombLore> _lore = new();

    /// <summary>Apporte des savoirs, une fois pour toutes, avant la première heure de travail.</summary>
    public void Inherit(IEnumerable<TombLore> lore)
    {
        if (Tick == 0 && _lore.Count == 0) _lore.AddRange(lore);
    }

    public bool Knows(TombDefinition.RockOrderDef order) => order.Teaches != null && _lore.Any(k => k.Id == order.Teaches);
    private float Known(TombDefinition.RockOrderDef order, Func<TombLore, float> factor) => _lore.Find(k => k.Id == order.Teaches) is { } k ? factor(k) : 1f;

    /// <summary>Savoirs que cette tombe a donnés : les gestes que l'on y a vraiment ordonnés.</summary>
    public IEnumerable<string> Learnt => _rocks.Select((r, i) => r.Order >= 0 ? Incidents[i].Orders[r.Order].Teaches : null).OfType<string>().Distinct();

    // ------------------------------------------------------------------ jours de repos

    /// <summary>L'équipe travaille aussi les deux jours de repos de chaque décade : le calendrier avance moins vite que l'ouvrage.</summary>
    public bool NoRest { get; set; }
    /// <summary>De 0 à 1. Elle ronge ce que l'on gagne sans repos, et rend chaque plafond plus dangereux.</summary>
    public float Fatigue { get; private set; }
    /// <summary>Années de travail sans repos pour épuiser l'équipe, et années à l'ordinaire pour la remettre.</summary>
    private const float TiringYears = 3f, RecoveryYears = 1.2f;
    /// <summary>Fatigue à partir de laquelle l'équipe s'en plaint.</summary>
    public const float Weary = 0.65f;

    /// <summary>Jours de calendrier que coûte un jour d'ouvrage ordinaire : huit au lieu de dix pour une équipe fraîche qui ne se repose pas.</summary>
    public float DayCost => NoRest ? 1f - 0.2f * (1f - Fatigue) : 1f;

    private void Tire(float dt)
    {
        if (Supply is not { } s || IsComplete || OnStrike) return;
        float years = (float)(dt * s.DaysPerSecond) / ReignDate.DaysPerYear;
        float before = Fatigue;
        Fatigue = Math.Clamp(Fatigue + (NoRest ? years / TiringYears : -years / RecoveryYears), 0f, 1f);
        if (before < Weary && Fatigue >= Weary) s.News.Enqueue(new SupplyNews("L'équipe n'en peut plus", "Sans jours de repos, les bras pèsent et l'on regarde moins le plafond. On ne gagne presque plus de temps.", true, Icon: "buste_ouvrier"));
    }

    /// <summary>Incident qui attend un ordre, ou -1.</summary>
    public int RockWaiting => Array.FindIndex(_rocks, r => r.State == RockState.Waiting);
    public RockState RockOf(int incident) => _rocks[incident].State;
    public int OrderOf(int incident) => _rocks[incident].Order;
    public int IncidentRoom(int incident) => _incidentRoom[incident];
    /// <summary>Le lieu d'un incident, avec les mots du joueur.</summary>
    public string PlaceOf(int incident) => _incidentRoom[incident] is var r and >= 0 ? Config.Tomb.Rooms[r].Name : IsHall ? "La grande salle" : IsGate ? IsObelisk(incident) ? IsDomain ? "Le colosse" : "Les obélisques" : Incidents[incident].OfStores ? "Les magasins" : IsDomain ? "Le temple" : "Le pylône" : IsStatue ? "Le Sphinx" : "La façade";
    private readonly int[] _incidentRoom;
    /// <summary>Secondes de simulation avant que le contremaître ne tranche.</summary>
    public double ForemanDecidesIn => RockWaiting is var i and >= 0 ? Math.Max(0, _rocks[i].Until - Tick) * TickSeconds : 0;
    public int Wounded => HurtUntil.Count(t => t > Tick);
    /// <summary>L'ordre demande du plâtre que le dépôt n'a pas.</summary>
    public bool CanAfford(TombDefinition.RockOrderDef order) => Plaster >= PlasterOf(order);

    private int IncidentIn(int room, bool decor = false)
    {
        if (room < 0) return -1; // la façade a ses propres règles
        for (int i = 0; i < _incidentRoom.Length; i++) if (_incidentRoom[i] == room && Incidents[i].Decor == decor) return i;
        return -1;
    }

    private int DugIn(int room) => Plan.RoomCells[room].Count - _roomBelow[room * 6 + 1];

    /// <summary>On ne creuse pas dans une salle qui attend un ordre, que l'on étaye ou que l'on dégage.</summary>
    private bool RoomHeld(int room, bool decor = false) => IncidentIn(room, decor) is var i and >= 0 && (_rocks[i].State == RockState.Waiting || DecorDue(i) || _rocks[i].State != RockState.Ahead && Tick < _rocks[i].Until);

    /// <summary>Des étais tiennent le plafond ; on les retire quand la salle est creusée et dégagée.</summary>
    public bool Propped(int room) => IncidentIn(room) is var i and >= 0 && _rocks[i].Order is var o and >= 0 && Incidents[i].Orders[o].Props && !(RoomReached(room, CellStage.Cut) && _roomRubble[room] == 0);

    /// <summary>Lenteur du creusement qui reste à faire dans la salle, d'après l'ordre donné.</summary>
    private float DigSlowness(int k) => IncidentIn(Plan.Cells[k].Room) is var i and >= 0 && _rocks[i].Order is var o and >= 0 ? SlownessOf(Incidents[i].Orders[o]) : 1f;

    /// <summary>Lenteur de la peinture qui reste à faire dans la salle, d'après l'ordre donné.</summary>
    private float PaintSlowness(int k) => Stage[k] == CellStage.Drafted && IncidentIn(Plan.Cells[k].Room, true) is var i and >= 0 && _rocks[i].Order is var o and >= 0 ? SlownessOf(Incidents[i].Orders[o]) : 1f;

    /// <summary>La peinture de la salle en est au point où sa question se pose.</summary>
    private bool DecorDue(int i)
    {
        if (!Incidents[i].Decor || _rocks[i].State != RockState.Ahead || _sketched[_incidentRoom[i]]) return false;
        int room = _incidentRoom[i], all = Plan.RoomCells[room].Count, left = _roomBelow[room * 6 + 5];
        if (left == 0) return false;
        // Les murs déjà pris par un peintre comptent : dans une petite salle, tous seraient commencés avant la question.
        int begun = all - left;
        foreach (int k in Plan.RoomCells[room]) if (Stage[k] == CellStage.Drafted && ReservedBy[k] >= 0) begun++;
        return begun >= Incidents[i].Part * all;
    }

    /// <summary>Une question à la fois : si une autre salle attend déjà un ordre, les peintres s'arrêtent et celle-ci vient après.</summary>
    private void AskDecor()
    {
        if (RockWaiting >= 0 || Enumerable.Range(0, _rocks.Length).Where(DecorDue).DefaultIfEmpty(-1).First() is not (>= 0 and var i)) return;
        (_rocks[i].State, _rocks[i].Until) = (RockState.Waiting, Tick + Ticks(Incidents[i].DelaySeconds));
        Register.Add(new TombEvent(TombEventKind.RockFound, Tick, i, 0));
    }

    /// <summary>Ce que le roi verra d'imparfait sur les murs, salle par salle.</summary>
    public IEnumerable<string> Faults => _rocks.Select((r, i) => r.Order >= 0 && (_incidentRoom[i] < 0 || !_sketched[_incidentRoom[i]]) ? Incidents[i].Orders[r.Order].Fault : null).OfType<string>();

    /// <summary>Le joueur, ou à défaut le contremaître, dit comment continuer.</summary>
    public bool OrderRock(int order) => OrderRock(order, false);

    private bool OrderRock(int order, bool foreman)
    {
        int i = RockWaiting;
        if (i < 0 || order < 0 || order >= Incidents[i].Orders.Count) return false;
        var chosen = Incidents[i].Orders[order];
        if (!CanAfford(chosen)) return false;
        Plaster -= PlasterOf(chosen);
        (_rocks[i].State, _rocks[i].Order, _rocks[i].Until) = (RockState.Ordered, order, Tick + Ticks(HaltOf(chosen)));
        Register.Add(new TombEvent(TombEventKind.RockOrdered, Tick, i, order));
        if (foreman) Supply?.News.Enqueue(new SupplyNews("Le contremaître a tranché", $"{PlaceOf(i)} : {char.ToLower(chosen.Name[0])}{chosen.Name[1..]}.", false, Icon: Incidents[i].Decor ? "tresor_vase" : "ciseau"));
        return true;
    }

    private long Ticks(float seconds) => (long)(seconds * Config.TickRate);

    private void UpdateRocks()
    {
        if (RockWaiting is var i and >= 0 && Tick >= _rocks[i].Until) OrderRock(Incidents[i].Orders.FindIndex(o => o.Foreman), true);
        if (Tick % Config.TickRate == 0) AskDecor();
    }

    /// <summary>Une case vient d'être abattue : le front rencontre-t-il la mauvaise roche, ou le plafond cède-t-il ?</summary>
    private void CheckRock(int k)
    {
        int room = Plan.Cells[k].Room, i = IncidentIn(room);
        if (i < 0) return;
        var rock = _rocks[i];
        float dug = DugIn(room) / (float)Plan.RoomCells[room].Count, from = Incidents[i].Part;
        if (rock.State == RockState.Ahead && dug >= from && dug < 1f && RockWaiting < 0)
        {
            (rock.State, rock.Until) = (RockState.Waiting, Tick + Ticks(Incidents[i].DelaySeconds));
            Register.Add(new TombEvent(TombEventKind.RockFound, Tick, i, 0));
        }
        else if (rock.State == RockState.Ordered && Fate(i, 1) < RiskOf(Incidents[i].Orders[rock.Order]) && dug >= from + (1f - from) * (0.35f + 0.6f * Fate(i, 2)))
            RockFalls(i, k);
    }

    private void RockFalls(int i, int at)
    {
        int room = Plan.Cells[at].Room;
        (_rocks[i].State, _rocks[i].Until) = (RockState.Collapsed, Tick + Ticks(Incidents[i].ClearSeconds * Led("arret")));
        foreach (int k in Plan.RoomCells[room])
        {
            if (Stage[k] == CellStage.Rock || Math.Abs(Plan.Cells[k].X - Plan.Cells[at].X) > FallRadius || Math.Abs(Plan.Cells[k].Y - Plan.Cells[at].Y) > FallRadius) continue;
            Rubble[k] += FallBaskets;
            _roomRubble[room] += FallBaskets;
        }
        _dirtyRooms.Add(room);
        // Les terrassiers les plus proches du front sont touchés.
        float Away(int w) => MathF.Abs(Workers.X[w] - Plan.Cells[at].X) + MathF.Abs(Workers.Y[w] - Plan.Cells[at].Y);
        var hurt = Enumerable.Range(0, Workers.Count).Where(w => Workers.Role[w] == Role.Digger && HurtUntil[w] <= Tick).OrderBy(Away).Take(1 + (int)(Fate(i, 3) * 4f)).ToList();
        foreach (int w in hurt)
        {
            HurtUntil[w] = Tick + Ticks(HealingSeconds * Led("guerison"));
            Release(w);
            GoToApron(w);
        }
        Register.Add(new TombEvent(TombEventKind.RockFell, Tick, i, hurt.Count));
        string men = hurt.Count == 0 ? "Personne n'était dessous." : hurt.Count == 1 ? "Un homme est blessé." : $"{hurt.Count} hommes sont blessés.";
        Supply?.News.Enqueue(new SupplyNews("Le plafond s'abat", $"{Config.Tomb.Rooms[room].Name} : la roche est tombée derrière le front. {men} Il faut dégager avant de reprendre.", true, Icon: "ciseau"));
    }

    private void GoToApron(int i)
    {
        Rest(i, 1f);
        if (Plan.CellAt[CellOf(i)] >= 0 || InHall(i)) GoTo(i, Plan.Apron[Rng.Range(0, Plan.Apron.Count)], WorkerState.Walking);
    }

    /// <summary>Sort d'un incident : toujours le même pour une même partie, mais différent d'une tombe à l'autre.</summary>
    private float Fate(int incident, uint kind)
    {
        uint tomb = 2166136261u;
        foreach (char c in Config.Tomb.Id) tomb = (tomb ^ c) * 16777619u;
        return Core.Fate.Of(Config.Seed ^ tomb, incident, kind);
    }

    // ------------------------------------------------------------------ décor laissé en dessin

    /// <summary>Le joueur a renoncé à peindre cette salle.</summary>
    public bool LeftAsSketch(int room) => _sketched[room];
    /// <summary>Salle dont on peut encore dire si elle sera peinte : prévue en couleurs, et pas déjà peinte.</summary>
    public bool CanSketch(int room) => !IsComplete && !ProcessionActive && Config.Tomb.Rooms[room] is { Decorated: true, SketchOnly: false } && !RoomReached(room, CellStage.Painted);

    /// <summary>Laisse la salle au dessin rouge, ou y renvoie les peintres.</summary>
    public bool Sketch(int room, bool on)
    {
        if (!CanSketch(room) || _sketched[room] == on) return false;
        _sketched[room] = on;
        _dirtyRooms.Add(room);
        return true;
    }

    /// <summary>Salles que le roi trouvera au dessin rouge parce que le joueur l'a voulu.</summary>
    public int SketchedRooms => _sketched.Count(s => s);

    // ------------------------------------------------------------------ explications et sauvegarde

    private void DiagnoseRocks(List<string> into)
    {
        for (int i = 0; i < _rocks.Length; i++)
        {
            string room = PlaceOf(i);
            if (_rocks[i].State == RockState.Waiting) into.Insert(0, Incidents[i].Aim ? $"{room} : les prêtres attendent ta décision pour tracer l'axe du temple." : Incidents[i].Decor ? $"{room} : le décor attend ta décision. On n'y peint plus." : IsBuilt ? $"{room} : le chantier attend ta décision." : IsStatue ? $"{room} : les tailleurs attendent ta décision." : $"{room} : la roche inquiète les hommes. On n'y creuse plus avant ton ordre.");
            else if (_rocks[i].State == RockState.Ahead || Tick >= _rocks[i].Until) continue;
            else if (Incidents[i].Decor) into.Insert(0, $"{room} : le décor est repris. Les peintres attendent.");
            else if (Incidents[i].Aim) into.Insert(0, $"{room} : on vérifie l'axe au cordeau avant de creuser plus loin.");
            else into.Insert(0, _rocks[i].State == RockState.Collapsed ? $"{room} : on {(IsBuilt ? "répare ce qui a cédé" : "dégage la roche tombée")}." : IsStatue || IsBuilt ? $"{room} : on prépare ce que tu as demandé avant de continuer." : $"{room} : on met le plafond en sûreté avant de creuser.");
        }
        if (Wounded is var n and > 0) into.Add(n == 1 ? "Un homme blessé se repose sur le parvis." : $"{n} hommes blessés se reposent sur le parvis.");
    }

    internal void WriteDecisions(BinaryWriter w)
    {
        foreach (var r in _rocks) { w.Write((byte)r.State); w.Write(r.Order); w.Write(r.Until); }
        foreach (long t in HurtUntil) w.Write(t);
        foreach (bool s in _sketched) w.Write(s);
        w.Write(Register.Count);
        w.Write(Foreman?.ToJson() ?? "");
        w.Write(JsonSerializer.Serialize(_lore)); w.Write(NoRest); w.Write(Fatigue);
        for (int j = 0; j < FaceRows.Length; j++) { w.Write(FaceRows[j]); w.Write(FaceDone[j]); w.Write(FaceMen[j]); }
        for (int b = 0; b < Chips.Length; b++) { w.Write(Chips[b]); w.Write(ChipsClaimed[b]); }
        for (int i = 0; i < Way.Length; i++) { w.Write(Way[i]); w.Write(WayZ[i]); w.Write(GoingDown[i]); }
        WriteStatue(w);
        foreach (var e in Register) { w.Write((byte)e.Kind); w.Write(e.Tick); w.Write(e.Incident); w.Write(e.B); }
    }

    internal void ReadDecisions(BinaryReader r, int version)
    {
        foreach (var k in _rocks) (k.State, k.Order, k.Until) = ((RockState)r.ReadByte(), r.ReadInt32(), r.ReadInt64());
        for (int i = 0; i < HurtUntil.Length; i++) HurtUntil[i] = r.ReadInt64();
        for (int i = 0; i < _sketched.Length; i++) _sketched[i] = r.ReadBoolean();
        int events = r.ReadInt32();
        if (version >= 4) Foreman = Campaign.Foreman.FromJson(r.ReadString());
        if (version >= 5)
        {
            _lore.AddRange(JsonSerializer.Deserialize<List<TombLore>>(r.ReadString())!);
            (NoRest, Fatigue) = (r.ReadBoolean(), r.ReadSingle());
        }
        // Version 6 : la façade d'un temple. Les tombes n'en ont pas, leurs sauvegardes plus anciennes se lisent donc sans changement.
        for (int j = 0; j < FaceRows.Length; j++) (FaceRows[j], FaceDone[j], FaceMen[j]) = (r.ReadByte(), r.ReadSingle(), r.ReadInt32());
        for (int b = 0; b < Chips.Length; b++) (Chips[b], ChipsClaimed[b]) = (r.ReadInt32(), r.ReadInt32());
        for (int i = 0; i < Way.Length; i++) (Way[i], WayZ[i], GoingDown[i]) = (r.ReadSingle(), r.ReadSingle(), r.ReadBoolean());
        ReadStatue(r);
        for (int n = events; n > 0; n--) Register.Add(new TombEvent((TombEventKind)r.ReadByte(), r.ReadInt64(), r.ReadInt32(), r.ReadInt32()));
    }
}
