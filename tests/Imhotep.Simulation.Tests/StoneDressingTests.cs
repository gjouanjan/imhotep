using Imhotep.Simulation.MiniGames;
using Xunit;

namespace Imhotep.Simulation.Tests;

public class StoneDressingTests
{
    /// <summary>Un joueur appliqué : le ciseau sur la zone la plus haute, coup dosé, puis le polissoir partout.</summary>
    private static StoneDressing PlayWell(DressingLevel level, uint seed, out float seconds)
    {
        var g = new StoneDressing(level, seed);
        seconds = 0;
        for (int n = 0; n < 160; n++)
        {
            float best = 0, bx = 0, by = 0;
            for (int y = 5; y < StoneDressing.Height; y += 8)
                for (int x = 5; x < StoneDressing.Width; x += 8)
                    if (g.MeanAt(x, y, 10) is var m && m > best) (best, bx, by) = (m, x, y);
            if (best < 1.1f) break;
            bool edge = Math.Min(Math.Min(bx, StoneDressing.Width - bx), Math.Min(by, StoneDressing.Height - by)) < StoneDressing.EdgeBand + 1;
            g.Strike(DressingTool.Chisel, bx, by, Math.Min(edge ? level.EdgeStrength * 0.9f : 1f, (best - 0.35f) / 2.6f));
            seconds += 0.7f;
        }
        for (int pass = 0; pass < 2; pass++)
            for (int y = 4; y < StoneDressing.Height; y += 11)
                for (int x = 4; x < StoneDressing.Width; x += 11) { g.Polish(x, y, 0.2f); seconds += 0.2f; }
        return g;
    }

    [Fact]
    public void Un_travail_soigne_vaut_trois_etoiles_a_chaque_niveau_dans_le_temps()
    {
        foreach (var level in DressingLevel.All)
            for (uint seed = 1; seed <= 4; seed++)
            {
                var g = PlayWell(level, seed, out float seconds);
                Assert.True(g.Stars == 3, $"{level.Name}, graine {seed} : {g.Score}, trop creusé {g.TooDeep:P0}, {g.Strikes} coups");
                Assert.True(level.Seconds <= 0 || seconds < level.Seconds, $"{level.Name} : {seconds} s");
            }
    }

    [Fact]
    public void Frapper_au_hasard_ne_suffit_pas()
    {
        var g = new StoneDressing(DressingLevel.All[0], 5);
        Assert.Equal(0, g.Stars);
        var r = new Random(3);
        for (int n = 0; n < 200; n++) g.Strike(DressingTool.Point, r.Next(StoneDressing.Width), r.Next(StoneDressing.Height), 1f);
        Assert.Equal(0, g.Stars);
        Assert.True(g.TooDeep > 0.3f);
        Assert.True(g.Chips > 0);
    }

    [Fact]
    public void Frapper_fort_pres_du_bord_fait_sauter_l_arete()
    {
        var g = new StoneDressing(DressingLevel.All[2], 7);
        Assert.False(g.Strike(DressingTool.Chisel, 3, 40, 0.3f).Chipped);
        Assert.False(g.Strike(DressingTool.Chisel, 70, 48, 1f).Chipped);
        Assert.True(g.Strike(DressingTool.Chisel, 3, 40, 0.9f).Chipped);
        Assert.True(g.H[40 * StoneDressing.Width] < -3);
    }

    [Fact]
    public void La_regle_ne_marque_que_les_points_hauts_et_ses_controles_sont_comptes()
    {
        var g = new StoneDressing(DressingLevel.All[2], 9);
        for (int k = 0; k < 4; k++) Assert.True(g.Check());
        Assert.False(g.Check());
        for (int i = 0; i < g.H.Length; i++) Assert.Equal(g.H[i] > g.Level.Tolerance, g.Ochre[i] > 0);
    }

    [Fact]
    public void Le_polissoir_ne_descend_jamais_sous_le_plan_et_le_temps_arrete_la_partie()
    {
        var g = new StoneDressing(DressingLevel.All[2], 11);
        for (int k = 0; k < 400; k++) g.Polish(70, 48, 0.1f);
        Assert.True(g.H.Min() >= 0);
        g.Advance(200);
        Assert.True(g.Finished);
        float h = g.H[0];
        g.Strike(DressingTool.Point, 0, 0, 1);
        Assert.Equal(h, g.H[0]);
    }
}
