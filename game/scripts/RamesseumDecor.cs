using Godot;
using Imhotep.Simulation.Excavation;

namespace Imhotep.Game;

/// <summary>
/// La rive ouest de Thèbes vers 1277 av. J.-C., autour du Ramesséum. Le temple regarde l'est : devant lui un quai et un canal venu du Nil, puis
/// la plaine cultivée ; derrière lui le désert, les tombes de Cheikh Abd el-Gournah et la montagne. Positions en mètres depuis le milieu de la
/// porte (x vers le nord, y vers l'est). Le canal, le quai et la montagne sont attestés ; leur dessin, les distances, raccourcies, les ateliers et
/// les villages sont supposés.
/// </summary>
public partial class RamesseumDecor : ThebanDecor
{
    private const float Bank = 77, OtherBank = 112;
    private Barge _barge = null!;

    public void Init(TombSimulation sim, Node2D entities, Vector2 origin)
    {
        Land(sim, origin, Bank, OtherBank, fields: true);
        AddChild(new Mountain { ZIndex = -27, TextureRepeat = TextureRepeatEnum.Enabled });
        AddChild(new Landing { ZIndex = -23, TextureRepeat = TextureRepeatEnum.Enabled });
        Heap(entities, 0, 6);
        entities.AddChild(_barge = new Barge { Position = Iso.ToScreen(_foot.X + 84, _foot.Y + 88), TextureFilter = TextureFilterEnum.LinearWithMipmaps });
        Town(entities);
    }

    /// <summary>Au sud et à l'ouest, le temple, ses magasins et son enceinte cachent ce qui est derrière eux.</summary>
    protected override bool Behind(float x, float y) => x < -30 && y < 0 || y < -200;

    private void Town(Node2D entities)
    {
        foreach (var (name, x, y) in new[]
                 {
                     // Entre l'esplanade et le quai : tailleurs, charpentiers, sculpteurs, scribes et médecin.
                     ("stone_workshop_2x2_active", 8f, 50f), ("stone_workshop_2x2_active", 22f, 51f), ("bible_atelier_sculpteur", 34f, 52f), ("bible_stele_statue_atelier", 44f, 52f), ("bible_sciage_pierre", 15f, 57f), ("carpentry_2x2_active", 54f, 51f), ("bible_madriers", 60f, 55f), ("bible_rondins", 64f, 51f), ("stock_cedar_1x1_lvl4", 58f, 49f), ("beams_lashed", 50f, 56f), ("stock_rope_1x1_lvl4", 68f, 49f),
                     ("scribes_office_2x2_idle", -8f, 51f), ("bible_medecin", -20f, 51f), ("stock_beer_1x1_lvl4", -14f, 49f), ("bible_atelier_vases_pierre", 28f, 58f), ("rest_shelter_2x2_idle", 40f, 58f), ("bible_roi_assis_granit", 47f, 57f),
                     // Boulangeries et brasserie du chantier.
                     ("bakery_2x2_active", -32f, 51f), ("bakery_2x2_active", -40f, 53f), ("brewery_2x2_active", -49f, 51f), ("kitchen_2x2_active", -58f, 53f), ("granary_2x2_idle", -66f, 51f), ("granary_2x2_idle", -72f, 53f), ("bible_mouture_grain", -45f, 58f), ("bible_boulangerie_poterie", -36f, 59f), ("stock_grain_1x1_lvl4", -62f, 57f),
                     // Le port du canal.
                     ("bible_marche_grain", -24f, 62f), ("bible_pesee_grain", -14f, 61f), ("bible_etal_poterie", -5f, 61f), ("bible_sechoir_poissons", 108f, 66f), ("storehouse_3x3_idle", 112f, 56f), ("stock_grain_1x1_lvl4", 24f, 64f), ("stock_beer_1x1_lvl4", 27f, 65f), ("stock_cedar_1x1_lvl4", 56f, 64f), ("stock_rope_1x1_lvl4", 60f, 65f),
                     // La briqueterie, dans l'enceinte, au plus près des magasins du nord : l'argile, la paille, l'eau.
                     ("bible_briqueterie", 54f, -14f), ("bible_briqueterie", 64f, -20f), ("bible_briques_batiment", 57f, -28f), ("stock_mudbrick_1x1_lvl4", 49f, -21f), ("stock_mudbrick_1x1_lvl4", 51f, -24f), ("stock_mudbrick_1x1_lvl4", 70f, -28f), ("stock_mudbrick_1x1_lvl3", 72f, -14f), ("bible_puits_abrite", 68f, -36f), ("bible_traineau_briques", 50f, -33f), ("bible_jarres_eau", 63f, -36f), ("stock_mudbrick_1x1_lvl4", 55f, -40f), ("stock_mudbrick_1x1_lvl4", 58f, -42f), ("bible_echelle", 52f, -46f),
                     // Au sud, d'autres briques, pour la rampe et pour les magasins.
                     ("stock_mudbrick_1x1_lvl4", -106f, 32f), ("stock_mudbrick_1x1_lvl4", -103f, 34f), ("stock_mudbrick_1x1_lvl3", -108f, 35.5f), ("bible_briqueterie", -116f, 40f),
                 })
            Still(name, x, y);
        Quarter(-176, 20, -118, 62, 3);                 // villages au bord du canal, hors de l'enceinte
        Quarter(-150, -112, -92, -30, 9);
        Quarter(-152, -206, -96, -128, 12);
        Quarter(94, -70, 142, 2, 21);
        Quarter(98, -186, 146, -92, 5);
        Quarter(122, 14, 176, 60, 17);
        for (int k = 0; k < 190; k++)
        {
            float x = -210 + k * 2.3f, n = Roll(k, 2), y = 62 + Roll(k, 3) * 10;
            bool quay = x is > -30 and < 118;
            if (!quay && n < 0.5f) Still($"palm_{(n < 0.2f ? "medium" : "large")}_f0{1 + k % 3}", x, y, k % 2 == 0);
            else if (!quay && n < 0.6f) Still($"doum_f0{1 + k % 3}", x, y, k % 2 == 0);
            if (!quay && n > 0.35f) Still($"{(k % 2 == 0 ? "reeds" : "papyrus")}_f0{1 + k % 3}", x, 73 + Roll(k, 5) * 3, k % 3 == 0);
            if (Roll(k, 9) < 0.6f) Still($"palm_{(k % 3 == 0 ? "large" : "medium")}_f0{1 + k % 3}", x, OtherBank + 8 + Roll(k, 7) * 14, k % 2 == 0);
            if (Roll(k, 10) < 0.35f) Still($"{(k % 2 == 0 ? "reeds" : "papyrus")}_f0{1 + k % 3}", x, OtherBank + 1 + Roll(k, 5) * 3, k % 3 == 0);
        }
        foreach (var (x, y) in new[] { (-60f, 128f), (-20f, 134f), (44f, 127f), (92f, 136f), (140f, 128f) }) Still("bible_chadouf_canal", x, y);
        // Jardins du temple : des arbres apportés avec leur motte, entre l'enceinte et les murs, puis le désert.
        for (int k = 0; k < 26; k++) Still(k % 3 == 0 ? $"tamarisk_f0{1 + k % 3}" : k % 3 == 1 ? "bible_sycomore" : $"palm_medium_f0{1 + k % 3}", 82 + Roll(k, 21) * 9, -198 + k * 7.4f, k % 2 == 0);
        for (int k = 0; k < 70; k++)
        {
            float x = -230 + Roll(k, 31) * 460, y = -254 + Roll(k, 32) * 38;
            Still(k % 5 == 0 ? "bible_chaos_rocheux" : k % 5 == 1 ? "bible_plateau_pierreux" : $"scrub_f0{1 + k % 3}", x, y, k % 2 == 0);
        }
        _still.Build();
        _far.Build();
        Loop(entities, "fx_campfire", -38f, 57f, 8); Loop(entities, "fx_campfire", 38f, 62f, 8); Loop(entities, "fx_campfire", -108f, 46f, 8);
        Loop(entities, "tailleur_chisel_se", 10f, 54f, 7); Loop(entities, "tailleur_chisel_se", 24f, 55f, 7); Loop(entities, "charpentier_saw_se", 56f, 55f, 6); Loop(entities, "boulanger_knead_se", -30f, 55f, 5); Loop(entities, "boulanger_knead_se", -37.5f, 56f, 5);
        Loop(entities, "scribe_write_se", -6f, 55f, 3); Loop(entities, "ouvrier_eat_se", 41.5f, 62f, 4); Loop(entities, "scribe_count_se", 30f, 67f, 3); Loop(entities, "scribe_count_se", 66f, 66f, 3); Loop(entities, "duo_chat_se", -18f, 56f, 3); Loop(entities, "duo_chat_se", 60f, -8f, 3); Loop(entities, "duo_chat_se", 108f, 50f, 3);
        foreach (var (name, x, y) in new[] { ("garde_stand_s_0", 74f, 66f), ("garde_stand_s_0", 94f, 66f), ("garde_stand_s_0", -6f, 3f), ("garde_stand_s_0", 6f, 3f) }) Put(entities, name, x, y);
        foreach (var (name, x, y, flip) in new[] { ("bible_chaland_pierres", 40f, 86f, false), ("boat_cargo_rowing_e", 8f, 86f, false), ("bible_voilier_charge", -26f, 88f, false), ("bible_barque_roseaux", -58f, 84f, false), ("bible_chaland_betail", 132f, 86f, false), ("boat_skiff_e", 116f, 84f, false) }) Put(entities, name, x, y, flip);
        foreach (var (name, y, speed, flip) in new[] { ("boat_cargo_rowing_e", 102f, 0.9f, false), ("boat_skiff_e", 97f, -0.7f, true), ("boat_barge_empty_se", 106f, -0.6f, true) }) Sail(Put(entities, name, 0, y, flip), y, speed);
    }

    /// <summary>Le canal passe devant le temple : les bateaux suivent x.</summary>
    protected override Vector2 Afloat(float along, float across) => new(along, across);

    public override void Refresh(float delta)
    {
        base.Refresh(delta);
        _barge.Set(_sim.MonolithsSet + (_sim.Convoy.Phase == HaulPhase.Waiting ? 0 : 1));
    }

    // ------------------------------------------------------------------ volumes

    /// <summary>Le chaland à quai avec le prochain roi, assis dessus : on compte qu'il en fallait un de plus de soixante mètres pour le plus gros ; celui-ci est raccourci.</summary>
    private partial class Barge : Node2D
    {
        private int _next = -1;
        public void Set(int next) { if (next == _next) return; _next = next; QueueRedraw(); }
        public override void _Draw()
        {
            Vector2 A(float x, float y, float z) => HallView.P(x, y, z);
            float[] xs = { -24, -20, -11, 11, 20, 24 }, half = { 1, 4, 5.6f, 5.6f, 4, 1 }, rise = { 3.4f, 2, 1.3f, 1.3f, 2, 3.4f };
            var hull = new Color("8d5f36");
            DrawColoredPolygon(Enumerable.Range(0, 6).Select(k => A(xs[k], half[k] + 1, -0.1f)).Concat(Enumerable.Range(0, 6).Reverse().Select(k => A(xs[k], -half[k], -0.1f))).ToArray(), new Color("12303a", 0.45f));
            for (int k = 0; k < 5; k++) BuiltView.Quad(this, A(xs[k], half[k], rise[k]), A(xs[k + 1], half[k + 1], rise[k + 1]), A(xs[k + 1], half[k + 1] * 0.74f, -0.2f), A(xs[k], half[k] * 0.74f, -0.2f), hull.Darkened(k < 3 ? 0.04f : 0.14f), null);
            for (int s = 1; s < 3; s++) DrawPolyline(Enumerable.Range(0, 6).Select(k => A(xs[k], half[k] * (1 - 0.08f * s), rise[k] * (1 - 0.3f * s))).ToArray(), new Color("4d331d", 0.6f), 5);
            var deck = Enumerable.Range(0, 6).Select(k => A(xs[k], half[k], rise[k])).Concat(Enumerable.Range(0, 6).Reverse().Select(k => A(xs[k], -half[k], rise[k]))).ToArray();
            DrawColoredPolygon(deck, new Color("b98a55"));
            for (float x = -17; x <= 17; x += 1.7f) DrawLine(A(x, -4.4f, 1.35f), A(x, 4.4f, 1.35f), new Color("5d3c20", 0.5f), 4);
            DrawPolyline(deck.Append(deck[0]).ToArray(), new Color("4d331d", 0.8f), 7);
            foreach (int s in new[] { -1, 1 }) DrawPolyline(new[] { A(s * 24, 0, 3.4f), A(s * 26, 0, 5), A(s * 26, 0, 6.4f) }, new Color("7b5029"), 20);
            foreach (float y in new[] { -2.6f, 2.6f }) { var oar = new[] { A(-22, y, 3.4f), A(-28, y * 1.3f, 0.2f) }; DrawPolyline(oar, new Color("4d331d"), 16); DrawPolyline(oar, new Color("a9774a"), 10); }
            if (_next is < 0 or > 3) return;
            // Le roi voyage assis, calé sur son traîneau, tenu par des cordes jusqu'aux plats-bords.
            float wide = _next == 0 ? 4.2f : 2.4f;
            Masonry.Prism(this, Masonry.Box(-wide - 1, -wide, 2 * wide + 2, 2 * wide), 1.3f, 1.9f, Masonry.Wood, null, 4);
            GateView.Picture(this, _next == 0 ? "geant" : _next == 1 ? "touy" : "assis", A(0, 0, 1.9f), _next > 1 ? 0.52f : 1);
            float high = _next == 0 ? 7.5f : 4;
            foreach (float x in new[] { -14f, 14f }) { DrawLine(A(Math.Sign(x) * wide * 0.7f, wide * 0.8f, high), A(x, 4.6f, 1.4f), new Color("4a331c"), 10); DrawLine(A(Math.Sign(x) * wide * 0.7f, wide * 0.8f, high), A(x, 4.6f, 1.4f), new Color("d8bd86"), 6); }
        }
    }

    /// <summary>Le quai de pierre, la cale par où montent les rois, et l'allée jusqu'à la porte.</summary>
    private partial class Landing : Node2D
    {
        public override void _Draw()
        {
            void Slab(float x, float y, float w, float d, int k)
            {
                DrawColoredPolygon(new[] { HallView.P(x, y, 0), HallView.P(x + w, y, 0), HallView.P(x + w, y + d, 0), HallView.P(x, y + d, 0) }, new Color("e8d3a4").Darkened(0.06f * Roll(k, 51)));
                DrawPolyline(new[] { HallView.P(x, y + d, 0), HallView.P(x, y, 0), HallView.P(x + w, y, 0) }, new Color("9a7c50", 0.4f), 3);
            }
            for (int k = 0; k < 35; k++) for (int i = 0; i < 4; i++) Slab(-5 + i * 2.5f, 1.2f + k * 2, 2.5f, 2, k * 4 + i);
            // La cale : limon tassé et traverses, du bord de l'eau à la route des traîneaux.
            BuiltView.Quad(this, HallView.P(78, 34, 0), HallView.P(97, 34, 0), HallView.P(97, 72, 0), HallView.P(78, 72, 0), new Color(0.84f, 0.78f, 0.72f), TombArt.Ground(0, 0.8f));
            for (float y = 36; y < 71; y += 2) DrawLine(HallView.P(79, y, 0), HallView.P(96, y, 0), new Color("6e4a2a", 0.7f), 13);
            foreach (var (x, w) in new[] { (-22f, 100f), (97f, 16f) })
            {
                Masonry.Prism(this, Masonry.Box(x, 70, w, 11), 0, 0.5f, Masonry.Limestone, TombArt.Ground(3, 0.45f), 5);
                for (float a = x + 2.4f; a < x + w; a += 2.4f) DrawLine(HallView.P(a, 70, 0.5f), HallView.P(a, 81, 0.5f), new Color("8a6b42", 0.4f), 4);
                for (float a = x + 3; a < x + w; a += 8) Masonry.Prism(this, Masonry.Box(a, 79.6f, 0.6f, 0.6f), 0.5f, 1.5f, Masonry.Wood, null, 3);
            }
            Masonry.Prism(this, Masonry.Box(78, 72, 19, 9), -0.2f, 0.12f, Masonry.Limestone.Darkened(0.08f), TombArt.Ground(3, 0.45f), 5);
        }
    }

    /// <summary>La montagne thébaine : un talus, une première falaise, une terrasse, puis la grande falaise claire et son plateau.</summary>
    internal partial class Mountain : Node2D
    {
        private static float Noise(float x, int salt)
        {
            int k = Mathf.FloorToInt(x);
            float t = x - k;
            t = t * t * (3 - 2 * t);
            return Mathf.Lerp(Roll(k + 500, salt), Roll(k + 501, salt), t);
        }

        public override void _Draw()
        {
            // Recul, hauteur : le profil de la pente, du sol au plateau. Les ravins creusent la falaise, plus en haut qu'en bas.
            (float Back, float High, float Cut)[] shape = { (0, 0, 0.2f), (16, 6, 0.4f), (34, 15, 0.7f), (48, 25, 1), (51, 40, 1), (66, 46, 1), (84, 56, 1), (90, 82, 1), (94, 100, 0.9f), (120, 108, 0.7f), (170, 114, 0.4f), (260, 112, 0.1f) };
            const float from = -620, to = 620, step = 9;
            int n = (int)((to - from) / step);
            Vector3 At(int i, int j)
            {
                float x = from + i * step, s = shape[j].Cut;
                float ravine = MathF.Pow(1 - MathF.Abs(2 * Noise(x / 44, 61) - 1), 2) * 34 + Noise(x / 17, 62) * 11;
                float tall = 0.66f + 0.42f * Noise(x / 130, 63) + 0.12f * Noise(x / 26, 64);
                return new Vector3(x, -262 - shape[j].Back - ravine * s - 26 * Noise(x / 170, 65), shape[j].High * tall * (1 + 0.05f * Noise(x / 7 + j * 3.1f, 66)));
            }
            var sun = new Vector3(-0.52f, 0.42f, 0.74f);
            for (int j = shape.Length - 2; j >= 0; j--)
                for (int i = 0; i < n; i++)
                {
                    Vector3 a = At(i, j), b = At(i + 1, j), c = At(i + 1, j + 1), d = At(i, j + 1);
                    var normal = (b - a).Cross(d - a).Normalized();
                    if (normal.Z < 0) normal = -normal;
                    float light = 0.72f + 0.44f * Math.Max(0, normal.Dot(sun)) + 0.05f * (Roll(i * 13 + j, 67) - 0.5f);
                    bool cliff = shape[j + 1].High - shape[j].High > 0.8f * (shape[j + 1].Back - shape[j].Back);
                    var tone = (cliff ? new Color(1.02f, 0.97f, 0.90f) : new Color(0.92f, 0.85f, 0.76f)) * light;
                    tone.A = 1;
                    Vector2 V(Vector3 p) => HallView.P(p.X, p.Y, p.Z);
                    BuiltView.Quad(this, V(d), V(c), V(b), V(a), tone, TombArt.Ground(3, 0.8f));
                    if (cliff) for (int l = 1; l < 5; l++) DrawLine(V(a.Lerp(d, l / 5f)), V(b.Lerp(c, l / 5f)), new Color("7a5634", 0.28f), 10);
                }
            // Des entrées de tombes de nobles, creusées au bas de la pente.
            for (int k = 0; k < 34; k++)
            {
                int i = 14 + k * 3 + (int)(Roll(k, 68) * 3);
                Vector3 p = At(i, 1).Lerp(At(i, 2), Roll(k, 69));
                Vector2 v = HallView.P(p.X, p.Y, p.Z);
                DrawColoredPolygon(new[] { v + new Vector2(-190, -20), v + new Vector2(190, 170), v + new Vector2(190, 235), v + new Vector2(-190, 45) }, new Color("e3c38f"));
                DrawColoredPolygon(new[] { v + new Vector2(-44, -128), v + new Vector2(44, -84), v + new Vector2(44, 98), v + new Vector2(-44, 54) }, new Color("3a2416"));
            }
        }
    }
}
