using System.Diagnostics;
using System.Globalization;
using Godot;
using Imhotep.Simulation.Construction;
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
public partial class Main : Node2D, IMonumentScene, IMiniMapScene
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
    private GroundworkRenderer? _works;
    private Surroundings? _around;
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
    bool IMonumentScene.MonumentResumed => Sim.Tick > 0;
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
        if (StorySession.Current is { } told) { OpenStory(told, args); return; }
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
            Skills = bench ? null : LoadSkills(monumentId), Supplied = !bench,
        }.WithMonumentCrew();
        config = config with { Workers = GetInt(args, "workers", config.Workers), Sledges = GetInt(args, "sledges", config.Sledges) };
        GD.Print($"Imhotep : {config.Monument.Name}, {config.Workers} personnages, {config.Sledges} traîneaux, graine {config.Seed}");
        var sw = Stopwatch.StartNew();
        // Ouvert depuis la carte : le chantier interrompu reprend là où il en était.
        // « --partie fichier » : une sauvegarde précise, pour les captures.
        var saved = args.TryGetValue("partie", out var file) ? SaveSystem.LoadFromFile(file) : campaignId != null ? Loading.Compute(() => CampaignSession.LoadSavedSite(campaignId)) : null;
        saved?.AttachSkills(LoadSkills(monumentId)); // chantier commencé avant l'arrivée des connaissances
        saved?.AttachSupply();
        // Mesures et avances rapides : personne pour répondre, le projet du fichier s'applique.
        _playerDecides = !bench && !args.ContainsKey("bench-avancements") && (!args.ContainsKey("advance") || args.ContainsKey("rampe") || args.ContainsKey("pente") || args.ContainsKey("demande") || args.ContainsKey("aretes") || args.ContainsKey("granit"));
        Build(saved ?? Loading.Compute(() => new Simulation.Simulation(config)));
        Loading.At(0.8f);
        GD.Print($"Scène construite en {sw.ElapsedMilliseconds} ms ({Sim.Blocks.Count} blocs)");

        Camera = new IsoCamera { Name = "Camera" };
        AddChild(Camera);
        // On ouvre sur le monument, au milieu de ce que les panneaux laissent voir.
        var window = GetViewportRect().Size;
        var (zoom, middle) = OpeningView(HudFrame.Free(window).Size);
        Camera.TargetZoom = Math.Min(Camera.Fitted(0.45f), zoom);
        Camera.Position = middle + (window / 2 - HudFrame.Free(window).GetCenter()) / Camera.TargetZoom;
        bool free = bench || args.ContainsKey("libre"); // « --libre » : caméra sans cadre, pour les captures
        Camera.Frame = () => free || _underground || Cutaway is { View: not SiteView.Outside } or { Moving: true } ? null : _frame;
        Camera.Widest = WidestView;
        Camera.MakeCurrent();

        _hud = new PerfHud { Name = "Hud", ExtraLines = HudLines, Visible = bench };
        AddChild(_hud);
        _construction = new ConstructionHud { Name = "Chantier" };
        _construction.Init(this);
        AddChild(_construction);
        _tools = new SiteTools { Name = "Outils" };
        _tools.Init(this);
        AddChild(_tools);
        Loading.At(0.9f);
        if (campaignId != null)
        {
            var back = new CampaignReturn { Name = "RetourCarte" };
            back.Init(campaignId, () => Sim.IsComplete, () => Simulation.Judgement.Of(Sim), () => (Sim.Foreman, Learnt()), () => SaveSystem.SaveToFile(Sim, CampaignSession.SitePath(campaignId)));
            AddChild(back);
        }
        if (Sim.Config.Monument.Ramp.Choices != null)
        {
            _ramp = new RampScreen { Name = "Rampe" };
            _ramp.Init(this);
            AddChild(_ramp);
        }
        if (Sim.Config.Monument.Flaws != null)
        {
            _flaw = new FlawScreen { Name = "Malfaçon" };
            _flaw.Init(this);
            AddChild(_flaw);
        }
        if (Sim.Config.Monument.Faces is { CanBend: true })
        {
            _slope = new SlopeScreen { Name = "Pente" };
            _slope.Init(this);
            AddChild(_slope);
        }
        if (Sim.HasEdges)
        {
            _edge = new EdgeScreen { Name = "Arêtes" };
            _edge.Init(this);
            AddChild(_edge);
        }
        if (Sim.HasGranite)
        {
            _granite = new GraniteScreen { Name = "Granit" };
            _granite.Init(this);
            AddChild(_granite);
        }
        if (Sim.HasDemands)
        {
            _demand = new DemandScreen { Name = "Demande du roi" };
            _demand.Init(this);
            AddChild(_demand);
        }
        if (Sim.HasFlood)
        {
            _flood = new FloodScreen { Name = "Crue" };
            _flood.Init(this);
            AddChild(_flood);
        }
        _judgement = new JudgementScreen { Name = "Jugement" };
        _judgement.Oaths = () => Sim.Foreman;
        _judgement.Init(monumentId, Sim.Plan.Definition.Name, () => Sim.Config.Monument.Reign, () => Simulation.Judgement.Of(Sim), () => Occupied || !HudShown || _finale is { Holding: true });
        AddFinale(args);
        if (Sim.IsComplete && !args.ContainsKey("jugement")) _judgement.Skip(); // « --jugement » : pour les captures
        AddChild(_judgement);
        AddToday();
        var oaths = new OathWatch { Name = "Serments" };
        oaths.Init(monumentId, () => Sim.Foreman, () => Simulation.Judgement.SoFar(Sim), () => Sim.Supply, () => Sim.IsComplete);
        AddChild(oaths);
        _knowledge = new KnowledgeLayer { Name = "Savoir" };
        _knowledge.Init(this, args);
        AddChild(_knowledge);
        // Un chantier neuf de la campagne choisit d'abord son contremaître. « --contremaitre » : le même écran, pour les captures.
        if (saved == null && (campaignId != null || args.ContainsKey("contremaitre")))
        {
            var helped = Sim.Skills?.Inherit(CampaignSession.Progress.Skills) ?? new();
            string carried = helped.Count == 0 ? "" : "Tes hommes n'arrivent pas les mains vides. Déjà en partie appris : " + string.Join(", ", helped.Select(k => Sim.Skills!.Catalogue.Skills[k].Name.ToLower())) + ".";
            _foreman = new ForemanScreen { Name = "Contremaître" };
            _foreman.Init(monumentId, Sim.Config.Monument.Reign?.Judgement?.Expected ?? 0, false, carried, () => _knowledge.Reading, v => Sim.Speed = v, man => Sim.Lead(man));
        }
        AddMoments();
        AddTutorial(args);
        AddZooms(args);
        if (_foreman != null) AddChild(_foreman);
        Loading.At(1);

        if (args.TryGetValue("focus", out var focus))
            Camera.Position = focus switch
            {
                "carriere" or "monument" or "quai" or "puits" or "entree" => PlaceOf(focus),
                "galerie" => Iso.ToScreen(Sim.ShaftX + 6, Sim.ShaftY + 2),
                "ensemble" => Iso.ToScreen(Sim.Config.MapWidth / 2f, Sim.Config.MapHeight / 2f),
                "temple" when Sim.Camp.FirstOrDefault(b => b.Kind == Simulation.Simulation.TempleKind) is { Width: > 0 } t => Iso.ToScreen(t.X + t.Width / 2f, t.Y + t.Depth / 2f),
                "arete" => Iso.ToScreen(Sim.Plan.TileX0 + Sim.Plan.TileW - 1f, Sim.Plan.TileY0 + Sim.Plan.TileD - 1f),
                "rampe" => Iso.ToScreen(Sim.Plan.TileX0 - 4f, Sim.Site.BandCenterY),
                "village" => Iso.ToScreen(Sim.Site.EntryX - 3f, Sim.Site.YardTiles.Y1 + 17f),
                "entrepot" => Iso.ToScreen(Sim.Site.YardTiles.X1 - 3f, Sim.Site.YardTiles.Y0 + 3f),
                _ when focus.Split(',') is { Length: 2 } at => Iso.ToScreen(float.Parse(at[0], CultureInfo.InvariantCulture), float.Parse(at[1], CultureInfo.InvariantCulture)), // case « x,y »
                _ => Camera.Position,
            };

        if (args.ContainsKey("nohud")) { _hud.Visible = false; _construction.SetShown(false); _tools.HideHud(); _knowledge.HideHud(); }
        if (args.ContainsKey("perf")) _hud.Visible = true;
        if (args.TryGetValue("speed", out var speedArg)) Sim.Speed = int.Parse(speedArg, CultureInfo.InvariantCulture);
        if (args.TryGetValue("projet-rampe", out var plan) && plan.Split(':') is { Length: 3 } r) // pente:largeur:poteaux, pour les captures
            for (int g = 0; g < Sim.Plan.Stages.Count; g++) Sim.DesignRamp(g, int.Parse(r[0]), int.Parse(r[1]), r[2] == "1");
        if (args.TryGetValue("repos", out var rest)) Sim.SetResting(int.Parse(rest));
        if (args.TryGetValue("advance", out var adv))
        {
            // Avance rapide sans rendu (captures, démonstrations) : N secondes de jeu.
            int ticks = (int)(float.Parse(adv, CultureInfo.InvariantCulture) * Sim.Config.TickRate);
            for (int t = 0; t < ticks && !Sim.IsComplete; t++) Sim.Step();
            if (Sim.Told) Blocks.Bedrock = Mathf.SmoothStep(0, 1, Mathf.Clamp((Sim.StoryNow.Ground - 0.12f) / 0.5f, 0, 1));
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
            if (dig == "1") Sim.FinishPit();
            if (dig == "1") foreach (int c in Sim.FinishPlan) Sim.Grid.Cells[c] = Terrain.Adorned;
            Sim.Grid.LevelVersion[Grid.Underground]++;
        }
        if (args.TryGetValue("essai", out var trial)) { Sim.StartTrial(Sim.Skills!.Catalogue.IndexOf(trial)); for (int t = 0; t < 25 * Sim.Config.TickRate; t++) Sim.Step(); Camera.Position = Iso.ToScreen(Sim.TrialGround.X, Sim.TrialGround.Y); }
        if (args.TryGetValue("atelier", out var stone)) DemoWorkshop(stone);
        if (args.TryGetValue("page", out var page)) _construction.ShowPage(page);
        if (args.ContainsKey("menu")) SiteMenu.Of(this).Toggle();
        if (args.ContainsKey("connaissances")) _tools.ToggleSkills();
        if (args.TryGetValue("rampe", out var how) && how != "attend") _ramp?.Open(); // « attend » : l'écran s'ouvre quand le chantier en a besoin
        if (args.TryGetValue("pente", out var slope)) // « ouvre » : l'écran ; sinon les ordres, pour les captures
        {
            if (slope == "ouvre") _slope?.Open(); else Sim.OrderSlope(Enum.Parse<Simulation.SlopeOrder>(slope));
        }
        if (args.TryGetValue("aretes", out var aim)) // « ouvre » : avance jusqu'à la prochaine visée et ouvre l'écran ; sinon l'ordre, pour les captures
        {
            for (int t = 0; t < 600_000 && Sim.HasEdges && !Sim.EdgesAwaitOrders; t++) { if (Sim.FlawedCourse >= 0) Sim.OrderFlaw(Simulation.FlawOrder.Wedge); Sim.Step(); }
            if (aim == "ouvre") _edge?.Open(); else Sim.OrderEdges(Enum.Parse<Simulation.EdgeOrder>(aim));
        }
        if (args.TryGetValue("granit", out var stoneOrder)) // « ouvre » : avance jusqu'à la prochaine question et ouvre l'écran ; sinon l'ordre (une hauteur ou un état)
        {
            for (int t = 0; t < 600_000 && Sim.HasGranite && !Sim.GraniteAwaitsOrders; t++) { if (Sim.FlawedCourse >= 0) Sim.OrderFlaw(Simulation.FlawOrder.Wedge); Sim.Step(); }
            if (stoneOrder == "ouvre") _granite?.Open(); else if (int.TryParse(stoneOrder, out int high)) Sim.OrderGraniteHeight(high); else Sim.OrderGraniteFace(Enum.Parse<Simulation.Monuments.GraniteFace>(stoneOrder));
        }
        if (args.TryGetValue("demande", out var wish)) // « ouvre » : l'écran ; sinon le numéro de l'ordre, puis « :secondes » de travail, pour les captures
        {
            var order = wish.Split(':');
            if (wish == "ouvre") _demand?.Open(); else Sim.AnswerDemand(Sim.PendingDemand, int.Parse(order[0]));
            for (int t = order.Length > 1 ? int.Parse(order[1]) * Sim.Config.TickRate : 0; t > 0; t--) Sim.Step();
        }
        if (args.TryGetValue("evenement", out var seen)) _moments!.Show(seen, GetFloat(args, "evenement-t", 8));
        if (args.ContainsKey("finale")) _finale!.Play(GetFloat(args, "finale", 0));
        if (args.TryGetValue("aujourdhui", out var era)) _today?.Open(era); // « 0,5 » : part d'autrefois ; « loupe » ; « :savoir » en plus, pour les captures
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

    /// <summary>Abords du monument (data/abords/&lt;id&gt;.json), sinon le décor par défaut. Un ancien banc d'essai, sans échelle réelle, n'en a pas.</summary>
    private static Surroundings? LoadSurroundings(Simulation.Simulation sim)
    {
        if (sim.Plan.Definition.BlockMeters == null) return null;
        string own = $"res://data/abords/{sim.Plan.Definition.Id}.json";
        var around = Surroundings.FromJson(Godot.FileAccess.GetFileAsString(Godot.FileAccess.FileExists(own) ? own : "res://data/abords/defaut.json"), sim).Fitted();
        // Dans la campagne, une pyramide voisine a la forme que le joueur lui a donnée.
        if (CampaignSession.CurrentMonument != null)
            foreach (var n in around.Neighbours) if (n.Monument.Length > 0 && CampaignSession.Progress.JudgementOf(n.Monument) is { } built) n.Take(LoadMonument(n.Monument), built);
        return around;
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
        _works?.QueueFree();
        _works = null;
        Cutaway?.QueueFree();
        Cutaway = null;

        Loading.At(0.2f);
        Sim = sim;
        _planShown = sim.PlanVersion;
        if (_playerDecides) sim.LetPlayerDecide();
        Iso.UseMonument(sim.Plan.Definition.Smooth, sim.Plan.Definition.BlockMeters);
        _ground = new GroundRenderer { Name = "Sol", ZIndex = -10 };
        AddChild(_ground);
        _around = LoadSurroundings(sim);
        _ground.Init(sim, _around);
        Loading.At(0.35f);

        _entities = new Node2D { Name = "Entites", YSortEnabled = true };
        AddChild(_entities);
        Blocks = new BlockRenderer { Name = "Blocs" };
        AddChild(Blocks);
        Blocks.ScaffoldLayers = () => sim.Scaffolding;
        Blocks.Init(sim.Blocks, sim.Site, sim.Plan, _entities);
        Loading.At(0.5f);
        Workers = new WorkerRenderer { Name = "Personnages" };
        AddChild(Workers);
        Workers.Init(sim.Workers, _entities, sim.Sledges, elevated: sim.IsWorkerOnMonument);
        Workers.Slope = sim.Site.RampSlope;
        Loading.At(0.55f);
        Logistics = new LogisticsRenderer { Name = "Logistique" };
        AddChild(Logistics);
        Logistics.Init(sim, Workers, _entities);
        _water = new WaterBearers { Name = "Verseurs" };
        AddChild(_water);
        _water.Init(sim, Workers, _entities);
        Loading.At(0.6f);
        Scenery = new Scenery { Name = "Decor" };
        AddChild(Scenery);
        Scenery.Init(sim, _entities, _around);
        if (sim.GroundSpots.Count > 0)
        {
            _works = new GroundworkRenderer { Name = "Terrain", ZIndex = -6 };
            AddChild(_works);
            _works.Init(sim, _entities, Workers);
        }
        Loading.At(0.7f);
        if (sim.Config.Monument is { Substructure: not null } or { Profile: not null })
        {
            _underground = false;
            Cutaway = sim.Config.Monument.Profile != null ? new ProfileView() : new CutawayView();
            Cutaway.Name = "Coupe";
            AddChild(Cutaway);
            Cutaway.Init(this);
        }
        Loading.At(0.75f);
        SetUnderground(_underground);
        _frame = SiteFrame();
        if (!sim.Told) MiniMap.Of(this).Init(this);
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
        if (Sim.Told && Cutaway is ProfileView section) Opened = section.View == SiteView.Cutaway || section.View == SiteView.Inside && Opened;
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
        else { Logistics.SelectedBlock = Workers.Selected = -1; Opened = view == SiteView.Cutaway || view == SiteView.Inside && (Opened || Cutaway is ProfileView); Cutaway.Go(view); }
    }

    /// <summary>Réglages de la vue en coupe sur tout ce qui est en surface.</summary>
    internal void Cut(Material? material, Vector4 slab, float cut, float opacity, bool hidden)
    {
        _entities.Material = Logistics.GroundMaterial = material;
        _ground.Cut(slab, cut, opacity);
        _ground.Visible = _entities.Visible = !hidden;
        if (_works != null) _works.Modulate = new Color(1, 1, 1, hidden ? 0 : opacity);
        Blocks.Opacity = opacity;
        Scenery.Sky = 1 - cut;
    }

    internal void ToggleDock() => _construction.ToggleDock();
    internal void OpenTimeline() => _knowledge.OpenTimeline();
    internal bool Underground => _underground;

    /// <summary>Déplace la caméra vers un lieu du chantier, vu du dehors.</summary>
    internal void Look(MainPlace place) => Look(PlaceOf(place == MainPlace.Quay ? "quai" : "monument"));

    internal void Look(Vector2 target)
    {
        if (Cutaway is { View: not SiteView.Outside } || _underground) Show(SiteView.Outside);
        if (Cutaway is { Moving: true } cut) cut.ReturnTo(target);
        else CreateTween().TweenProperty(Camera, "position", target, 0.6).SetTrans(Tween.TransitionType.Sine);
    }

    private Vector2 MonumentCenter => Iso.ToScreen(Sim.Plan.TileX0 + Sim.Plan.TileW / 2f, Sim.Plan.TileY0 + Sim.Plan.TileD / 2f);

    /// <summary>Le monument entier tel qu'il est bâti ce jour-là, du coin le plus bas au sommet, avec un peu de sable autour.</summary>
    private (float Zoom, Vector2 Middle) OpeningView(Vector2 room)
    {
        var plan = Sim.Plan;
        int top = 0;
        for (int b = 0; b < Sim.Blocks.Count; b++) if (Sim.Blocks.IsInMonument(b)) top = Math.Max(top, Sim.Blocks.Layer[b] + 1);
        float high = Iso.ToScreen(plan.TileX0, plan.TileY0).Y - top * Iso.BlockLayerH, low = Iso.ToScreen(plan.TileX0 + plan.TileW, plan.TileY0 + plan.TileD).Y;
        float wide = (plan.TileW + plan.TileD) * Iso.TileW / 2f;
        return (Math.Min(room.X / wide, room.Y / (low - high)) * 0.92f, new Vector2(MonumentCenter.X, (high + low) / 2));
    }

    // ------------------------------------------------------------------ cadre de la caméra

    /// <summary>Recul maximal : le monument achevé tient à l'aise dans l'écran, sans que ses abords prennent toute la place.</summary>
    private float WidestView => Math.Max(5600, Sim.Plan.TileW * Iso.TileW * 1.9f);
    private Rect2 _frame;

    /// <summary>Tout ce qui fait vivre le chantier : monument, entrepôt, village, front de carrière et quai. La caméra n'en sort pas.</summary>
    private Rect2 SiteFrame()
    {
        var (site, plan) = (Sim.Site, Sim.Plan);
        var c = MonumentCenter;
        var view = new Vector2(WidestView, WidestView * 9 / 16);
        var frame = new Rect2(c - view / 2, view); // le monument peut toujours se placer au milieu
        void Add(float x, float y) => frame = frame.Expand(Iso.ToScreen(x, y));
        foreach (var b in Sim.Camp) { Add(b.X, b.Y); Add(b.X + b.Width, b.Y + b.Depth); }
        Add(site.YardTiles.X0, site.YardTiles.Y1 + 1); Add(site.HeapTiles.X0, site.HeapTiles.Y0);
        Add(16, site.EntryY - 6); Add(16, site.EntryY + 6);
        Add(site.NileX0 + 11, site.EntryY - 4); Add(site.NileX0 + 11, site.EntryY + 4);
        foreach (var n in _around?.Neighbours ?? new())
        {
            float h = n.BaseMeters / 20f, x = plan.TileX0 + plan.TileW / 2f + n.X, y = plan.TileY0 + plan.TileD / 2f + n.Y;
            Add(x - h, y - h); Add(x + h, y - h); Add(x + h, y + h); Add(x - h, y + h);
            frame = frame.Expand(Iso.ToScreen(x, y) - new Vector2(0, n.HeightMeters * (Iso.PxPerMeter ?? 7.84f)));
        }
        return frame.Grow(260);
    }

    // ------------------------------------------------------------------ mini-carte

    IsoCamera IMiniMapScene.MiniMapCamera => Camera;

    /// <summary>La mini-carte montre exactement ce que la caméra peut atteindre.</summary>
    Rect2 IMiniMapScene.MiniMapBounds => _frame;

    Node2D IMiniMapScene.MiniMapGround(Rect2 shown)
    {
        var ground = new GroundRenderer();
        ground.Init(Sim, _around);
        ground.Refresh(0, shown, 0.1f, 0);
        return ground;
    }

    void IMiniMapScene.DrawMiniMap(CanvasItem canvas, Func<Vector2, Vector2> at, float scale)
    {
        var plan = Sim.Plan;
        // Quartiers et pyramides voisines, sous le monument.
        foreach (var p in _around?.Places ?? Array.Empty<Surroundings.Placed>())
        {
            Color? ink = p.District.Kind switch { "necropole" => new Color("8f7748"), "palmeraie" => new Color("3f6b33"), "enclos" or "briqueterie" or "troupeau" or "halte" or "port" or "champs" => null, _ => new Color("8a5230") };
            if (ink is not { } dot) continue;
            for (float y = p.Y0 + 0.7f; y < p.Y1 + 1; y += 1.6f)
                for (float x = p.X0 + 0.7f; x < p.X1 + 1; x += 1.6f)
                    if (p.Covers(x, y)) canvas.DrawRect(new Rect2(at(Iso.ToScreen(x, y)) - Vector2.One, new Vector2(2, 1.6f)), dot);
        }
        foreach (var n in _around?.Neighbours ?? new())
        {
            float x = plan.TileX0 + plan.TileW / 2f + n.X, y = plan.TileY0 + plan.TileD / 2f + n.Y;
            var (light, shade) = NeighbourPyramid.Faces(n, p => at(Iso.ToScreen(x, y) + p));
            canvas.DrawColoredPolygon(light, new Color("e8d8b0"));
            canvas.DrawColoredPolygon(shade, new Color("a5895c"));
        }
        Color top = new("f0e2bf"), west = new("cbb283"), east = new("a5895c");
        var bottom = Iso.ToScreen(plan.TileX0, plan.TileY0);
        canvas.DrawPolyline(new[] { bottom, Iso.ToScreen(plan.TileX0 + plan.TileW, plan.TileY0), Iso.ToScreen(plan.TileX0 + plan.TileW, plan.TileY0 + plan.TileD), Iso.ToScreen(plan.TileX0, plan.TileY0 + plan.TileD), bottom }.Select(at).ToArray(), new Color("6b4a2a", 0.7f), 1);
        for (int k = 0; k < plan.Courses.Count; k++)
        {
            var c = plan.Courses[k];
            if (Sim.Site.PlacedPerCourse[k] * 3 < c.Count) continue;
            Vector2 P(int x, int y, int up) => at(Iso.ToScreen(x / 2f, y / 2f) - new Vector2(0, (c.Layer + up) * Iso.BlockLayerH));
            canvas.DrawColoredPolygon(new[] { P(c.X0, c.Y1, 0), P(c.X1, c.Y1, 0), P(c.X1, c.Y1, 1), P(c.X0, c.Y1, 1) }, west);
            canvas.DrawColoredPolygon(new[] { P(c.X1, c.Y1, 0), P(c.X1, c.Y0, 0), P(c.X1, c.Y0, 1), P(c.X1, c.Y1, 1) }, east);
            canvas.DrawColoredPolygon(new[] { P(c.X0, c.Y0, 1), P(c.X1, c.Y0, 1), P(c.X1, c.Y1, 1), P(c.X0, c.Y1, 1) }, top);
        }
        var w = Sim.Workers;
        for (int i = 0; i < w.Count; i += Math.Max(1, w.Count / 90))
            if (w.Level[i] == 0) canvas.DrawRect(new Rect2(at(Iso.ToScreen(w.X[i], w.Y[i]) - new Vector2(0, Sim.Site.SurfaceHeight(w.X[i], w.Y[i]) * Iso.BlockLayerH)) - Vector2.One, new Vector2(2, 2)), new Color("7a3f1d"));
        if (Sim.Site.Boat != BoatState.Away)
        {
            var b = at(Iso.ToScreen(Sim.Site.BoatX, Sim.Site.BoatY));
            canvas.DrawColoredPolygon(new[] { b + new Vector2(-5, 0), b + new Vector2(5, 0), b + new Vector2(3, 3), b + new Vector2(-3, 3) }, new Color("6a3d1c"));
            canvas.DrawColoredPolygon(new[] { b + new Vector2(0, -7), b + new Vector2(0, -1), b + new Vector2(-4, -1) }, new Color("fff3d6"));
        }
    }

    internal float DockTop => _construction.DockTop;

    private RampScreen? _ramp;
    private JudgementScreen? _judgement;
    /// <summary>Vrai de l'achèvement à la fermeture du jugement, scène de fin comprise, puis le temps que le jour revienne.</summary>
    public bool Judging => Sim.IsComplete && (_judgement is { Pending: true } || _finale is { Holding: true } or { Lit: true } || _today is { Shown: true });
    internal bool JudgementShown => _judgement is { Shown: true };
    private FlawScreen? _flaw;
    private SlopeScreen? _slope;
    private EdgeScreen? _edge;
    private GraniteScreen? _granite;
    private DemandScreen? _demand;
    private FloodScreen? _flood;
    internal void PrepareFlood() => _flood?.Toggle();
    private bool _playerDecides;
    private int _planShown;
    internal bool HudShown => _construction.Visible;
    /// <summary>Un autre écran retient déjà le joueur.</summary>
    private Moments? _moments;

    /// <summary>Un nœud neuf à chaque chantier ouvert : ce que l'ancien avait posé part avec l'ancienne scène.</summary>
    private void AddMoments()
    {
        _moments?.QueueFree();
        _moments = new Moments { Name = "Événements" };
        _moments.Init(new Moments.Stage(Sim.Config.Seed, SiteMoments.Pyramid, () => Sim.IsComplete ? null : Sim.Supply?.Date, () => Sim.Speed, () => Sim.Pace, Camera.VisibleWorldRect,
            () => Occupied || _underground || Cutaway is { View: not SiteView.Outside }, _entities), Sim, _around);
        AddChild(_moments);
    }

    private Finale? _finale;

    /// <summary>La fin du chantier passe avant le jugement ; un chantier rouvert achevé ne la rejoue pas.</summary>
    private void AddFinale(Dictionary<string, string> args)
    {
        _finale = new Finale { Name = "Fin" };
        string king = Sim.Config.Monument.Reign?.Ruler is { Length: > 0 } r ? r : CampaignSession.Definition.Has(Sim.Plan.Definition.Id) ? CampaignSession.Definition.Monument(Sim.Plan.Definition.Id).Pharaoh : "le roi";
        _finale.Init(new Finale.Stage(SiteMoments.Pyramid, Sim.Plan.Definition.Name, king, Camera, () => _entities, () => Sim.IsComplete && !_measuring, () => Occupied || !HudShown || Cutaway is { Moving: true },
            () => _judgement is { Pending: true }, FinaleHud, CalmForFinale, () => Simulation.Judgement.Of(Sim), () => $"{French(Sim.Blocks.Count)} pierres{Finale.Span(Sim.Supply)}", WholeMonument, () => new Rect2(Sim.Plan.TileX0, Sim.Plan.TileY0, Sim.Plan.TileW, Sim.Plan.TileD), BehindAnnex));
        _judgement!.Replay = () => _finale.Play();
        if (Sim.IsComplete) _finale.Skip();
        AddChild(_finale);
    }

    private TodayScreen? _today;

    /// <summary>Le monument achevé, à côté de ce qu'il est de nos jours (touche O).</summary>
    private void AddToday()
    {
        if (_measuring || TodayWorld.Book.Of(Sim.Plan.Definition.Id) == null) return;
        _today = new TodayScreen { Name = "Aujourd'hui" };
        _today.Init(new TodayScreen.Stage(Sim.Plan.Definition.Id, Sim.Plan.Definition.Name, Camera, () => Sim, () => { var w = new TodayPyramid(); w.Init(Sim, _around); return w; },
            () => Sim.IsComplete && !_measuring, () => Occupied || !HudShown || _judgement is { Pending: true } or { Shown: true } || Cutaway is { Moving: true }, FinaleHud, () => { _knowledge.Later(); CalmForFinale(); }, WholeMonument, this));
        AddChild(_today);
        _judgement!.Today = () => _today.Open();
    }

    /// <summary>Dans l'emprise d'un bâtiment du chantier, ou derrière la silhouette d'une pyramide de reine.</summary>
    private bool BehindAnnex(Vector2 p) => Sim.Camp.Any(b =>
    {
        if (new Rect2(b.X, b.Y, b.Width, b.Depth).Grow(0.6f).HasPoint(p)) return true;
        if (!b.Kind.StartsWith("pyramide") || p.X > b.X + b.Width || p.Y > b.Y + b.Depth) return false;
        const float margin = 0.8f; // la lueur déborde du feu
        Vector2 west = Iso.ToScreen(b.X - margin, b.Y + b.Depth + margin), east = Iso.ToScreen(b.X + b.Width + margin, b.Y - margin), middle = (west + east) / 2;
        return Geometry2D.IsPointInPolygon(Iso.ToScreen(p.X, p.Y), new[] { west, Iso.ToScreen(b.X + b.Width, b.Y + b.Depth), east, middle - new Vector2(0, (east.X - west.X) * 0.4f) });
    });

    /// <summary>« 4 800 », avec l'espace qui ne se coupe pas.</summary>
    private static string French(int n) => n.ToString("#,0", CultureInfo.InvariantCulture).Replace(',', '\u00A0');

    private void FinaleHud(bool on)
    {
        _construction.SetShown(on);
        _tools.Visible = on;
    }

    /// <summary>Dehors, au pas réel, monument refermé.</summary>
    private void CalmForFinale()
    {
        if (Cutaway is { View: not SiteView.Outside }) Cutaway.Go(SiteView.Outside, true);
        else if (Cutaway == null && _underground) SetUnderground(false);
        Opened = false;
        Sim.Speed = 1;
    }

    /// <summary>Tout l'ouvrage à l'écran, avec le ciel de désert autour et la place du titre en bas.</summary>
    private (Vector2, float) WholeMonument()
    {
        var p = Sim.Plan;
        var r = new Rect2(Iso.ToScreen(p.TileX0, p.TileY0), Vector2.Zero).Expand(Iso.ToScreen(p.TileX0 + p.TileW, p.TileY0)).Expand(Iso.ToScreen(p.TileX0 + p.TileW, p.TileY0 + p.TileD)).Expand(Iso.ToScreen(p.TileX0, p.TileY0 + p.TileD))
            .Expand(MonumentCenter - new Vector2(0, p.Layers * Iso.BlockLayerH));
        var window = GetViewportRect().Size;
        float zoom = Math.Min(window.X * 0.72f / r.Size.X, window.Y * 0.6f / r.Size.Y);
        return (r.GetCenter() + new Vector2(0, window.Y * 0.09f / zoom), zoom);
    }

    /// <summary>Force du vent de sable, de 0 à 1.</summary>
    internal float Wind => _moments?.Wind ?? 0;
    private ForemanScreen? _foreman;
    private bool ChoosingForeman => IsInstanceValid(_foreman);
    private IEnumerable<string> Learnt() => Sim.Skills is { } s ? s.Catalogue.Skills.Where((_, k) => s.Has(k)).Select(d => d.Id) : Array.Empty<string>();
    internal bool Occupied => ChoosingForeman || _tutorial.Touring || _workshop != null || _tools.SkillsOpen || _knowledge.Reading
        || _ramp is { Shown: true } || _flaw is { Shown: true } || _flood is { Shown: true } || _slope is { Shown: true } || _edge is { Shown: true } || _granite is { Shown: true } || _demand is { Shown: true } || _finale is { Playing: true } || _today is { Shown: true };

    private WorkshopScreen? _workshop;
    private bool _hudShown = true;
    internal WorkshopScreen? Workshop => _workshop;

    /// <summary>Ouvre ou ferme l'atelier du tailleur. Le chantier est figé tant qu'il est ouvert (§11).</summary>
    public void ToggleWorkshop()
    {
        bool leaving = _workshop != null;
        Camera.UserControl = leaving;
        Visible = leaving; // l'atelier couvre tout l'écran : inutile de dessiner le chantier derrière
        if (leaving) _construction.SetShown(_hudShown); else { _hudShown = _construction.Visible; _construction.SetShown(false); }
        _tools.Visible = _hudShown && leaving;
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
        if (_works != null) _works.Visible = !on;
        Blocks.SetVisible(!on);
        Workers.Underground = on;
        Logistics.Underground = on;
    }

    public override void _Process(double delta)
    {
        if (Story != null || Sim == null) return; // le récit conduit lui-même la scène
        if (_workshop != null) return; // mini-jeu ouvert : rien ne bouge sur le chantier
        long start = Stopwatch.GetTimestamp();
        _alpha = Sim.Advance(delta, StepBudgetMs);
        double steps = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        UpdateOpening((float)delta);
        if (_planShown != Sim.PlanVersion) { _planShown = Sim.PlanVersion; Blocks.Replan(); }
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
        Scenery.Dusk = _finale is { Lit: true };
        Scenery.Refresh(delta, view, Sim.Speed, Sim.Pace);
        _ground.Refresh(delta, view, zoom, Sim.Speed);
        _works?.Refresh(delta, _alpha, zoom);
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
        if (Story != null) return;
        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } click)
        {
            if (Cutaway is { Mix: > 0.5f } cut)
            {
                cut.SelectedRoom = cut.RoomUnder(GetGlobalMousePosition());
                return;
            }
            // Un homme passe devant sa pierre : viser juste le choisit, sinon c'est le bloc.
            Workers.Selected = Workers.At(GetGlobalMousePosition(), _alpha, 4 / Camera.Zoom.X);
            Logistics.SelectedBlock = _underground || Workers.Selected >= 0 ? -1 : PickBlock(GetGlobalMousePosition());
            return;
        }
        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
        {
            Logistics.SelectedBlock = Workers.Selected = -1;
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
            case Key.R: _ramp?.Toggle(); break;
            case Key.M: // un écran ouvert se referme ; sinon, d'abord ce qui bloque la pose
                if (_demand is { Shown: true }) _demand.Close();
                else if (_slope is { Shown: true }) _slope.Close();
                else if (_edge is { Shown: true }) _edge.Close();
                else if (_granite is { Shown: true }) _granite.Close();
                else if (Sim.FlawedCourse >= 0) _flaw?.Toggle();
                else if (_slope != null && Sim.SlopeAwaitsOrders) _slope.Open();
                else if (_edge != null && Sim.EdgesAwaitOrders) _edge.Open();
                else if (_granite != null && Sim.GraniteAwaitsOrders && Sim.PendingDemand < 0) _granite.Open();
                else _demand?.Open();
                break;
            case Key.N: _flood?.Toggle(); break;
            case Key.Escape:
                if (_ramp is { Shown: true }) { _ramp.Close(); break; }
                if (_flaw is { Shown: true }) { _flaw.Close(); break; }
                if (_flood is { Shown: true }) { _flood.Close(); break; }
                if (_slope is { Shown: true }) { _slope.Close(); break; }
                if (_edge is { Shown: true }) { _edge.Close(); break; }
                if (_granite is { Shown: true }) { _granite.Close(); break; }
                if (_demand is { Shown: true }) { _demand.Close(); break; }
                if (Logistics.SelectedBlock < 0 && Workers.Selected < 0 && Cutaway is not { SelectedRoom: >= 0 }) SiteMenu.Of(this).Toggle();
                Logistics.SelectedBlock = Workers.Selected = -1;
                if (Cutaway != null) Cutaway.SelectedRoom = -1;
                break;
            case Key.T: ToggleWorkshop(); break;
            case Key.K: _tools.ToggleSkills(); break;
            case Key.F3: _hud.Visible = !_hud.Visible; break;
            case Key.F5: QuickSave(); break;
            case Key.F9: Loading.During(GetTree(), "Le chantier revient à sa sauvegarde", QuickLoad); break;
        }
    }

    internal void QuickSave()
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
            loaded.AttachSupply();
            double loadMs = sw.Elapsed.TotalMilliseconds;
            Build(loaded);
            AddMoments();
            AddZooms(ParseArgs(OS.GetCmdlineUserArgs()));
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
        if (_finale is not { Playing: true } && _ramp is not { Shown: true } && _flaw is not { Shown: true } && _slope is not { Shown: true } && _edge is not { Shown: true } && _granite is not { Shown: true } && _demand is not { Shown: true } && _zooms == null) (Camera.TargetZoom, Camera.Zoom) = (zoom, new Vector2(zoom, zoom)); // l'écran de la rampe cadre lui-même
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
