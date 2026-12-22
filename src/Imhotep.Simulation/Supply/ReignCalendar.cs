namespace Imhotep.Simulation.Supply;

/// <summary>Les trois saisons de quatre mois de l'année égyptienne, puis les cinq jours en plus.</summary>
public enum Season : byte { Akhet = 0, Peret = 1, Shemu = 2, Epagomenal = 3 }

/// <summary>
/// Date du calendrier civil égyptien : douze mois de trente jours et cinq jours « épagomènes ».
/// </summary>
/// <param name="Year">Année de règne, à partir de 1.</param>
/// <param name="Month">Mois dans la saison, de 1 à 4 (0 pour les jours épagomènes).</param>
/// <param name="Day">Jour du mois, de 1 à 30 (de 1 à 5 pour les jours épagomènes).</param>
public readonly record struct ReignDate(int Year, Season Season, int Month, int Day)
{
    public const int DaysPerYear = 365, DaysPerMonth = 30;

    public static ReignDate FromDay(double days, int firstYear)
    {
        long total = (long)Math.Floor(Math.Max(0, days));
        int year = firstYear + (int)(total / DaysPerYear), day = (int)(total % DaysPerYear);
        if (day >= 360) return new ReignDate(year, Season.Epagomenal, 0, day - 359);
        return new ReignDate(year, (Season)(day / 120), day % 120 / DaysPerMonth + 1, day % DaysPerMonth + 1);
    }

    public string SeasonName => Season switch { Season.Akhet => "Akhet", Season.Peret => "Péret", Season.Shemu => "Chémou", _ => "jours épagomènes" };

    /// <summary>« 2e mois d'Akhet ».</summary>
    public string MonthText => Season == Season.Epagomenal ? "Jours épagomènes" : $"{(Month == 1 ? "1er" : $"{Month}e")} mois {(Season == Season.Akhet ? "d'" : "de ")}{SeasonName}";

    /// <summary>Ce que vit le pays à cette saison.</summary>
    public string SeasonText => Season switch
    {
        Season.Akhet => "l'inondation : le Nil couvre les champs",
        Season.Peret => "la décrue et les semailles",
        Season.Shemu => "la chaleur et les moissons",
        _ => "les cinq jours ajoutés à la fin de l'année",
    };

    /// <summary>
    /// Nom de l'année d'après les recensements du bétail, un tous les deux ans. Le journal de Merer, écrit sous Khéops,
    /// est daté de « l'année après le 13e recensement », soit l'an 26.
    /// </summary>
    public string CountText
    {
        get
        {
            int n = (Year + 1) / 2;
            string nth = n == 1 ? "1er" : $"{n}e";
            return Year % 2 == 1 ? $"année du {nth} recensement" : $"année après le {nth} recensement";
        }
    }
}
