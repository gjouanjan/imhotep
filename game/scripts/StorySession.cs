using System.Text.Json;
using Godot;
using Imhotep.Simulation.Story;

namespace Imhotep.Game;

/// <summary>Découvertes racontées : lesquelles existent, où l'on en est, et ce que contient le carnet (user://saves/decouvertes.json).</summary>
public static class StorySession
{
    public sealed class Record
    {
        public int Step { get; set; }
        public bool Finished { get; set; }
        public HashSet<string> Finds { get; set; } = new();
    }

    private static readonly Dictionary<string, StoryBook> _books = new();
    private static Dictionary<string, Record>? _records;

    /// <summary>Monument raconté par la scène du chantier ; null : l'ancien chantier.</summary>
    public static string? Current { get; private set; }
    /// <summary>Étape où ouvrir le récit ; -1 : là où on l'a quitté.</summary>
    public static int OpenAt { get; private set; } = -1;

    private static string FilePath => ProjectSettings.GlobalizePath("user://saves/decouvertes.json");
    private static string BookPath(string id) => $"res://data/recit/{id}.json";
    public static bool Exists(string id) => Godot.FileAccess.FileExists(BookPath(id));

    public static StoryBook Book(string id)
    {
        if (!_books.TryGetValue(id, out var book)) _books[id] = book = StoryBook.FromJson(Godot.FileAccess.GetFileAsString(BookPath(id)));
        return book;
    }

    private static Dictionary<string, Record> Records
    {
        get
        {
            if (_records != null) return _records;
            try { _records = File.Exists(FilePath) ? JsonSerializer.Deserialize<Dictionary<string, Record>>(File.ReadAllText(FilePath)) : null; }
            catch (Exception e) when (e is JsonException or IOException)
            {
                GD.PushWarning($"Carnet illisible, mis de côté : {e.Message}");
                try { File.Move(FilePath, FilePath + ".abime", true); } catch (IOException) { }
            }
            return _records ??= new();
        }
    }

    public static Record Of(string id)
    {
        if (!Records.TryGetValue(id, out var r) || r == null) Records[id] = r = new Record();
        r.Finds ??= new();
        return r;
    }

    public static bool Started(string id) => Records.TryGetValue(id, out var r) && (r.Step > 0 || r.Finished || r.Finds?.Count > 0);

    public static void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            string draft = FilePath + ".tmp";
            File.WriteAllText(draft, JsonSerializer.Serialize(Records, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(draft, FilePath, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GD.PushWarning($"Carnet non enregistré : {e.Message}"); }
    }

    /// <summary>Ouvrir directement sur le monument achevé.</summary>
    public static bool AtFinished { get; private set; }

    public static void Open(SceneTree tree, string id, int step = -1, bool finished = false)
    {
        (Current, OpenAt, AtFinished) = (id, step, finished);
        Loading.Open(tree, CampaignSession.SiteScene, "Imhotep rassemble ses souvenirs", new[] { "entites.png", "sols.png", "blocs.png", "pistes.png" }.Select(f => "res://assets/sprites/" + f).ToArray());
    }

    /// <summary>« --visite-essai » : la visite se déroule seule, sans attendre la voix (voir outils/recit/README.md).</summary>
    public static bool Trial { get; private set; }

    /// <summary>Lancement direct, pour les essais et les captures : « --recit djeser --etape 2.7 ».</summary>
    internal static void Read(Dictionary<string, string> args)
    {
        Trial = args.ContainsKey("visite-essai");
        if (!args.TryGetValue("recit", out var id)) return;
        Current = id.Length > 0 && id != "1" ? id : "djeser";
        if (args.TryGetValue("etape", out var at) && at.Split('.') is { Length: 2 } p) OpenAt = Book(Current).IndexOf(int.Parse(p[0]), int.Parse(p[1]));
    }

    public static void Leave() => (Current, OpenAt, AtFinished) = (null, -1, false);
}
