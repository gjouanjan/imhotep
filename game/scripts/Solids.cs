using Godot;

namespace Imhotep.Game;

/// <summary>
/// Volumes simples du monde moderne (immeubles, cars, passerelles, garde-corps), sans image : des faces de couleur réunies en
/// bandes de profondeur. Des milliers d'immeubles ne coûtent que quelques dizaines de dessins, triés avec les visiteurs.
/// Positions en cases, hauteurs en mètres ; le soleil vient de la gauche, comme pour le monument.
/// </summary>
public partial class Solids : Node2D
{
    private const float Band = 32, Chunk = 1200;

    private sealed class Part { public readonly List<Vector2> Points = new(); public readonly List<Color> Colors = new(); public readonly List<int> Index = new(); }
    private readonly Dictionary<(int, int), List<(float Depth, Part Part)>> _bands = new();
    private Part _now = new();
    private readonly float _meter;

    /// <summary>Met au sol un point de la grille ; une tombe y ajoute sa profondeur.</summary>
    public Func<float, float, Vector2> Ground { get; init; } = Iso.ToScreen;

    /// <summary>Rang de dessin d'un point : son ordonnée à l'écran, sauf au fond d'une tombe où tout suit la règle des personnages.</summary>
    public Func<float, float, float>? Rank { get; init; }

    public Solids()
    {
        YSortEnabled = true;
        _meter = Iso.PxPerMeter ?? 7.84f;
    }

    /// <summary>Commence un objet : tout ce qui suit se dessine à la profondeur de ce point.</summary>
    public Solids At(float x, float y)
    {
        float depth = Rank?.Invoke(x, y) ?? Ground(x, y).Y;
        var key = (Mathf.FloorToInt(depth / Band), Mathf.FloorToInt(Ground(x, y).X / Chunk));
        if (!_bands.TryGetValue(key, out var list)) _bands[key] = list = new();
        list.Add((depth, _now = new Part()));
        return this;
    }

    public Vector2 Point(float x, float y, float z) => Ground(x, y) - new Vector2(0, z * _meter);

    public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color top, Color? low = null)
    {
        int n = _now.Points.Count;
        _now.Points.AddRange(new[] { a, b, c, d });
        _now.Colors.AddRange(new[] { top, top, low ?? top, low ?? top });
        _now.Index.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
    }

    /// <summary>Boîte posée en (x, y), de « wide » sur « deep » cases, entre deux hauteurs.</summary>
    public void Box(float x, float y, float wide, float deep, float z0, float z1, Color color, Color? roof = null)
    {
        Color sun = color, shade = color.Darkened(0.34f), top = roof ?? color.Lightened(0.16f);
        float x1 = x + wide, y1 = y + deep;
        South(x, x1, y1, z0, z1, sun);
        East(x1, y, y1, z0, z1, shade);
        Quad(Point(x, y, z1), Point(x1, y, z1), Point(x1, y1, z1), Point(x, y1, z1), top);
    }

    /// <summary>Pan de mur tourné vers le sud, au soleil.</summary>
    public void South(float x0, float x1, float y, float z0, float z1, Color c) => Quad(Point(x0, y, z1), Point(x1, y, z1), Point(x1, y, z0), Point(x0, y, z0), c, c.Darkened(0.06f));

    /// <summary>Pan de mur tourné vers l'est, à l'ombre.</summary>
    public void East(float x, float y0, float y1, float z0, float z1, Color c) => Quad(Point(x, y1, z1), Point(x, y0, z1), Point(x, y0, z0), Point(x, y1, z0), c, c.Darkened(0.08f));

    /// <summary>
    /// Une ruine de blocs : la hauteur restante de chaque case de « step » mètres, en assises. Seules les faces découvertes sont dessinées.
    /// </summary>
    public void Ruin(float x, float y, float wide, float deep, float step, Func<float, float, float> high, Color stone, float course = 1.1f)
    {
        int nx = Mathf.CeilToInt(wide / step), ny = Mathf.CeilToInt(deep / step);
        var h = new float[nx + 1, ny + 1];
        for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++) h[i, j] = Math.Max(0, MathF.Round(high((i + 0.5f) / nx, (j + 0.5f) / ny) / course) * course);
        for (int j = 0; j < ny; j++)
            for (int i = 0; i < nx; i++)
            {
                if (h[i, j] <= 0) continue;
                float a = x + i * step, b = y + j * step, top = h[i, j];
                Color Tone(int k) => stone.Lightened((Hash(i * 7 + k * 3, j * 5 + k) % 100) / 100f * 0.13f).Darkened((Hash(i + k, j) % 100) / 100f * 0.07f);
                At(a + step / 2, b + step / 2);
                for (float z = h[i, j + 1]; z < top - 0.01f; z += course) { South(a, a + step, b + step, z, z + course, Tone((int)(z * 3))); South(a, a + step, b + step, z, z + 0.07f, stone.Darkened(0.35f)); }
                for (float z = h[i + 1, j]; z < top - 0.01f; z += course) { East(a + step, b, b + step, z, z + course, Tone((int)(z * 3) + 1).Darkened(0.32f)); East(a + step, b, b + step, z, z + 0.07f, stone.Darkened(0.55f)); }
                Quad(Point(a, b, top), Point(a + step, b, top), Point(a + step, b + step, top), Point(a, b + step, top), Tone(9).Lightened(0.12f));
            }
    }

    /// <summary>Fût rond, coupole ou minaret, d'un rayon à l'autre.</summary>
    public void Round(float x, float y, float r0, float r1, float z0, float z1, Color c, bool cap = true)
    {
        const int n = 14;
        Vector2 On(int k, float r, float z) => Point(x + r * Mathf.Cos(k * Mathf.Tau / n), y + r * Mathf.Sin(k * Mathf.Tau / n), z);
        for (int k = 0; k < n; k++)
        {
            float a = (k + 0.5f) * Mathf.Tau / n, facing = Mathf.Cos(a) + Mathf.Sin(a);
            if (facing < -0.2f) continue;
            float light = 0.62f + 0.38f * Mathf.Clamp(0.5f + 0.5f * (Mathf.Sin(a) - 0.75f * Mathf.Cos(a)), 0, 1);
            var tone = new Color(c.R * light, c.G * light, c.B * light);
            Quad(On(k, r1, z1), On(k + 1, r1, z1), On(k + 1, r0, z0), On(k, r0, z0), tone);
        }
        if (cap && r1 > 0.05f) for (int k = 0; k < n; k += 2) Quad(On(k, r1, z1), On(k + 1, r1, z1), On(k + 2, r1, z1), Point(x, y, z1), c.Lightened(0.14f));
    }

    /// <summary>À appeler une fois tout posé.</summary>
    public void Build()
    {
        foreach (var ((_, _), list) in _bands)
        {
            list.Sort((a, b) => a.Depth.CompareTo(b.Depth));
            var origin = new Vector2(0, list[list.Count / 2].Depth);
            var points = new List<Vector2>();
            var colors = new List<Color>();
            var index = new List<int>();
            foreach (var (_, p) in list)
            {
                int n = points.Count;
                points.AddRange(p.Points.Select(v => v - origin));
                colors.AddRange(p.Colors);
                index.AddRange(p.Index.Select(i => i + n));
            }
            if (points.Count == 0) continue;
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = points.ToArray();
            arrays[(int)Mesh.ArrayType.Color] = colors.ToArray();
            arrays[(int)Mesh.ArrayType.Index] = index.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            AddChild(new MeshInstance2D { Mesh = mesh, Position = origin });
            Loading.Pulse();
        }
        _bands.Clear();
    }

    // ------------------------------------------------------------------ objets d'aujourd'hui

    private static uint Hash(int a, int b) => (uint)(a * 668265263 + b * 374761393) * 2246822519u >> 7;
    /// <summary>Cases pour un mètre : 0,1 autour d'une pyramide, 1 dans une tombe ou un temple.</summary>
    private float M => _meter > 40 ? 1 : 0.1f;

    private static readonly Color[] Plasters = { new("cdb48c"), new("b98d68"), new("c7a679"), new("a87657"), new("d8c7a4"), new("bfa58a"), new("b5835f"), new("d3b592") };

    /// <summary>Immeuble du Caire : ossature de béton, brique ou enduit sable, fenêtres, linge et citernes sur le toit.</summary>
    public void Building(float x, float y, float wide, float deep, int floors, int seed)
    {
        uint h = Hash(seed, floors);
        var wall = Plasters[h % Plasters.Length];
        float top = floors * 3.1f;
        At(x + wide / 2, y + deep / 2);
        Box(x, y, wide, deep, 0, top, wall, wall.Lerp(new Color("8f8474"), 0.45f));
        Color glass = new("3f4a52"), pane = new("2e353c"), slab = wall.Lightened(0.14f);
        int across = Math.Max(2, Mathf.RoundToInt(wide / M / 3.6f)), along = Math.Max(2, Mathf.RoundToInt(deep / M / 3.6f));
        for (int f = 0; f < floors; f++)
        {
            float z = f * 3.1f + 0.9f;
            for (int k = 0; k < across; k++) if (Hash(seed + k, f) % 7 != 0) { float a = x + wide * (k + 0.28f) / across; South(a, a + wide * 0.44f / across, y + deep, z, z + 1.4f, glass); }
            for (int k = 0; k < along; k++) if (Hash(seed - k, f) % 7 != 0) { float a = y + deep * (k + 0.28f) / along; East(x + wide, a, a + deep * 0.44f / along, z, z + 1.4f, pane); }
            if (f > 0) { South(x, x + wide, y + deep, f * 3.1f - 0.15f, f * 3.1f + 0.12f, slab); East(x + wide, y, y + deep, f * 3.1f - 0.15f, f * 3.1f + 0.12f, slab.Darkened(0.34f)); }
        }
        // Le toit : cage d'escalier, citerne.
        Box(x + wide * 0.15f, y + deep * 0.15f, wide * 0.3f, deep * 0.3f, top, top + 2.4f, wall);
        if (h % 3 != 0) Box(x + wide * 0.62f, y + deep * 0.3f, 1.8f * M, 1.8f * M, top, top + 1.9f, new Color(h % 2 == 0 ? "d9dde0" : "5f7f97"));
    }

    /// <summary>Car de tourisme, rangé le long de l'axe x (sinon y).</summary>
    public void Bus(float x, float y, bool alongX, Color band)
    {
        float wide = (alongX ? 11.5f : 2.6f) * M, deep = (alongX ? 2.6f : 11.5f) * M;
        At(x + wide / 2, y + deep / 2);
        Box(x, y, wide, deep, 0.15f, 0.55f, new Color("2a2a2c"));
        Box(x, y, wide, deep, 0.45f, 3.3f, new Color("eceae4"));
        South(x, x + wide, y + deep, 0.5f, 1.2f, band); East(x + wide, y, y + deep, 0.5f, 1.2f, band.Darkened(0.3f));
        South(x + wide * 0.03f, x + wide * 0.97f, y + deep, 1.6f, 2.7f, new Color("33424d")); East(x + wide, y + deep * 0.03f, y + deep * 0.97f, 1.6f, 2.7f, new Color("263139"));
    }

    public void Car(float x, float y, bool alongX, Color paint)
    {
        float wide = (alongX ? 4.3f : 1.8f) * M, deep = (alongX ? 1.8f : 4.3f) * M;
        At(x + wide / 2, y + deep / 2);
        Box(x, y, wide, deep, 0.2f, 0.85f, paint);
        var (cx, cy, cw, cd) = alongX ? (x + wide * 0.22f, y + deep * 0.08f, wide * 0.52f, deep * 0.84f) : (x + wide * 0.08f, y + deep * 0.22f, wide * 0.84f, deep * 0.52f);
        Box(cx, cy, cw, cd, 0.85f, 1.45f, new Color("33424d"), paint);
    }

    /// <summary>Guérite des gardiens ou kiosque : murs clairs et toit débordant.</summary>
    public void Booth(float x, float y, float wide, float deep, float tall, Color wall, Color roof)
    {
        At(x + wide / 2, y + deep / 2);
        Box(x, y, wide, deep, 0, tall, wall);
        South(x + wide * 0.2f, x + wide * 0.8f, y + deep, tall * 0.4f, tall * 0.8f, new Color("3a434a"));
        float o = 0.35f * M;
        Box(x - o, y - o, wide + 2 * o, deep + 2 * o, tall, tall + 0.22f, roof);
    }

    /// <summary>Toile d'ombrage sur quatre poteaux.</summary>
    public void Awning(float x, float y, float wide, float deep, float tall, Color cloth)
    {
        At(x + wide / 2, y + deep / 2);
        foreach (var (a, b) in new[] { (0f, 0f), (1f, 0f), (0f, 1f), (1f, 1f) }) Post(x + a * wide, y + b * deep, 0, tall, 0.09f, new Color("6b5a48"));
        Box(x, y, wide, deep, tall, tall + 0.12f, cloth);
    }

    public void Post(float x, float y, float z0, float z1, float thick, Color c) => Box(x - thick * M / 2, y - thick * M / 2, thick * M, thick * M, z0, z1, c);

    /// <summary>Barrière basse : poteaux et corde, d'un point à l'autre.</summary>
    public void Rope(float x0, float y0, float x1, float y1, float step, Color post, Color rope)
    {
        float length = new Vector2(x1 - x0, y1 - y0).Length();
        int n = Math.Max(1, Mathf.RoundToInt(length / step));
        for (int k = 0; k <= n; k++)
        {
            float x = Mathf.Lerp(x0, x1, k / (float)n), y = Mathf.Lerp(y0, y1, k / (float)n);
            At(x, y);
            Post(x, y, 0, 1.0f, 0.07f, post);
            if (k == n) break;
            float nx = Mathf.Lerp(x0, x1, (k + 1) / (float)n), ny = Mathf.Lerp(y0, y1, (k + 1) / (float)n), mx = (x + nx) / 2, my = (y + ny) / 2;
            foreach (var (ax, ay, az, bx, by, bz) in new[] { (x, y, 0.95f, mx, my, 0.72f), (mx, my, 0.72f, nx, ny, 0.95f) })
                Quad(Point(ax, ay, az), Point(bx, by, bz), Point(bx, by, bz - 0.05f), Point(ax, ay, az - 0.05f), rope);
        }
    }

    /// <summary>Projecteur du son et lumière, couché au sol.</summary>
    public void Spotlight(float x, float y)
    {
        At(x, y);
        Box(x - 0.3f * M, y - 0.2f * M, 0.6f * M, 0.4f * M, 0, 0.5f, new Color("3b3d40"));
        South(x - 0.22f * M, x + 0.22f * M, y + 0.2f * M, 0.1f, 0.42f, new Color("cfd8dc"));
    }

    /// <summary>Panneau d'information incliné, sur deux pieds.</summary>
    public void Panel(float x, float y)
    {
        At(x, y);
        Post(x - 0.4f * M, y, 0, 0.9f, 0.08f, new Color("4d4a45")); Post(x + 0.4f * M, y, 0, 0.9f, 0.08f, new Color("4d4a45"));
        Box(x - 0.6f * M, y, 1.2f * M, 0.08f * M, 0.8f, 1.6f, new Color("e8dfc8"));
        South(x - 0.5f * M, x + 0.5f * M, y + 0.081f * M, 1.15f, 1.5f, new Color("8a6a43"));
        South(x - 0.5f * M, x + 0.2f * M, y + 0.081f * M, 0.95f, 1.05f, new Color("6b5644"));
    }
}
