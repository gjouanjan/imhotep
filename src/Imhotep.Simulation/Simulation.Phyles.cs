using Imhotep.Simulation.Agents;

namespace Imhotep.Simulation;

/// <summary>
/// Deuxième décision du joueur : les cinq équipes et leur repos. Le chantier se partage en cinq équipes ; à chaque décade,
/// zéro, une ou deux se reposent, à tour de rôle. Une équipe qui travaille se fatigue : elle ralentit, ses cordes cassent
/// plus souvent, puis des hommes se blessent. Une équipe au repos finit sa tâche et n'en prend pas d'autre.
///
/// La fatigue suit le calendrier. Un traîneau et ses haleurs sont de la même équipe ; les boulangers et la réserve n'en sont pas.
/// </summary>
public sealed partial class Simulation
{
    public const int PhyleCount = 5;
    private const double DaysPerDecade = 10;
    private readonly float[] _fatigue = new float[PhyleCount];
    private readonly float[] _phylePace = { 1f, 1f, 1f, 1f, 1f };

    /// <summary>Équipes au repos à chaque décade, choisies par le joueur.</summary>
    public int RestingPhyles { get; private set; }

    /// <summary>Le chantier connaît la fatigue : il lui faut un calendrier et le réglage « equipes » du monument.</summary>
    public bool HasPhyles => Supply != null && Config.Monument.Phyles != null;

    public float Fatigue(int phyle) => _fatigue[phyle];
    public float AverageFatigue => _fatigue.Sum() / PhyleCount;

    private int Decade => (int)(Supply!.Days / DaysPerDecade);

    /// <summary>Le repos tourne : l'équipe qui vient de se reposer est la dernière à se reposer de nouveau.</summary>
    public bool IsResting(int phyle)
    {
        if (!HasPhyles || Site.AllPlaced) return false;
        for (int k = 0; k < RestingPhyles; k++) if ((Decade * RestingPhyles + k) % PhyleCount == phyle) return true;
        return false;
    }

    /// <summary>Équipe d'un ouvrier, ou -1 s'il n'appartient à aucune.</summary>
    public int PhyleOf(int i) => Workers.Role[i] is Role.Baker or Role.Reserve or Role.Boatman or Role.Envoy ? -1
        : Workers.Role[i] == Role.Hauler && Workers.Task[i] >= 0 ? PhyleOfSledge(Workers.Task[i]) : i % PhyleCount;

    public static int PhyleOfSledge(int s) => s % PhyleCount;

    public bool SetResting(int teams)
    {
        if (!HasPhyles || teams is < 0 or > 2) return false;
        RestingPhyles = teams;
        return true;
    }

    private bool OnBreak(int i) => HasPhyles && PhyleOf(i) is >= 0 and var p && IsResting(p);

    /// <summary>Part de l'allure normale que garde l'équipe.</summary>
    public float PhylePace(int phyle) => phyle < 0 ? 1f : _phylePace[phyle];

    private float PaceAt(float fatigue) => Config.Monument.Phyles is { } def ? 1f - def.Slowing * MathF.Max(0f, fatigue - def.Margin) : 1f;

    /// <summary>Danger de rupture de corde, multiplié par la fatigue de ceux qui tirent.</summary>
    private float TiredRope(int s) => HasPhyles ? 1f + Config.Monument.Phyles!.RopeRisk * _fatigue[PhyleOfSledge(s)] : 1f;

    private void StartPhyles()
    {
        if (HasPhyles) RestingPhyles = Config.Monument.Phyles!.Resting;
    }

    private void UpdatePhyles(float dt)
    {
        if (!HasPhyles || Site.AllPlaced) return;
        var def = Config.Monument.Phyles!;
        float share = (float)(dt * Supply!.DaysPerSecond / DaysPerDecade);
        int decade = Decade;
        bool turned = decade != (int)((Supply.Days - dt * Supply.DaysPerSecond) / DaysPerDecade);
        for (int p = 0; p < PhyleCount; p++)
        {
            _fatigue[p] = Math.Clamp(_fatigue[p] + (IsResting(p) ? -def.Recovery : def.Tiring) * share, 0f, def.Worst);
            _phylePace[p] = PaceAt(_fatigue[p]);
            if (!turned || IsResting(p)) continue;
            int thing = decade * PhyleCount + p;
            if (Fate(thing, 6) < def.Accident * Led("accidents") * (_fatigue[p] - def.AccidentFrom) / (1f - def.AccidentFrom))
                Register.Add(new SiteEvent(SiteEventKind.Exhausted, Tick, p, Hurt(Role.Hauler, 1 + (int)(Fate(thing, 7) * 2f))));
        }
    }

    private void DiagnosePhyles(List<string> into)
    {
        if (!HasPhyles || Site.AllPlaced) return;
        int worn = _fatigue.Count(f => f > Config.Monument.Phyles!.AccidentFrom);
        if (worn > 0) into.Insert(0, $"Hommes à bout : {(worn == 1 ? "une équipe est épuisée" : $"{worn} équipes sont épuisées")}, elle{(worn == 1 ? " ralentit" : "s ralentissent")} et les accidents menacent.");
    }

    private void WritePhyles(BinaryWriter w)
    {
        w.Write(RestingPhyles);
        foreach (float f in _fatigue) w.Write(f);
    }

    private void ReadPhyles(BinaryReader r)
    {
        RestingPhyles = Math.Clamp(r.ReadInt32(), 0, 2);
        for (int p = 0; p < PhyleCount; p++)
        {
            _fatigue[p] = r.ReadSingle();
            _phylePace[p] = PaceAt(_fatigue[p]);
        }
    }
}
