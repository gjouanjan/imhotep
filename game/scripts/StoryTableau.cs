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
        // Les « photo: » sont de vraies photographies ; celle qui n'est pas livrée est passée.
        ["fouille"] = new[] { new View("photo:planche", new(0.5f, 0.5f), 1.0f, new(0.5f, 0.5f), 1.1f), new View("photo:fouilles", new(0.5f, 0.5f), 1.0f, new(0.5f, 0.5f), 1.15f, 0.11f),
            new View("fouille_b", new(0.46f, 0.5f), 1.1f, new(0.448f, 0.53f), 2.2f, 0.22f), new View("statue", new(0.5f, 0.5f), 1.0f, new(0.5f, 0.42f), 1.25f, 0.32f), new View("photo:statue", new(0.5f, 0.5f), 1.0f, new(0.5f, 0.3f), 1.2f, 0.52f), new View("photo:firth", new(0.5f, 0.5f), 1.0f, new(0.5f, 0.5f), 1.2f, 0.75f) },
        ["caveau"] = new[] { new View("caveau_a", new(0.5f, 0.42f), 1.12f, new(0.53f, 0.55f), 1.3f), new View("caveau_b", new(0.53f, 0.55f), 1.3f, new(0.5f, 0.5f), 1.0f, 0.52f) },
        ["socle"] = new[] { new View("socle", new(0.48f, 0.5f), 1.0f, new(0.56f, 0.6f), 1.5f) },
        ["lauer"] = new[] { new View("lauer_a", new(0.4f, 0.5f), 1.02f, new(0.44f, 0.5f), 1.08f), new View("photo:lauer1", new(0.5f, 0.5f), 1.0f, new(0.62f, 0.72f), 2.1f, 0.10f), new View("photo:lauer2", new(0.5f, 0.5f), 1.0f, new(0.5f, 0.5f), 1.2f, 0.36f),
            new View("lauer_b", new(0.44f, 0.5f), 1.08f, new(0.5f, 0.5f), 1.0f, 0.50f), new View("photo:vue1935", new(0.5f, 0.5f), 1.0f, new(0.5f, 0.5f), 1.15f, 0.73f), new View("photo:fete", new(0.5f, 0.5f), 1.0f, new(0.4f, 0.7f), 1.2f, 0.87f) },
        ["echafaudages"] = new[] { new View("echafaudages", new(0.55f, 0.5f), 1.4f, new(0.5f, 0.5f), 1.0f) },
        // Khéops : images dans assets/recit/kheops/tableaux.
        ["sarcophage"] = new[] { new View("kheops/galerie", new(0.5f, 0.6f), 1.25f, new(0.5f, 0.6f), 1.7f), new View("kheops/sarcophage_fond", new(0.5f, 0.5f), 1.0f, new(0.5f, 0.56f), 1.12f, 0.29f) },
        ["entree"] = new[] { new View("kheops/entree", new(0.5f, 0.5f), 1.0f, new(0.5f, 0.52f), 1.18f), new View("photo:entree", new(0.5f, 0.5f), 1.0f, new(0.5f, 0.42f), 1.25f, 0.25f), new View("kheops/entree", new(0.5f, 0.70f), 1.5f, new(0.512f, 0.76f), 2.3f, 0.50f) },
        ["galerie"] = new[] { new View("kheops/galerie", new(0.5f, 0.62f), 1.0f, new(0.5f, 0.50f), 1.5f) },
        ["chambre"] = new[] { new View("kheops/chambre", new(0.5f, 0.5f), 1.0f, new(0.53f, 0.60f), 1.9f) },
        ["marques"] = new[] { new View("kheops/marques", new(0.6f, 0.55f), 1.25f, new(0.46f, 0.48f), 1.12f) },
        ["petrie"] = new[] { new View("kheops/petrie", new(0.5f, 0.5f), 1.0f, new(0.56f, 0.55f), 1.12f), new View("photo:petrie1880", new(0.5f, 0.5f), 1.0f, new(0.6f, 0.4f), 1.5f, 0.14f), new View("photo:gizeh1867", new(0.5f, 0.5f), 1.0f, new(0.5f, 0.45f), 1.15f, 0.30f),
            new View("kheops/petrie", new(0.6f, 0.6f), 1.3f, new(0.68f, 0.62f), 2.0f, 0.43f), new View("photo:ascension", new(0.5f, 0.5f), 1.0f, new(0.5f, 0.45f), 1.15f, 0.56f), new View("kheops/petrie", new(0.68f, 0.62f), 1.9f, new(0.5f, 0.5f), 1.0f, 0.67f) },
        ["barque"] = new[] { new View("kheops/barque_a", new(0.5f, 0.4f), 1.0f, new(0.5f, 0.55f), 1.35f), new View("kheops/barque_b", new(0.45f, 0.5f), 1.25f, new(0.5f, 0.5f), 1.0f, 0.57f) },
        ["papyrus"] = new[] { new View("kheops/papyrus_a", new(0.4f, 0.5f), 1.0f, new(0.30f, 0.62f), 1.5f), new View("kheops/papyrus_b", new(0.5f, 0.5f), 1.05f, new(0.5f, 0.5f), 1.0f, 0.36f) },
        ["suite_kheops"] = new[] { new View("kheops/suite", new(0.46f, 0.56f), 1.12f, new(0.5f, 0.5f), 1.0f) },
        // La pyramide rhomboïdale : images dans assets/recit/rhomboidale/tableaux ; « suite » est l'image de Djéser, cinq pyramides à la même échelle.
        ["cercueil"] = new[] { new View("rhomboidale/rouge", new(0.5f, 0.35f), 1.2f, new(0.5f, 0.65f), 1.35f), new View("rhomboidale/cercueil_fond", new(0.5f, 0.5f), 1.0f, new(0.5f, 0.56f), 1.12f, 0.29f) },
        ["porte_nord"] = new[] { new View("rhomboidale/porte_nord", new(0.5f, 0.5f), 1.0f, new(0.52f, 0.49f), 1.2f), new View("photo:parement", new(0.5f, 0.5f), 1.0f, new(0.5f, 0.6f), 1.2f, 0.27f),
            new View("rhomboidale/porte_nord", new(0.52f, 0.49f), 1.3f, new(0.54f, 0.48f), 1.8f, 0.55f), new View("photo:porte", new(0.5f, 0.5f), 1.0f, new(0.5f, 0.45f), 1.2f, 0.80f) },
        ["voute"] = new[] { new View("photo:voute", new(0.5f, 0.5f), 1.0f, new(0.5f, 0.6f), 1.15f), new View("rhomboidale/voute", new(0.5f, 0.75f), 1.35f, new(0.5f, 0.3f), 1.2f, 0.20f) },
        ["troncs"] = new[] { new View("rhomboidale/troncs", new(0.5f, 0.5f), 1.0f, new(0.52f, 0.42f), 1.45f) },
        ["vent"] = new[] { new View("rhomboidale/vent", new(0.5f, 0.5f), 1.0f, new(0.49f, 0.5f), 1.35f) },
        ["porte_ouest"] = new[] { new View("photo:lepsius", new(0.5f, 0.5f), 1.0f, new(0.5f, 0.5f), 1.1f), new View("rhomboidale/troncs", new(0.5f, 0.45f), 1.2f, new(0.48f, 0.4f), 1.4f, 0.13f), new View("photo:fakhry", new(0.5f, 0.5f), 1.0f, new(0.46f, 0.42f), 1.5f, 0.42f), new View("rhomboidale/porte_ouest", new(0.5f, 0.5f), 1.0f, new(0.44f, 0.5f), 1.9f, 0.62f) },
        ["suite_rhomboidale"] = new[] { new View("suite", new(0.66f, 0.58f), 1.4f, new(0.5f, 0.5f), 1.0f) },
        // La pyramide rouge : images dans assets/recit/pyramide_rouge/tableaux ; la mise au tombeau et le couloir de 1839 sont ceux de la rhomboïdale.
        ["cercueil_rouge"] = new[] { new View("rhomboidale/rouge", new(0.5f, 0.35f), 1.2f, new(0.5f, 0.65f), 1.35f), new View("rhomboidale/cercueil_fond", new(0.5f, 0.5f), 1.0f, new(0.5f, 0.56f), 1.12f, 0.29f) },
        ["entree_rouge"] = new[] { new View("pyramide_rouge/entree_rouge", new(0.5f, 0.5f), 1.0f, new(0.5f, 0.45f), 1.3f), new View("photo:escalier", new(0.5f, 0.5f), 1.0f, new(0.5f, 0.45f), 1.2f, 0.34f), new View("photo:vue", new(0.5f, 0.5f), 1.0f, new(0.5f, 0.5f), 1.15f, 0.62f), new View("pyramide_rouge/entree_rouge", new(0.52f, 0.44f), 1.8f, new(0.52f, 0.44f), 3.0f, 0.85f) },
        ["antichambre"] = new[] { new View("pyramide_rouge/antichambre", new(0.5f, 0.85f), 1.4f, new(0.5f, 0.25f), 1.25f), new View("photo:voute", new(0.5f, 0.5f), 1.0f, new(0.5f, 0.4f), 1.2f, 0.52f) },
        ["porte_haute"] = new[] { new View("pyramide_rouge/porte_haute", new(0.5f, 0.6f), 1.05f, new(0.49f, 0.28f), 2.0f) },
        ["sol_arrache"] = new[] { new View("photo:encorbellement", new(0.5f, 0.5f), 1.0f, new(0.5f, 0.4f), 1.2f), new View("pyramide_rouge/sol_arrache", new(0.5f, 0.2f), 1.2f, new(0.5f, 0.8f), 1.5f, 0.15f), new View("photo:chambre", new(0.5f, 0.5f), 1.0f, new(0.5f, 0.6f), 1.25f, 0.68f) },
        ["chauves_souris"] = new[] { new View("rhomboidale/vent", new(0.5f, 0.5f), 1.0f, new(0.49f, 0.5f), 1.3f) },
        ["hyene"] = new[] { new View("photo:petrie1880", new(0.5f, 0.5f), 1.0f, new(0.6f, 0.4f), 1.4f), new View("pyramide_rouge/hyene", new(0.5f, 0.5f), 1.0f, new(0.5f, 0.43f), 2.3f, 0.15f) },
        ["pyramidion"] = new[] { new View("pyramide_rouge/pyramidion", new(0.5f, 0.5f), 1.0f, new(0.56f, 0.78f), 1.5f), new View("photo:pyramidion", new(0.5f, 0.5f), 1.0f, new(0.5f, 0.55f), 1.2f, 0.42f) },
        ["soir_rouge"] = new[] { new View("pyramide_rouge/soir", new(0.5f, 0.5f), 1.0f, new(0.5f, 0.5f), 1.2f), new View("photo:soir", new(0.5f, 0.5f), 1.0f, new(0.5f, 0.5f), 1.15f, 0.46f) },
        ["suite_rouge"] = new[] { new View("suite", new(0.74f, 0.55f), 1.7f, new(0.5f, 0.5f), 1.0f) },
        // Khéphren : images dans assets/recit/khephren/tableaux ; la mise au tombeau reprend le corps et le couvercle de Khéops, et la vue finale est la sienne.
        ["tombeau_khephren"] = new[] { new View("khephren/tombeau_fond", new(0.5f, 0.5f), 1.22f, new(0.5f, 0.55f), 1.06f) },
        ["temple_granit"] = new[] { new View("khephren/temple", new(0.5f, 0.5f), 1.0f, new(0.30f, 0.52f), 1.35f) },
        ["entree_khephren"] = new[] { new View("khephren/entree", new(0.5f, 0.5f), 1.0f, new(0.5f, 0.55f), 1.12f), new View("photo:angle", new(0.5f, 0.5f), 1.0f, new(0.5f, 0.55f), 1.2f, 0.26f), new View("khephren/entree", new(0.5f, 0.8f), 1.7f, new(0.55f, 0.18f), 2.3f, 0.46f) },
        ["chambre_khephren"] = new[] { new View("khephren/chambre", new(0.5f, 0.45f), 1.0f, new(0.52f, 0.6f), 1.45f), new View("photo:sarcophage", new(0.5f, 0.5f), 1.0f, new(0.45f, 0.5f), 1.2f, 0.36f), new View("photo:chambre", new(0.5f, 0.5f), 1.0f, new(0.45f, 0.35f), 1.2f, 0.6f) },
        ["temple_jour"] = new[] { new View("khephren/temple_jour", new(0.45f, 0.5f), 1.0f, new(0.52f, 0.55f), 1.35f), new View("photo:temple", new(0.5f, 0.5f), 1.0f, new(0.5f, 0.45f), 1.15f, 0.28f), new View("khephren/temple_jour", new(0.6f, 0.75f), 1.5f, new(0.5f, 0.8f), 1.35f, 0.48f), new View("photo:port", new(0.5f, 0.5f), 1.0f, new(0.6f, 0.5f), 1.15f, 0.84f) },
        ["belzoni"] = new[] { new View("photo:entree1820", new(0.5f, 0.5f), 1.0f, new(0.45f, 0.55f), 1.25f), new View("khephren/herse", new(0.5f, 0.5f), 1.0f, new(0.5f, 0.58f), 1.9f, 0.24f), new View("photo:chambre1820", new(0.5f, 0.5f), 1.0f, new(0.45f, 0.6f), 1.25f, 0.52f), new View("photo:inscription", new(0.5f, 0.5f), 1.0f, new(0.55f, 0.45f), 1.3f, 0.74f) },
        ["mariette"] = new[] { new View("photo:mariette1853", new(0.5f, 0.5f), 1.0f, new(0.5f, 0.45f), 1.15f), new View("khephren/puits", new(0.5f, 0.5f), 1.0f, new(0.53f, 0.6f), 1.7f, 0.22f), new View("photo:statue", new(0.5f, 0.5f), 1.0f, new(0.45f, 0.25f), 1.7f, 0.58f) },
        ["coiffe"] = new[] { new View("khephren/coiffe", new(0.5f, 0.5f), 1.0f, new(0.52f, 0.42f), 1.5f), new View("photo:coiffe", new(0.5f, 0.5f), 1.0f, new(0.5f, 0.3f), 1.35f, 0.42f) },
        ["suite_khephren"] = new[] { new View("kheops/suite", new(0.52f, 0.5f), 1.2f, new(0.5f, 0.5f), 1.0f) },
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

    private View[] Views => _views;
    private View[] _views = Array.Empty<View>();
    private static bool IsPhoto(View v) => v.Picture.StartsWith("photo:");
    private static StoryPhotos.Photo? PhotoOf(View v) => StoryPhotos.Find(v.Picture["photo:".Length..]);

    private static Texture2D Load(string name) => Pictures.TryGetValue(name, out var t) ? t : Pictures[name] = GD.Load<Texture2D>(name.Split('/') is { Length: 2 } p ? $"res://assets/recit/{p[0]}/tableaux/{p[1]}.webp" : $"res://assets/recit/djeser/tableaux/{name}.webp");

    public void Set(string name, Main main)
    {
        _wanted = name.Length > 0 && All.ContainsKey(name);
        if (!_wanted) return;
        _name = name;
        _views = All[name].Where(v => !IsPhoto(v) || PhotoOf(v) != null).ToArray();
        foreach (var v in _views) if (IsPhoto(v)) _ = PhotoOf(v)!.Texture; else Load(v.Picture);
        if (name == "sarcophage") foreach (string piece in new[] { "corps", "devant", "couvercle" }) Load("kheops/sarcophage_" + piece);
        if (name is "cercueil" or "cercueil_rouge") foreach (string piece in new[] { "kheops/sarcophage_corps", "rhomboidale/cercueil_devant", "rhomboidale/cercueil_couvercle" }) Load(piece);
        if (name == "tombeau_khephren") foreach (string piece in new[] { "kheops/sarcophage_corps", "khephren/tombeau_devant", "khephren/tombeau_couvercle" }) Load(piece);
        if (name == "papyrus") Load("kheops/papyrus_feuille");
        if (name == "caveau") { Load("caveau_corps"); Load("caveau_bouchon"); }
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
        var views = Views;
        int k = views.Length - 1;
        while (k > 0 && _part < views[k].Start) k--;
        return k;
    }

    /// <summary>Rectangle où dessiner une vue pour que son point visé soit au centre, sans jamais montrer le bord.</summary>
    private Rect2 Frame(int k)
    {
        var views = Views;
        var v = views[k];
        float end = k + 1 < views.Length ? views[k + 1].Start : 1, u = Ease((_part - v.Start) / Math.Max(0.01f, end - v.Start));
        var size = Load(v.Picture).GetSize();
        float scale = Math.Max(Size.X / size.X, Size.Y / size.Y) * Mathf.Lerp(v.ZoomFrom, v.ZoomTo, u);
        var wide = size * scale;
        var at = Size / 2 - v.From.Lerp(v.To, u) * wide;
        return new Rect2(new Vector2(Mathf.Clamp(at.X, Size.X - wide.X, 0), Mathf.Clamp(at.Y, Size.Y - wide.Y, 0)), wide);
    }

    /// <summary>Une place de l'image (de 0 à 1) dans la fenêtre.</summary>
    public Vector2? At(Vector2 place)
    {
        if (!Visible) return null;
        if (IsPhoto(Views[Current()])) return Size / 2;
        switch (_name)
        {
            case "lauer" or "fouille": return Size / 2;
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

    private void Paint(int k, float alpha)
    {
        var v = Views[k];
        if (!IsPhoto(v)) { DrawTextureRect(Load(v.Picture), Frame(k), false, new Color(1, 1, 1, alpha)); return; }
        // Une vraie photographie : le tirage entier, sur une table sombre, puis on s'approche.
        var photo = PhotoOf(v)!;
        float end = k + 1 < Views.Length ? Views[k + 1].Start : 1, u = Ease((_part - v.Start) / Math.Max(0.01f, end - v.Start) * 1.15f - 0.15f);
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(new Color("1d130c"), alpha));
        DrawTextureRect(photo.Texture, new Rect2(-Size * 0.15f, Size * 1.3f), false, new Color(0.42f, 0.30f, 0.18f, 0.16f * alpha));
        var box = new Rect2(new Vector2(Size.X * 0.2f, 92 * Unit), new Vector2(Size.X * 0.6f, Size.Y - 372 * Unit));
        StoryPhotos.Print(this, photo, box, alpha, v.From.Lerp(v.To, u), Mathf.Lerp(v.ZoomFrom, v.ZoomTo, u), Unit);
        Caption(new Vector2(Size.X / 2, box.End.Y + 58 * Unit), $"{photo.Caption}, {photo.Year}", alpha, 24);
        var font = KnowledgeTheme.BodyFont;
        DrawString(font, new Vector2(0, box.End.Y + 92 * Unit), photo.Credit, HorizontalAlignment.Center, Size.X, (int)(15 * Unit), new Color(WoodStyle.Soft, 0.8f * alpha));
    }

    // Repères de l'image calculée par tableaux3d.py, scène « caveau » : 14,2 m de large, vue plongeante de 11 degrés.
    private static readonly float Tilt = Mathf.DegToRad(11);
    private static Vector2 Spot(float x, float y, float z) => new(0.5f + x / 14.2f, 0.5f - ((z - 2.35f) * MathF.Cos(Tilt) + y * MathF.Sin(Tilt)) / 14.2f * 16 / 9);

    /// <summary>La mise au tombeau : le corps descend au bout des cordes, puis le bouchon de granit ferme l'ouverture.</summary>
    private void Burial()
    {
        var f = Frame(Current());
        const float Hole = 0.62f, Beam = 5.76f;
        float down = Ease((_part - 0.35f) / 0.165f), laid = Ease((_part - 0.52f) / 0.04f), shut = Ease((_part - 0.57f) / 0.13f), come = Ease((_part - 0.54f) / 0.03f);
        void Hang(string picture, float lift, float top, float half, float alpha)
        {
            if (alpha <= 0) return;
            Vector2 On(float x, float y, float z) => f.Position + Spot(x, y, z) * f.Size;
            var tone = new Color(new Color("a9814c"), alpha);
            float wide = Math.Max(1.5f, 0.045f / 14.2f * f.Size.X);
            foreach (float side in new[] { -0.24f, 0.24f })
            {
                // De la charge à la poutre, puis de la poutre aux mains des haleurs.
                DrawLine(On(Hole + side, 0.23f, Beam + 0.02f), On(Hole + Mathf.Clamp(side, -half, half), 0, top + lift), tone, wide, true);
                DrawPolyline(new[] { On(Hole + side, 0.40f, Beam + 0.17f), On(-0.72f, 0.5f, 4.28f), On(-1.52f, 0.4f, 4.24f), On(-2.22f, 0.6f, 4.26f), On(-2.5f, 0.6f, 3.7f) }, tone, wide, true);
            }
            DrawTextureRect(Load(picture), new Rect2(f.Position - new Vector2(0, (Spot(0, 0, 0) - Spot(0, 0, lift)).Y * f.Size.Y), f.Size), false, new Color(1, 1, 1, alpha));
        }
        Hang("caveau_corps", 2.95f * (1 - down) + 0.02f * MathF.Sin((float)_clock * 1.3f) * (1 - down), 1.9f, 0.2f, 1 - laid);
        Hang("caveau_bouchon", 1.35f * (1 - shut), 3.55f, 0.5f, come);
        Caption(f.Position + Spot(3.5f, 0, 2.55f) * f.Size + new Vector2(150 * Unit, 0), "L'ouverture : un mètre de large", Ease((_part - 0.21f) / 0.04f) * (1 - Ease((_part - 0.35f) / 0.04f)), 23);
        Caption(f.Position + Spot(3.5f, 0, 2.55f) * f.Size + new Vector2(150 * Unit, 0), "Le bouchon : 3,5 tonnes de granit", Ease((_part - 0.57f) / 0.04f), 23);
    }

    public override void _Draw()
    {
        if (_name.Length == 0) return;
        var views = Views;
        int k = Current();
        // Fondu d'une vue à la suivante.
        float into = k == 0 ? 1 : Ease((_part - views[k].Start) / 0.04f);
        if (into < 1) Paint(k - 1, 1);
        Paint(k, into);
        switch (_name)
        {
            case "colonnade": Dust(new Color(1, 0.9f, 0.7f)); break;
            case "serdab" when k == 2: Dust(new Color(1, 0.86f, 0.62f)); break;
            case "graffiti": Writing(); break;
            case "caveau": Burial(); break;
            case "socle": Signs(); break;
            case "suite": Names(); break;
            case "sarcophage" when k == 1: Entomb("kheops/sarcophage_"); break;
            case "cercueil" when k == 0: Caption(new Vector2(Size.X / 2, 150 * Unit), "Dans la pyramide rouge, deux kilomètres au nord", Ease((_part - 0.06f) / 0.05f), 26); break;
            case "cercueil" or "cercueil_rouge" when k == 1: Entomb("rhomboidale/cercueil_"); break;
            case "tombeau_khephren": Entomb("khephren/tombeau_", 0.6f); break;
            case "belzoni" when _part > 0.80f: Diptych("chambre1820", "inscription", Ease((_part - 0.80f) / 0.04f)); break;
            case "temple_granit": Dust(new Color(1, 0.93f, 0.80f)); break;
            case "mariette" when k == 1: Caption(new Vector2(Size.X / 2, 150 * Unit), "Le temple de la vallée, 1860", Ease((_part - 0.26f) / 0.05f), 26); break;
            case "voute" or "troncs" or "chambre_khephren" or "antichambre" or "porte_haute" or "sol_arrache" when !IsPhoto(views[k]): Dust(new Color(1, 0.86f, 0.62f)); break;
            case "vent": Wind(); break;
            case "porte_ouest" when Views[k].Picture == "rhomboidale/troncs": Caption(new Vector2(Size.X / 2, 150 * Unit), "Abdel Salam Hussein, 1946-1949", Ease((_part - 0.17f) / 0.05f), 26); break;
            case "porte_ouest" when Views[k].Picture == "rhomboidale/porte_ouest": Caption(new Vector2(Size.X / 2, 150 * Unit), "Ahmed Fakhry, 1951-1955", Ease((_part - 0.65f) / 0.05f), 26); break;
            case "suite_rhomboidale": NamesFromBent(); break;
            case "suite_rouge": NamesFromRed(); break;
            case "chauves_souris": Bats(); break;
            case "hyene" when k == views.Length - 1: Eyes(); break;
            case "galerie": Dust(new Color(1, 0.86f, 0.62f)); break;
            case "marques": RedMarks(); break;
            case "barque" when k == 1: Caption(new Vector2(Size.X / 2, 150 * Unit), "La barque de Khéops, 43 mètres de long", Ease((_part - 0.62f) / 0.05f), 28); break;
            case "papyrus" when k == 0: Caption(new Vector2(Size.X / 2, 150 * Unit), "Ouadi el-Jarf, au bord de la mer Rouge", Ease((_part - 0.17f) / 0.05f), 28); break;
            case "papyrus": Fragments(); break;
            case "suite_kheops" or "suite_khephren": ThreeKings(); break;
            case "echafaudages": Years(); break;
        }
    }

    /// <summary>Deux photographies côte à côte : la gravure et ce que l'on voit au même endroit aujourd'hui.</summary>
    private void Diptych(string left, string right, float alpha)
    {
        if (StoryPhotos.Find(left) is not { } a || StoryPhotos.Find(right) is not { } b) return;
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(new Color("1d130c"), alpha));
        foreach (var (photo, x) in new[] { (a, 0.07f), (b, 0.52f) })
        {
            var box = new Rect2(new Vector2(Size.X * x, 120 * Unit), new Vector2(Size.X * 0.41f, Size.Y - 430 * Unit));
            StoryPhotos.Print(this, photo, box, alpha, new Vector2(0.5f, 0.5f), 1, Unit);
            Caption(new Vector2(box.GetCenter().X, box.End.Y + 58 * Unit), photo.Year == "2006" ? "La même chambre, en 2006" : "La chambre, dessinée vers 1820", alpha, 22);
            DrawString(KnowledgeTheme.BodyFont, new Vector2(box.Position.X, box.End.Y + 92 * Unit), photo.Credit, HorizontalAlignment.Center, box.Size.X, (int)(14 * Unit), new Color(WoodStyle.Soft, 0.8f * alpha));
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
