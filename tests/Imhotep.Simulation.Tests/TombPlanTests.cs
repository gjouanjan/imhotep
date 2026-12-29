using Imhotep.Simulation.Excavation;
using Imhotep.Simulation.Monuments;
using Xunit.Abstractions;

namespace Imhotep.Simulation.Tests;

public class TombPlanTests
{
    private readonly ITestOutputHelper _out;
    public TombPlanTests(ITestOutputHelper output) => _out = output;

    public static readonly string[] Ids = { "kv20", "kv34", "kv35", "wv22", "kv62", "kv57", "kv17", "kv7", "kv11", "kv9", "abou_simbel", "sphinx", "karnak_hypostyle", "louxor", "ramesseum" };
    public static IEnumerable<object[]> AllTombs => Ids.Select(i => new object[] { i });

    [Theory, MemberData(nameof(AllTombs))]
    public void Les_dix_tombes_sont_valides_et_respectent_les_surfaces_relevees(string id)
    {
        var def = TombDefinition.FromJson(TestData.MonumentJson(id)); // vérifie aussi chevauchements et accès
        Assert.Equal(id, def.Id);
        var plan = new TombPlan(def);
        float data = def.Rooms.Sum(r => r.Width * r.Length);
        int rooms = plan.Cells.Count(c => !c.Gate) + plan.Pillars.Count;
        _out.WriteLine($"{id} : {plan.Cells.Count} cases, grille {plan.Width} x {plan.Height}, profondeur {plan.MaxDepth:F1} m, {rooms} cases pour {data:F0} m²");
        Assert.InRange(rooms / data, 0.85f, 1.2f);
        if (def.RealArea is { } real) Assert.InRange(plan.Cells.Count / real, 0.85f, 1.2f);
    }

    [Fact]
    public void Le_tombeau_de_Toutankhamon_a_les_six_espaces_du_releve()
    {
        var plan = new TombPlan(TombDefinition.FromJson(TestData.MonumentJson("kv62")));
        Assert.Equal(new[] { "A", "B", "I", "Ia", "J", "Ja" }, plan.Definition.Rooms.Select(r => r.Id));
        // Seule la chambre funéraire est peinte.
        Assert.Equal("J", Assert.Single(plan.Definition.Rooms, r => r.Decorated).Id);
        Assert.Equal(plan.BurialRoom, plan.Cells[plan.CellAt[plan.SarcophagusCell]].Room);
    }

    [Fact]
    public void Une_tombe_incoherente_est_refusee_avec_des_messages_clairs()
    {
        string json = TestData.MonumentJson("kv62");
        var e = Assert.Throws<MonumentDefinitionException>(() => TombDefinition.FromJson(json.Replace("\"id\": \"Ia\"", "\"id\": \"B\"")));
        Assert.Contains(e.Errors, m => m.Contains("double"));
        // Deux salles sur la même porte : elles se chevauchent.
        e = Assert.Throws<MonumentDefinitionException>(() => TombDefinition.FromJson(json.Replace("\"id\": \"J\", \"nom\": \"Chambre funéraire\", \"type\": \"chambre_funeraire\", \"depuis\": \"I\", \"cote\": \"droite\"",
            "\"id\": \"J\", \"nom\": \"Chambre funéraire\", \"type\": \"chambre_funeraire\", \"depuis\": \"I\", \"cote\": \"avant\"")));
        Assert.Contains(e.Errors, m => m.Contains("chevauchent") || m.Contains("touchent"));
    }
}
