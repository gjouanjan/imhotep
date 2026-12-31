using Godot;
using Imhotep.Simulation.World;

namespace Imhotep.Game;

/// <summary>
/// Quartiers autour du chantier, d'après data/abords : chaque genre a sa façon de bâtir et ses habitants. Les maisons et tout ce
/// qui ne bouge pas partent dans <see cref="ScenicBatch"/> ; seuls les passants, les bêtes et les fumées restent des nœuds.
/// </summary>
public partial class Scenery
{
    private Surroundings? _around;
    private ScenicBatch _still = null!;

    private void Still(string name, float x, float y, bool flip = false, float grow = 1f) => _still.Add(name, Iso.ToScreen(x, y), SizeOf(name) * grow, flip);

    /// <summary>Tirage reproductible entre 0 et 1.</summary>
    private static float Roll(float x, float y, int salt) => Hash((int)(x * 23) + salt * 7919, (int)(y * 23) + salt * 104729) % 1009 / 1009f;

    private void Districts()
    {
        if (_around == null) return;
        foreach (var p in _around.Places)
        {
            for (int y = p.Y0; y <= p.Y1; y++) for (int x = p.X0; x <= p.X1; x++) _taken.Add((x, y));
            switch (p.District.Kind)
            {
                case "maisons": Houses(p); break;
                case "baraquements": Barracks(p); break;
                case "boulangeries": Bakeries(p); break;
                case "ateliers": Workshops(p); break;
                case "enclos": Pen(p); break;
                case "briqueterie": Brickyard(p); break;
                case "necropole": Necropolis(p); break;
                case "palmeraie": Grove(p); break;
                case "troupeau": Herd(p); break;
                case "halte": Halt(p); break;
                case "port": Harbour(p); break;
                case "champs": Harvesters(p); break;
            }
        }
        var c = new Vector2(_sim.Plan.TileX0 + _sim.Plan.TileW / 2f, _sim.Plan.TileY0 + _sim.Plan.TileD / 2f);
        foreach (var n in _around.Neighbours)
        {
            var at = c + new Vector2(n.X, n.Y);
            float half = n.BaseMeters / 20f + 1;
            for (float y = at.Y - half; y < at.Y + half; y++) for (float x = at.X - half; x < at.X + half; x++) _taken.Add((Mathf.FloorToInt(x), Mathf.FloorToInt(y)));
            NeighbourPyramid.Add(n, at, _still, _still);
        }
    }

    private static readonly string[] Passers = { "ouvrier_walk", "porteur_carry", "porteur_eau_walk", "ouvrier_walk", "ane_pack_walk" };

    /// <summary>Passants d'un quartier : ils suivent les rues, qui se croisent à angle droit.</summary>
    private void Passer(int k, params (float x, float y)[] path)
    {
        string walk = Passers[(int)(Hash(k * 13 + (int)path[0].x, (int)path[0].y * 7) % (uint)Passers.Length)];
        Walker(walk, walk == "porteur_carry" ? "porteur_stand" : walk.StartsWith("ouvrier") ? "ouvrier_idle" : walk, 1.15f, walk.StartsWith("ane") ? 0 : 2.5f, -1, path);
    }

    /// <summary>Maisons dos à dos par deux rangées, puis une rue ; une venelle toutes les cinq maisons.</summary>
    private void Houses(Surroundings.Placed p)
    {
        bool town = p.District.Variant == "ville";
        float lot = town ? 0.74f : 0.56f, street = town ? 0.62f : 0.55f, block = 2 * lot + street, lane = 5 * lot + street * 0.8f;
        float x1 = p.X1 + 1, y1 = p.Y1 + 1;
        int rows = Mathf.FloorToInt((y1 - p.Y0) / block), cols = Mathf.CeilToInt((x1 - p.X0) / lane);
        for (int r = 0; r < rows; r++)
            for (int side = 0; side < 2; side++)
                for (int c = 0; c < cols; c++)
                    for (int i = 0; i < 5; i++)
                    {
                        if (r == rows / 2 && c == cols / 2 - 1 && rows > 1) continue; // la place du marché
                        float x = p.X0 + c * lane + (i + 0.5f) * lot, y = p.Y0 + r * block + (side + 0.5f) * lot;
                        if (x > x1 - lot / 2 || !p.Covers(x, y)) continue;
                        float n = Roll(x, y, 1);
                        if (n > p.District.Density) { Yard(x, y); continue; }
                        float kind = Roll(x, y, 2);
                        string name = kind < (town ? 0.62f : 0.16f) ? $"house_lvl2_2x2_idle{1 + (int)(Roll(x, y, 3) * 2.99f)}"
                            : kind < (town ? 0.70f : 0.17f) ? $"house_lvl3_2x2_idle{1 + (int)(Roll(x, y, 3) * 1.99f)}" : $"house_lvl1_1x1_idle{1 + (int)(Roll(x, y, 3) * 3.99f)}";
                        if (Roll(x, y, 13) < (town ? 0.42f : 0.24f)) name = "bible_" + Homes[(int)(Roll(x, y, 14) * (Homes.Length - 0.01f))];
                        Still(name, x + (Roll(x, y, 4) - 0.5f) * 0.1f, y + (Roll(x, y, 5) - 0.5f) * 0.1f, Roll(x, y, 6) < 0.5f);
                    }
        if (rows > 1 && cols > 1) Market(p.X0 + (cols / 2 - 1) * lane + 2.5f * lot, p.Y0 + rows / 2 * block + lot, lot / 0.74f);
        for (int r = 0; r + 1 < rows; r++)
        {
            float a = p.Y0 + (r + 1) * block - street / 2, b = a + block;
            float west = p.X0 + 0.2f, east = x1 - 0.3f, mid = p.X0 + lane * Math.Max(1, cols / 2) - street * 0.4f;
            Passer(r, (west, a), (mid, a), (mid, b), (west, b));
            Passer(r + 40, (east, b), (mid + 0.12f, b), (mid + 0.12f, a), (east, a));
            Passer(r + 80, (mid - 1.5f, a + 0.08f), (west + 0.4f, a + 0.08f), (east - 0.8f, a + 0.08f));
            Passer(r + 120, (east - 0.5f, a - 0.08f), (mid + 0.8f, a - 0.08f), (west + 1.4f, a - 0.08f));
            // Ceux qui sont chez eux : devant les portes, hors du passage.
            for (float x = west + 0.5f + Roll(r, west, 15) * 0.6f; x < east; x += 0.9f + Roll(x, a, 16) * 1.3f) if (p.Covers(x, a)) Dweller(x, a - 0.2f);
            if (r % 2 == 0) Animate(Roll(r, west, 7) < 0.5f ? "duo_chat_se" : "boulanger_knead_se", west + 1.1f, a - 0.12f, 3f);
            if (r % 3 == 1) Animate("oie_walk_se", mid + 1.2f, a + 0.05f, 4f);
        }
    }

    /// <summary>Maisons de brique de l'Ancien Empire ; une en chantier, une à l'abandon de temps en temps.</summary>
    private static readonly string[] Homes =
    {
        "maison_une_piece", "maison_escalier", "maison_galerie", "maison_silo", "maison_une_piece", "maison_escalier", "maisons_jumelles", "maison_contremaitre", "maison_silo", "silos_enclos",
        "hutte_roseaux", "maison_chantier", "maison_galerie", "maison_ruine",
    };

    private static readonly string[] Dwellers = { "porteuse_jarre", "mere", "fillette", "garcon", "ancien", "potier", "mere", "poissonnier" };

    /// <summary>Un habitant arrêté : femme, enfant, ancien, artisan, tourné comme le veut le tirage.</summary>
    private void Dweller(float x, float y) => Still($"bible_{Dwellers[(int)(Roll(x, y, 17) * (Dwellers.Length - 0.01f))]}_{1 + (int)(Roll(x, y, 18) * 2.99f)}", x, y, Roll(x, y, 19) < 0.5f);

    /// <summary>Le marché : une halle de nattes, des étals de part et d'autre, et ceux qui viennent troquer.</summary>
    private void Market(float x, float y, float room)
    {
        void Stall(string name, float dx, float dy) => Still("bible_" + name, x + dx * room, y + dy * room);
        Stall("marche_couvert", -0.1f, -0.1f);
        // Deux rangs d'étals devant la halle, une allée au milieu ; derrière, les réserves des marchands.
        Stall("etal_poissonnier", -1.05f, -0.42f); Stall("marche_grain", -1.1f, 0.12f); Stall("etal_poterie", -1.6f, -0.15f); Stall("pesee_grain", -1.55f, 0.4f);
        Stall("echoppe", 0.82f, -0.4f); Stall("etal_poterie", 1.35f, -0.45f); Stall("etal_poissonnier", 0.95f, 0.15f); Stall("marche_grain", 1.5f, 0.1f);
        Stall("vannerie", -0.75f, 0.62f); Stall("jarres_eau", 0.62f, 0.66f); Stall("jarres_ratelier", -0.55f, -0.62f); Stall("amphores_paire", 0.5f, -0.6f); Stall("natte_tressage", 1.2f, 0.6f);
        Stall("poissonnier_1", -0.86f, -0.2f); Stall("porteuse_jarre_1", -0.78f, 0.36f); Stall("mere_1", 0.42f, 0.5f); Stall("fillette_2", 0.5f, 0.52f); Stall("ancien_1", -0.12f, 0.6f); Stall("potier_2", 1.05f, -0.28f);
        Stall("garcon_3", 0.18f, 0.72f); Stall("mere_3", 1.3f, 0.34f); Stall("porteuse_jarre_3", -1.38f, 0.22f); Stall("ancien_3", 0.72f, -0.1f);
        Animate("duo_chat_se", x - 0.5f * room, y + 0.42f * room, 3f); Animate("scribe_count_se", x + 0.6f * room, y + 0.42f * room, 3f); Animate("duo_chat_se", x + 1.18f * room, y - 0.12f * room, 3f, true);
        Walker("paysan_stand", "paysan_stand", 0, 0, 1, (x + 0.05f, y + 0.5f * room)); Walker("paysan_stand", "paysan_stand", 0, 0, 0, (x - 1.32f * room, y + 0.02f));
        Walker("ane_pack_walk", "ane_pack_walk", 0, 0, 1, (x + 0.28f, y + 0.62f * room)); Walker("ane_pack_walk", "ane_pack_walk", 0, 0, 1, (x - 1.2f * room, y + 0.62f * room));
        Walker("brasseuse_stand", "brasseuse_stand", 0, 0, 0, (x - 0.3f, y + 0.55f * room)); Walker("brasseuse_stand", "brasseuse_stand", 0, 0, 1, (x + 1.15f * room, y + 0.36f * room));
        Walker("porteur_carry", "porteur_unload", 1f, 3f, -1, (x - 1.7f * room, y + 0.76f * room), (x + 1.7f * room, y + 0.76f * room));
    }

    /// <summary>Ce qu'on trouve dans une cour de village : le four, la meule, le métier à tisser, les bêtes, le puits.</summary>
    private static readonly string[] Yards =
    {
        "four_pain", "mouture_grain", "tissage", "vannerie", "jarres_eau", "enclos_chevres", "canards", "metier_tisser", "puits_abrite", "treille_repas",
        "salaison", "blanchisserie", "four_a_pain", "grenier_silo", "menuiserie", "ruches", "medecin", "pesee_grain", "four_poterie", "scribe_abri",
        "puits_margelle", "potager_porteur", "puits_margelle", "potager_porteur", "four_faience_rond",
    };

    /// <summary>Cour ou jardin entre deux maisons.</summary>
    private void Yard(float x, float y)
    {
        if (Roll(x, y, 11) < 0.62f) { Still("bible_" + Yards[(int)(Roll(x, y, 12) * (Yards.Length - 0.01f))], x, y); return; }
        float n = Roll(x, y, 8);
        if (n > 0.8f) { Still("bible_sycomore", x, y, n > 0.9f); return; }
        if (n < 0.35f) Still($"palm_{(n < 0.15f ? "small" : "medium")}_f0{1 + (int)(Roll(x, y, 9) * 2.99f)}", x, y);
        else if (n < 0.5f) Still("stock_beer_1x1_lvl3", x, y);
        else if (n < 0.62f) Still("stock_grain_1x1_lvl2", x, y);
        else if (n < 0.7f) Animate("chevre_graze_se", x, y, 4f);
        else if (n < 0.8f) Still($"acacia_f0{1 + (int)(Roll(x, y, 9) * 2.99f)}", x, y);
    }

    /// <summary>Longs dortoirs parallèles, gardés à leurs portes.</summary>
    private void Barracks(Surroundings.Placed p)
    {
        const float w = 2.3f, d = 3.4f, gap = 0.7f;
        int cols = Mathf.FloorToInt((p.X1 + 1 - p.X0 + gap) / (w + gap)), rows = Mathf.FloorToInt((p.Y1 + 1 - p.Y0 + gap) / (d + gap));
        for (int r = 0; r < rows; r++)
        {
            float street = p.Y0 + (r + 1) * (d + gap) - gap / 2;
            for (int c = 0; c < cols; c++)
            {
                float x = p.X0 + c * (w + gap) + w / 2;
                Still("baraquement", x, p.Y0 + r * (d + gap) + d / 2);
                if ((c + r) % 3 == 0) Walker("garde_stand", "garde_stand", 0, 0, 0, (x + w / 2 + 0.2f, street));
                if ((c + r) % 3 == 1) Animate("ouvrier_eat_se", x + w / 2 + 0.3f, street - 0.7f, 4f);
            }
            float end = p.X0 + cols * (w + gap) - gap;
            for (int k = 0; k < 3; k++) Passer(r * 3 + k, (p.X0 + k * 2.1f, street - 0.1f + k * 0.1f), (end - k, street - 0.1f + k * 0.1f));
        }
    }

    private void Smoke(float x, float y) { Animate("fx_smoke", x, y, 5f, lift: 0); }

    /// <summary>Fours, brasseries et silos en rangs, piles de moules à pain, fumées.</summary>
    private void Bakeries(Surroundings.Placed p)
    {
        int n = 0;
        for (float y = p.Y0 + 0.7f; y < p.Y1 + 0.7f; y += 1.25f)
        {
            for (float x = p.X0 + 0.7f; x < p.X1 + 0.6f; x += 0.98f, n++)
            {
                string kind = (n % 15) switch
                {
                    3 => "bible_four_a_pain", 6 => "bible_brasserie", 7 => "bible_grenier_silo", 9 => "bible_mouture_grain", 13 => "bible_four_pain", 14 => "bible_treille_repas",
                    _ => (n % 5) switch { 0 or 3 => "bakery_2x2_active", 1 => "brewery_2x2_active", 2 => "granary_2x2_idle", _ => "kitchen_2x2_active" },
                };
                Still(kind, x, y, n % 2 == 1);
                float side = Roll(x, y, 1);
                if (kind is "bakery_2x2_active" or "brewery_2x2_active" && side < 0.6f) Smoke(x - 0.1f, y - 0.15f);
                if (side < 0.45f) Still("stock_breadmould_1x1_lvl3", x + 0.5f, y + 0.28f);
                else if (side < 0.6f) Still("stock_grain_1x1_lvl3", x + 0.5f, y + 0.25f);
                else if (side < 0.8f) { Still("bible_jarres_ratelier", x + 0.45f, y + 0.2f); Still(side < 0.7f ? "bible_pains_panier" : "bible_meule", x + 0.52f, y + 0.32f); }
                else Still("stock_beer_1x1_lvl4", x + 0.5f, y + 0.25f);
                if (n % 5 == 0) Animate("boulanger_oven_se", x + 0.05f, y + 0.42f, 5f);
                if (n % 5 == 1) Walker("brasseuse_stand", "brasseuse_stand", 0, 0, 1, (x + 0.1f, y + 0.36f));
                if (n % 5 == 3) Animate("boulanger_knead_se", x + 0.1f, y + 0.42f, 5f);
            }
            Passer(n, (p.X0 + 0.2f, y + 0.62f), (p.X1 + 0.6f, y + 0.62f));
        }
    }

    private void Workshops(Surroundings.Placed p)
    {
        int n = (int)Hash(p.X0, p.Y0) % 3;
        for (float y = p.Y0 + 1f; y < p.Y1 + 0.7f; y += 1.75f)
        {
            for (float x = p.X0 + 1f; x < p.X1 + 0.7f; x += 1.6f, n++)
            {
                (string house, string man, string stock) = (n % 9) switch
                {
                    4 => ("bible_atelier_vases_pierre", "tailleur_chisel_se", "stock_limestone_1x1_lvl2"),
                    5 => ("bible_poterie_quartier", "porteur_load_se", "stock_beer_1x1_lvl3"),
                    6 => ("bible_greniers_silos", "scribe_count_se", "stock_grain_1x1_lvl4"),
                    7 => ("bible_sciage_pierre", "tailleur_chisel_se", "stock_limestone_1x1_lvl4"),
                    8 => ("bible_boulangerie_poterie", "boulanger_knead_se", "stock_breadmould_1x1_lvl3"),
                    0 => ("storehouse_3x3_idle", "scribe_count_se", "stock_grain_1x1_lvl4"),
                    1 => ("carpentry_2x2_active", "charpentier_saw_se", "stock_cedar_1x1_lvl3"),
                    2 => ("stone_workshop_2x2_active", "tailleur_chisel_se", "stock_limestone_1x1_lvl3"),
                    _ => ("granary_2x2_idle", "porteur_load_se", "stock_grain_1x1_lvl3"),
                };
                Still(house, x, y);
                Animate(man, x + 0.15f, y + 0.6f, 6f);
                Still(stock, x + 0.75f, y + 0.3f);
                string[] corner = { "bible_menuiserie", "stock_rope_1x1_lvl3", "bible_vannerie", "bible_atelier_faience", "stock_beer_1x1_lvl2", "bible_metier_tisser", "bible_four_potier", "bible_soufflage_creuset", "bible_pesee_ciseaux", "bible_coulee_cuivre", "bible_four_faience_rond" };
                Still(corner[n % corner.Length], x - 0.6f, y + 0.6f);
                Still(n % 2 == 0 ? "bible_madriers" : "bible_rondins", x + 0.95f, y + 0.62f);
            }
            Passer(n, (p.X0 + 0.2f, y + 0.9f), (p.X1 + 0.7f, y + 0.9f));
        }
    }

    /// <summary>Mur de brique autour d'un rectangle, ouvert au milieu du côté sud.</summary>
    private void Wall(float x0, float y0, float x1, float y1)
    {
        for (float x = x0 + 0.5f; x < x1; x++)
        {
            Still("mur_brique", x, y0);
            if (Math.Abs(x - (x0 + x1) / 2) > 0.6f) Still("mur_brique", x, y1);
        }
        for (float y = y0 + 0.5f; y < y1; y++) { Still("mur_brique", x0, y, true); Still("mur_brique", x1, y, true); }
    }

    private void Pen(Surroundings.Placed p)
    {
        float x0 = p.X0 + 0.5f, y0 = p.Y0 + 0.5f, x1 = p.X1 + 0.5f, y1 = p.Y1 + 0.5f;
        Wall(x0, y0, x1, y1);
        for (float y = y0 + 0.6f; y < y1 - 0.3f; y += 0.62f)
            for (float x = x0 + 0.6f; x < x1 - 0.3f; x += 0.62f)
            {
                float n = Roll(x, y, 1), dx = (Roll(x, y, 2) - 0.5f) * 0.4f, dy = (Roll(x, y, 3) - 0.5f) * 0.4f;
                if (n < 0.34f) Still($"boeuf_stand_{(n < 0.12f ? "s" : n < 0.24f ? "se" : "e")}_0", x + dx, y + dy, Roll(x, y, 4) < 0.5f);
                else if (n < 0.48f) Animate(n < 0.41f ? "chevre_graze_se" : "mouton_graze_se", x + dx, y + dy, 4f, Roll(x, y, 4) < 0.5f);
            }
        Still("rest_shelter_2x2_idle", x1 - 1.1f, y0 + 0.9f);
        Walker("paysan_stand", "paysan_stand", 0, 0, 1, ((x0 + x1) / 2 + 0.5f, y1 + 0.2f));
        Walker("chien_trot", "chien_sit", 2f, 5f, 1, (x0 + 1, y1 + 0.35f), (x1 - 1, y1 + 0.35f));
    }

    /// <summary>Briques qui sèchent en longues files, mouleurs au travail, porteurs vers la ville.</summary>
    private void Brickyard(Surroundings.Placed p)
    {
        float mx = (p.X0 + p.X1 + 1) / 2f, my = (p.Y0 + p.Y1 + 1) / 2f;   // le moule, le bassin à limon et les briques rangées
        Still("bible_briques_batiment", mx - 0.45f, my); Still("bible_briqueterie", mx + 0.55f, my + 0.05f);
        for (float y = p.Y0 + 0.5f; y < p.Y1 + 0.8f; y += 0.8f)
            for (float x = p.X0 + 0.4f; x < p.X1 + 0.8f; x += 0.42f)
            {
                if (!p.Covers(x, y)) continue;
                float n = Roll(x, y, 1);
                if (Math.Abs(x - mx) < 1 && Math.Abs(y - my) < 0.75f) continue;
                if (n < 0.03f) { Still("bible_traineau_briques", x, y); continue; }
                if (n < 0.62f) Still($"stock_mudbrick_1x1_lvl{1 + (int)(n * 6.4f)}", x, y);
                else if (n < 0.68f) Animate("ouvrier_mortar_se", x, y, 6f);
                else if (n < 0.72f) Animate("porteur_load_se", x, y, 5f);
                else if (n < 0.75f) Animate("excavateur_dig_se", x, y, 6f);
            }
        for (int k = 0; k < 3; k++)
        {
            float y = p.Y0 + 0.9f + k * 1.6f;
            Walker("porteur_carry", "porteur_unload", 1.1f, 2f, -1, (p.X0 + 0.4f + k, y), (p.X1 + 0.6f, y));
        }
        Still("rest_shelter_2x2_idle", p.X1 + 0.3f, p.Y0 + 0.2f);
    }

    private void Necropolis(Surroundings.Placed p)
    {
        bool stone = p.District.Variant == "pierre";
        // Longueur nord-sud ; la brique archaïque est plus vaste et moins bien alignée que la pierre de Gizeh.
        float w = stone ? 1.1f : 1.5f, d = stone ? 2.4f : 3.2f, gx = stone ? 0.75f : 1.15f, gy = stone ? 0.8f : 0.95f;
        int k = 0;
        for (float y = p.Y0 + d / 2; y + d / 2 <= p.Y1 + 1; y += d + gy)
            for (float x = p.X0 + w / 2 + 0.2f; x + w / 2 <= p.X1 + 1; x += w + gx, k++)
            {
                float n = Roll(x, y, 1);
                if (n > p.District.Density) { if (stone && n > 0.92f) Still("bible_chapelle_fausse_porte", x, y); else if (n > 0.93f) Still($"scrub_f0{1 + k % 3}", x, y); continue; }
                float jitter = stone ? 0 : 0.35f, grow = stone ? 1 : 0.62f + 0.38f * Roll(x, y, 4);
                float mx = x + (Roll(x, y, 2) - 0.5f) * jitter, my = y + (Roll(x, y, 3) - 0.5f) * jitter;
                bool unfinished = stone && Roll(x, y, 5) < 0.4f;
                Still(!stone ? "mastaba_brique" : unfinished ? "mastaba_pierre_noyau" : "mastaba_pierre", mx, my, false, grow);
                if (unfinished && k % 3 == 0) { Animate("tailleur_chisel_se", mx + w / 2 + 0.2f, my + 0.4f, 7f); Still("stock_limestone_1x1_lvl3", mx + w / 2 + 0.25f, my - 0.3f); }
                else if (k % 7 == 2) Walker("pretre_stand", "pretre_stand", 0, 0, 7, (mx + w / 2 + 0.22f, my + 0.35f));
            }
        // Un cortège d'offrandes passe entre les tombes, un garde veille.
        float path = p.Y0 + d + gy / 2;
        for (int i = 0; i < 3; i++) Walker(i == 0 ? "ane_pack_walk" : "porteur_carry", i == 0 ? "ane_pack_walk" : "porteur_stand", 0.9f, 3f, -1, (p.X0 + i * 0.35f, path), (p.X1 - 1 + i * 0.35f, path));
        Walker("garde_stand", "garde_stand", 0, 0, 0, (p.X0 + (p.X1 - p.X0) / 2f, p.Y1 + 0.9f));
    }

    private void Grove(Surroundings.Placed p)
    {
        for (float y = p.Y0 + 0.3f; y < p.Y1 + 1; y += 0.62f)
            for (float x = p.X0 + 0.3f; x < p.X1 + 1; x += 0.62f)
            {
                if (!p.Covers(x, y)) continue;
                float n = Roll(x, y, 1), ox = (Roll(x, y, 2) - 0.5f) * 0.5f, oy = (Roll(x, y, 3) - 0.5f) * 0.5f;
                int v = 1 + (int)(Roll(x, y, 4) * 2.99f);
                bool flip = Roll(x, y, 5) < 0.5f;
                if (n < 0.30f) Still($"palm_{(n < 0.08f ? "small" : n < 0.20f ? "medium" : "large")}_f0{v}", x + ox, y + oy, flip);
                else if (n < 0.36f) Still("bible_palmier_dattier", x + ox, y + oy, flip);
                else if (n < 0.40f) Still(v == 1 ? "bible_palmier_doum" : $"doum_f0{v}", x + ox, y + oy, flip);
                else if (n < 0.415f) Still("bible_sycomore", x + ox, y + oy, flip);
                else if (n < 0.44f) Still($"tamarisk_f0{v}", x + ox, y + oy, flip);
                else if (n < 0.455f) Animate("mouton_graze_se", x + ox, y + oy, 4f, flip);
            }
        Still("house_lvl1_1x1_idle2", p.X0 + 1.2f, p.Y1 + 0.3f);
        Still("bible_rucher", p.X0 + 2.3f, p.Y1 + 0.5f); Still("bible_puits_abrite", p.X0 + 0.3f, p.Y1 + 0.6f);
        Walker("paysan_stand", "paysan_stand", 0, 0, 1, (p.X0 + 1.5f, p.Y1 + 0.6f));
        Walker("porteur_eau_walk", "porteur_eau_pour", 1.1f, 3f, -1, (p.X0 + 0.5f, p.Y0 + p.District.Depth / 2f), (p.X1 + 0.5f, p.Y0 + p.District.Depth / 2f));
    }

    private void Herd(Surroundings.Placed p)
    {
        for (int k = 0; k < 16; k++)
        {
            float x = p.X0 + p.District.Width * (0.25f + 0.5f * Roll(k, p.X0, 1)), y = p.Y0 + p.District.Depth * (0.25f + 0.5f * Roll(k, p.Y0, 2));
            Animate(k % 3 == 0 ? "mouton_graze_se" : "chevre_graze_se", x, y, 4f, k % 2 == 0);
        }
        float cx = p.X0 + p.District.Width / 2f, cy = p.Y0 + p.District.Depth / 2f;
        Walker("paysan_stand", "paysan_stand", 0, 0, 1, (cx - 1.2f, cy + 1.6f));
        Walker("chien_trot", "chien_sit", 2.2f, 4f, 1, (cx - 2.4f, cy - 1.8f), (cx + 2.4f, cy - 1.8f), (cx + 2.4f, cy + 1.9f), (cx - 2.4f, cy + 1.9f));
        Still("bible_acacia_nilotica", cx - 1.5f, cy + 1.2f); Still("bible_abri_attente", cx + 1.6f, cy + 1.7f);
        for (int k = 0; k < p.District.Width * p.District.Depth / 5; k++)
        {
            float x = p.X0 + p.District.Width * Roll(k, 3, 3), y = p.Y0 + p.District.Depth * Roll(k, 5, 4), n = Roll(k, 7, 5);
            Still(n < 0.6f ? $"scrub_f0{1 + k % 3}" : n < 0.8f ? $"tamarisk_f0{1 + k % 3}" : $"acacia_f0{1 + k % 3}", x, y, k % 2 == 0);
        }
    }

    /// <summary>Caravane au repos : ânes, ballots, tentes et feux.</summary>
    private void Halt(Surroundings.Placed p)
    {
        for (float y = p.Y0 + 1; y < p.Y1; y += 2.2f)
            for (float x = p.X0 + 1; x < p.X1; x += 2.2f)
            {
                float n = Roll(x, y, 1);
                Still(n < 0.3f ? "physician_tent_2x2_idle" : n < 0.6f ? "rest_shelter_2x2_idle" : n < 0.85f ? "bible_abri_attente" : "bible_puits_abrite", x, y);
                Still("bible_outre_jarre", x - 0.45f, y + 0.55f);
                Animate(n < 0.5f ? "duo_chat_se" : "ouvrier_eat_se", x + 0.55f, y + 0.5f, 3f);
                if (n < 0.6f) Animate("fx_campfire", x + 0.75f, y + 0.3f, 8f);
                Still(n < 0.5f ? "stock_grain_1x1_lvl3" : "stock_rope_1x1_lvl3", x - 0.6f, y + 0.4f);
                for (int k = 0; k < 3; k++) Still("ane_pack_walk_" + (k % 2 == 0 ? "se" : "e") + "_0", x + 0.2f + k * 0.28f, y + 1.05f, k == 1);
            }
        // Un convoi va et vient entre la halte et le désert.
        for (int k = 0; k < 5; k++) Walker("ane_pack_walk", "ane_pack_walk", 1f, 0f, -1, (p.X0 - 6 + k * 0.4f, p.Y0 - 0.6f), (p.X1 + k * 0.4f, p.Y0 - 0.6f));
    }

    private static readonly string[] Moored = { "boat_cargo_sail_ne", "boat_skiff_se", "bible_voilier_charge", "boat_cargo_rowing_ne", "bible_chaland_betail", "bible_barque_roseaux", "bible_chaland_pierres", "bible_rameurs_ne", "bible_radeau_so", "bible_voile_so" };
    private static readonly string[] Shore = { "sechoir_poissons", "chantier_naval_2", "scribe_quai", "abri_filets", "fabrique_barque_roseaux", "cargaison", "etal_poissonnier" };

    /// <summary>Appontements, barques amarrées, marchandises et portefaix. Le quartier touche la rive ouest ou la rive est du Nil.</summary>
    private void Harbour(Surroundings.Placed p)
    {
        bool west = p.X1 < _sim.Site.NileX0;
        float bank = west ? _sim.Site.NileX0 : p.X0, toWater = west ? 1 : -1;
        int k = 0;
        for (int y = p.Y0; y <= p.Y1; y++) _taken.Add((west ? _sim.Site.NileX0 : p.X0 - 1, y)); // pas de papyrus devant les barques
        for (float y = p.Y0 + 0.8f; y < p.Y1 + 0.6f; y += 1.9f, k++)
        {
            Still("landing_stage_3x2_active", bank + toWater * 0.15f, y);
            string boat = Moored[(k + p.Y0) % Moored.Length];
            Still(boat, bank + toWater * 1.05f, y + 0.55f, boat.EndsWith("_se"));
            Still(k % 2 == 0 ? "stock_grain_1x1_lvl4" : "stock_beer_1x1_lvl4", bank - toWater * 0.7f, y + 0.2f);
            Still(k % 2 == 0 ? "stock_cedar_1x1_lvl3" : "stock_rope_1x1_lvl3", bank - toWater * 1.1f, y - 0.3f);
            if (k % 2 == 1) Still("storehouse_3x3_idle", bank - toWater * 2f, y + 0.5f);
            else Still("bible_" + Shore[(k / 2 + p.Y0) % Shore.Length], bank - toWater * 1.7f, y + 0.4f);
            Walker("batelier_stand", "batelier_stand", 0, 0, 1, (bank - toWater * 0.35f, y + 0.45f));
            Walker("porteur_carry", k % 2 == 0 ? "porteur_load" : "porteur_unload", 1f, 2.4f, -1, (bank - toWater * 0.4f, y + 0.7f), (bank - toWater * 2.2f, y + 0.95f));
            if (k % 2 == 0) Animate("scribe_count_se", bank - toWater * 1.2f, y + 0.4f, 3f);
        }
    }

    private void Harvesters(Surroundings.Placed p)
    {
        for (float y = p.Y0 + 0.6f; y < p.Y1 + 1; y += 2.4f) Ploughman(p.X0 + 0.3f, p.X1 + 0.6f, y);
    }

    /// <summary>Un bouvier et ses bœufs font des allers-retours dans leur parcelle.</summary>
    private void Ploughman(float x0, float x1, float y)
    {
        Walker("boeuf_pull", "boeuf_pull", 0.7f, 0f, -1, (x0, y), (x1, y));
        Walker("ouvrier_walk", "ouvrier_walk", 0.7f, 0f, -1, (x0 - 0.3f, y), (x1 - 0.3f, y));
    }

    /// <summary>Champs des deux rives : laboureurs, glaneurs, et un village de paysans tous les quelques arpents.</summary>
    private void Fields()
    {
        int first = _strollers.Count, still = _loops.Count;
        FieldHands();
        for (int k = first; k < _strollers.Count; k++) _hands.Add((_strollers[k].Sprite, _strollers[k].Walk == SpriteBank.Clip("paysan_stand")));
        for (int k = still; k < _loops.Count; k++) _hands.Add((_loops[k].Sprite, true));
    }

    /// <summary>Gens des champs ; vrai pour ceux qui restent toute la saison sèche, faux pour l'attelage, qui ne sort qu'aux semailles.</summary>
    private readonly List<(Sprite2D Sprite, bool Always)> _hands = new();
    private Crops.Work? _work;

    private void Hands()
    {
        var work = Crops.At(_sim.Date);
        if (work == _work) return;
        _work = work;
        foreach (var (s, always) in _hands) s.SelfModulate = (always ? work != Crops.Work.Flood : work is Crops.Work.Sowing) ? Colors.White : Colors.Transparent;
    }

    private void FieldHands()
    {
        if (_around == null) return;
        int n0 = _sim.Site.NileX0;
        for (int side = 0; side < 2; side++)
        {
            int width = side == 0 ? _around.Cultivated.West : _around.Cultivated.East;
            for (int y = _sim.Site.PortY - 34; y < _sim.Site.EntryY + 48; y += 7)
            {
                if (side == 0 && Math.Abs(y - _sim.Site.PortY) < 14) continue;
                float near = side == 0 ? n0 - 1.2f : n0 + 11.2f, far = side == 0 ? n0 - width + 1f : n0 + 9f + width - 1f;
                bool Clear(float x, float yy) => _around.At(Mathf.FloorToInt(x), Mathf.FloorToInt(yy)) == null && _sim.Grid.InBounds(Mathf.FloorToInt(x), Mathf.FloorToInt(yy));
                float row = y + 1.5f + Roll(y, side, 1) * 3;
                if (!Clear(near, row) || !Clear(far, row)) continue;
                if (Roll(y, side, 2) < 0.6f) Ploughman(Math.Min(near, far), Math.Max(near, far), row);
                for (int k = 0; k < 4; k++)
                {
                    float x = Mathf.Lerp(near, far, Roll(k, y, 3)), yy = y + 0.6f + Roll(k, y, 4) * 5;
                    if (!Clear(x, yy)) continue;
                    if (k % 2 == 0) Walker("paysan_stand", "paysan_stand", 0, 0, k == 0 ? 1 : 0, (x, yy)); else Animate("excavateur_dig_se", x, yy, 5f, Roll(k, y, 5) < 0.5f);
                }
            }
        }
    }

    /// <summary>Jardin de l'enclos, prêtres de l'avant-cour et porteurs d'offrandes de la chaussée.</summary>
    private void LowerTemple()
    {
        if (_sim.Site.LowerEnclosure is not { } e || _sim.Site.Causeway is not { } c || _sim.Site.Forecourt is not { } f) return;
        float axis = c.Y + 0.5f;
        // Des arbres en rangs, sauf là où s'élève le temple.
        for (int row = 0; row < 8; row++)
            for (int k = 0; k < 6; k++)
            {
                float x = e.X0 + 1f + k * 0.8f, y = e.Y0 + 0.8f + row * 0.9f;
                if (x > f.X0 - 0.3f && y > f.Y0 - 5.1f || row < 2 && k > 3) continue; // le temple ; la maison du gardien
                Still((row + k) % 3 == 0 ? $"acacia_f0{1 + k % 3}" : $"palm_{((row * 5 + k) % 2 == 0 ? "small" : "medium")}_f0{1 + (row + k) % 3}", x, y, (row + k) % 2 == 0, 0.8f);
            }
        Still("house_lvl2_2x2_idle1", e.X0 + 4.7f, e.Y0 + 1.2f);
        Walker("porteur_eau_walk", "porteur_eau_pour", 1f, 3f, -1, (e.X0 + 0.6f, e.Y0 + 1f), (e.X0 + 0.6f, e.Y0 + 7f));
        Walker("pretre_stand", "pretre_stand", 0f, 0f, 0, (f.X0 + 1.15f, axis - 0.1f));
        Walker("pretre_stand", "pretre_stand", 0f, 0f, 1, (f.X0 + 1.55f, axis + 0.1f));
        for (int k = 0; k < 3; k++) Walker("porteur_carry", "porteur_stand", 0.8f, 2f, -1, (f.X0 + 0.7f + k * 1.4f, axis), (c.X1 - 0.2f - k * 0.8f, axis));
    }

    /// <summary>Quai du chantier : réserves, denrées et hommes sur ses bords, hors de la voie des traîneaux ; bateaux amarrés de part et d'autre.</summary>
    private void QuayLife()
    {
        var q = _sim.Site.QuayTiles;
        float n = q.Y0 + 0.25f, s = q.Y1 + 0.75f;
        string[] goods = { "stock_cedar_1x1_lvl4", "stock_grain_1x1_lvl4", "stock_beer_1x1_lvl4", "stock_rope_1x1_lvl4", "stock_limestone_1x1_lvl4", "stock_grain_1x1_lvl3" };
        for (int k = 0; k < 18; k++)
        {
            float x = q.X0 + 0.3f + k * 0.31f;
            if (k % 6 != 5) { Still(goods[k / 3 % goods.Length], x, n + k % 2 * 0.25f); Still(goods[(k / 3 + 3) % goods.Length], x, s - k % 2 * 0.25f); }
        }
        bool basin = _sim.Site.BasinTiles != null; // les murs du bassin séparent le quai de ses magasins
        float back = basin ? 0.8f : 0;
        Still("storehouse_3x3_idle", q.X0 + 0.6f, q.Y0 - 0.9f - back); Still("storehouse_3x3_idle", q.X0 + 1.8f, q.Y0 - 0.9f - back); Still("scribes_office_2x2_idle", q.X0 + 0.7f, q.Y1 + 2f + back);
        for (int k = 0; k < 3; k++)
        {
            Walker("porteur_carry", "porteur_unload", 1f, 2f, -1, (q.X1 + 0.6f, n + 0.45f + k * 0.12f), (q.X0 + 0.7f + k * 1.1f, n + 0.45f + k * 0.12f));
            Walker("porteur_carry", "porteur_load", 1f, 2f, -1, (q.X0 + 0.9f + k * 1.2f, s - 0.5f - k * 0.12f), (q.X1 + 0.6f, s - 0.5f - k * 0.12f));
        }
        Walker("batelier_stand", "batelier_stand", 0, 0, 1, (q.X1 + 0.7f, n + 0.2f)); Walker("batelier_stand", "batelier_stand", 0, 0, 0, (q.X1 + 0.75f, s - 0.2f));
        Walker("garde_stand", "garde_stand", 0, 0, 0, (q.X0 + 0.3f, basin ? _sim.Site.BasinGate.First - 0.3f : s - 0.9f));
        Animate("duo_chat_se", q.X0 + 3.1f, s - 0.45f, 3f);
        if (_sim.Site.BasinTiles is { } b)
        {
            // Barques rangées le long des murs ; le milieu reste libre pour le chaland de Tourah.
            string[] fleet = { "boat_cargo_sail_se", "boat_cargo_rowing_se", "boat_skiff_se", "bible_barque_roseaux" };
            for (int k = 0; k < 4; k++)
            {
                float x = b.X0 + 1.5f + k * 1.8f;
                Still(fleet[k], x, b.Y0 + 0.75f); Still(fleet[(k + 2) % 4], x + 0.6f, b.Y1 + 0.35f);
                Walker("batelier_stand", "batelier_stand", 0, 0, k % 2, (x + 0.1f, b.Y0 + 0.72f));
            }
            Still("landing_stage_3x2_active", b.X0 + 0.1f, b.Y0 + 1.6f); Still("landing_stage_3x2_active", b.X0 + 0.1f, b.Y1 - 0.4f);
            return;
        }
        float water = _sim.Site.NileX0 + 0.9f;
        Still("boat_cargo_sail_ne", water, q.Y0 - 1.2f); Still("boat_cargo_rowing_ne", water, q.Y0 - 3f); Still("bible_barque_roseaux", water, q.Y1 + 2.1f); Still("bible_voilier_charge", water, q.Y1 + 3.6f); Still("bible_rameurs_ne", water, q.Y1 + 5.2f);
        for (int k = 0; k < 3; k++) Still("landing_stage_3x2_active", _sim.Site.NileX0 + 0.1f, k == 0 ? q.Y0 - 2f : q.Y1 + 1.6f + k * 1.4f);
    }
}
