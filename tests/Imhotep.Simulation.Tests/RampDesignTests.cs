using Imhotep.Simulation.Decisions;

namespace Imhotep.Simulation.Tests;

public class RampDesignTests
{
    private const float Block = 5.007f;
    private static readonly int[] Runs = { 2, 3, 4 };
    private static RampDesign Ramp(int run, int width = 4, int courses = 19) => new(run, width, courses, Block);

    [Fact]
    public void Une_rampe_douce_demande_moins_de_haleurs_mais_plus_de_remblai()
    {
        for (int i = 1; i < Runs.Length; i++)
        {
            RampDesign steep = Ramp(Runs[i - 1]), gentle = Ramp(Runs[i]);
            Assert.True(gentle.Haulers(2.7f, true) < steep.Haulers(2.7f, true));
            Assert.True(gentle.FillCells > steep.FillCells);
            Assert.True(gentle.LengthMeters > steep.LengthMeters);
        }
    }

    [Fact]
    public void Mouiller_le_sable_epargne_des_bras_mais_laisse_filer_le_traineau()
    {
        var ramp = Ramp(3);
        Assert.True(ramp.Haulers(2.7f, true) < ramp.Haulers(2.7f, false));
        Assert.True(ramp.RunsAway(true));
        Assert.False(ramp.RunsAway(false));
        Assert.False(Ramp(4).RunsAway(true));
    }

    [Fact]
    public void Le_remblai_suit_le_volume_d_un_coin_de_pente_constante()
    {
        var ramp = Ramp(3);
        float height = ramp.Courses * RampDesign.CourseRatio * Block;
        float wedge = height * ramp.LengthMeters / 2 * ramp.Width * Block;
        Assert.InRange(ramp.FillCubicMeters / wedge, 1f, 1f + 1.01f / ramp.Courses); // les marches dépassent la pente
        Assert.Equal(ramp.FillCells, 2 * Ramp(3, 2).FillCells);
    }

    [Fact]
    public void Deux_voies_seulement_sur_la_rampe_large()
    {
        Assert.False(Ramp(3, 2).Wide);
        Assert.True(Ramp(3, 4).Wide);
    }
}
