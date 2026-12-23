using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.Supply;

namespace Imhotep.Simulation.Excavation;

/// <summary>
/// Vivres et calendrier d'une tombe. À la différence des pyramides, le chantier ne prête pas de boulangers : le grain est un
/// salaire versé au village de Deir el-Médina, où les familles et les servantes de l'État le moulent et le cuisent.
/// Mal payée, l'équipe ralentit, puis pose ses outils : la première grève connue date de l'an 29 de Ramsès III.
/// </summary>
public sealed partial class TombSimulation
{
    /// <summary>En dessous, les hommes ont trop faim pour descendre travailler. Des rations maigres (0,75) suffisent à l'éviter.</summary>
    private const float StrikeBelow = 0.7f;

    /// <summary>Le récit de la vraie grève : il n'accompagne que la disette historique, pas une équipe mal nourrie par le joueur.</summary>
    public const string StrikeStory = "greve_an_29";

    /// <summary>Null si la tombe se joue sans vivres.</summary>
    public SupplyState? Supply { get; internal set; }
    public ReignDate? Date => Supply?.Date;
    /// <summary>L'équipe a posé ses outils ; elle reprend à la première livraison complète.</summary>
    public bool OnStrike { get; internal set; }

    private float Vigorous(float dt) => Supply == null ? dt : dt * Supply.Vigor;

    /// <summary>
    /// Donne des vivres et un calendrier. Une tombe commencée sans eux les reçoit à la date qu'elle aurait atteinte ;
    /// son plan sauvegardé ignore le règne, d'où <paramref name="reign"/>.
    /// </summary>
    public void AttachSupply(MonumentDefinition.ReignDef? reign = null)
    {
        reign ??= Config.Tomb.Reign;
        if (Supply != null || reign == null) return;
        Supply = NewSupply(reign);
        Supply.Days = Math.Max(IsComplete ? 0 : GameSeconds, Progress * reign.SiteSeconds) * Supply.DaysPerSecond;
        Supply.Fill(Workers.Count);
    }

    private SupplyState NewSupply(MonumentDefinition.ReignDef reign) =>
        new(reign.FirstYear, reign.Years * ReignDate.DaysPerYear / Math.Max(1.0, reign.SiteSeconds), Config.Seed, Diet.Village) { ShortageYear = reign.ShortageYear };

    private void UpdateFood(float dt)
    {
        if (Supply is not { } s || IsComplete) return;
        int year = s.Date.Year;
        Tire(dt);
        s.Advance(dt * DayCost, Workers.Count, s.BakersNeeded(Workers.Count) + 1); // le village cuit toujours assez, s'il a du grain
        if (s.Date.Year != year) Judgement.TellYear(s, Config.Tomb.Reign);
        bool paid = s.PaidInFull(Workers.Count);
        if (OnStrike && paid)
        {
            OnStrike = false;
            s.News.Enqueue(new SupplyNews("Le travail reprend", "Le grain est enfin livré. L'équipe redescend dans la tombe.", false));
        }
        else if (!OnStrike && !paid && s.Fed < StrikeBelow && !ProcessionActive && !AllDone())
        {
            OnStrike = true;
            s.News.Enqueue(new SupplyNews("L'équipe pose ses outils", "« Nous avons faim. » Plus personne ne travaille tant que le grain n'est pas livré.", true,
                s.Shortage(s.Date) ? StrikeStory : null));
        }
    }

    private void DiagnoseFood(List<string> into)
    {
        if (Supply is not { } s) return;
        if (OnStrike) into.Add("L'équipe est en grève : elle a faim et attend son grain.");
        else if (s.Fed < 0.9f && s.Grain <= s.Diet.SacksPerMonth) into.Add("Le grenier est vide : les ouvriers ont faim et travaillent moins vite.");
        else if (s.Fed < 0.9f) into.Add("Rations maigres : les ouvriers se fatiguent et travaillent moins vite.");
    }
}
