using System.Globalization;
using Godot;
using Imhotep.Simulation.Excavation;
using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.Save;

namespace Imhotep.Game;

/// <summary>
/// Chantier d'une tombe creusée dans la roche. Ouverte depuis la vallée, ou seule :
/// godot --path game res://scenes/Tombe.tscn -- --monument kv62 [--advance s] [--speed n] [--focus salle] [--zoom z] [--screenshot fichier]
/// </summary>
public partial class TombScene : Node2D, IMonumentScene, IMiniMapScene
{
    public const string ScenePath = "res://scenes/Tombe.tscn";

    public TombSimulation Sim { get; private set; } = null!;
    public TombRenderer View { get; private set; } = null!;
    public IsoCamera Camera { get; private set; } = null!;
    public string Message { get; private set; } = "";

    private WorkerRenderer _workers = null!;
    private Node2D _entities = null!;
    private TombHud _hud = null!;

    // Ce que le panthéon du savoir attend d'un chantier.
    public string MonumentId => Sim.Config.Tomb.Id;
    public bool MonumentComplete => Sim.IsComplete;
    public bool RoomFinished(string room) => Sim.Config.Tomb.Rooms.FindIndex(r => r.Id == room) is >= 0 and var k && Sim.RoomDone(k);
    public bool MonumentResumed => Sim.Tick > 0;
    public int GameSpeed { get => Sim.Speed; set => Sim.Speed = value; }
    public bool CameraControl { set => Camera.UserControl = value; }

    private string Kind => Sim.IsDomain ? Simulation.World.SiteMoments.Domain : Sim.IsGate ? Simulation.World.SiteMoments.Gate : Sim.IsHall ? Simulation.World.SiteMoments.Hall : Sim.IsStatue ? Simulation.World.SiteMoments.Statue : Sim.IsRockTemple ? Simulation.World.SiteMoments.Temple : Simulation.World.SiteMoments.Tomb;

    public static bool IsTomb(string id)
    {
        string path = DataPath(id);
        return Godot.FileAccess.FileExists(path) && MonumentGenre.Of(Godot.FileAccess.GetFileAsString(path)) == MonumentGenre.Excavation;
    }

    public static string DataPath(string id) => $"res://data/monuments/{id}.json";
    public static TombDefinition LoadDefinition(string id) => TombDefinition.FromJson(Godot.FileAccess.GetFileAsString(DataPath(id)));

    public override void _Ready()
    {
        Iso.UseScale(TombRenderer.DepthPx); // une case vaut 1 m
        var args = Main.ParseArgs(OS.GetCmdlineUserArgs());
        string id = CampaignSession.CurrentMonument ?? args.GetValueOrDefault("monument", "kv62");
        Camera = new IsoCamera { Name = "Camera", Closest = 2f };
        AddChild(Camera);
        TombSimulation? sim = null;
        if (CampaignSession.CurrentMonument != null && !TombSession.Fresh && CampaignSession.HasSavedSite(id)) sim = Loading.Compute(() => TryLoad(id));
        TombSession.Fresh = false;
        bool fresh = sim == null;
        if (args.TryGetValue("partie", out var file)) { sim = TombSave.LoadFromFile(file); sim.AttachSupply(sim.Config.Tomb.Reign); } // pour les captures
        if (sim == null) { sim = new TombSimulation(new TombConfig { Tomb = LoadDefinition(id) }); sim.AttachSupply(); }
        Loading.At(0.1f);
        Build(sim);
        Loading.At(0.8f);
        Camera.MakeCurrent();
        var back = new CampaignReturn { Name = "RetourCarte" };
        back.Init(id, () => Sim.IsComplete, () => Simulation.Judgement.Of(Sim), () => (Sim.Foreman, Sim.Learnt), Save);
        AddChild(back);
        var tabs = SideTabs.Of(this);
        if (!Sim.IsTemple) SiteMenu.Of(this).Add(20, "Vallée des Rois", ToValley);
        var map = MiniMap.Of(this);
        if (Sim.IsRockTemple)
        {
            map.AddView("pyramide", "Voir la façade", () => { ShowInside(false); FrameTomb(); });
            map.AddView("salles", "Couper la montagne pour voir les salles, ou la refermer (Tab)", () => { ShowInside(!View.Facade!.Cut); FrameTomb(); });
            map.AddView("oeil", "Centrer sur le sanctuaire", () => { ShowInside(true); GlideTo(View.RoomCenter(Sim.Plan.BurialRoom)); });
        }
        else if (Sim.IsStatue)
        {
            map.AddView("pyramide", "Voir tout le chantier (C)", FrameTomb);
            map.AddView("oeil", "Voir le Sphinx de près", () => Frame(View.Statue!.Statue()));
            map.AddView("salles", "Voir le temple", () => { FrameTomb(); GlideTo(View.RoomCenter(Math.Max(0, Sim.Config.Tomb.Rooms.FindIndex(r => r.Pillars is { Length: 2 })))); Camera.TargetZoom = Camera.Fitted(0.3f); });
            map.AddView("vallee", "Voir le plateau et ses pyramides (Tab)", ShowPlateau);
        }
        else if (Sim.IsHall)
        {
            map.AddView("pyramide", "Voir tout le chantier (C)", FrameTomb);
            map.AddView("salles", "Changer de vue : salle ouverte, nef, dehors (Tab)", NextLook);
            map.AddView("oeil", "Voir la nef de près", () => { ShowHall(HallLook.Nave); Frame(View.Hall!.Nave()); });
        }
        else if (Sim.IsGate)
        {
            map.AddView("pyramide", "Voir tout le chantier (C)", () => { ShowGate(GateLook.Front); FrameTomb(); });
            map.AddView("salles", Sim.IsDomain ? "Couper le pylône pour voir les cours, ou le refermer (Tab)" : "Couper le pylône pour voir la cour, ou le refermer (Tab)", NextLook);
            map.AddView("oeil", Sim.IsDomain ? "Voir le colosse et la première cour de près" : "Voir les colosses et les obélisques de près", () => { ShowGate(GateLook.Front); Frame(View.Gate!.Giants()); });
        }
        else
        {
            map.AddView("salles", "Voir toute la tombe (C)", FrameTomb);
            map.AddView("pyramide", "Centrer sur l'entrée", () => GlideTo(View.CellCenter(Sim.Plan.Apron[Sim.Plan.Apron.Count / 2])));
            map.AddView("oeil", "Centrer sur la chambre funéraire", () => GlideTo(View.RoomCenter(Sim.Plan.BurialRoom)));
            map.AddView("vallee", "Vallée des Rois (V). Le chantier est enregistré.", ToValley);
        }
        map.AddTool("plus", "Approcher (molette)", () => Camera.Step(1));
        map.AddTool("moins", "Reculer (molette)", () => Camera.Step(-1));
        map.AddTool("sauver", "Sauvegarder (F5)", Save);
        map.AddTool("liste", "Montrer ou cacher le panneau du bas", () => _hud.ToggleDock());
        _judgement = new JudgementScreen { Name = "Jugement" };
        _judgement.Oaths = () => Sim.Foreman;
        _judgement.Init(id, Sim.Config.Tomb.Name, () => Sim.Config.Tomb.Reign, () => Simulation.Judgement.Of(Sim), () => _knowledge.Reading || !_hud.Visible || _finale is { Holding: true });
        AddFinale();
        if (Sim.IsComplete && !args.ContainsKey("jugement")) _judgement.Skip(); // « --jugement » : pour les captures
        AddChild(_judgement);
        AddToday();
        var oaths = new OathWatch { Name = "Serments" };
        oaths.Init(id, () => Sim.Foreman, () => Simulation.Judgement.SoFar(Sim), () => Sim.Supply, () => Sim.IsComplete);
        AddChild(oaths);
        AddChild(_cartouche = new CartoucheCard { Name = "Cartouche" });
        _rock = new RockScreen { Name = "Roche" };
        _rock.Init(this);
        AddChild(_rock);
        _knowledge = new KnowledgeLayer { Name = "Savoir" };
        var knowledge = _knowledge;
        knowledge.Init(this, args);
        AddChild(knowledge);
        // Les gestes appris dans les tombes déjà achevées. « --savoirs » : tous, pour les captures.
        if (fresh && (CampaignSession.CurrentMonument != null || args.ContainsKey("savoirs")))
            Sim.Inherit(CampaignSession.TombLore.Where(k => args.ContainsKey("savoirs") || CampaignSession.Progress.Skills.Contains(k.Id)));
        if (fresh && (CampaignSession.CurrentMonument != null && !args.ContainsKey("screenshot") || args.ContainsKey("contremaitre")))
        {
            string carried = Sim.Lore.Count == 0 ? "" : "Ce que tes équipes ont appris dans d'autres tombes : " + string.Join(", ", Sim.Lore.Select(k => char.ToLower(k.Name[0]) + k.Name[1..])) + ".";
            _foreman = new ForemanScreen { Name = "Contremaître" };
            _foreman.Init(id, Sim.Config.Tomb.Reign?.Judgement?.Expected ?? 0, true, carried, () => _knowledge.Reading, v => Sim.Speed = v, man => Sim.Lead(man));
        }
        AddMoments();
        AddTutorial(args);
        AddZooms(args);
        if (_foreman != null) AddChild(_foreman);
        Loading.At(1);

        float Num(string k, float d) => args.TryGetValue(k, out var v) ? float.Parse(v, CultureInfo.InvariantCulture) : d;
        if (args.ContainsKey("advance"))
        {
            int ticks = (int)(Num("advance", 0) * Sim.Config.TickRate);
            for (int t = 0; t < ticks && !Sim.IsComplete; t++) Sim.Step();
            while (Sim.Supply?.News.Count > 1) Sim.Supply.News.Dequeue(); // le passé n'a plus à être annoncé
        }
        if (args.ContainsKey("speed")) Sim.Speed = (int)Num("speed", 1);
        if (args.ContainsKey("coupe")) ShowInside(true); // pour les captures
        View.Facade?.Jump();
        FrameTomb();
        if (args.TryGetValue("focus", out var focus) && Sim.Config.Tomb.Rooms.FindIndex(r => r.Id == focus) is var room and >= 0)
        {
            Camera.Position = View.RoomCenter(room);
            Camera.TargetZoom = 0.5f;
        }
        if (args.TryGetValue("vue", out var look) && Sim.IsHall) { ShowHall(look == "nef" ? HallLook.Nave : look == "dehors" ? HallLook.Outside : HallLook.Open); Frame(look == "nef" ? View.Hall!.Nave() : View.Hall!.Close()); }
        if (args.TryGetValue("vue", out look) && Sim.IsGate) { ShowGate(look == "cour" ? GateLook.Court : GateLook.Front); Frame(look == "cour" ? View.Gate!.Court() : look == "colosses" ? View.Gate!.Giants() : View.Gate!.Close()); }
        if (args.ContainsKey("plateau") && Sim.IsStatue) ShowPlateau();
        if (focus == "sphinx" && View.Statue is { } seenStatue) Frame(seenStatue.Statue());
        if (focus == "parvis") Camera.Position = Sim.Plan.Apron.Select(View.CellCenter).Aggregate((a, b) => a + b) / Sim.Plan.Apron.Count + new Vector2(0, 90);
        if (args.ContainsKey("select") && Sim.Config.Tomb.Rooms.FindIndex(r => r.Id == args["select"]) is var sel and >= 0) View.Select(sel);
        Camera.TargetZoom = Num("zoom", Camera.TargetZoom);
        Camera.Zoom = new Vector2(Camera.TargetZoom, Camera.TargetZoom);
        if (args.TryGetValue("page", out var page)) _hud.ShowPage(page);
        if (args.ContainsKey("menu")) SiteMenu.Of(this).Toggle();
        if (args.ContainsKey("nohud")) { _hud.SetShown(false); tabs.Visible = false; knowledge.HideHud(); }
        if (args.TryGetValue("evenement", out var seen)) _moments!.Show(seen, args.TryGetValue("evenement-t", out var since) ? float.Parse(since, CultureInfo.InvariantCulture) : 8);
        if (args.TryGetValue("aujourdhui", out var era)) _today?.Open(era); // comme dans Main
        if (args.ContainsKey("finale")) _finale!.Play(Num("finale", 0));
        if (args.ContainsKey("cartouche")) CallDeferred(nameof(ReadNearest)); // pour les captures
        if (args.TryGetValue("screenshot", out var shot)) Capture(shot);
    }

    private void Build(TombSimulation sim)
    {
        View?.QueueFree(); _entities?.QueueFree(); _workers?.QueueFree(); _hud?.QueueFree();
        Sim = sim;
        _entities = new Node2D { Name = "Entites", YSortEnabled = true };
        View = new TombRenderer { Name = "Coupe" };
        AddChild(View);
        AddChild(_entities);
        View.Init(sim, _entities);
        Loading.At(0.4f);
        _workers = new WorkerRenderer { Name = "Personnages" };
        AddChild(_workers);
        _workers.LayerPx = TombRenderer.DepthPx;
        if (sim.IsStatue) _workers.Rise = SphinxView.Rise;
        _workers.Init(sim.Workers, _entities, spread: 0.3f);
        HideFolk(null);
        if (View.Built is { } hall) _workers.Perch = hall.GroundUnder;
        Loading.At(0.5f);
        _hud = new TombHud { Name = "Panneau" };
        _hud.Init(this);
        AddChild(_hud);
        MiniMap.Of(this).Init(this);
    }

    private JudgementScreen? _judgement;
    /// <summary>Vrai de l'achèvement à la fermeture du jugement, scène de fin comprise, puis le temps que le jour revienne.</summary>
    public bool Judging => Sim.IsComplete && (_judgement is { Pending: true } || _today is { Shown: true } || _finale is { Holding: true } or { Lit: true });
    internal bool JudgementShown => _judgement is { Shown: true };
    private RockScreen? _rock;
    private CartoucheCard _cartouche = null!;
    private bool _pointed, _hand; // la souris a bougé au-dessus du chantier ; elle montre un cartouche

    /// <summary>Ouvre le cartouche le plus proche du milieu de l'écran.</summary>
    private async void ReadNearest()
    {
        for (int k = 0; k < 8; k++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        var middle = GetViewportRect().Size / 2;
        var to = GetCanvasTransform().AffineInverse();
        for (float r = 0; r < middle.X; r += 6)
            for (float a = 0; a < Mathf.Tau; a += 6 / Math.Max(6, r))
                if (middle + Vector2.FromAngle(a) * r is var at && View.CartoucheAt(to * at) is { } name) { _cartouche.Open(name, MonumentId, at); return; }
    }

    /// <summary>La main paraît au-dessus d'un cartouche que l'on peut lire.</summary>
    private void PointAtNames()
    {
        bool hand = _pointed ? View.CartoucheAt(GetGlobalMousePosition()) != null : _hand && GetViewport().GuiGetHoveredControl() == null;
        _pointed = false;
        if (hand == _hand) return;
        _hand = hand;
        Input.SetDefaultCursorShape(hand ? Input.CursorShape.PointingHand : Input.CursorShape.Arrow);
    }

    public override void _ExitTree() => Input.SetDefaultCursorShape();
    internal bool RockShown => _rock is { Shown: true };
    internal bool RockWaiting => Sim.RockWaiting >= 0;
    /// <summary>Un autre écran occupe la vue, ou l'interface est cachée : une décision attend son tour.</summary>
    private Moments? _moments;

    /// <summary>Un nœud neuf à chaque chantier ouvert : ce que l'ancien avait posé part avec l'ancienne scène.</summary>
    private void AddMoments()
    {
        _moments?.QueueFree();
        _moments = new Moments { Name = "Événements" };
        _moments.Init(new Moments.Stage(Sim.Config.Seed, Kind, () => Sim.IsComplete ? null : Sim.Supply?.Date, () => Sim.Speed, () => 1, Camera.VisibleWorldRect, () => Occupied, _entities),
            Sim.Plan.Apron.Select(View.CellCenter).ToArray(), View.CellCenter(Sim.Plan.Cells[Sim.Plan.RoomCells[0][0]].Cell));
        AddChild(_moments);
    }

    private AutoZoom? _zooms;

    /// <summary>Premiers coups de pioche et ouverture de la plus grande salle, vus de près (réglage « Zooms automatiques »).</summary>
    private void AddZooms(Dictionary<string, string> args)
    {
        _zooms?.QueueFree();
        _zooms = null;
        string? shown = args.GetValueOrDefault("zoom-auto");
        if (Kind is not (Simulation.World.SiteMoments.Tomb or Simulation.World.SiteMoments.Temple) || shown == null && args.Keys.Any(k => k is "screenshot" or "advance" or "nohud" or "mesures" || k.StartsWith("bench"))) return;
        var sim = Sim;
        bool Open(int room) => sim.Plan.RoomCells[room].Any(c => sim.Stage[c] != CellStage.Rock);
        int main = Enumerable.Range(1, Math.Max(0, sim.Config.Tomb.Rooms.Count - 1)).DefaultIfEmpty(0).MaxBy(r => sim.Plan.RoomCells[r].Count);
        var shots = new List<AutoZoom.Shot>
        {
            new("entree", "Le creusement commence", "Les terrassiers entament la roche ; les porteurs sortent les déblais au panier.", () => Open(0), () => View.CellCenter(sim.Plan.Cells[sim.Plan.RoomCells[0][0]].Cell), 0.9f),
        };
        if (main > 0) shots.Add(new("salle", sim.Config.Tomb.Rooms[main].Name, "La plus grande salle s'ouvre au bout des couloirs.", () => Open(main), () => View.CellCenter(sim.Plan.Cells[sim.Plan.RoomCells[main][0]].Cell), 0.8f));
        _zooms = new AutoZoom { Name = "Zooms" };
        _zooms.Init(new AutoZoom.Stage(Camera, () => Occupied || RockWaiting || RockShown, () => Sim.Speed, v => Sim.Speed = v, 14, shots), shown != null);
        AddChild(_zooms);
        if (shown is not null and not "1") _zooms.Play(shown);
    }

    private TodayScreen? _today;

    /// <summary>L'ouvrage achevé, tel qu'on le visite aujourd'hui.</summary>
    private void AddToday()
    {
        _today = new TodayScreen { Name = "Aujourd'hui" };
        _today.Init(new TodayScreen.Stage(MonumentId, Sim.Config.Tomb.Name, Camera, () => Sim, () => Now(),
            () => Sim.IsComplete, () => Occupied || _judgement is { Pending: true } || RockShown,
            on => { _hud.SetShown(on); SideTabs.Of(this).Visible = on; }, () => { _knowledge.Later(); View.Select(-1); _cartouche.Close(); ShowHall(HallLook.Open); ShowGate(GateLook.Front); if (Sim.IsRockTemple) { ShowInside(false); View.Facade!.Jump(); } }, WholeTomb, this));
        AddChild(_today);
        _judgement!.Today = () => _today.Open();
    }

    private TodayWorld Now()
    {
        if (!Sim.IsTemple) { var tomb = new TodayTomb(); tomb.Init(Sim); return tomb; }
        var temple = new TodayTemple();
        temple.Init(Sim);
        return temple;
    }

    private Finale? _finale;

    /// <summary>La fin du chantier passe avant le jugement ; une tombe rouverte achevée ne la rejoue pas.</summary>
    private void AddFinale()
    {
        _finale = new Finale { Name = "Fin" };
        string king = Sim.Config.Tomb.Reign?.Ruler is { Length: > 0 } r ? r : CampaignSession.Definition.Has(MonumentId) ? CampaignSession.Definition.Monument(MonumentId).Pharaoh : "le roi";
        _finale.Init(new Finale.Stage(Kind, Sim.Config.Tomb.Name, king, Camera, () => _entities, () => Sim.IsComplete, () => Occupied, () => _judgement is { Pending: true },
            on => { _hud.SetShown(on); SideTabs.Of(this).Visible = on; }, () => { View.Select(-1); Sim.Speed = 1; }, () => Simulation.Judgement.Of(Sim),
            () => Sim.IsDomain ? $"Deux pylônes, un roi de seize mètres, {Sim.Magazines.Length} magasins{Finale.Span(Sim.Supply)}" : Sim.IsGate ? $"Un pylône de 24 mètres, six colosses, deux obélisques{Finale.Span(Sim.Supply)}" : Sim.IsHall ? $"Cent trente-quatre colonnes, 5 400 m²{Finale.Span(Sim.Supply)}" : Sim.IsStatue ? $"Un lion de 72 mètres, un temple de {Sim.Plan.Pillars.Count / 4} piliers{Finale.Span(Sim.Supply)}" : $"{(Sim.IsRockTemple ? "Quatre colosses de vingt mètres, " : "")}{Sim.Stage.Length} m² creusés{Finale.Span(Sim.Supply)}", WholeTomb));
        _finale.InTomb(this);
        _judgement!.Replay = () => _finale.Play();
        if (Sim.IsComplete) _finale.Skip();
        AddChild(_finale);
    }

    /// <summary>Hommes que l'on ne dessine plus, pendant la scène de fin.</summary>
    internal void HideFolk(Func<float, float, float, bool>? hidden) =>
        _workers.Hidden = View.Built is { } hall ? (x, y, z) => hall.Hides(x, y, z) || hidden != null && hidden(x, y, z) : !Sim.IsRockTemple ? hidden : (x, y, z) => Buried(x, y, z) || hidden != null && hidden(x, y, z);

    /// <summary>Dans un temple, on ne voit pas les hommes à travers la montagne ; en coupe, ceux de la façade partent avec elle.</summary>
    private bool Buried(float x, float y, float z) => View.Inside ? z > 1.5f : z < 0.1f && y < Sim.Plan.FacadeAt.Y - 0.2f;

    /// <summary>Cet homme est caché par la montagne, ou parti avec elle.</summary>
    internal bool Hides(int i) => View.Built is { } hall ? hall.Hides(Sim.Workers.X[i], Sim.Workers.Y[i], Sim.Workers.Z[i]) : Sim.IsRockTemple && Buried(Sim.Workers.X[i], Sim.Workers.Y[i], Sim.Workers.Z[i]);

    /// <summary>La scène de fin fait avancer sa propre barque.</summary>
    internal bool HideBarque { set => View.HideBarque = value; }

    /// <summary>La salle ouverte, puis la nef, puis le dehors ; on reste où l'on est.</summary>
    private void NextLook() { if (View.Built is { } h) { h.NextLook(); View.FloorsChanged(); } }
    internal void ShowGate(GateLook look) { if (View.Gate is { } g && g.Look != look) { g.Look = look; View.FloorsChanged(); } }
    internal void ShowHall(HallLook look) { if (View.Hall is { } h && h.Look != look) { h.Look = look; View.FloorsChanged(); } }

    /// <summary>Coupe la montagne au ras du sol, ou la referme.</summary>
    internal void ShowInside(bool on) { if (View.Facade is { } f) f.Cut = on; }

    private ForemanScreen? _foreman;
    private bool ChoosingForeman => IsInstanceValid(_foreman);
    internal bool Occupied => ChoosingForeman || _tutorial.Touring || _knowledge.Reading || !_hud.Visible || JudgementShown || _finale is { Playing: true } || _today is { Shown: true };
    private KnowledgeLayer _knowledge = null!;
    public void Tell(string story) => _knowledge.Tell(story);
    public void OpenTimeline() => _knowledge.OpenTimeline();
    private void GlideTo(Vector2 target) => CreateTween().TweenProperty(Camera, "position", target, 0.6).SetTrans(Tween.TransitionType.Sine);

    // ------------------------------------------------------------------ mini-carte : le plan de la tombe

    IsoCamera IMiniMapScene.MiniMapCamera => Camera;
    Rect2 IMiniMapScene.MiniMapBounds => View.WorldBounds().Grow(View.WorldBounds().Size.X * 0.06f);
    Node2D? IMiniMapScene.MiniMapGround(Rect2 shown) => null;

    void IMiniMapScene.DrawMiniMap(CanvasItem canvas, Func<Vector2, Vector2> at, float scale)
    {
        // Une case est un losange ; dessinée un rien plus grande, elle touche ses voisines.
        var half = new Vector2(Iso.TileW, Iso.TileH) / 2 * scale * 1.08f;
        void Cell(int cell, Color c)
        {
            var p = at(View.CellCenter(cell));
            canvas.DrawColoredPolygon(new[] { p - new Vector2(half.X, 0), p - new Vector2(0, half.Y), p + new Vector2(half.X, 0), p + new Vector2(0, half.Y) }, c);
        }
        foreach (int c in Sim.Plan.Apron) Cell(c, new Color("d9b67a"));
        for (int k = 0; k < Sim.Plan.Cells.Count; k++)
            Cell(Sim.Plan.Cells[k].Cell, Sim.Plan.Cells[k].Room == View.SelectedRoom ? new Color("3fb0a8")
                : Sim.Stage[k] switch { CellStage.Rock => new Color("4e3524"), CellStage.Cut => new Color("8d6a44"), _ => Sim.RoomDone(Sim.Plan.Cells[k].Room) ? new Color("f0cf85") : new Color("bd9660") });
        if (View.Statue is { } lion)
        {
            // La statue et les pierres déjà posées, vues du ciel.
            void Block(float x, float y, float wide, float deep, Color c) => canvas.DrawColoredPolygon(Masonry.Box(x, y, wide, deep).Select(p => at(lion.At(p.X, p.Y, 0))).ToArray(), c);
            var stone = new Color("8d6a44").Lerp(new Color("f0cf85"), Sim.FaceShare(FaceWork.Carve));
            Block(-37, -9, 56, 18, stone); Block(19, -8.5f, 18, 5.5f, stone); Block(19, 3, 18, 5.5f, stone);
            foreach (var s in Sim.Stones.Take(Sim.StonesLaid)) if (!s.Pillar) Block(s.X, s.Y, s.Wide, s.Deep, new Color("f0cf85"));
        }
        if (View.Hall is { } temple)
        {
            // Pylônes, murs, rampe et colonnes, vus du ciel.
            void Block(float x, float y, float wide, float deep, Color c) => canvas.DrawColoredPolygon(Masonry.Box(x, y, wide, deep).Select(p => at(temple.At(p.X, p.Y, 0))).ToArray(), c);
            Color pale = new("e6c990"), wall = new("a98455");
            Block(-54.5f, -52, 109, 52, Sim.EarthBaskets > 0 && !Sim.HallEmptied ? new Color("8f6c42") : new Color("c9a56c"));
            Block(-50, -66, 100, 14, pale); Block(-50, 0, 46, 14, pale); Block(4, 0, 46, 14, pale);
            Block(-54.5f, -52, 2.5f, 52, wall); Block(52, -52, 2.5f, 52, wall);
            if (Sim.EarthBaskets > 0 && !Sim.HallEmptied) Block(54.5f, -27, 67.5f, 13, new Color("8f6c42"));
            for (int b = 0; b < HallShape.Rows; b++)
            {
                float r = HallShape.RadiusOf(b) * 1.25f;
                if (Sim.BuiltOf(b) > 0) foreach (float y in HallShape.ColumnsY(b)) Block(HallShape.RowX[b] - r, y - r, 2 * r, 2 * r, Sim.RowsDone(b, FaceWork.Paint) >= HallShape.NaveTop ? new Color("3fb0a8") : new Color("f6e2b0"));
            }
        }
        if (View.Gate is { } gate)
        {
            // Pylône, rampe, cour, vieux temple et monolithes, vus du ciel.
            void Block(float x, float y, float wide, float deep, Color c) => canvas.DrawColoredPolygon(Masonry.Box(x, y, wide, deep).Select(p => at(gate.At(p.X, p.Y, 0))).ToArray(), c);
            Color pale = new("e6c990"), wall = new("a98455");
            if (Sim.IsDomain)
            {
                // Magasins, grande salle et cours : ils s'éclairent à mesure.
                for (int k = 0; k < Sim.Magazines.Length; k++) if (Sim.MagazineShare(k) is var done and > 0 && Sim.Magazines[k] is var m) Block(m.X, m.Y, m.Long, m.Wide * 0.8f, new Color("7a4f35").Lerp(new Color("d9a860"), done));
                if (Sim.RearShare > 0) { Block(-27, -168, 54, 65, wall.Lerp(pale, Sim.RearShare)); Block(-27, -98, 54, 40, new Color("c9a56c")); Block(-34, -58, 68, 5, wall.Lerp(pale, Sim.RearShare)); }
                Block(-27, -53, 54, 43, new Color("c9a56c"));
            }
            else { Block(-27, -67, 54, 57, new Color("c9a56c")); Block(-10, -119, 20, 52, pale); Block(-27, -164, 54, 45, wall); }
            if (Sim.EarthBaskets > 0 && !Sim.HallEmptied) Block(-100, -10, 67, 10, new Color("8f6c42"));
            for (int b = 0; b < GateShape.Rows; b++)
                if (Sim.BuiltOf(b) > 0) Block(Sim.G.BandX(b) - 1.9f, -10, 3.8f, 10, Sim.RowsDone(b, FaceWork.Paint) >= Sim.G.High ? new Color("3fb0a8") : new Color("a98455").Lerp(new Color("f6e2b0"), Sim.BuiltOf(b) / (float)Sim.G.High));
            foreach (var m in Sim.G.Monoliths.Take(Sim.MonolithsSet)) Block(m.X - 2, m.Y - 2, 4, 4, new Color("c8694a"));
        }
        var w = Sim.Workers;
        for (int i = 0; i < w.Count; i++)
            canvas.DrawRect(new Rect2(at(Iso.ToScreen(w.X[i], w.Y[i]) + new Vector2(0, Sim.DepthAt(w.X[i], w.Y[i]) * TombRenderer.DepthPx)) - Vector2.One, new Vector2(2, 2)), new Color("fff3d6"));
    }

    /// <summary>Cadre toute la tombe dans la partie de l'écran que l'interface laisse libre.</summary>
    public void FrameTomb()
    {
        _plateau = false;
        (Camera.Position, Camera.TargetZoom) = WholeTomb();
    }

    private bool _plateau;

    /// <summary>Recule jusqu'aux pyramides déjà debout, ou revient au chantier.</summary>
    private void ShowPlateau()
    {
        if (_plateau) { FrameTomb(); return; }
        _plateau = true;
        (Camera.Position, Camera.TargetZoom) = Whole(View.Statue!.Plateau());
    }

    private void Frame(Rect2 what)
    {
        _plateau = false;
        (Camera.Position, Camera.TargetZoom) = Whole(what.Grow(200));
    }

    /// <summary>Hors de la vue du plateau, la caméra reste autour du Sphinx et de son temple.</summary>
    private Rect2? Around() => View.Built is { } h ? Finishing ? null : h.Site().Grow(2200) : View.Statue is not { } s || Finishing ? null : _plateau ? s.Plateau().Grow(70000) : s.Site().Grow(1500);
    private bool Finishing => _finale is { Playing: true };

    /// <summary>Position et zoom qui montrent tout l'ouvrage ; pour la fin du Sphinx, avec les pyramides derrière lui.</summary>
    private (Vector2, float) WholeTomb() => View.Statue is { } s && Finishing ? Whole(s.Plateau() is var r ? r.GrowIndividual(0, 0, 0, r.Size.Y * 0.1f) : default) // le titre tient sous le Sphinx
        : Whole(View.WorldBounds().Grow(120));

    private (Vector2, float) Whole(Rect2 b)
    {
        var window = GetViewportRect().Size;
        var free = HudFrame.Free(window);
        float fit = Math.Min(free.Size.X / b.Size.X, free.Size.Y / b.Size.Y);
        if (View.Built != null) (Camera.Frame, Camera.Widest) = (Around, Sim.IsDomain ? 30000 : 20000);
        if (View.Statue != null) (Camera.Frame, Camera.Widest) = (Around, _plateau ? 200000 : 15500);
        Camera.Farthest = Math.Min(IsoCamera.MinZoom, fit);
        float zoom = Math.Min(fit, Camera.Fitted(1));
        return (b.GetCenter() + (window / 2 - free.GetCenter()) / zoom, zoom);
    }

    /// <summary>Choisit une salle et l'amène au milieu de la vue laissée libre, à gauche d'un panneau large de « panel » pixels.</summary>
    public void FocusRoom(int room, float panel = 0)
    {
        ShowInside(room >= 0);
        if (room < 0) { View.Select(-1); if (View.Statue is { } lion) Frame(lion.Statue()); else if (View.Built is { } hall) Frame(hall.Close()); else FrameTomb(); return; }
        if (View.Built is { Outside: true } shut) { shut.OpenUp(); View.FloorsChanged(); }
        _plateau = false; // la façade
        View.Select(room);
        Camera.TargetZoom = Math.Max(Camera.TargetZoom, Camera.Fitted(0.45f));
        var window = GetViewportRect().Size;
        var free = HudFrame.Free(window);
        if (panel > 0) free.Size = new Vector2(window.X - free.Position.X - panel, free.Size.Y);
        Camera.Position = View.RoomCenter(room) + (window / 2 - free.GetCenter()) / Camera.TargetZoom;
    }

    public override void _Process(double delta)
    {
        float alpha = Sim.Advance(delta);
        if (View.Statue is { } statue) statue.Shoulder = i => _workers.RopeShoulder(i, alpha);
        if (View.Built is { } hall) hall.Shoulder = i => _workers.RopeShoulder(i, alpha);
        View.Refresh(delta, alpha);
        _workers.UpdateSprites(alpha, delta, Camera.VisibleWorldRect(), Camera.Zoom.X, Sim.Speed);
        _workers.Celebrate = Sim.IsComplete && _finale is not { Playing: true };
        if (_today is not { Shown: true }) PointAtNames();
        View.TextureFilter = _entities.TextureFilter = SpriteBank.FilterFor(Camera.Zoom.X * Iso.Figure);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right }) _cartouche.Close();
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } click && View.CartoucheAt(GetGlobalMousePosition()) is { } name) { _cartouche.Open(name, MonumentId, click.Position); return; }
        if (e is InputEventMouseMotion) _pointed = true;
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }) { View.Select(View.RoomAt(GetGlobalMousePosition())); return; }
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }) { View.Select(-1); return; }
        if (e is not InputEventKey { Pressed: true, Echo: false } key) return;
        switch (key.Keycode)
        {
            case Key.Space: Sim.Speed = Sim.Speed == 0 ? 1 : 0; break;
            case >= Key.Key1 and <= Key.Key9 when key.Keycode - Key.Key1 < TombSimulation.SpeedLevels.Length: Sim.Speed = TombSimulation.SpeedLevels[(int)(key.Keycode - Key.Key1)]; break;
            case Key.Escape when _cartouche.Shown: _cartouche.Close(); break;
            case Key.Escape: SiteMenu.Of(this).Toggle(); break;
            case Key.C: FrameTomb(); break;
            case Key.F5: Save(); break;
            case Key.F9: if (TryLoad(MonumentId) is { } s) { Build(s); AddMoments(); AddZooms(Main.ParseArgs(OS.GetCmdlineUserArgs())); } break;
            case Key.V when !Sim.IsTemple: ToValley(); break;
            case Key.Tab when Sim.IsRockTemple: ShowInside(!View.Facade!.Cut); FrameTomb(); break;
            case Key.Tab when Sim.IsStatue: ShowPlateau(); break;
            case Key.Tab when Sim.IsBuilt: NextLook(); break;
            case Key.M: _rock?.Toggle(); break;
        }
    }

    public void Save()
    {
        TombSave.SaveToFile(Sim, CampaignSession.SitePath(MonumentId));
        Message = "Chantier sauvegardé.";
    }

    private TombSimulation? TryLoad(string id)
    {
        if (!CampaignSession.HasSavedSite(id)) { Message = "Aucune sauvegarde de cette tombe."; return null; }
        try { var s = TombSave.LoadFromFile(CampaignSession.SitePath(id)); s.AttachSupply(LoadDefinition(id).Reign); Message = "Chantier repris."; return s; }
        catch (Exception e) when (e is SaveCorruptedException or IOException) { Message = $"Sauvegarde refusée : {e.Message}"; return null; }
    }

    /// <summary>Retour à la vallée ; le chantier en cours est sauvegardé.</summary>
    public void ToValley()
    {
        Save();
        CampaignSession.OpenValley(GetTree());
    }

    private async void Capture(string path)
    {
        await ToSignal(GetTree().CreateTimer(float.Parse(Main.ParseArgs(OS.GetCmdlineUserArgs()).GetValueOrDefault("shot-delay", "1.2"), CultureInfo.InvariantCulture)), SceneTreeTimer.SignalName.Timeout);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print($"Capture : {path} ({Sim.PhaseLabel}, {Sim.Progress:P0}, {Engine.GetFramesPerSecond()} images/s, tick {Sim.Stats.AvgTickMs:F3} ms)");
        GetTree().Quit();
    }
}
