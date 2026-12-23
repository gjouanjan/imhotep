using Godot;
using Imhotep.Simulation.Core;

namespace Imhotep.Game;

/// <summary>
/// La paroi que la taille du plateau laisse derrière la base (« terrain.entaille ») : dix mètres à l'angle nord-ouest, de moins en
/// moins vers l'est et le sud. Le sol qui la touche en haut est le plateau d'origine. Dessinée une fois, sous les figurants.
/// </summary>
public partial class RockTerrace : Node2D
{
    /// <summary>Hauteur à l'angle : dix mètres, une assise de 3,187 m faisant 25 pixels.</summary>
    private const float Corner = 10f / 3.187f * 25f;
    private static readonly Color Lit = new(1.14f, 1.2f, 1.3f), Shade = new(0.80f, 0.78f, 0.84f);

    private readonly List<(Vector2 From, Vector2 To, float High, float Next, bool Lit, int Key)> _panels = new();
    private Texture2D[] _rock = null!;

    /// <summary>Longueurs, en cases, de la paroi du nord et de celle de l'ouest depuis l'angle (x, y).</summary>
    public void Init(int x, int y, int east, int south)
    {
        (Name, ZIndex, UseParentMaterial, TextureRepeat, TextureFilter) = ("Paroi", -5, true, TextureRepeatEnum.Enabled, TextureFilterEnum.LinearWithMipmaps);
        _rock = Enumerable.Range(0, 3).Select(k => GD.Load<Texture2D>($"res://assets/interieur/roche_{k}.png")).ToArray();
        // Un quart de case à la fois : le haut suit les cassures de la roche.
        void Side(int length, bool lit, Func<float, Vector2> at)
        {
            float High(int k) => k == 0 ? Corner : k >= length * 4 ? 0 : Corner * MathF.Pow(1 - k / (length * 4f), 0.8f) * (0.86f + 0.2f * Fate.Of(0, k / 2, lit ? 1u : 2u));
            for (int k = 0; k < length * 4; k++) _panels.Add((Iso.ToScreen(at(k / 4f).X, at(k / 4f).Y), Iso.ToScreen(at((k + 1) / 4f).X, at((k + 1) / 4f).Y), High(k), High(k + 1), lit, k));
        }
        Side(east, true, t => new Vector2(x + 1 + t, y + 1));
        Side(south, false, t => new Vector2(x + 1, y + 1 + t));
    }

    public override void _Draw()
    {
        foreach (var (a, b, h0, h1, lit, key) in _panels)
        {
            Vector2 up0 = a - new Vector2(0, h0), up1 = b - new Vector2(0, h1);
            float u = key % 4 / 4f;
            var ink = lit ? Lit : Shade;
            var foot = ink.Darkened(0.18f);
            if (h0 + h1 > 1) DrawPolygon(new[] { a, b, up1, up0 }, new[] { foot, foot, ink, ink },
                new[] { new Vector2(u, 1), new Vector2(u + 0.25f, 1), new Vector2(u + 0.25f, 1 - h1 / 192f * 1.5f), new Vector2(u, 1 - h0 / 192f * 1.5f) }, _rock[key / 4 % 3]);
            // L'arête du plateau prend le soleil ; le pied reste dans l'ombre et la poussière.
            DrawLine(up0, up1, new Color(1f, 0.93f, 0.76f, 0.75f), 3, true);
            DrawLine(a, b, new Color(0.35f, 0.22f, 0.12f, 0.35f), 4, true);
        }
    }
}
