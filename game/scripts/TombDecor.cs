using Godot;
using Imhotep.Simulation.Excavation;

namespace Imhotep.Game;

/// <summary>
/// Décor d'une tombe : abris, réserves et végétation du parvis, tas de déblais qui grandit, sarcophage tiré par le
/// cortège, puis mobilier funéraire déposé dans les salles quand le chantier est achevé. N'agit pas sur la simulation.
/// </summary>
public sealed partial class TombDecor
{
    private readonly TombSimulation _sim;
    private readonly Node2D _entities, _inside;
    private readonly List<Sprite2D> _heap = new();
    private readonly List<(Sprite2D sprite, SpriteCell[] frames, float fps, float lift)> _loops = new();
    private readonly List<(int x, int y)> _taken = new();
    private readonly Sprite2D _coffin;
    private readonly TempleShore? _shore;
    private int _heapLevel = -1;
    private readonly List<Sprite2D> _donkeys = new();
    private readonly Clip _walk = SpriteBank.Clip("ane_pack_walk");
    private Sprite2D? _grain;
    private Vector2 _from, _to;
    private int _deliveries, _grainLevel = -1;
    private float _caravan = float.PositiveInfinity;
    private readonly List<Deposit> _deposits = new();
    private Sprite2D? _priest;
    private bool _furnished, _coffinFlip;
    private float _time;

    private readonly Func<bool>? _hallSeen;

    /// <param name="hallSeen">Vrai quand l'intérieur d'une salle à colonnes est visible.</param>
    public TombDecor(TombSimulation sim, Node2D entities, Node2D inside, Func<bool>? hallSeen = null)
    {
        _hallSeen = hallSeen;
        _inside = inside;
        _sim = sim;
        _entities = entities;
        _coffin = SpriteBank.NewSprite();
        if (sim.Today) return; // le camp et le trésor sont partis ; TodayTomb et TodayTemple posent le reste
        Apron();
        if (sim.IsRockTemple)
        {
            var (x, y) = sim.Plan.FacadeAt;
            entities.AddChild(_shore = new TempleShore { Name = "Bord du Nil" });
            _shore.Init(new Vector2(x, y), entities);
        }
        if (sim.IsTemple) _coffin.TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps;
        else _coffin.Scale *= Size("tresor_sarcophage");
        _coffin.Visible = false;
        entities.AddChild(_coffin);
    }

    private static uint Hash(int x, int y) => (uint)(x * 668265263 + y * 374761393) * 2246822519u >> 7;

    /// <summary>Correction de taille des objets dessinés trop grands à côté d'un homme de 1,70 m (cotes du mobilier de KV62).</summary>
    private static float Size(string name) => name switch
    {
        "tresor_naos" => 1.1f,    // chapelle canope : environ 2 m
        "tresor_anubis" => 0.62f, // coffre au chacal : 1,18 m
        "tresor_vase" => 0.62f,   // vase d'albâtre : environ 0,65 m
        "tresor_coffres" or "tresor_coffrets" => 0.78f,
        "tresor_malle" => 0.85f,
        "tresor_jarre" => 0.9f,
        "tresor_lit" => 0.82f,    // lit : environ 1,80 m de long
        "rock_large" => 0.6f, "rock_medium" => 0.5f, "rock_small" => 0.4f,
        _ when name.StartsWith("scrub") => 0.55f, // touffes rabougries
        "tresor_sarcophage" => 1.1f,
        _ => SpriteBank.Proportions.RelativeToWorker(name), // le reste suit data/proportions.json
    };

    private Sprite2D Place(string name, float x, float y, float depth = 0, bool flip = false)
    {
        var s = SpriteBank.NewSprite();
        s.Scale *= Size(name);
        Pose(s, name, x, y, depth, flip);
        (_furnished ? _inside : _entities).AddChild(s);
        return s;
    }

    /// <summary>Même tri en profondeur que les ouvriers : la position suit le plan, le dessin descend au fond de la salle.</summary>
    private static void Pose(Sprite2D s, string name, float x, float y, float depth, bool flip)
    {
        s.Position = Iso.ToScreen(x, y) - new Vector2(0, depth * WorkerRenderer.SortPerLayer);
        SpriteBank.Show(s, SpriteBank.Get(name), flip, Lift(depth));
    }

    private static float Lift(float depth) => -depth * (TombRenderer.DepthPx + WorkerRenderer.SortPerLayer);

    private void Animate(string name, float x, float y, float fps, float depth = 0, float raise = 0) =>
        _loops.Add((Place(name + "_0", x, y, depth), SpriteBank.Frames(name), fps, Lift(depth) + raise));

    // ------------------------------------------------------------------ parvis

    private void Apron()
    {
        var plan = _sim.Plan;
        int w = plan.Width;
        Vector2 Center(int c) => new(c % w + 0.5f, c / w + 0.5f);
        Vector2 dump = Center(plan.DumpCell), store = Center(plan.StoreCell);
        var gate = plan.RoomCells[0].Select(k => Center(plan.Cells[k].Cell)).OrderBy(p => plan.Apron.Min(c => Center(c).DistanceSquaredTo(p))).First();

        foreach (var (dx, dy) in new[] { (-0.9f, -0.9f), (0.5f, -1.3f), (-1.4f, 0.4f), (-0.3f, -2f), (-2.1f, -0.6f), (1.5f, -1.1f), (-1.2f, 1.5f) }) _heap.Add(Place("stock_rubble_1x1_lvl1", dump.X + dx, dump.Y + dy));

        if (_sim.IsBuilt) _heap.ForEach(s => s.QueueFree()); // KarnakDecor et LouxorDecor dressent une vraie butte de terre
        if (_sim.IsBuilt) _heap.Clear();
        // À Louxor, les équipes tirent leurs traîneaux juste à côté : l'abri s'écarte pour ne pas être traversé.
        var depot = _sim.IsGate ? store + new Vector2(-9f, 0.5f) : store;
        // Dépôt : l'abri derrière, les réserves d'huile, de plâtre et de pigments autour.
        Place("rest_shelter_2x2_idle", depot.X - 1.5f, depot.Y - 1.5f);
        Place("stock_beer_1x1_lvl3", depot.X + 0.6f, depot.Y - 1.2f); _grain = Place("stock_grain_1x1_lvl3", depot.X - 1.3f, depot.Y + 0.7f);
        Place("stock_rope_1x1_lvl2", depot.X + 1.5f, depot.Y - 0.6f); Place("tool_basket", depot.X - 0.4f, depot.Y + 1.2f);
        Animate("scribe_count_se", depot.X + 1.1f, depot.Y + 0.9f, 3f);

        // La caravane du grain vient du bord du parvis le plus proche du dépôt, sans croiser l'entrée ni les déblais.
        var rim = plan.Apron.Select(Center).Where(p => p.DistanceTo(store) > 3f).OrderByDescending(p => p.DistanceTo(gate) + p.DistanceTo(dump) - p.DistanceTo(store)).ToList();
        (_from, _to) = (rim.Count > 0 ? rim[0] : store, store + new Vector2(0.4f, 0.2f));
        if (_sim.IsRockTemple) _from = new Vector2(store.X - 4, plan.FacadeAt.Y + 43); // les vivres arrivent par le fleuve
        if (_sim.IsStatue) _from = new Vector2(plan.FacadeAt.X - 42, plan.FacadeAt.Y + 32.8f); // la piste du sud, hors de la voie des traîneaux
        if (_sim.IsHall) _from = new Vector2(plan.FacadeAt.X + 30, plan.FacadeAt.Y + 49); // du port, au bord du fleuve
        if (_sim.IsGate) _from = new Vector2(plan.FacadeAt.X + 24, plan.FacadeAt.Y + 41); // des greniers, au nord
        for (int k = 0; k < 3; k++) { var a = Place("ane_pack_walk_e_0", _from.X, _from.Y); a.Visible = false; _donkeys.Add(a); }

        // Le reste du parvis, hors des chemins qui relient l'entrée, le dépôt et les déblais.
        float Path(Vector2 p, Vector2 a, Vector2 b) => p.DistanceTo(Geometry2D.GetClosestPointToSegment(p, a, b));
        var apron = new HashSet<int>(plan.Apron);
        var free = plan.Apron.Where(c => Center(c) is var p && p.DistanceTo(dump) > 3.6f && p.DistanceTo(store) > 3.4f && Path(p, gate, dump) > 1.7f && Path(p, gate, store) > 1.7f && Path(p, _from, _to) > 1.5f).ToList();
        if (_sim.IsStatue) free.RemoveAll(c => Center(c).Y < plan.FacadeAt.Y + 31.2f); // traîneaux et tailleurs passent là
        if (_sim.IsHall) free.RemoveAll(c => Center(c) is var p && (p.X > plan.FacadeAt.X + 34 || p.Y < plan.FacadeAt.Y + 15 || Math.Abs(p.X - plan.FacadeAt.X) < 7)); // blocs, traîneaux, butte et avenue
        if (_sim.IsGate) free.RemoveAll(c => Center(c) is var p && (p.X > plan.FacadeAt.X + 26 || p.Y < plan.FacadeAt.Y + 27.5f || p.X < plan.FacadeAt.X - 72 || Math.Abs(p.X - plan.FacadeAt.X) < 10)); // voies, blocs, butte et allée
        bool Rim(int c) => !apron.Contains(c + 1) || !apron.Contains(c - 1) || !apron.Contains(c + w) || !apron.Contains(c - w);
        var tent = free.Where(c => !Rim(c)).OrderByDescending(c => Center(c).DistanceTo(gate) + Center(c).DistanceTo(store) * 0.6f).FirstOrDefault(-1);
        if (tent >= 0)
        {
            var t = Center(tent);
            Place("physician_tent_2x2_idle", t.X, t.Y);
            Animate("duo_chat_se", t.X + 1.6f, t.Y + 0.9f, 3f);
            free.RemoveAll(c => Center(c).DistanceTo(t) < 2.4f);
        }
        // Medjay en faction de part et d'autre de l'entrée : la nécropole royale était gardée.
        foreach (float side in new[] { -1f, 1f })
            if (plan.Apron.Select(Center).Where(p => p.DistanceTo(gate) is > 1.6f and < 3.2f && (p.X - gate.X) * side > 0.4f && Path(p, gate, dump) > 0.7f && Path(p, gate, store) > 0.7f).OrderBy(p => p.DistanceTo(gate)).Cast<Vector2?>().FirstOrDefault() is { } post)
                Place("garde_stand_s_0", post.X, post.Y);
        Animate("contremaitre_order_se", gate.X + (dump.X > store.X ? 1.6f : -1.6f) * 0.8f, gate.Y + (_sim.IsRockTemple ? 3.2f : _sim.IsStatue ? 5.6f : _sim.IsBuilt ? 3.4f : -1.9f), 3f);
        Deposits(gate, free, c => Center(c));
        foreach (int c in free)
        {
            uint h = Hash(c % w, c / w);
            int v = 1 + (int)(h / 4096 % 3);
            var p = Center(c) + new Vector2(h % 50 / 100f - 0.25f, h / 64 % 50 / 100f - 0.25f);
            uint roll = h / 7 % 100;
            string? name = Rim(c)
                ? roll < 16 ? v == 1 ? "rock_large" : v == 2 ? "rock_medium" : "rock_small" : roll < 27 ? $"scrub_f0{v}" : null // vallée sans eau : ni acacia ni tamaris
                : roll < 3 ? "rock_small" : roll < 5 ? $"scrub_f0{v}" : null;
            if (name != null) Place(name, p.X, p.Y, flip: (h & 1) == 0);
        }
    }

    // ------------------------------------------------------------------ dépôts de fondation

    /// <summary>Petites fosses devant l'entrée, hors des passages : ouvertes et garnies pendant le rite, puis rebouchées.</summary>
    private void Deposits(Vector2 gate, List<int> free, Func<int, Vector2> center)
    {
        if (_sim.Config.Tomb.Deposits is not { } def) return;
        for (int k = 0; k < def.Count && free.Count > 0; k++)
        {
            int c = free.OrderBy(o => center(o).DistanceTo(gate)).First();
            var p = center(c);
            free.RemoveAll(o => center(o).DistanceTo(p) < 1.3f);
            var pit = new Deposit { Position = Iso.ToScreen(p.X, p.Y) - new Vector2(0, 14) };
            _entities.AddChild(pit);
            _deposits.Add(pit);
            pit.Gifts.Add(Place("tresor_vase", p.X - 0.12f, p.Y + 0.02f));
            pit.Gifts.Add(Place("tresor_jarre", p.X + 0.16f, p.Y - 0.1f, flip: k % 2 == 0));
            pit.At = p;
        }
        _priest = Place("pretre_stand_s_0", gate.X, gate.Y);
        ShowDeposits();
    }

    private void ShowDeposits()
    {
        if (_priest == null) return;
        int buried = _sim.DepositsBuried;
        for (int k = 0; k < _deposits.Count; k++) _deposits[k].Set(k < buried ? 2 : k == buried ? 1 : 0);
        _priest.Visible = buried < _deposits.Count;
        if (_priest.Visible) Pose(_priest, "pretre_stand_s_0", _deposits[buried].At.X - 0.5f, _deposits[buried].At.Y - 0.5f, 0, false);
    }

    private partial class Deposit : Node2D
    {
        public Vector2 At;
        public readonly List<Sprite2D> Gifts = new();
        private int _state = -1;

        /// <summary>0 = rien encore, 1 = fosse ouverte et garnie, 2 = rebouchée.</summary>
        public void Set(int state)
        {
            if (state == _state) return;
            _state = state;
            foreach (var g in Gifts) g.Visible = state == 1;
            QueueRedraw();
        }

        public override void _Draw()
        {
            if (_state <= 0) return;
            Vector2[] Oval(float size, float dy) => Enumerable.Range(0, 20).Select(k => new Vector2(Mathf.Cos(k * Mathf.Tau / 20) * 46 * size, Mathf.Sin(k * Mathf.Tau / 20) * 23 * size + 14 + dy)).ToArray();
            if (_state == 2) { DrawColoredPolygon(Oval(1, 0), new Color("a9814f", 0.55f)); DrawColoredPolygon(Oval(0.7f, -3), new Color("d8b47c", 0.7f)); return; }
            DrawColoredPolygon(Oval(1.12f, 0), new Color("e2c391", 0.8f));
            DrawColoredPolygon(Oval(1, 0), new Color("6d4a2c"));
            DrawColoredPolygon(Oval(0.86f, 3), new Color("3d281a"));
        }
    }

    // ------------------------------------------------------------------ mobilier funéraire

    /// <summary>Le trésor du roi, adossé aux parois du fond, loin des portes et du sarcophage.</summary>
    private void Furnish()
    {
        var plan = _sim.Plan;
        int sx = plan.SarcophagusCell % plan.Width, sy = plan.SarcophagusCell / plan.Width;
        for (int r = 0; r < plan.RoomCells.Length; r++)
        {
            string type = _sim.Config.Tomb.Rooms[r].Type;
            var (items, share) = type switch
            {
                "annexe" when _sim.IsTemple => (new[] { "tresor_vase", "tresor_coffrets", "tresor_jarre", "stock_beer_1x1_lvl2", "tresor_vase" }, 4),
                _ when _sim.IsTemple => (Array.Empty<string>(), 1),
                "chambre_funeraire" => (new[] { "tresor_naos", "chacal_brancard", "coffre_dore+canopes_albatre", "lit_dore_lions", "fauteuil_dore+faucon_dore", "anubis_dore+canopes_quatre" }, 7),
                "annexe" => (new[] { "coffre_ouchebtis_peint+statuette_doree", "barque_modele_dais+tresor_vase", "coffre_anubis_peint+coffre_dore", "lit_dore_lions", "canopes_quatre+tresor_jarre", "osiris_vegetant+anubis_dore", "bateau_maquette+faucon_dore", "stock_beer_1x1_lvl2" }, 4),
                "salle" => (new[] { "char_dore_petit", "coffre_anubis_peint+tresor_vase", "lit_dore_lions", "fauteuil_dore+statuette_doree", "bateau_maquette+tresor_jarre", "coffre_dore+coffre_ouchebtis_peint" }, 7),
                _ => (Array.Empty<string>(), 1),
            };
            if (items.Length == 0) continue;
            var cells = plan.RoomCells[r].Select(k => plan.Cells[k]).ToList();
            var doors = plan.Cells.Where(c => c.Gate && cells.Any(o => Math.Abs(o.X - c.X) + Math.Abs(o.Y - c.Y) <= 1)).ToList();
            bool Rock(int x, int y) => plan.CellAt[y * plan.Width + x] < 0;
            var spots = cells.Where(c => !c.Gate && (Rock(c.X - 1, c.Y) || Rock(c.X, c.Y - 1)) && !plan.Pillars.ContainsKey(c.Cell - 1) && !plan.Pillars.ContainsKey(c.Cell - plan.Width)
                    && doors.All(d => Math.Abs(d.X - c.X) + Math.Abs(d.Y - c.Y) > 1) && Math.Max(Math.Abs(c.X - sx), Math.Abs(c.Y - sy)) > 1)
                .OrderBy(c => c.X + c.Y).ToList();
            int budget = Math.Clamp(cells.Count / share, 1, 6), n = r;
            if (type == "chambre_funeraire") n = 0;
            foreach (var c in spots)
            {
                if (budget == 0) break;
                if (_taken.Any(t => Math.Max(Math.Abs(t.x - c.X), Math.Abs(t.y - c.Y)) < 2)) continue;
                _taken.Add((c.X, c.Y));
                string name = items[n++ % items.Length];
                // Le lit et le coffre longent la paroi : dessinés le long de y, retournés contre l'autre paroi.
                bool flip = Rock(c.X, c.Y - 1) && !Rock(c.X - 1, c.Y);
                float deep = _sim.DepthAt(c.X + 0.5f, c.Y + 0.5f);
                // « a+b » : deux pièces côte à côte le long de la paroi.
                var pair = name.Split('+');
                for (int k = 0; k < pair.Length; k++)
                {
                    float side = pair.Length == 1 ? 0 : k == 0 ? -0.4f : 0.38f, x = c.X + 0.5f + (flip ? side : 0), y = c.Y + 0.5f + (flip ? 0 : side);
                    if (Furniture.Has(pair[k])) _inside.AddChild(Furniture.New(pair[k], x, y, deep, Lift(deep), flip));
                    else Place(pair[k], x, y, deep, flip);
                }
                budget--;
            }
        }
        float d = _sim.DepthAt(sx + 0.5f, sy + 0.5f);
        Animate("fx_sparkle", sx + 0.9f, sy + 0.9f, 7f, d, 46);
    }

    // ------------------------------------------------------------------ animation

    public void Refresh(double delta, float alpha)
    {
        if (_sim.Today) return;
        ShowDeposits();
        _shore?.Refresh((float)delta * Math.Min(_sim.Speed, 3));
        _time += (float)delta * Math.Min(_sim.Speed, 3);
        for (int i = 0; i < _loops.Count; i++)
        {
            var (s, frames, fps, lift) = _loops[i];
            SpriteBank.Show(s, frames[(int)(_time * fps + i * 1.7f) % frames.Length], false, lift);
        }
        Caravan((float)delta * Math.Min(_sim.Speed, 3));
        int level = Math.Min(_heap.Count * 4, (_sim.DumpedBaskets + 11) / 12);
        if (level != _heapLevel)
        {
            _heapLevel = level;
            for (int k = 0; k < _heap.Count; k++)
            {
                int l = Math.Clamp(level - k * 4, 0, 4);
                _heap[k].Visible = l > 0;
                if (l > 0) SpriteBank.Show(_heap[k], SpriteBank.Get($"stock_rubble_1x1_lvl{l}"));
            }
        }
        if (_sim.IsComplete && !_furnished) { _furnished = true; Furnish(); }
        Coffin(alpha);
    }

    /// <summary>À chaque salaire, trois ânes montent le grain au dépôt puis repartent. Aux grandes vitesses, une caravane à la fois.</summary>
    private void Caravan(float dt)
    {
        if (_sim.Supply is not { } s) return;
        int level = Math.Clamp((int)MathF.Ceiling(s.MonthsLeft(_sim.Workers.Count) / Simulation.Supply.SupplyState.GranaryMonths * 4), 0, 4);
        if (level != _grainLevel && _grain != null)
        {
            _grainLevel = level;
            _grain.Visible = level > 0;
            if (level > 0) SpriteBank.Show(_grain, SpriteBank.Get($"stock_grain_1x1_lvl{level}"));
        }
        const float speed = 1.3f, unload = 2.5f, gap = 1.3f;
        float way = _from.DistanceTo(_to), trip = 2 * way / speed + unload;
        if (s.Deliveries != _deliveries && _caravan > trip + 3 * gap) _caravan = 0;
        _deliveries = s.Deliveries;
        if (_caravan > trip + 3 * gap) return;
        _caravan += dt;
        for (int k = 0; k < _donkeys.Count; k++)
        {
            float t = _caravan - k * gap;
            _donkeys[k].Visible = t > 0 && t < trip;
            if (!_donkeys[k].Visible) continue;
            float there = way / speed, share = t < there ? t / there : t < there + unload ? 1 : 1 - (t - there - unload) / there;
            // De front au dépôt, chacun à sa place.
            var side = new Vector2(_from.Y - _to.Y, _to.X - _from.X).Normalized() * (k - 1) * 0.7f;
            var p = _from.Lerp(_to, share) + side;
            var d = (t < there + unload ? 1 : -1) * (_to - _from);
            int dir = Clip.Direction(d.X, d.Y), frame = t > there && t < there + unload ? 0 : (int)(t * 8) % _walk.Length;
            _donkeys[k].Position = Iso.ToScreen(p.X, p.Y);
            SpriteBank.Show(_donkeys[k], _walk.Frame(dir, frame), Clip.Mirrored(dir));
        }
    }

    private void Coffin(float alpha)
    {
        _coffin.Visible = _sim.ProcessionActive || _sim.IsComplete;
        if (!_coffin.Visible) return;
        float pos = Mathf.Lerp(_sim.PrevProcessionPos, _sim.ProcessionPos, alpha);
        var (x, y) = _sim.ProcessionPoint(pos);
        var (nx, ny) = _sim.ProcessionPoint(pos - 0.5f);
        if (Mathf.Abs(x - nx) + Mathf.Abs(y - ny) > 0.05f) _coffinFlip = Mathf.Abs(y - ny) > Mathf.Abs(x - nx);
        if (_sim.IsStatue)
        {
            float deep = _sim.DepthAt(x, y);
            _coffin.Position = Iso.ToScreen(x, y) - new Vector2(0, deep * WorkerRenderer.SortPerLayer);
            SphinxView.ShowKing(_coffin, _coffinFlip, Lift(deep));
            return;
        }
        if (_sim.IsBuilt)
        {
            // La barque d'Amon entre par la porte et suit la nef, ou la cour.
            _coffin.Position = Iso.ToScreen(x, y);
            _coffin.Visible = _hallSeen?.Invoke() ?? true;
            FacadeView.Show(_coffin, _coffinFlip ? "barque_y" : "barque_x");
            return;
        }
        if (!_sim.IsRockTemple) { Pose(_coffin, "tresor_sarcophage", x, y, _sim.DepthAt(x, y), _coffinFlip); return; }
        // La barque du dieu, sur son traîneau ; du dehors, elle disparaît en passant la porte.
        _coffin.Position = Iso.ToScreen(x, y);
        _coffin.Visible = _inside.Visible || y > _sim.Plan.FacadeAt.Y - 0.5f;
        FacadeView.Show(_coffin, _coffinFlip ? "barque_y" : "barque_x");
    }
}
