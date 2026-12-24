using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Excavation;

namespace Imhotep.Simulation.Tests;

/// <summary>Décisions propres aux tombes : la roche qui trahit et le décor laissé en dessin.</summary>
public class TombDecisionTests
{
    private static TombSimulation Start(string id, uint seed = 1234, Action<TombDefinition>? change = null)
    {
        var def = TombDefinition.FromJson(TestData.MonumentJson(id));
        change?.Invoke(def);
        var sim = new TombSimulation(new TombConfig { Tomb = def, Seed = seed });
        sim.AttachSupply();
        return sim;
    }

    private static void Until(TombSimulation sim, Func<bool> stop, int seconds = 4 * 3600)
    {
        for (int t = 0; t < seconds * 20 && !stop(); t++) sim.Step();
        Assert.True(stop(), "rien n'est arrivé");
    }

    private static int DugIn(TombSimulation sim, int room) => sim.Plan.RoomCells[room].Count(k => sim.Stage[k] != CellStage.Rock);

    [Theory, MemberData(nameof(TombPlanTests.AllTombs), MemberType = typeof(TombPlanTests))]
    public void Chaque_tombe_a_sa_roche_qui_trahit_et_dit_ce_qui_est_suppose(string id)
    {
        var def = TombDefinition.FromJson(TestData.MonumentJson(id));
        Assert.NotEmpty(def.Incidents!);
        foreach (var i in def.Incidents!)
        {
            Assert.Contains(i.Known, k => k.Certainty == "hypothese"); // aucun geste n'est connu, partout on le dit
            if (def.Facade?.Statue != null && i.OnFacade && i.Orders.All(o => o.Risk == 0))
            {
                // Le visage et la peau d'une statue : rien ne tombe, mais ce qui l'embellit coûte du temps.
                Assert.All(i.Orders.Where(o => o.Look is "barbe" or "habille"), o => Assert.True(o.HaltSeconds > 0 && o.Slowness > 1f, o.Name));
                continue;
            }
            if (def.Facade?.Hall != null && i.Orders.All(o => o.Risk == 0))
            {
                // Le décor d'une salle à colonnes : la hâte se voit sur la pierre, ou bien le soin coûte du temps.
                Assert.Contains(i.Orders, o => o.Fault != null);
                Assert.All(i.Orders.Where(o => o.Fault != null), o => Assert.True(o.HaltSeconds == 0 && o.Slowness <= 1f, o.Name));
                continue;
            }
            if (def.Facade?.Gate != null && i.Orders.All(o => o.Risk == 0))
            {
                // Une porte : ce que le roi regrettera coûte toujours moins que l'ordre le plus soigné.
                float Price(TombDefinition.RockOrderDef o) => o.HaltSeconds + 100 * o.Slowness;
                Assert.Contains(i.Orders, o => o.Fault != null);
                Assert.All(i.Orders.Where(o => o.Fault != null), o => Assert.True(Price(o) < i.Orders.Where(x => x.Fault == null).Max(Price), o.Name));
                continue;
            }
            Assert.True(i.Orders.Count >= 3);
            if (i.Decor)
            {
                Assert.Contains(i.Orders, o => o.Fault != null); // aller vite se voit
                Assert.All(i.Orders, o => Assert.True(o.Fault != null || o.HaltSeconds > 0 || o.Slowness > 1f, $"{id}, {o.Name} : bien faire a un prix"));
                continue;
            }
            if (i.Aim)
            {
                // Un temple : la visée la plus droite coûte du temps, la plus rapide écarte l'axe.
                if (i.Orders.Any(o => o.Drift > 0)) Assert.Equal(i.Orders.OrderBy(o => o.Drift), i.Orders.OrderByDescending(o => o.HaltSeconds));
                continue;
            }
            // Aucun ordre ne domine les autres : le plus sûr coûte toujours quelque chose.
            var safest = i.Orders.MinBy(o => o.Risk)!;
            Assert.True(safest.HaltSeconds > 0 || safest.Slowness > 1.5f || safest.Plaster > 0, i.Room);
        }
    }

    [Fact]
    public void Le_front_s_arrete_dans_la_salle_jusqu_a_l_ordre_et_le_reste_continue()
    {
        var sim = Start("kv17");
        Until(sim, () => sim.RockWaiting >= 0);
        int room = sim.IncidentRoom(0);
        int before = -1, baskets = sim.DumpedBaskets;
        for (int t = 0; t < 40 * 20; t++)
        {
            sim.Step();
            if (t == 15 * 20) before = DugIn(sim, room); // les coups déjà portés s'achèvent
        }
        Assert.Equal(before, DugIn(sim, room));
        Assert.True(sim.DumpedBaskets > baskets);
        Assert.Contains(sim.Blockers(), b => b.Contains("ton ordre"));
        Assert.True(sim.OrderRock(1)); // au petit ciseau : rien ne s'arrête
        Assert.False(sim.OrderRock(0));
        Until(sim, () => DugIn(sim, room) > before, 60);
    }

    [Fact]
    public void Sans_ordre_le_contremaitre_tranche_a_la_fin_du_delai()
    {
        var sim = Start("kv62");
        Until(sim, () => sim.RockWaiting >= 0);
        var def = sim.Config.Tomb.Incidents![0];
        long found = sim.Tick;
        Until(sim, () => sim.RockWaiting < 0, 200);
        Assert.InRange((sim.Tick - found) / 20f, def.DelaySeconds - 1, def.DelaySeconds + 1);
        Assert.True(def.Orders[sim.OrderOf(0)].Foreman);
        Assert.Contains(sim.Supply!.News, n => n.Title == "Le contremaître a tranché");
        Assert.True(sim.Propped(sim.IncidentRoom(0)));
        Until(sim, () => sim.RoomDone(sim.IncidentRoom(0)));
        Assert.False(sim.Propped(sim.IncidentRoom(0)));
    }

    [Fact]
    public void Un_plafond_qui_tombe_blesse_bouche_la_salle_et_reste_au_bilan()
    {
        var sim = Start("kv17", change: d => { d.Incidents!.RemoveAt(1); d.Incidents[0].Orders[2].Risk = 1f; });
        Until(sim, () => sim.RockWaiting >= 0);
        sim.OrderRock(2);
        int room = sim.IncidentRoom(0);
        Until(sim, () => sim.RockOf(0) == RockState.Collapsed);
        var fall = sim.Register[^1];
        Assert.Equal(TombEventKind.RockFell, fall.Kind);
        Assert.InRange(fall.B, 1, 4);
        Assert.Equal(fall.B, sim.Wounded);
        Assert.True(sim.RoomRubble(room) >= 6);
        Until(sim, () => sim.Wounded == 0, 130);
        Until(sim, () => sim.IsComplete);
        Assert.All(sim.Rubble, r => Assert.Equal(0, r));
        var end = Judgement.Of(sim)!;
        Assert.Equal((1, fall.B), (end.RockFalls, end.Hurt));
        Assert.Contains("la roche s'est abattue", end.Speech());
        Assert.Contains("1 plafond tombé", end.Summary);
    }

    [Fact]
    public void Un_ordre_en_platre_attend_que_le_depot_en_ait()
    {
        var sim = Start("kv11");
        Until(sim, () => sim.RockWaiting >= 0);
        var wall = sim.Config.Tomb.Incidents![0].Orders[0];
        while (sim.CanAfford(wall)) wall.Plaster += 10;
        Assert.False(sim.OrderRock(0));
        wall.Plaster = 10;
        float before = sim.Plaster;
        Assert.True(sim.OrderRock(0));
        Assert.Equal(before - 10, sim.Plaster);
    }

    [Fact]
    public void Un_decor_laisse_en_dessin_fait_gagner_du_temps_et_le_roi_le_voit()
    {
        var painted = Start("wv22");
        var sketched = Start("wv22");
        int rooms = 0;
        for (int r = 0; r < sketched.Config.Tomb.Rooms.Count; r++) if (sketched.Sketch(r, true)) rooms++;
        Assert.Equal(sketched.Config.Tomb.Rooms.Count(r => r.Decorated && !r.SketchOnly), rooms);
        int burial = sketched.Plan.BurialRoom;
        Assert.True(sketched.Sketch(burial, false)); // on peut changer d'avis
        Assert.True(sketched.Sketch(burial, true));
        Until(painted, () => painted.IsComplete);
        Until(sketched, () => sketched.IsComplete);
        Assert.True(sketched.GameSeconds < painted.GameSeconds);
        Assert.DoesNotContain(CellStage.Painted, sketched.Stage);
        Assert.False(sketched.Sketch(burial, false));
        Assert.Equal(rooms, Judgement.Of(sketched)!.Sketched);
        Assert.Contains("dessin rouge", Judgement.Of(sketched)!.Speech());
        Assert.DoesNotContain("dessin rouge", Judgement.Of(painted)!.Speech());
    }

    [Fact]
    public void Une_partie_rechargee_garde_ses_ordres_ses_blesses_et_ses_esquisses()
    {
        var sim = Start("kv17", change: d => d.Incidents![0].Orders[2].Risk = 1f);
        sim.Sketch(sim.Plan.BurialRoom, true);
        Until(sim, () => sim.RockWaiting >= 0);
        var waiting = TombSave.Deserialize(TombSave.Serialize(sim));
        Assert.Equal((sim.RockWaiting, sim.ForemanDecidesIn), (waiting.RockWaiting, waiting.ForemanDecidesIn));
        sim.OrderRock(2);
        Until(sim, () => sim.Wounded > 0);
        var copy = TombSave.Deserialize(TombSave.Serialize(sim));
        Assert.Equal((sim.Wounded, sim.SketchedRooms, sim.Register.Count), (copy.Wounded, copy.SketchedRooms, copy.Register.Count));
        for (int t = 0; t < 4000; t++) { sim.Step(); copy.Step(); }
        Assert.Equal(TombSave.StateHash(sim), TombSave.StateHash(copy));
    }

    [Fact]
    public void Le_sort_depend_de_la_partie_et_non_du_moment()
    {
        // Même graine, même ordre donné plus tard : le plafond tombe ou tient de la même façon.
        foreach (uint seed in new uint[] { 1, 2, 3, 4, 5, 6 })
        {
            RockState End(int wait)
            {
                var sim = Start("kv62", seed);
                Until(sim, () => sim.RockWaiting >= 0);
                for (int t = 0; t < wait * 20; t++) sim.Step();
                sim.OrderRock(2);
                Until(sim, () => sim.RoomReached(sim.IncidentRoom(0), CellStage.Cut));
                return sim.RockOf(0);
            }
            Assert.Equal(End(0), End(30));
        }
    }

    /// <summary>Donne le premier ordre venu à la roche, et s'arrête à la question du décor.</summary>
    private static int UntilDecor(TombSimulation sim)
    {
        bool Asked() => sim.RockWaiting is var i and >= 0 && sim.Config.Tomb.Incidents![i].Decor;
        Until(sim, () => { if (sim.RockWaiting >= 0 && !Asked()) sim.OrderRock(1); return Asked(); });
        return sim.RockWaiting;
    }

    [Theory, InlineData("kv34"), InlineData("kv35"), InlineData("wv22"), InlineData("kv62"), InlineData("kv57"), InlineData("kv17"), InlineData("kv7"), InlineData("kv11"), InlineData("kv9")]
    public void Le_decor_arrete_les_peintres_de_sa_salle_jusqu_a_l_ordre(string id)
    {
        var sim = Start(id);
        int i = UntilDecor(sim), room = sim.IncidentRoom(i);
        int Painted() => sim.Plan.RoomCells[room].Count(k => sim.Stage[k] == CellStage.Painted);
        // Les gestes commencés s'achèvent ; aucun autre mur de la salle ne se peint avant l'ordre.
        var closed = sim.Plan.RoomCells[room].Where(k => sim.Stage[k] != CellStage.Painted && sim.ReservedBy[k] < 0).ToList();
        Assert.True(closed.Count > 0, $"{id} : {Painted()} murs peints sur {sim.Plan.RoomCells[room].Count}, tous les autres commencés");
        while (sim.RockWaiting == i)
        {
            Assert.DoesNotContain(closed, k => sim.Stage[k] == CellStage.Painted);
            if (sim.ForemanDecidesIn < 1) break;
            sim.Step();
        }
        int hasty = sim.Config.Tomb.Incidents![i].Orders.FindLastIndex(o => o.Fault != null);
        Assert.True(sim.OrderRock(hasty));
        Until(sim, () => sim.IsComplete);
        var end = Judgement.Of(sim)!;
        Assert.Equal(sim.Config.Tomb.Incidents[i].Orders[hasty].Fault, end.WallFaults);
        Assert.Contains(end.WallFaults, end.Speech());
        Assert.Equal(end, Judgement.Of(TombSave.Deserialize(TombSave.Serialize(sim))));
    }

    [Fact]
    public void Sans_repos_le_calendrier_ralentit_puis_la_fatigue_mange_le_gain()
    {
        var (steady, pushed) = (Start("kv17"), Start("kv17"));
        pushed.NoRest = true;
        for (int t = 0; t < 200 * 20; t++) { steady.Step(); pushed.Step(); }
        Assert.InRange(pushed.Supply!.Days / steady.Supply!.Days, 0.79, 0.9);
        Assert.Equal(steady.DugCells, pushed.DugCells); // la roche ne cède pas plus vite : ce sont les jours qui comptent
        var order = pushed.Config.Tomb.Incidents![0].Orders[2];
        Assert.True(pushed.RiskOf(order) > steady.RiskOf(order));
        Until(pushed, () => pushed.Fatigue >= 1f);
        Assert.Equal(1f, pushed.DayCost);
        Assert.Contains(pushed.Supply.News, n => n.Title == "L'équipe n'en peut plus");
        var copy = TombSave.Deserialize(TombSave.Serialize(pushed));
        Assert.Equal((true, 1f), (copy.NoRest, copy.Fatigue));
        pushed.NoRest = false;
        Until(pushed, () => pushed.Fatigue <= 0f);
    }

    [Fact]
    public void Un_geste_s_apprend_en_l_ordonnant_et_coute_moins_dans_la_tombe_suivante()
    {
        var lore = TombLore.FromJson(File.ReadAllText(Path.Combine(TestData.RepoRoot, "game", "data", "savoirs_tombes.json")));
        var first = Start("kv34");
        Until(first, () => first.RockWaiting >= 0);
        Assert.Empty(first.Learnt);
        first.OrderRock(0);
        Assert.Equal(new[] { "etais" }, first.Learnt);
        var next = Start("kv35");
        next.Inherit(lore.Where(k => first.Learnt.Contains(k.Id)));
        var (props, chisel) = (next.Config.Tomb.Incidents![0].Orders[0], next.Config.Tomb.Incidents[0].Orders[1]);
        Assert.True(next.Knows(props));
        Assert.True(next.HaltOf(props) < props.HaltSeconds);
        Assert.Equal(chisel.Slowness, next.SlownessOf(chisel));
        next.Step();
        next.Inherit(lore); // trop tard : le chantier a commencé
        Assert.Single(TombSave.Deserialize(TombSave.Serialize(next)).Lore);
        // Tout geste cité par une tombe existe, et tout geste du fichier s'apprend quelque part.
        var cited = TombPlanTests.AllTombs.SelectMany(t => TombDefinition.FromJson(TestData.MonumentJson((string)((object[])t)[0])).Incidents!).SelectMany(i => i.Orders).Select(o => o.Teaches).OfType<string>().Distinct();
        Assert.Equal(lore.Select(k => k.Id).Order(), cited.Order());
    }

    [Fact]
    public void Un_fichier_incoherent_est_refuse()
    {
        string json = TestData.MonumentJson("kv62");
        Assert.Throws<Monuments.MonumentDefinitionException>(() => TombDefinition.FromJson(json.Replace("\"salle\": \"I\"", "\"salle\": \"Z\"")));
        Assert.Throws<Monuments.MonumentDefinitionException>(() => TombDefinition.FromJson(json.Replace("\"contremaitre\": true", "\"contremaitre\": false")));
    }
}
