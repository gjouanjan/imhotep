using Godot;

namespace Imhotep.Game;

/// <summary>
/// Les tableaux du récit : une image plein écran, sur laquelle la caméra avance lentement, et ce qu'Imhotep y montre.
/// Les images sont calculées par outils/recit/tableaux3d.py.
/// </summary>
public partial class StoryTableau : Control
{
    private sealed record View(string Picture, Vector2 From, float ZoomFrom, Vector2 To, float ZoomTo, float Start = 0);

    // Une ou plusieurs vues par tableau : point visé (de 0 à 1) et grossissement au début et à la fin.
    private static readonly Dictionary<string, View[]> All = new()
    {
        ["colonnade"] = new[] { new View("p219", new(0.5f, 0.5f), 1.0f, new(0.5f, 0.55f), 1.28f), new View("colonnade", new(0.5f, 0.55f), 1.02f, new(0.42f, 0.50f), 1.45f, 0.39f) },
        ["serdab"] = new[] { new View("serdab", new(0.5f, 0.5f), 1.0f, new(0.448f, 0.53f), 2.4f), new View("p220", new(0.45f, 0.5f), 1.0f, new(0.6f, 0.45f), 1.4f, 0.32f), new View("statue", new(0.5f, 0.5f), 1.05f, new(0.52f, 0.36f), 1.6f, 0.62f) },
        ["graffiti"] = new[] { new View("graffiti", new(0.52f, 0.5f), 1.12f, new(0.46f, 0.5f), 1.02f) },
        ["fouille"] = new[] { new View("fouille_a", new(0.5f, 0.5f), 1.0f, new(0.46f, 0.5f), 1.1f), new View("fouille_b", new(0.46f, 0.5f), 1.1f, new(0.448f, 0.53f), 2.2f, 0.28f), new View("statue", new(0.5f, 0.5f), 1.0f, new(0.5f, 0.42f), 1.25f, 0.64f) },
        ["socle"] = new[] { new View("socle", new(0.48f, 0.5f), 1.0f, new(0.56f, 0.6f), 1.5f) },
        ["lauer"] = new[] { new View("lauer_a", new(0.4f, 0.5f), 1.02f, new(0.44f, 0.5f), 1.08f), new View("lauer_b", new(0.44f, 0.5f), 1.08f, new(0.5f, 0.5f), 1.0f, 0.62f) },
        ["echafaudages"] = new[] { new View("echafaudages", new(0.55f, 0.5f), 1.4f, new(0.5f, 0.5f), 1.0f) },
        ["suite"] = new[] { new View("suite", new(0.2f, 0.62f), 1.9f, new(0.5f, 0.5f), 1.0f) },
    };

    private static readonly Dictionary<string, Texture2D> Pictures = new();
    private string _name = "";
    private float _part, _shown;
    private bool _wanted;
    private double _clock;

    /// <summary>Le tableau cache toute la scène.</summary>
    public bool Covers => Visible && _shown > 0.5f;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
    }

    private static Texture2D Load(string name) => Pictures.TryGetValue(name, out var t) ? t : Pictures[name] = GD.Load<Texture2D>($"res://assets/recit/djeser/tableaux/{name}.webp");

    public void Set(string name, Main main)
    {
        _wanted = name.Length > 0 && All.ContainsKey(name);
        if (_wanted) { _name = name; foreach (var v in All[name]) Load(v.Picture); }
    }

    public void Tell(float part, float time, float dt, float dark)
    {
        // Le changement se fait sous le voile sombre : le tableau est là d'un coup.
        _shown = _wanted ? 1 : 0;
        (_part, Visible) = (part, _wanted);
        _clock += dt;
        if (Visible) QueueRedraw();
    }

    private static float Ease(float u) { u = Mathf.Clamp(u, 0, 1); return u * u * (3 - 2 * u); }

    private int Current()
    {
        var views = All[_name];
        int k = views.Length - 1;
        while (k > 0 && _part < views[k].Start) k--;
        return k;
    }

    /// <summary>Rectangle où dessiner une vue pour que son point visé soit au centre, sans jamais montrer le bord.</summary>
    private Rect2 Frame(int k)
    {
        var views = All[_name];
        var v = views[k];
        float end = k + 1 < views.Length ? views[k + 1].Start : 1, u = Ease((_part - v.Start) / Math.Max(0.01f, end - v.Start));
        var size = Load(v.Picture).GetSize();
        float scale = Math.Max(Size.X / size.X, Size.Y / size.Y) * Mathf.Lerp(v.ZoomFrom, v.ZoomTo, u);
        var wide = size * scale;
        var at = Size / 2 - v.From.Lerp(v.To, u) * wide;
        return new Rect2(new Vector2(Mathf.Clamp(at.X, Size.X - wide.X, 0), Mathf.Clamp(at.Y, Size.Y - wide.Y, 0)), wide);
    }

    /// <summary>Une place de l'image (de 0 à 1) dans la fenêtre. « Lauer » et « Firth » : leur vignette, fixe à l'écran.</summary>
    public Vector2? At(Vector2 place)
    {
        if (!Visible) return null;
        switch (_name)
        {
            case "lauer" or "fouille": return Portrait().GetCenter();
            case "socle": var s = Frame(0); return s.Position + new Vector2(0.60f, 0.655f) * s.Size;
            case "serdab":
                // Les deux trous : sur le coffre fermé, puis sur la coupe ; de l'intérieur, on ne les voit plus.
                int now = Current();
                if (now == 2) return null;
                var h = Frame(now);
                return h.Position + (now == 0 ? new Vector2(0.448f, 0.53f) : new Vector2(0.355f, 0.487f)) * h.Size;
            default: var f = Frame(Current()); return f.Position + place * f.Size;
        }
    }

    private float Unit => HudFrame.Factor(Size);

    private Rect2 Portrait() => new(new Vector2(_name == "lauer" ? Size.X - 330 * Unit : 90 * Unit, 150 * Unit), new Vector2(240, 290) * Unit);

    public override void _Draw()
    {
        if (_name.Length == 0) return;
        var views = All[_name];
        int k = Current();
        // Fondu d'une vue à la suivante.
        float into = k == 0 ? 1 : Ease((_part - views[k].Start) / 0.05f);
        if (into < 1) DrawTextureRect(Load(views[k - 1].Picture), Frame(k - 1), false);
        DrawTextureRect(Load(views[k].Picture), Frame(k), false, new Color(1, 1, 1, into));
        switch (_name)
        {
            case "colonnade": Dust(new Color(1, 0.9f, 0.7f)); break;
            case "serdab" when k == 2: Dust(new Color(1, 0.86f, 0.62f)); break;
            case "graffiti": Writing(); break;
            case "fouille": Sitter("firth", "Les fouilles de Cecil Firth", 0.05f); break;
            case "lauer": Sitter("lauer", "Le chantier de J.-P. Lauer", 0.02f); break;
            case "socle": Signs(); break;
            case "suite": Names(); break;
            case "echafaudages": Years(); break;
        }
    }

    /// <summary>Poussière dans la lumière.</summary>
    private void Dust(Color tone)
    {
        for (int k = 0; k < 46; k++)
        {
            float x = (k * 0.6180f + (float)_clock * 0.004f * (1 + k % 3)) % 1, y = (k * 0.7548f + Mathf.Sin((float)_clock * 0.2f + k) * 0.02f + 1) % 1;
            DrawCircle(new Vector2(x, y) * Size, (1 + k % 3 * 0.7f) * Unit, new Color(tone, 0.12f + 0.18f * MathF.Pow(MathF.Sin((float)_clock * 0.7f + k * 2.1f), 2)));
        }
    }

    private static readonly FontFile Hieroglyphs = GD.Load<FontFile>("res://fonts/NotoSansEgyptianHieroglyphs-Regular.ttf");

    /// <summary>Les scribes écrivent à l'encre, colonne après colonne ; le nom du roi s'éclaire quand Imhotep le lit.</summary>
    private void Writing()
    {
        var f = Frame(0);
        float u = f.Size.X / 1600;
        // « Le scribe est venu voir le temple de Djéser », formule des visiteurs du Nouvel Empire.
        string[] rows = { "𓇋𓅱𓏏 𓊪𓅱 𓇋𓂋𓈖 𓏞", "𓂋 𓌳𓁹𓁹 𓉟𓏏 𓊹", "𓂦𓊃𓂋" };
        float[] start = { 0.14f, 0.30f, 0.46f };
        int size = (int)(74 * u);
        for (int r = 0; r < rows.Length; r++)
        {
            float a = (_part - start[r]) / 0.15f;
            if (a <= 0) continue;
            var glyphs = rows[r].EnumerateRunes().ToArray();
            int shown = Math.Min(glyphs.Length, (int)Math.Ceiling(a * glyphs.Length));
            string said = string.Concat(glyphs.Take(shown).Select(g => g.ToString()));
            var at = f.Position + new Vector2(r == 2 ? 640 : 470, 330 + r * 128) * u;
            if (r == 2 && _part > 0.52f) for (int g = 0; g < 7; g++) DrawCircle(at + new Vector2(120, -22) * u, (190 - g * 24) * u, new Color(1, 0.82f, 0.42f, 0.045f * Ease((_part - 0.52f) / 0.08f)));
            DrawString(Hieroglyphs, at + Vector2.One * 1.5f * u, said, HorizontalAlignment.Left, -1, r == 2 ? (int)(size * 1.25f) : size, new Color(0.95f, 0.8f, 0.6f, 0.35f));
            DrawStringOutline(Hieroglyphs, at, said, HorizontalAlignment.Left, -1, r == 2 ? (int)(size * 1.25f) : size, Math.Max(2, (int)(3 * u)), new Color(0.13f, 0.08f, 0.05f, 0.62f));
            DrawString(Hieroglyphs, at, said, HorizontalAlignment.Left, -1, r == 2 ? (int)(size * 1.25f) : size, new Color(0.13f, 0.08f, 0.05f, 0.9f));
        }
        if (_part > 0.56f) Caption(f.Position + new Vector2(770, 700) * u, "« Djéser », écrit à l'encre", Ease((_part - 0.56f) / 0.06f));
    }

    private void Caption(Vector2 at, string text, float alpha, int size = 25)
    {
        if (alpha <= 0) return;
        int px = (int)(size * Unit);
        var font = KnowledgeTheme.TitleFont;
        float wide = font.GetStringSize(text, HorizontalAlignment.Left, -1, px).X;
        var box = new Rect2(at - new Vector2(wide / 2 + 16 * Unit, px * 1.15f), new Vector2(wide + 32 * Unit, px * 1.75f));
        DrawStyleBox(new StyleBoxFlat { BgColor = new Color(0.10f, 0.055f, 0.03f, 0.72f * alpha), CornerRadiusTopLeft = 8, CornerRadiusTopRight = 8, CornerRadiusBottomLeft = 8, CornerRadiusBottomRight = 8 }, box);
        DrawString(font, at - new Vector2(wide / 2, 0), text, HorizontalAlignment.Left, -1, px, new Color(WoodStyle.Title, alpha));
    }

    /// <summary>Vignette encadrée : l'œuvre d'un découvreur (aucun portrait libre de droits n'est livré).</summary>
    private void Sitter(string find, string name, float from)
    {
        float a = Ease((_part - from) / 0.06f);
        if (a <= 0) return;
        var box = Portrait();
        DrawStyleBox(new StyleBoxFlat { BgColor = new Color(new Color("efe0bd"), a), BorderColor = new Color(new Color("6b4422"), a), BorderWidthLeft = 8, BorderWidthRight = 8, BorderWidthTop = 8, BorderWidthBottom = 8, CornerRadiusTopLeft = 8, CornerRadiusTopRight = 8, CornerRadiusBottomLeft = 8, CornerRadiusBottomRight = 8, ShadowColor = new Color(0, 0, 0, 0.5f * a), ShadowSize = 18 }, box);
        string path = $"res://assets/recit/djeser/carnet/{find}.webp";
        if (!Pictures.TryGetValue(path, out var t)) Pictures[path] = t = GD.Load<Texture2D>(path);
        var inner = box.Grow(-16 * Unit);
        var size = t.GetSize();
        float k = Math.Min(inner.Size.X / size.X, inner.Size.Y / size.Y);
        DrawTextureRect(t, new Rect2(inner.Position + (inner.Size - size * k) / 2, size * k), false, new Color(1, 0.97f, 0.9f, a));
        Caption(new Vector2(box.GetCenter().X, box.End.Y + 42 * Unit), name, a, 23);
    }

    private void Signs()
    {
        var f = Frame(0);
        float king = Ease((_part - 0.2f) / 0.06f) * (1 - Ease((_part - 0.5f) / 0.06f)), his = Ease((_part - 0.52f) / 0.08f);
        void Halo(Vector2 at, Vector2 half, float a)
        {
            for (int g = 0; g < 9; g++) { DrawSetTransform(f.Position + at * f.Size, 0, half * f.Size); DrawCircle(Vector2.Zero, 1.25f - g * 0.1f, new Color(1, 0.80f, 0.36f, 0.05f * a)); }
            DrawSetTransform(Vector2.Zero);
        }
        Halo(new Vector2(0.28f, 0.62f), new Vector2(0.075f, 0.16f), king);
        Halo(new Vector2(0.60f, 0.655f), new Vector2(0.16f, 0.10f), his);
        Caption(f.Position + new Vector2(0.28f, 0.385f) * f.Size, "Netjérikhet, le roi", king);
        Caption(f.Position + new Vector2(0.60f, 0.79f) * f.Size, "Imhotep", _part > 0.66f ? Ease((_part - 0.66f) / 0.05f) : 0, 34);
    }

    private void Names()
    {
        var f = Frame(0);
        (float X, float Y, string Name, string High)[] all = { (0.142f, 0.60f, "Djéser", "62 m"), (0.271f, 0.555f, "Meïdoum", "92 m"), (0.442f, 0.53f, "Rhomboïdale", "105 m"), (0.634f, 0.53f, "Rouge", "105 m"), (0.855f, 0.455f, "Khéops", "147 m") };
        for (int k = 0; k < all.Length; k++)
        {
            float a = Ease((_part - 0.04f - k * 0.075f) / 0.05f);
            var at = f.Position + new Vector2(all[k].X, all[k].Y) * f.Size - new Vector2(0, 30 * Unit);
            Caption(at, $"{all[k].Name}, {all[k].High}", a, 21);
        }
    }

    private void Years() => Caption(new Vector2(Size.X / 2, 150 * Unit), $"{2006 + (int)(14 * Mathf.Clamp((_part - 0.05f) / 0.42f, 0, 1))}", Ease(_part / 0.05f), 44);
}
