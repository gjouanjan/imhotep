namespace Imhotep.Simulation.Supply;

/// <summary>Rations distribuées, choisies par le joueur.</summary>
public enum RationLevel : byte { Lean = 0, Ordinary = 1, Generous = 2 }

/// <summary>Annonce à montrer au joueur.</summary>
/// <param name="Story">Récit historique à ouvrir avec l'annonce (data/savoir/recits.json), ou null.</param>
public readonly record struct SupplyNews(string Title, string Text, bool Bad, string? Story = null, string? Icon = null);

/// <summary>Ce que reçoit un homme et comment le grain lui arrive : ce n'est pas pareil sous Djéser et à Deir el-Médina.</summary>
public sealed record Diet
{
    /// <summary>Sacs de grain par homme et par mois.</summary>
    public required float SacksPerMonth { get; init; }
    /// <summary>Jour du mois où le grain arrive.</summary>
    public required int PayDay { get; init; }
    public float SacksPerRation => SacksPerMonth / ReignDate.DaysPerMonth;

    /// <summary>Grand chantier de l'Ancien Empire : un sac d'environ 48 litres pour le pain, un demi pour la bière.</summary>
    public static readonly Diet Site = new() { SacksPerMonth = 1.5f, PayDay = 1 };

    /// <summary>
    /// Équipe de la Tombe : cinq sacs et demi (khar de 76,9 litres) par mois pour un ouvrier, comme sur le papyrus de la grève
    /// (Turin 1880, an 29 de Ramsès III : « 8 hommes, chacun 5 sacs et 2 oipé »). Ce salaire nourrit toute la famille et sert
    /// de monnaie ; le jeu ne montre que le pain et la bière des hommes. Il est versé le 28 pour le mois suivant.
    /// </summary>
    public static readonly Diet Village = new() { SacksPerMonth = 5.5f, PayDay = 28 };
}

/// <summary>
/// Vivres du chantier. Le grain arrive au début de chaque mois ; boulangers et brasseurs en font du pain et de la bière ;
/// tout le monde mange chaque jour. Les calculs suivent les jours du calendrier, pas ceux du joueur.
///
/// Repères : dix pains et deux cruches de bière par jour pour un homme (conte du Paysan éloquent, liste de salaires
/// d'Améni au Ouadi Hammamat, Moyen Empire) ; quarante sacs de pain par mois pour les quarante hommes de Merer, sous
/// Khéops (papyrus du Ouadi el-Jarf, P. Tallet). Le grain de la bière, le travail d'un boulanger et l'effet de la crue
/// sur les livraisons sont des choix de jeu. La mouture est faite par les familles du village, qu'on ne compte pas.
/// </summary>
public sealed class SupplyState
{
    public const float LoavesPerRation = 10f, JugsPerRation = 2f;
    /// <summary>Rations préparées par jour et par boulanger ou brasseur.</summary>
    public const float RationsPerBaker = 25f;
    /// <summary>Le pain et la bière se gardent peu : on n'en prépare pas plus d'avance.</summary>
    public const float FreshDays = 10f;
    public const float GranaryMonths = 4f, StartMonths = 2f;
    /// <summary>Mois de grain que des magasins neufs permettent de garder en plus (Ramesséum).</summary>
    public float ExtraMonths;
    /// <summary>Une année ordinaire laisse un peu de grain de côté.</summary>
    public const float DeliveryMargin = 1.08f;
    /// <summary>Jours qu'il faut pour que les corps se ressentent d'un changement de ration.</summary>
    private const float BodyDays = 20f;

    /// <summary>Jours écoulés depuis le début du chantier.</summary>
    public double Days;
    /// <summary>Sacs de grain au grenier, pains cuits, cruches de bière.</summary>
    public float Grain, Bread, Beer;
    public RationLevel Ration = RationLevel.Ordinary;
    /// <summary>Ce que les ouvriers ont mangé ces derniers temps ; 1 = une ration ordinaire.</summary>
    public float Fed = 1f;
    /// <summary>Sacs livrés au début du mois en cours.</summary>
    public float LastDelivery;

    /// <summary>Année où les greniers du roi manquent de grain ; 0 = jamais.</summary>
    public int ShortageYear { get; init; }
    /// <summary>Part des livraisons qui arrive pendant la disette.</summary>
    public const float ShortageShare = 0.35f;
    /// <summary>Livraisons reçues depuis le début (non sauvegardé : sert à montrer la caravane).</summary>
    public int Deliveries { get; private set; }

    public Diet Diet { get; }
    private int _warned = -1;
    public int FirstYear { get; }
    public double DaysPerSecond { get; }
    public uint Seed { get; }

    /// <summary>Annonces pas encore affichées (non sauvegardées).</summary>
    public readonly Queue<SupplyNews> News = new();

    public SupplyState(int firstYear, double daysPerSecond, uint seed, Diet? diet = null) => (FirstYear, DaysPerSecond, Seed, Diet) = (firstYear, daysPerSecond, seed, diet ?? Diet.Site);

    public ReignDate Date => ReignDate.FromDay(Days, FirstYear);

    public static float Share(RationLevel level) => level switch { RationLevel.Lean => 0.75f, RationLevel.Generous => 1.25f, _ => 1f };

    /// <summary>Allure du travail : 1 avec des rations ordinaires, un peu plus si l'on mange mieux, moitié moins si l'on jeûne.</summary>
    public float Vigor => Fed >= 1f ? MathF.Min(1.05f, 1f + (Fed - 1f) * 0.2f) : 0.5f + 0.5f * MathF.Max(0f, Fed);

    /// <summary>Hauteur de la crue d'une année ; 1 = ordinaire. La pierre de Palerme note cette hauteur année après année.</summary>
    public float Flood(int year)
    {
        uint x = Seed * 2654435761u ^ (uint)year * 2246822519u;
        x ^= x >> 15; x *= 3266489917u; x ^= x >> 13;
        return 0.76f + (x % 1000) / 999f * 0.36f;
    }

    /// <summary>Récolte dont on vit à cette date : celle de l'année passée jusqu'aux moissons, puis la nouvelle.</summary>
    public float Harvest(ReignDate d) => Flood(d.Season is Season.Shemu or Season.Epagomenal ? d.Year : d.Year - 1);

    /// <summary>Mois de rations ordinaires que contient le grenier.</summary>
    public float MonthsLeft(int people) => Grain / (Diet.SacksPerMonth * Math.Max(1, people));

    /// <summary>Boulangers et brasseurs nécessaires pour nourrir tout le monde.</summary>
    public int BakersNeeded(int people) => (int)MathF.Ceiling(people * Share(Ration) / RationsPerBaker);

    public void Fill(int people)
    {
        Grain = LastDelivery = StartMonths * Diet.SacksPerMonth * people;
        Bread = FreshDays * 0.5f * LoavesPerRation * people;
        Beer = FreshDays * 0.5f * JugsPerRation * people;
    }

    /// <summary>Fait passer du temps : livraison du mois, fournées, repas.</summary>
    public void Advance(float seconds, int people, int bakersAtWork)
    {
        // Pas de plus d'un jour : aux grandes vitesses, une livraison ou un repas ne se saute pas.
        double left = seconds * DaysPerSecond;
        while (left > 1e-9)
        {
            double step = Math.Min(left, 1.0);
            left -= step;
            var before = Date;
            Days += step;
            var now = Date;
            if (now.Month != before.Month || now.Season != before.Season) Announce(now, people);
            if (now.Season != Season.Epagomenal && now.Day >= Diet.PayDay && (before.Day < Diet.PayDay || before.Month != now.Month || before.Season != now.Season)) Deliver(now, people);
            Live((float)step, people, bakersAtWork);
        }
    }

    /// <summary>Vrai pendant les mois de disette : du troisième mois d'Akhet au quatrième mois de Péret.</summary>
    public bool Shortage(ReignDate d) => ShortageYear > 0 && d.Year == ShortageYear && (d.Season == Season.Akhet && d.Month >= 3 || d.Season == Season.Peret);

    /// <summary>La dernière livraison couvrait-elle à peu près le mois ?</summary>
    public bool PaidInFull(int people) => LastDelivery >= 0.75f * Diet.SacksPerMonth * people;

    private void Deliver(ReignDate d, int people)
    {
        LastDelivery = Diet.SacksPerMonth * people * DeliveryMargin * (Shortage(d) ? ShortageShare : Harvest(d));
        Grain = MathF.Min((GranaryMonths + ExtraMonths) * Diet.SacksPerMonth * people, Grain + LastDelivery);
        Deliveries++;
        // Une seule alerte par récolte : elle suffit pour choisir ses rations.
        int harvest = d.Season == Season.Shemu ? d.Year : d.Year - 1;
        if (_warned != harvest && MonthsLeft(people) < 1.3f && Harvest(d) < 0.93f)
        {
            _warned = harvest;
            News.Enqueue(new SupplyNews("Le grenier se vide", "Le grain du mois ne suffit plus. Des rations maigres feraient tenir les réserves.", true));
        }
    }

    private void Announce(ReignDate d, int people)
    {
        if (d.Season == Season.Epagomenal) return;
        if (ShortageYear > 0 && d.Year == ShortageYear - 1 && d is { Season: Season.Peret, Month: 1 })
            News.Enqueue(new SupplyNews("Les greniers du roi se vident", $"Les scribes s'inquiètent : en l'an {ShortageYear}, les salaires de grain risquent d'arriver en retard. C'est le moment de faire des réserves.", true));
        if (ShortageYear > 0 && d.Year == ShortageYear && d is { Season: Season.Akhet, Month: 3 })
            News.Enqueue(new SupplyNews("Les salaires n'arrivent plus", "À peine plus d'un tiers du grain est livré, et cela durera des mois : le grenier devra tenir.", true));
        if (d.Season == Season.Akhet && d.Month == 3)
        {
            float f = Flood(d.Year);
            if (f < 0.88f) News.Enqueue(new SupplyNews("Crue faible", "Le Nil monte peu cette année. Après les prochaines moissons, il arrivera moins de grain : pensez à en garder.", true));
            else if (f > 1.05f) News.Enqueue(new SupplyNews("Belle crue", "Le Nil a bien couvert les champs. Les prochaines moissons seront bonnes.", false));
        }
    }

    private void Live(float days, int people, int bakers)
    {
        float share = Share(Ration);
        float inStore = MathF.Min(Bread / LoavesPerRation, Beer / JugsPerRation);
        float need = people * share * days;
        float room = MathF.Max(0f, FreshDays * people * share + need - inStore);
        float baked = MathF.Min(MathF.Min(bakers * RationsPerBaker * days, room), Grain / Diet.SacksPerRation);
        Grain -= baked * Diet.SacksPerRation;
        Bread += baked * LoavesPerRation;
        Beer += baked * JugsPerRation;

        float eaten = MathF.Min(need, inStore + baked);
        Bread = MathF.Max(0f, Bread - eaten * LoavesPerRation);
        Beer = MathF.Max(0f, Beer - eaten * JugsPerRation);
        float today = people > 0 && days > 0 ? eaten / (people * days) : 1f;
        Fed += (today - Fed) * MathF.Min(1f, days / BodyDays);
    }

    // ------------------------------------------------------------------ sauvegarde

    internal void Write(BinaryWriter w)
    {
        w.Write(FirstYear); w.Write(DaysPerSecond); w.Write(Seed); w.Write(Days);
        w.Write(Grain); w.Write(Bread); w.Write(Beer);
        w.Write((byte)Ration); w.Write(Fed); w.Write(LastDelivery);
    }

    internal static SupplyState Read(BinaryReader r, Diet? diet = null, int shortageYear = 0) =>
        new(r.ReadInt32(), r.ReadDouble(), r.ReadUInt32(), diet)
        {
            ShortageYear = shortageYear,
            Days = r.ReadDouble(), Grain = r.ReadSingle(), Bread = r.ReadSingle(), Beer = r.ReadSingle(),
            Ration = (RationLevel)r.ReadByte(), Fed = r.ReadSingle(), LastDelivery = r.ReadSingle(),
        };
}
