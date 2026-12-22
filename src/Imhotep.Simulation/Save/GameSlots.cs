using System.Globalization;

namespace Imhotep.Simulation.Save;

/// <summary>
/// Parties rangées. La partie en cours est posée dans le dossier des sauvegardes (campagne.json, chantier_*.imhsave) ;
/// une nouvelle partie la range dans parties/&lt;date&gt;/ au lieu de l'effacer, et l'on peut la rouvrir plus tard.
/// </summary>
public sealed class GameSlots
{
    public const string ProgressFile = "campagne.json";
    private const string SitePrefix = "chantier_", SiteSuffix = ".imhsave";
    private readonly string _dir;
    private readonly string[] _extra;

    public sealed record Slot(string Folder, DateTime LastPlayed, IReadOnlyList<string> Sites);

    /// <param name="saveDir">Dossier des sauvegardes.</param>
    /// <param name="extraFiles">Autres fichiers qui appartiennent à la partie (panthéon), par chemin complet.</param>
    public GameSlots(string saveDir, params string[] extraFiles) => (_dir, _extra) = (saveDir, extraFiles);

    private string Shelf => Path.Combine(_dir, "parties");

    /// <summary>Partie en cours, ou null s'il n'y en a pas.</summary>
    public Slot? Current => Read(_dir);

    /// <summary>Parties rangées, la plus récente d'abord.</summary>
    public IReadOnlyList<Slot> Shelved =>
        !Directory.Exists(Shelf) ? Array.Empty<Slot>()
        : Directory.GetDirectories(Shelf).Select(Read).OfType<Slot>().OrderByDescending(s => s.LastPlayed).ToList();

    /// <summary>Range la partie en cours ; renvoie son dossier, ou null s'il n'y avait rien à ranger.</summary>
    public string? Shelve()
    {
        if (Current is not { } current) return null;
        string name = current.LastPlayed.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture), folder = Path.Combine(Shelf, name);
        for (int k = 2; Directory.Exists(folder); k++) folder = Path.Combine(Shelf, $"{name}_{k}");
        Directory.CreateDirectory(folder);
        foreach (var f in Files(_dir)) File.Move(f, Path.Combine(folder, Path.GetFileName(f)));
        foreach (var f in _extra.Where(File.Exists)) File.Move(f, Path.Combine(folder, Path.GetFileName(f)));
        return folder;
    }

    /// <summary>Reprend une partie rangée ; celle en cours prend sa place parmi les parties rangées.</summary>
    public void Open(Slot slot)
    {
        if (!Directory.Exists(slot.Folder)) throw new DirectoryNotFoundException(slot.Folder);
        Shelve();
        foreach (var f in Files(slot.Folder)) File.Move(f, Path.Combine(_dir, Path.GetFileName(f)));
        foreach (var f in _extra)
        {
            string kept = Path.Combine(slot.Folder, Path.GetFileName(f));
            if (File.Exists(kept)) File.Move(kept, f);
        }
        if (!Directory.EnumerateFileSystemEntries(slot.Folder).Any()) Directory.Delete(slot.Folder);
    }

    private static IEnumerable<string> Files(string dir) => !Directory.Exists(dir) ? Array.Empty<string>()
        : Directory.GetFiles(dir).Where(f => Path.GetFileName(f) is var n && (n.StartsWith(ProgressFile) || n.StartsWith(SitePrefix))).ToArray();

    private static Slot? Read(string dir)
    {
        var files = Files(dir).ToList();
        if (files.Count == 0) return null;
        // Chantiers interrompus, le dernier joué d'abord ; un chantier recommencé laisse un « .precedent » qui ne compte pas.
        var sites = files.Where(f => f.EndsWith(SiteSuffix) && !f.EndsWith(".precedent" + SiteSuffix)).OrderByDescending(File.GetLastWriteTimeUtc)
            .Select(f => Path.GetFileName(f)[SitePrefix.Length..^SiteSuffix.Length]).ToList();
        return new Slot(dir, files.Max(File.GetLastWriteTime), sites);
    }
}
