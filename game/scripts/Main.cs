using System.Diagnostics;
using System.Globalization;
using Godot;
using Imhotep.Simulation.Core;
using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.Save;
using Imhotep.Simulation.World;

namespace Imhotep.Game;

/// <summary>
/// Point d'entrée du prototype Djéser. Charge la définition du monument (data/monuments/*.json),
/// construit la simulation, puis les couches de rendu : sol (TileMapLayer), entités triées en Y
/// (monument et rampe par lots, blocs en circulation, traîneaux, bateau, personnages), caméra et panneaux.
///
/// Arguments (après « -- ») : --monument djeser --workers 220 --sledges 44 --prebuilt 0 --seed 1234 --bench 40
/// </summary>
public partial class Main : Node2D, IMonumentScene
{
    public Simulation.Simulation Sim { get; private set; } = null!;
    public IsoCamera Camera { get; private set; } = null!;
    public BlockRenderer Blocks { get; private set; } = null!;
    public WorkerRenderer Workers { get; private set; } = null!;
    public LogisticsRenderer Logistics { get; private set; } = null!;
    private WaterBearers _water = null!;
    public Scenery Scenery { get; private set; } = null!;

    /// <summary>Monument et part déjà bâtie imposés par les mesures ; null en jeu.</summary>
    internal static (string Monument, float Prebuilt)? Forced;

    /// <summary>Durée de la dernière image côté C# : simulation et mise à jour des sprites, hors rendu du moteur.</summary>
    public double LogicMs { get; private set; }
    /// <summary>Détail de cette durée, en ms : pas de simulation, pierres, personnages, traîneaux et cordes.</summary>
    internal (double Steps, double Blocks, double Workers, double Loads) Costs { get; private set; }
    /// <summary>Temps de calcul du chantier par image : au-delà, le retard s'étale sur les images suivantes.</summary>
    private const double StepBudgetMs = 5;
    private bool _measuring;
    private SimConfig _config = null!;

    private GroundRenderer _ground = null!;
    private Node2D _entities = null!;
    private PerfHud _hud = null!;
    private ConstructionHud _construction = null!;
    private KnowledgeLayer _knowledge = null!;
    private SiteTools _tools = null!;
    private bool _underground;
    /// <summary>Coupe et vues intérieures ; null si le monument n'a pas d'appartements décrits.</summary>
    public SectionView? Cutaway { get; private set; }

    string IMonumentScene.MonumentId => Sim.Plan.Definition.Id;
    bool IMonumentScene.MonumentComplete => Sim.IsComplete;
    int IMonumentScene.GameSpeed { get => Sim.Speed; set => Sim.Speed = value; }
    bool IMonumentScene.CameraControl { set => Camera.UserControl = value; }

    private float _alpha;
    private string _lastSaveInfo = "";
    private double _autosaveTimer = 120;
    private int _autosaveSlot;
    private Task? _autosaveTask;

    private string SaveDir => ProjectSettings.GlobalizePath("user://saves");

    public override void _Ready()
    {
        var args = ParseArgs(OS.GetCmdlineUserArgs());
        bool bench = args.ContainsKey("bench");
        string? campaignId = CampaignSession.CurrentMonument;
        string monumentId = campaignId ?? Forced?.Monument ?? (args.TryGetValue("monument", out var m) ? m : bench ? "djeser_benchmark" : "djeser");
        if (TombScene.IsTomb(monumentId))
        {
            // Une tombe se creuse : elle a sa propre scène.
            TombSession.Fresh = true;
            Callable.From(() => CampaignSession.OpenSite(GetTree(), monumentId)).CallDeferred();
            SetProcess(false);
            SetProcessUnhandledInput(false);
            return;
        }
        var config = new SimConfig
        {
            Monument = LoadMonument(monumentId),
            Workers = bench ? 500 : 220,
            Sledges = bench ? 60  : Simulation.Simulation.MaxTeams,
            PrebuiltFraction = GetFloat(args, "prebuilt", Forced?.Prebuilt ?? (bench ? 0.8f : 0f)),
            Seed = (uint)GetInt(args, "seed", 1234),
            Skills = bench ? null : LoadSkills(monumentId),
        }.WithMonumentCrew();
        config = config with { Workers = GetInt(args, "workers", config.Workers), Sledges = GetInt(args, "sledges", config.Sledges) };
        GD.Print($"Imhotep : {config.Monument.Name}, {config.Workers} personnages, {config.Sledges} traîneaux, graine {config.Seed}");
        var sw = Stopwatch.StartNew();
        // Ouvert depuis la carte : le chantier interrompu reprend là où il en était.
        var saved = campaignId != null ? CampaignSession.LoadSavedSite(campaignId) : null;
        saved?.AttachSkills(LoadSkills(monumentId)); // chantier commencé avant l'arrivée des connaissances
        Build(saved ?? new Simulation.Simulation(config));
        GD.Print($"Scène construite en {sw.ElapsedMilliseconds} ms ({Sim.Blocks.Count} blocs)");

        Camera = new IsoCamera { Name = "Camera" };
        AddChild(Camera);
        Camera.Position = Iso.ToScreen(Sim.Site.EntryX + 2f, Sim.Site.EntryY + 3f);
        Camera.TargetZoom = bench ? 0.5f : 0.75f;
        Camera.MakeCurrent();

        _hud = new PerfHud { Name = "Hud", ExtraLines = HudLines, Visible = bench };
        AddChild(_hud);
        _construction = new ConstructionHud { Name = "Chantier" };
        _construction.Init(this);
        AddChild(_construction);
        _tools = new SiteTools { Name = "Outils" };
        _tools.Init(this, campaignId != null);
        AddChild(_tools);
        if (campaignId != null)
        {
            var back = new CampaignReturn { Name = "RetourCarte" };
            back.Init(campaignId, () => Sim.IsComplete, () => SaveSystem.SaveToFile(Sim, CampaignSession.SitePath(campaignId)));
            AddChild(back);
        }
        _knowledge = new KnowledgeLayer { Name = "Savoir" };
        _knowledge.Init(this, args);
        AddChild(_knowledge);

        if (args.TryGetValue("focus", out var focus))
            Camera.Position = focus switch
            {
                "carriere" => Iso.ToScreen(20, Sim.Config.MapHeight / 2f),
                "galerie" => Iso.ToScreen(Sim.ShaftX + 6, Sim.ShaftY + 2),
                "ensemble" => Iso.ToScreen(Sim.Config.MapWidth / 2f, Sim.Config.MapHeight / 2f),
                "monument" => Iso.ToScreen(Sim.Plan.TileX0 + Sim.Plan.TileW / 2f, Sim.Plan.TileY0 + Sim.Plan.TileD / 2f),
                "arete" => Iso.ToScreen(Sim.Plan.TileX0 + Sim.Plan.TileW - 1f, Sim.Plan.TileY0 + Sim.Plan.TileD - 1f),
                "rampe" => Iso.ToScreen(Sim.Site.CorridorTiles.X0 + 2f, Sim.Site.BandCenterY),
                "village" => Iso.ToScreen(Sim.Site.EntryX - 3f, Sim.Site.YardTiles.Y1 + 17f),
                "entrepot" => Iso.ToScreen(Sim.Site.YardTiles.X1 - 3f, Sim.Site.YardTiles.Y0 + 3f),
                "quai" => Iso.ToScreen(Sim.Site.NileX0 - 2f, Sim.Site.EntryY),
                _ => Camera.Position,
            };

        if (args.ContainsKey("nohud")) { _hud.Visible = false; _construction.Visible = false; _tools.HideHud(); _knowledge.HideHud(); }
        if (args.ContainsKey("perf")) _hud.Visible = true;
        if (args.TryGetValue("speed", out var speedArg)) Sim.Speed = int.Parse(speedArg, CultureInfo.InvariantCulture);
        if (args.TryGetValue("advance", out var adv))
        {
            // Avance rapide sans rendu (captures, démonstrations) : N secondes de jeu.
            int ticks = (int)(float.Parse(adv, CultureInfo.InvariantCulture) * Sim.Config.TickRate);
            for (int t = 0; t < ticks && !Sim.IsComplete; t++) Sim.Step();
            Blocks.Refresh();
        }

        if (focus == "halage") // le traîneau chargé le plus haut
        {
            var sl = Sim.Sledges;
            int top = -1;
            for (int s = 0; s < sl.Count; s++) if (sl.Block[s] >= 0 && sl.HasRoute(s) && Sim.Blocks.State[sl.Block[s]] == BlockState.Hauling && (top < 0 || sl.Z[s] > sl.Z[top])) top = s;
            if (top >= 0) Camera.Position = Iso.ToScreen(sl.X[top], sl.Y[top]) - new Vector2(0, sl.Z[top] * Workers.LayerPx);
        }
        if (args.ContainsKey("select")) Logistics.SelectedBlock = GetInt(args, "select", -1);
        if (args.ContainsKey("reload")) { QuickSave(); QuickLoad(); GD.Print(_lastSaveInfo); }

        if (args.ContainsKey("open")) Opened = true;
        if (args.ContainsKey("learn")) for (int k = 0; k < Sim.Skills?.Progress.Length; k++) Sim.Skills.Learn(k, 1f, "");
        if (args.TryGetValue("dig", out var dig))
        {
            // Captures : appartements creusés et parés sans attendre.
            foreach (int c in Sim.DigPlan.Take((int)(Sim.DigPlan.Count * float.Parse(dig, CultureInfo.InvariantCulture)))) Sim.Grid.Cells[c] = Terrain.Gallery;
            if (dig == "1") foreach (int c in Sim.FinishPlan) Sim.Grid.Cells[c] = Terrain.Adorned;
            Sim.Grid.LevelVersion[Grid.Underground]++;
        }
        if (args.TryGetValue("essai", out var trial)) { Sim.StartTrial(Sim.Skills!.Catalogue.IndexOf(trial)); for (int t = 0; t < 25 * Sim.Config.TickRate; t++) Sim.Step(); Camera.Position = Iso.ToScreen(Sim.TrialGround.X, Sim.TrialGround.Y); }
        if (args.TryGetValue("atelier", out var stone)) DemoWorkshop(stone);
        if (args.ContainsKey("connaissances")) _tools.ToggleSkills();
        if (args.TryGetValue("screenshot", out var shotPath)) CaptureLater(shotPath, GetFloat(args, "shot-delay", 3f), GetFloat(args, "zoom", 0.5f), args.ContainsKey("underground"));

        _config = config;
        if (args.TryGetValue("bench-avancements", out var fractions))
        {
            _measuring = true;
            _construction.Visible = false;
            var bm = new MonumentBench { Name = "Mesures" };
            AddChild(bm);
            bm.Init(this, fractions, GetFloat(args, "bench-duree", 4f));
        }
        if (args.TryGetValue("bench", out var benchSeconds))
        {
            var benchmark = new Benchmark { Name = "Benchmark" };
            AddChild(benchmark);
            benchmark.Init(this, float.Parse(benchSeconds, CultureInfo.InvariantCulture));
        }
    }

    /// <summary>Connaissances propres au monument (connaissances_&lt;id&gt;.json), sinon le fichier commun.</summary>
    private static Simulation.Skills.SkillCatalogue LoadSkills(string id)
    {
        string own = $"res://data/connaissances_{id}.json";
        return Simulation.Skills.SkillCatalogue.FromJson(Godot.FileAccess.GetFileAsString(Godot.FileAccess.FileExists(own) ? own : "res://data/connaissances.json"));
    }

    /// <summary>Lit une définition de monument fournie avec le jeu (res://data/monuments/&lt;id&gt;.json).</summary>
    private static MonumentDefinition LoadMonument(string id)
    {
        string path = $"res://data/monuments/{id}.json";
        if (!Godot.FileAccess.FileExists(path)) throw new FileNotFoundException($"Monument introuvable : {path}");
        return MonumentDefinition.FromJson(Godot.FileAccess.GetFileAsString(path));
    }

    /// <summary>(Re)construit les couches de rendu pour une simulation (au démarrage et au chargement).</summary>
    internal void Rebuild(float prebuilt) => Build(new Simulation.Simulation(_config with { PrebuiltFraction = prebuilt }));

    private void Build(Simulation.Simulation sim)
    {
        _ground?.QueueFree();
        _entities?.QueueFree();
        Blocks?.QueueFree();
        Workers?.QueueFree();
        Logistics?.QueueFree();
        _water?.QueueFree();
        Scenery?.QueueFree();
        Cutaway?.QueueFree();
        Cutaway = null;

        Sim = sim;
        Iso.UseMonument(sim.Plan.Definition.Smooth, sim.Plan.Definition.BlockMeters);
        _ground = new GroundRenderer { Name = "Sol", ZIndex = -10 };
        AddChild(_ground);
        _ground.Init(sim);

        _entities = new Node2D { Name = "Entites", YSortEnabled = true };
        AddChild(_entities);
        Blocks = new BlockRenderer { Name = "Blocs" };
        AddChild(Blocks);
        Blocks.Init(sim.Blocks, sim.Site, sim.Plan, _entities);
        Workers = new WorkerRenderer { Name = "Personnages" };
        AddChild(Workers);
        Workers.Init(sim.Workers, _entities, sim.Sledges, elevated: sim.IsWorkerOnMonument);
        Workers.Slope = sim.Site.RampSlope;
        Logistics = new LogisticsRenderer { Name = "Logistique" };
        AddChild(Logistics);
        Logistics.Init(sim, Workers, _entities);
        _water = new WaterBearers { Name = "Verseurs" };
        AddChild(_water);
        _water.Init(sim, Workers, _entities);
        Scenery = new Scenery { Name = "Decor" };
        AddChild(Scenery);
        Scenery.Init(sim, _entities);
        if (sim.Config.Monument is { Substructure: not null } or { Profile: not null })
        {
            _underground = false;
            Cutaway = sim.Config.Monument.Profile != null ? new ProfileView() : new CutawayView();
            Cutaway.Name = "Coupe";
            AddChild(Cutaway);
            Cutaway.Init(this);
        }
        SetUnderground(_underground);
    }

    /// <summary>Pyramide ouverte en son milieu, pour voir les projets emboîtés.</summary>
    public bool Opened { get; set; }
    private float _opening;

    /// <summary>Ouvre ou referme la pyramide. Une coupe nord-sud, elle, reste toujours ouverte.</summary>
    public void ToggleOpened()
    {
        if (Cutaway?.View is null or SiteView.Outside || Cutaway is CutawayView { View: SiteView.Cutaway }) Opened = !Opened;
    }

    /// <summary>De 0 (fermée) à 1 (moitié avant retirée).</summary>
    public float Opening => _opening;

    /// <summary>Les rangées de devant s'effacent une à une, puis reviennent.</summary>
    private void UpdateOpening(float delta)
    {
        float goal = Opened ? 1 : 0;
        if (_opening == goal && (goal > 0) == (Math.Min(Blocks.CutRow, Blocks.CutColumn) != int.MaxValue)) return;
        _opening = Mathf.MoveToward(_opening, goal, delta / 0.9f);
        if (Sim.Plan.Definition.Profile != null)
        {
            // Coupe nord-sud : c'est la moitié est qui s'efface.
            int width = Sim.Plan.Definition.Base.Width, east = Sim.Plan.OriginBX + width;
            int column = _opening <= 0 ? int.MaxValue : east - Mathf.RoundToInt(_opening * (width / 2));
            Blocks.CutColumn = _ground.CutColumn = column;
            float cx = column / 2f, ex = east / 2f, ny = Sim.Plan.TileY0, sy = ny + Sim.Plan.TileD;
            Workers.Hidden = Logistics.Hidden = column < east ? (x, y, z) => z > 0.2f && x >= cx && x < ex && y >= ny && y < sy : null;
            return;
        }
        int depth = Sim.Plan.Definition.Base.Depth, front = Sim.Plan.OriginBY + depth;
        int row = _opening <= 0 ? int.MaxValue : front - Mathf.RoundToInt(_opening * (depth / 2));
        Blocks.CutRow = _ground.CutRow = row;
        Func<float, float, float, bool>? hidden = null;
        if (row < front)
        {
            float x0 = Sim.Plan.TileX0, x1 = x0 + Sim.Plan.TileW, y0 = row / 2f, y1 = front / 2f;
            hidden = (x, y, z) => z > 0.2f && x >= x0 && x < x1 && y >= y0 && y < y1;
        }
        Workers.Hidden = Logistics.Hidden = hidden;
    }

    /// <summary>Extérieur, coupe ou intérieur. Sans appartements, la coupe et l'intérieur montrent la galerie d'essai.</summary>
    public void Show(SiteView view)
    {
        if (Cutaway == null) SetUnderground(view != SiteView.Outside);
        else { Logistics.SelectedBlock = -1; Opened = view == SiteView.Cutaway || view == SiteView.Inside && (Opened || Cutaway is ProfileView); Cutaway.Go(view); }
    }

    /// <summary>Réglages de la vue en coupe sur tout ce qui est en surface.</summary>
    internal void Cut(Material? material, Vector4 slab, float cut, float opacity, bool hidden)
    {
        _entities.Material = Logistics.GroundMaterial = material;
        _ground.Cut(slab, cut, opacity);
        _ground.Visible = _entities.Visible = !hidden;
        Blocks.Opacity = opacity;
        Scenery.Sky = 1 - cut;
    }

    private WorkshopScreen? _workshop;
    private bool _hudShown = true;
    internal WorkshopScreen? Workshop => _workshop;

    /// <summary>Ouvre ou ferme l'atelier du tailleur. Le chantier est figé tant qu'il est ouvert (§11).</summary>
    public void ToggleWorkshop()
    {
        bool leaving = _workshop != null;
        Camera.UserControl = leaving;
        Visible = leaving; // l'atelier couvre tout l'écran : inutile de dessiner le chantier derrière
        if (leaving) _construction.Visible = _hudShown; else (_hudShown, _construction.Visible) = (_construction.Visible, false);
        if (_workshop != null) { _workshop.QueueFree(); _workshop = null; return; }
        _workshop = new WorkshopScreen { Name = "Atelier" };
        _workshop.Init(ToggleWorkshop);
        AddChild(_workshop);
    }

    /// <summary>Vérification : le chantier est identique, octet pour octet, avant et après une partie.</summary>
    private async void DemoWorkshop(string what)
    {
        byte[] before = SaveSystem.Serialize(Sim);
        ToggleWorkshop();
        var p = what.Split(':');
        if (p.Length > 1) _workshop!.Play(int.Parse(p[0]), int.Parse(p[1]), p.Contains("poli"), p.Contains("regle"), p.Contains("fini"));
        await ToSignal(GetTree().CreateTimer(2), SceneTreeTimer.SignalName.Timeout);
        GD.Print($"Chantier pendant le mini-jeu : {(before.AsSpan().SequenceEqual(SaveSystem.Serialize(Sim)) ? "inchangé" : "MODIFIÉ")}");
    }

    public void SetUnderground(bool on)
    {
        _underground = on;
        _ground.Underground = on;
        Scenery.Underground = on;
        Blocks.SetVisible(!on);
        Workers.Underground = on;
        Logistics.Underground = on;
    }

    public override void _Process(double delta)
    {
        if (_workshop != null) return; // mini-jeu ouvert : rien ne bouge sur le chantier
        long start = Stopwatch.GetTimestamp();
        _alpha = Sim.Advance(delta, StepBudgetMs);
        double steps = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        UpdateOpening((float)delta);
        Blocks.Refresh();
        double blocks = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        var view = Camera.VisibleWorldRect();
        float zoom = Camera.Zoom.X;
        _entities.TextureFilter = SpriteBank.FilterFor(zoom * Iso.Figure);
        Workers.Celebrate = Sim.IsComplete;
        Workers.UpdateSprites(_alpha, delta, view, zoom, Sim.Speed, Sim.Pace);
        double workers = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        Logistics.UpdateSprites(_alpha, view, zoom);
        double loads = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        Costs = (steps, blocks - steps, workers - blocks, loads - workers);
        _water.UpdateSprites(_alpha, delta, view, !_underground, Sim.Pace);
        Scenery.Refresh(delta, view, Sim.Speed, Sim.Pace);
        _ground.Refresh(delta, view, zoom, Sim.Speed);
        Cutaway?.Refresh(delta, _alpha, Sim.Speed);
        LogicMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;

        if (_measuring) return; // une mesure n'écrit rien dans les sauvegardes du joueur
        _autosaveTimer -= delta;
        if (_autosaveTimer <= 0 && (_autosaveTask == null || _autosaveTask.IsCompleted))
        {
            _autosaveTimer = 120;
            // Sérialisation entre deux ticks sur le thread principal (rapide), écriture disque en arrière-plan.
            byte[] bytes = SaveSystem.Serialize(Sim);
            string path = Path.Combine(SaveDir, $"autosave_{_autosaveSlot}.imhsave");
            _autosaveSlot = (_autosaveSlot + 1) % 3;
            _autosaveTask = Task.Run(() => SaveSystem.WriteAtomic(bytes, path));
            _lastSaveInfo = $"Sauvegarde auto : {Path.GetFileName(path)}";
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } click)
        {
            if (Cutaway is { Mix: > 0.5f } cut)
            {
                cut.SelectedRoom = cut.RoomUnder(GetGlobalMousePosition());
                return;
            }
            Logistics.SelectedBlock = _underground ? -1 : PickBlock(GetGlobalMousePosition());
            return;
        }
        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
        {
            Logistics.SelectedBlock = -1;
            if (Cutaway != null) Cutaway.SelectedRoom = -1;
            return;
        }
        if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;
        switch (key.Keycode)
        {
            case Key.Tab: Show(Cutaway == null ? _underground ? SiteView.Outside : SiteView.Inside : (SiteView)(((int)Cutaway.View + 1) % 3)); break;
            case Key.C: ToggleOpened(); break;
            case Key.Space: Sim.Speed = Sim.Speed == 0 ? 1 : 0; break;
            case >= Key.Key1 and <= Key.Key9 when key.Keycode - Key.Key1 < Sim.SpeedLevels.Length: Sim.Speed = Sim.SpeedLevels[(int)(key.Keycode - Key.Key1)]; break;
            case Key.Escape: Logistics.SelectedBlock = -1; if (Cutaway != null) Cutaway.SelectedRoom = -1; break;
            case Key.T: ToggleWorkshop(); break;
            case Key.K: _tools.ToggleSkills(); break;
            case Key.F3: _hud.Visible = !_hud.Visible; break;
            case Key.F5: QuickSave(); break;
            case Key.F9: QuickLoad(); break;
        }
    }

    private void QuickSave()
    {
        var sw = Stopwatch.StartNew();
        string path = Path.Combine(SaveDir, "quicksave.imhsave");
        SaveSystem.SaveToFile(Sim, path);
        _lastSaveInfo = $"Sauvegardé en {sw.Elapsed.TotalMilliseconds:F1} ms ({new FileInfo(path).Length / 1024} Ko)";
    }

    private void QuickLoad()
    {
        string path = Path.Combine(SaveDir, "quicksave.imhsave");
        if (!File.Exists(path)) { _lastSaveInfo = "Aucune sauvegarde rapide (F5 d'abord)."; return; }
        var sw = Stopwatch.StartNew();
        try
        {
            var loaded = SaveSystem.LoadFromFile(path);
            loaded.AttachSkills(LoadSkills(loaded.Plan.Definition.Id));
            double loadMs = sw.Elapsed.TotalMilliseconds;
            Build(loaded);
            _lastSaveInfo = $"Chargé en {loadMs:F1} ms (+ {sw.Elapsed.TotalMilliseconds - loadMs:F0} ms de reconstruction de la scène)";
        }
        catch (SaveCorruptedException e)
        {
            _lastSaveInfo = $"Sauvegarde refusée : {e.Message}";
        }
    }

    /// <summary>Bloc sous la souris : d'abord les blocs en circulation, puis le monument de l'assise la plus haute vers le sol.</summary>
    private int PickBlock(Vector2 world)
    {
        int best = -1;
        float bestD = 22f * 22f / Math.Max(0.5f, Camera.Zoom.X);
        foreach (int b in Sim.LooseBlocks)
        {
            var (ground, z, onSledge) = Logistics.BlockScreen(b, _alpha);
            var center = ground - new Vector2(0, z * Iso.BlockLayerH + Iso.BlockLayerH / 2f + (onSledge ? 9 : 0));
            float d = center.DistanceSquaredTo(world);
            if (d < bestD) { bestD = d; best = b; }
        }
        if (best >= 0) return best;
        for (int layer = Sim.Plan.Layers - 1; layer >= 0; layer--)
        {
            // Le dessus d'un bloc de l'assise « layer » est décalé de (layer + 1) assises vers le haut.
            var g = Iso.ToGrid(world + new Vector2(0, (layer + 1) * Iso.BlockLayerH));
            int bx = (int)Mathf.Floor(g.X * 2f), by = (int)Mathf.Floor(g.Y * 2f);
            if (by >= Blocks.CutRow || bx >= Blocks.CutColumn || Sim.Site.HeightAt(bx, by) != layer + 1) continue;
            int id = Sim.Plan.BlockIdAt(bx, by, layer);
            if (id >= 0 && Sim.Blocks.IsInMonument(id)) return id;
        }
        return -1;
    }

    private string HudLines()
    {
        var st = Sim.Stats;
        string speed = Sim.Speed == 0 ? "pause" : $"×{Sim.Speed}";
        return
            $"Simulation : tick {st.AvgTickMs:F3} ms (max {st.MaxTickMs:F2})   jeu {speed}   tick n° {Sim.Tick}\n" +
            $"Pathfinding : {st.LastPathCount} chemins ce tick, {st.PendingPaths} en attente, {st.PathsTotal} au total\n" +
            $"Personnages : {Sim.Workers.Count} simulés, {Workers.VisibleCount} visibles, {Workers.AnimatedCount} animés cette image ; {Sim.LooseBlocks.Count} blocs en circulation\n" +
            $"Blocs : {Sim.Blocks.PlacedCount} posés / {Sim.Blocks.Count}, {Blocks.SliceCount} tranches, {Blocks.LastRebuiltSlices} reconstruites\n" +
            $"Galerie : {Sim.DugCells}/{Sim.DigPlan.Count} cases creusées   vue : {(_underground ? "souterrain" : "surface")}   zoom {Camera.Zoom.X:F2}\n" +
            (_lastSaveInfo.Length > 0 ? _lastSaveInfo + "\n" : "");
    }

    /// <summary>Capture d'écran automatique (documentation, comparaison visuelle) puis fermeture.</summary>
    private async void CaptureLater(string path, float delay, float zoom, bool underground)
    {
        Camera.TargetZoom = zoom;
        Camera.Zoom = new Vector2(zoom, zoom);
        if (underground) SetUnderground(true);
        if (Main.ParseArgs(OS.GetCmdlineUserArgs()).TryGetValue("view", out var view))
        {
            var parts = view.Split(':');
            Opened = parts[0] == "coupe" || Cutaway is ProfileView;
            Cutaway?.Go(parts[0] == "coupe" ? SiteView.Cutaway : SiteView.Inside, true);
            if (Cutaway != null && parts.Length > 1 && Cutaway.FindRoom(parts[1]) is var room and >= 0)
            {
                Cutaway.SelectedRoom = parts.Length > 2 ? room : -1;
                Camera.Position = Cutaway.RoomCenter(room) + new Vector2(180 / zoom, -30);
                Camera.TargetZoom = zoom;
                Camera.Zoom = new Vector2(zoom, zoom);
            }
        }
        await ToSignal(GetTree().CreateTimer(delay), SceneTreeTimer.SignalName.Timeout);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print($"Capture enregistrée : {path}");
        GetTree().Quit();
    }

    // ------------------------------------------------------------------ arguments

    internal static Dictionary<string, string> ParseArgs(string[] args)
    {
        var d = new Dictionary<string, string>();
        for (int i = 0; i < args.Length; i++)
        {
            if (!args[i].StartsWith("--")) continue;
            string key = args[i][2..];
            d[key] = i + 1 < args.Length && !args[i + 1].StartsWith("--") ? args[++i] : "1";
        }
        return d;
    }

    private static int GetInt(Dictionary<string, string> a, string k, int def) =>
        a.TryGetValue(k, out var v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int r) ? r : def;

    private static float GetFloat(Dictionary<string, string> a, string k, float def) =>
        a.TryGetValue(k, out var v) && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float r) ? r : def;
}
