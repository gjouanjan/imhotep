using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;

namespace Imhotep.Game;

/// <summary>Photos d'archives d'un récit (data/recit/&lt;monument&gt;_photos.json, écrit par outils/recit/photos.py), avec leur auteur et leur licence.</summary>
public static class StoryPhotos
{
    public sealed class Photo
    {
        [JsonPropertyName("id")] public string Id { get; set; } = "";
        [JsonPropertyName("image")] public string Picture { get; set; } = "";
        [JsonPropertyName("legende")] public string Caption { get; set; } = "";
        [JsonPropertyName("annee")] public string Year { get; set; } = "";
        [JsonPropertyName("source")] public string Source { get; set; } = "";
        [JsonPropertyName("licence")] public string Licence { get; set; } = "";
        [JsonPropertyName("page")] public string Page { get; set; } = "";
        public string Credit => $"{Source} ({Licence})";
        private Texture2D? _texture;
        [JsonIgnore] public Texture2D Texture => _texture ??= GD.Load<Texture2D>(Picture);
    }

    private static readonly Dictionary<string, List<Photo>> Books = new();

    public static List<Photo> Of(string monument)
    {
        if (Books.TryGetValue(monument, out var l)) return l;
        string path = $"res://data/recit/{monument}_photos.json";
        return Books[monument] = Godot.FileAccess.FileExists(path) ? JsonSerializer.Deserialize<List<Photo>>(Godot.FileAccess.GetFileAsString(path))! : new();
    }

    public static Photo? Find(string id) => Of(StorySession.Current ?? "djeser").FirstOrDefault(p => p.Id == id);

    /// <summary>Un tirage ancien posé sur une table : marge blanche, ombre, image qui avance doucement vers « to ».</summary>
    public static void Print(Control on, Photo photo, Rect2 box, float alpha, Vector2 to, float zoom, float unit)
    {
        var t = photo.Texture;
        var size = t.GetSize();
        float k = Math.Min(box.Size.X / size.X, box.Size.Y / size.Y), edge = 16 * unit;
        var print = new Rect2(box.GetCenter() - size * k / 2, size * k);
        on.DrawStyleBox(new StyleBoxFlat { BgColor = new Color(new Color("f1ead9"), alpha), ShadowColor = new Color(0, 0, 0, 0.6f * alpha), ShadowSize = (int)(26 * unit), CornerRadiusTopLeft = 3, CornerRadiusTopRight = 3, CornerRadiusBottomLeft = 3, CornerRadiusBottomRight = 3 }, print.Grow(edge));
        var seen = size / zoom;
        var at = (to * size - seen / 2).Clamp(Vector2.Zero, size - seen);
        on.DrawTextureRectRegion(t, print, new Rect2(at, seen), new Color(1, 1, 1, alpha));
        on.DrawRect(print, new Color(0.2f, 0.12f, 0.05f, 0.35f * alpha), false, 1);
    }
}
