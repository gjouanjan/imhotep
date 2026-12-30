using Godot;
using Imhotep.Simulation.Excavation;

namespace Imhotep.Game;

/// <summary>
/// Louxor vers 1275 av. J.-C., autour du chantier : au sud la colonnade, la cour et le sanctuaire d'Aménophis III, à l'ouest le quai et le Nil, au
/// nord le départ de l'allée vers Karnak, à l'est les rues de Thèbes. Positions en mètres depuis le milieu de la porte (x vers l'ouest, y vers le
/// nord). Dimensions du vieux temple d'après les plans publiés, simplifiées ; quai, ateliers et maisons sont supposés. L'allée de sphinx que l'on
/// voit aujourd'hui date surtout de Nectanébo Ier, mille ans plus tard : on n'en montre qu'un court début, supposé.
/// </summary>
public partial class LouxorDecor : ThebanDecor
{
    /// <summary>Rives du Nil, en mètres à l'ouest de la porte.</summary>
    private const float Bank = 101, OtherBank = 236;
    private Cargo _cargo = null!;

    public void Init(TombSimulation sim, Node2D entities, Vector2 origin)
    {
        Land(sim, origin, Bank, OtherBank, west: true);
        AddChild(new OldTemple { ZIndex = -24, TextureFilter = TextureFilterEnum.LinearWithMipmaps });
        AddChild(new Alley { ZIndex = -23 });
        for (int k = 0; k < 6; k++)
            foreach (int side in new[] { -1, 1 })
                entities.AddChild(new Sphinx { West = side < 0, Position = Iso.ToScreen(_foot.X + side * 7.2f, _foot.Y + 47 + k * 5.4f), TextureFilter = TextureFilterEnum.LinearWithMipmaps });
        Heap(entities, 0, 6);
        entities.AddChild(_cargo = new Cargo { Position = Iso.ToScreen(_foot.X + 105.5f, _foot.Y + 21), TextureFilter = TextureFilterEnum.LinearWithMipmaps });
        Town(entities);
    }

    /// <summary>À l'est de la cour et du vieux temple, tout passe derrière leurs murs.</summary>
    protected override bool Behind(float x, float y) => x < -27 && y < -2;

    private void Town(Node2D entities)
    {
        foreach (var (name, x, y) in new[]
                 {
                     // Ateliers au nord du dépôt de pierres, entre l'allée et le quai.
                     ("stone_workshop_2x2_active", 40f, 50f), ("stone_workshop_2x2_active", 60f, 50f), ("carpentry_2x2_active", 50f, 52f), ("stock_cedar_1x1_lvl4", 55f, 49f), ("beams_lashed", 45f, 48f), ("stock_rope_1x1_lvl4", 65.5f, 49f), ("rest_shelter_2x2_idle", 72f, 51f),
                     ("scribes_office_2x2_idle", 30f, 51f), ("physician_tent_2x2_idle", 21f, 50f), ("stock_beer_1x1_lvl4", 34.5f, 49f), ("stock_beer_1x1_lvl3", 76f, 50f),
                     // Chapelles de l'allée : Sekhmet au chevet du médecin, la stèle des offrandes en face.
                     ("bible_sekhmet_assise_socle", 21f, 43f), ("bible_place_stele", -21f, 43f), ("bible_sekhmet_hd", 27f, 45f),
                     // Boulangeries et greniers.
                     ("bible_atelier_sculpteur", 81f, 53f), ("bible_amon_hd", 75f, 56.5f), ("bible_mout_hd", 77.5f, 57.5f), ("bible_khonsou_hd", 80f, 58.5f), ("bible_roi_assis_granit", 74f, 59f), ("bible_stele_statue_atelier", 83f, 62f), ("bible_atelier_vases_pierre", 66f, 57f), ("bible_madriers", 54.5f, 54.5f), ("bible_rondins", 46f, 54.5f),
                     ("bakery_2x2_active", 24f, 62f), ("bakery_2x2_active", 31f, 63f), ("brewery_2x2_active", 39f, 62f), ("granary_2x2_idle", 47f, 63f), ("granary_2x2_idle", 51.5f, 64f), ("granary_2x2_idle", 56f, 65f), ("kitchen_2x2_active", 63f, 63f), ("storehouse_3x3_idle", 73f, 64f), ("stock_grain_1x1_lvl4", 44f, 66f),
                     // Le port, le long de la rive.
                     ("landing_stage_3x2_active", 99f, 52f), ("landing_stage_3x2_active", 99f, 72f), ("storehouse_3x3_idle", 88f, 58f), ("bible_chantier_naval_2", 91f, 84f), ("bible_cargaison", 88f, 46f), ("bible_scribe_quai", 86f, 52f), ("bible_sechoir_poissons", 91f, 63f), ("bible_etal_poissonnier", 86f, 68f), ("bible_marche_grain", 85f, 75f), ("bible_etal_poterie", 91f, 77f), ("stock_grain_1x1_lvl4", 92f, 53f), ("stock_beer_1x1_lvl4", 93.5f, 55f), ("stock_cedar_1x1_lvl4", 92f, 70f), ("stock_rope_1x1_lvl4", 94f, 72f),
                     // Entre la cour et le fleuve : les maisons des prêtres et leurs jardins.
                     ("house_lvl2_2x2_idle1", 52f, -16f), ("house_lvl2_2x2_idle3", 60f, -20f), ("house_lvl2_2x2_idle2", 50f, -27f), ("scribes_office_2x2_idle", 68f, -14f), ("house_lvl2_2x2_idle2", 71f, -26f), ("house_lvl2_2x2_idle1", 59f, -34f), ("house_lvl2_2x2_idle3", 48f, -41f), ("granary_2x2_idle", 68f, -38f),
                     ("storehouse_3x3_idle", 58f, -48f), ("house_lvl2_2x2_idle1", 47f, -56f), ("house_lvl2_2x2_idle2", 70f, -52f),
                     // Des briques pour la rampe, au bout des terres.
                     ("stock_mudbrick_1x1_lvl4", -106f, 32f), ("stock_mudbrick_1x1_lvl4", -103f, 34f), ("stock_mudbrick_1x1_lvl3", -108f, 35.5f),
                 })
            Still(name, x, y);
        Quarter(-104, 48, -16, 92, 3);                  // Thèbes, au nord-est, de part et d'autre de l'allée
        Quarter(18, 76, 84, 96, 5);
        Quarter(-112, -96, -40, -22, 9);                // derrière la rampe, à l'est de la cour
        Quarter(-112, -190, -46, -104, 12);
        Quarter(-160, -60, -118, 90, 17);
        Quarter(40, -186, 78, -70, 21);
        for (int k = 0; k < 9; k++)
            foreach (int side in new[] { -1, 1 })
                if (side > 0) Still($"{(k % 3 == 0 ? "tamarisk" : "scrub")}_f0{1 + k % 3}", 13.5f, 48 + k * 4.6f);   // rien de haut devant les sphinx
                else if (k % 2 == 0) Still($"palm_{(k % 4 == 0 ? "large" : "medium")}_f0{1 + k % 3}", side * 12.5f, 47 + k * 4.6f, side < 0);
                else Still($"tamarisk_f0{1 + k % 3}", side * 12.5f, 47 + k * 4.6f);
        // Palmiers et roseaux des deux rives.
        for (int k = 0; k < 170; k++)
        {
            float y = -200 + k * 2.1f, n = Roll(k, 2), x = 87 + Roll(k, 3) * 8;
            bool quay = y is > 2 and < 34, port = y is > 46 and < 80;
            if (!quay && !port && n < 0.42f && (y < -74 || x > 88)) Still($"palm_{(n < 0.16f ? "medium" : "large")}_f0{1 + k % 3}", x, y, k % 2 == 0);
            else if (!quay && !port && n < 0.5f) Still($"doum_f0{1 + k % 3}", x, y, k % 2 == 0);
            else if (!quay && n < 0.85f) Still($"{(k % 2 == 0 ? "reeds" : "papyrus")}_f0{1 + k % 3}", 98.4f + Roll(k, 5) * 2, y, k % 3 == 0);
            if (Roll(k, 9) < 0.6f) Still($"palm_{(k % 3 == 0 ? "large" : "medium")}_f0{1 + k % 3}", OtherBank + 8 + Roll(k, 7) * 12, y, k % 2 == 0);
        }
        // Jardins du vieux temple, le long de ses murs et entre les maisons.
        for (int k = 0; k < 46; k++)
        {
            bool west = k % 2 == 0;
            float x = west ? 32 + Roll(k, 21) * 8 : -40 + Roll(k, 21) * 8, y = -200 + Roll(k, 22) * 176;
            if (west && y > -72 && x < 36) continue;    // le mur de la cour et ses échafaudages
            Still(k % 3 == 0 ? $"tamarisk_f0{1 + k % 3}" : $"palm_{(k % 4 < 2 ? "large" : "medium")}_f0{1 + k % 3}", x, y, k % 2 == 0);
        }
        for (int k = 0; k < 40; k++)
        {
            float x = 40 + Roll(k, 31) * 44, y = -68 + Roll(k, 32) * 62;
            Still(k % 3 == 0 ? $"palm_medium_f0{1 + k % 3}" : k % 3 == 1 ? $"scrub_f0{1 + k % 3}" : $"tamarisk_f0{1 + k % 3}", x, y, k % 2 == 0);
        }
        _still.Build();
        _far.Build();
        Loop(entities, "fx_campfire", 28f, 66f, 8); Loop(entities, "fx_campfire", 70f, 54f, 8); Loop(entities, "fx_campfire", -60f, 45f, 8);
        Loop(entities, "tailleur_chisel_se", 42f, 53f, 7); Loop(entities, "tailleur_chisel_se", 62f, 53f, 7); Loop(entities, "charpentier_saw_se", 52f, 55f, 6); Loop(entities, "boulanger_knead_se", 26.5f, 65f, 5); Loop(entities, "boulanger_knead_se", 33.5f, 66f, 5);
        Loop(entities, "scribe_write_se", 31.5f, 54f, 3); Loop(entities, "ouvrier_eat_se", 71.5f, 55.5f, 4); Loop(entities, "scribe_count_se", 95f, 50f, 3); Loop(entities, "duo_chat_se", 16f, 58f, 3); Loop(entities, "duo_chat_se", -14f, 62f, 3); Loop(entities, "duo_chat_se", 55f, -22f, 3); Loop(entities, "duo_chat_se", 64f, -30f, 3);
        foreach (var (name, x, y) in new[] { ("pretre_stand_s_0", -3f, 46f), ("pretre_stand_s_0", 3f, 46f), ("garde_stand_s_0", 95f, 13f), ("garde_stand_s_0", 95f, 30f) }) Put(entities, name, x, y);
        foreach (var (name, x, y, flip) in new[] { ("bible_rameurs_ne", 105f, 46f, false), ("boat_skiff_e", 105f, 66f, true), ("bible_voilier_charge", 106f, 82f, false), ("bible_barque_roseaux", 105f, 92f, false), ("bible_chaland_betail", 106f, -24f, false), ("bible_barque_roseaux", 105f, -44f, false), ("boat_skiff_e", 105f, -8f, true) }) Put(entities, name, x, y, flip);
        // Le fleuve descend vers le nord, à gauche en bas ; les voiles le remontent, vent dans le dos.
        foreach (var (name, x, speed, flip) in new[] { ("bible_voile_ne", 126f, -1.4f, false), ("bible_rameurs_so", 146f, 1.1f, false), ("bible_radeau_ne", 114f, -0.5f, false), ("bible_voile_ne", 166f, -1.1f, false), ("bible_chaland_so", 186f, 0.8f, false) }) Sail(Put(entities, name, x, 0, flip), x, speed);
    }

    /// <summary>Le fleuve coule le long du temple : les bateaux suivent y.</summary>
    protected override Vector2 Afloat(float along, float across) => new(across, along);

    public override void Refresh(float delta)
    {
        base.Refresh(delta);
        _cargo.Set(_sim.MonolithsSet + (_sim.Convoy.Phase == HaulPhase.Waiting ? 0 : 1));
    }

    // ------------------------------------------------------------------ volumes

    /// <summary>Le chaland à quai, avec le prochain colosse couché dessus.</summary>
    private partial class Cargo : Node2D
    {
        private int _next = -1;
        public void Set(int next) { if (next == _next) return; _next = next; QueueRedraw(); }
        public override void _Draw()
        {
            // Une coque plate le long du quai : l'étrave au nord, prête à redescendre le courant.
            Vector2 A(float x, float y, float z) => HallView.P(x, y, z);
            float[] ys = { -12, -9.5f, -5, 5, 9.5f, 12 }, half = { 0.7f, 2.3f, 3.1f, 3.1f, 2.3f, 0.7f }, rise = { 2.1f, 1.3f, 0.9f, 0.9f, 1.3f, 2.1f };
            var hull = new Color("8d5f36");
            DrawColoredPolygon(Enumerable.Range(0, 6).Select(k => A(half[k] + 0.7f, ys[k], -0.1f)).Concat(Enumerable.Range(0, 6).Reverse().Select(k => A(-half[k], ys[k], -0.1f))).ToArray(), new Color("12303a", 0.45f));
            for (int k = 0; k < 5; k++) BuiltView.Quad(this, A(half[k], ys[k], rise[k]), A(half[k + 1], ys[k + 1], rise[k + 1]), A(half[k + 1] * 0.72f, ys[k + 1], -0.2f), A(half[k] * 0.72f, ys[k], -0.2f), hull.Darkened(k < 3 ? 0.16f : 0.05f), null);
            var deck = Enumerable.Range(0, 6).Select(k => A(half[k], ys[k], rise[k])).Concat(Enumerable.Range(0, 6).Reverse().Select(k => A(-half[k], ys[k], rise[k]))).ToArray();
            DrawColoredPolygon(deck, new Color("b98a55"));
            for (float y = -8; y <= 8; y += 1.6f) DrawLine(A(-2.6f, y, 0.95f), A(2.6f, y, 0.95f), new Color("5d3c20", 0.5f), 4);
            DrawPolyline(deck.Append(deck[0]).ToArray(), new Color("4d331d", 0.8f), 6);
            foreach (int s in new[] { -1, 1 }) DrawPolyline(new[] { A(0, s * 12, 2.1f), A(0, s * 13, 3.1f), A(0, s * 12.9f, 4) }, new Color("7b5029"), 16);
            if (_next >= 6 || _next < 0) return;
            // Sous ses nattes : on ne voit que la forme de la charge et ses cordes.
            bool big = GateView.G.Monoliths[_next].Kind == MonolithKind.Seated;
            float high = big ? 5.2f : 2.4f, l = big ? 5.5f : 5, w = big ? 2.2f : 1.4f;
            Masonry.Prism(this, Masonry.Box(-w, -l, 2 * w, 2 * l), 0.95f, 0.95f + high, new Color("d2b27c"), TombArt.Ground(3, 0.5f), 4, 0.35f);
            for (float y = -l + 1.2f; y < l; y += 1.9f) DrawPolyline(new[] { A(w, y, 1), A(w - 0.35f, y, 0.95f + high), A(-w + 0.35f, y, 0.95f + high) }, new Color("6b4a2c"), 7);
        }
    }

    private partial class Sphinx : Node2D
    {
        public bool West;
        public override void _Draw()
        {
            DrawColoredPolygon(new[] { HallView.P(-2.2f, -0.9f, 0), HallView.P(3.4f, -1.9f, 0), HallView.P(3.4f, -0.2f, 0), HallView.P(-2.2f, 0.9f, 0) }, new Color(HallView.Shade, 0.24f));
            GateView.Picture(this, West ? "sphinx_ouest" : "sphinx_est", Vector2.Zero);
        }
    }

    /// <summary>Le dallage de l'allée, le quai et son chemin vers le temple.</summary>
    private partial class Alley : Node2D
    {
        public override void _Draw()
        {
            void Slab(float x, float y, float w, float d, int k)
            {
                DrawColoredPolygon(new[] { HallView.P(x, y, 0), HallView.P(x + w, y, 0), HallView.P(x + w, y + d, 0), HallView.P(x, y + d, 0) }, new Color("e8d3a4").Darkened(0.06f * Roll(k, 51)));
                DrawPolyline(new[] { HallView.P(x, y + d, 0), HallView.P(x, y, 0), HallView.P(x + w, y, 0) }, new Color("9a7c50", 0.4f), 3);
            }
            for (int k = 0; k < 38; k++) for (int i = 0; i < 4; i++) Slab(-5 + i * 2.5f, 1.2f + k * 2, 2.5f, 2, k * 4 + i);
            Masonry.Prism(this, Masonry.Box(90, 4, 11.5f, 30), 0, 0.35f, Masonry.Limestone, TombArt.Ground(3, 0.45f), 5);
            for (float y = 6.4f; y < 34; y += 2.4f) DrawLine(HallView.P(90, y, 0.35f), HallView.P(101.5f, y, 0.35f), new Color("8a6b42", 0.4f), 4);
            for (float y = 5; y < 34; y += 7) Masonry.Prism(this, Masonry.Box(100.6f, y, 0.5f, 0.5f), 0.35f, 1.3f, Masonry.Wood, null, 3);
        }
    }

    /// <summary>Le temple d'Aménophis III, du fond vers la cour neuve : sanctuaire, salle à colonnes, cour du soleil, grande colonnade.</summary>
    internal partial class OldTemple : Node2D
    {
        /// <summary>De nos jours : ni toits, ni corniches, ni couleurs.</summary>
        public bool Ruined;

        public override void _Ready() => TextureRepeat = TextureRepeatEnum.Enabled;

        private void Box(float x, float y, float wide, float deep, float high, float slope = 0)
        {
            var foot = Masonry.Box(x, y, wide, deep);
            Masonry.Prism(this, foot, 0, high, HallView.Wall0, TombArt.Ground(3, 0.45f), 5, slope);
            Masonry.Stones(this, foot, 0, high, 1.1f, 2.4f, slope, 2.5f, 0.07f);
        }

        private void Cornice(float x, float y, float wide, float high)
        {
            if (Ruined) return;
            int n = (int)(wide / 0.9f);
            for (int k = 0; k < n; k++)
            {
                float a = x + wide * k / n, b = x + wide * (k + 1) / n;
                DrawColoredPolygon(new[] { HallView.P(a, y, high - 0.1f), HallView.P(b, y, high - 0.1f), HallView.P(b, y + 0.5f, high + 1.2f), HallView.P(a, y + 0.5f, high + 1.2f) }, (k % 4) switch { 0 => new Color("2f7f8f"), 2 => new Color("b5452c"), _ => new Color("efe0bb") });
            }
        }

        private void Column(string name, float x, float y, float scale) => GateView.Picture(this, name, HallView.P(x, y, 0), scale, new Color(0.97f, 0.95f, 0.93f));

        private void Roof(float x, float y, float wide, float deep, float low, float high)
        {
            if (Ruined)
            {
                foreach (float side in new[] { 0.26f, 0.74f })
                    if (deep > wide) Masonry.Prism(this, Masonry.Box(x + wide * side - 0.7f, y, 1.4f, deep * 0.94f), low, high - 0.4f, HallView.Stone, TombArt.Ground(3, 0.45f), 4);
                    else Masonry.Prism(this, Masonry.Box(x, y + deep * side - 0.7f, wide, 1.4f), low, high - 0.4f, HallView.Stone, TombArt.Ground(3, 0.45f), 4);
                return;
            }
            Masonry.Prism(this, Masonry.Box(x, y, wide, deep), low, high, HallView.Stone, TombArt.Ground(3, 0.45f), 4);
            for (float a = y + 2.4f; a < y + deep; a += 2.4f) DrawLine(HallView.P(x, a, high), HallView.P(x + wide, a, high), new Color("8a6b42", 0.35f), 4);
        }

        public override void _Draw()
        {
            // Sanctuaire et salles des offrandes, puis la salle aux trente-deux colonnes, couvertes.
            Box(-17, -206, 34, 30, 9); Cornice(-17, -176, 34, 9);
            Box(-23, -182, 46, 18, 10.5f); Cornice(-23, -164, 46, 10.5f);
            for (int k = 0; k < 5; k++) Masonry.Pit(this, -18 + k * 8, -176, 3, 5, 10.5f, 7, HallView.Stone, new Color("8a6a44"));
            // La cour du soleil : murs, deux rangs de colonnes en boutons de papyrus sur trois côtés.
            Vector2[] floor = { HallView.P(-26, -164, 0), HallView.P(26, -164, 0), HallView.P(26, -119, 0), HallView.P(-26, -119, 0) };
            DrawPolygon(floor, Enumerable.Repeat(new Color("e3cb9b"), 4).ToArray(), floor.Select(p => p / new Vector2(512, 256)).ToArray(), TombArt.Ground(3, 0.45f));
            Box(-27.5f, -164, 1.5f, 45, 10);
            const float s = 0.62f;                       // neuf mètres trente
            foreach (float y in new[] { -161f, -156.5f }) for (float x = -22; x <= 22; x += 4.4f) Column("colonne_peinte", x, y, s);
            Roof(-26, -164, 52, 9.4f, 9.3f, 11);
            foreach (float x in new[] { -23f, -18.5f }) for (float y = -151; y <= -121; y += 4.3f) Column("colonne_peinte", x, y, s);
            Roof(-26, -154.6f, 9.4f, 35.6f, 9.3f, 11);
            foreach (float x in new[] { 18.5f, 23f }) for (float y = -151; y <= -121; y += 4.3f) Column("colonne_peinte", x, y, s);
            Roof(16.6f, -154.6f, 9.4f, 35.6f, 9.3f, 11);
            Box(26, -164, 1.5f, 45, 11);
            Box(10, -120.5f, 17.5f, 1.5f, 11); Box(-27.5f, -120.5f, 17.5f, 1.5f, 11);
            // La grande colonnade : sept paires de fûts de seize mètres entre deux murs plus bas.
            Box(-10.5f, -119, 1.5f, 51, 9.5f);
            foreach (float x in new[] { -4.4f, 4.4f })
            {
                for (int k = 6; k >= 0; k--) Column("grande", x, -73 - k * 6.9f, 0.78f);
                Masonry.Prism(this, Masonry.Box(x - 1.2f, -117.5f, 2.4f, 47.5f), 16.4f, 18.6f, HallView.Stone, TombArt.Ground(3, 0.45f), 4);
                for (float y = -116; y < -72; y += 2.3f) DrawColoredPolygon(new[] { HallView.P(x + 1.2f, y, 16.9f), HallView.P(x + 1.2f, y + 1.3f, 16.9f), HallView.P(x + 1.2f, y + 1.3f, 18), HallView.P(x + 1.2f, y, 18) }, (int)(y * 10) % 2 == 0 ? new Color("28607f", 0.75f) : new Color("a97e28", 0.75f));
            }
            Box(9, -119, 1.5f, 51, 9.5f);
            Box(4, -69, 23, 2, 11); Box(-27, -69, 23, 2, 11);     // la façade de la colonnade, que la cour neuve vient toucher
        }
    }
}
