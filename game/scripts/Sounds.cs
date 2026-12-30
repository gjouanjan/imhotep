using Godot;
using Imhotep.Simulation.Excavation;
using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Construction;

namespace Imhotep.Game;

/// <summary>
/// Musique, ambiances et bruits. Un seul nœud, à côté des scènes : il regarde la scène en cours et s'y adapte, les scènes
/// n'ont rien à déclarer. Fichiers : res://assets/sons, fabriqués par outils/sons ; changer un son, c'est remplacer son fichier.
///
/// Sur un chantier, on entend ce que montre la caméra : les bruits partent des ouvriers à l'écran, plus fort de près, et leur
/// nombre par seconde est plafonné, donc ×280 ne devient pas un vacarme. En pause, les hommes se taisent, le vent reste.
/// Mesures et captures restent muettes, sauf avec « --son ».
/// </summary>
public partial class Sounds : Node
{
    public const string Folder = "res://assets/sons/";
    public const string MusicBus = "Musique", SiteBus = "Chantier", SignalBus = "Annonces";
    private const float Silent = -60;
    private const double Beat = 0.2;    // secondes entre deux regards sur la scène
    private const int Voices = 12;      // bruits courts en même temps, au plus
    private static readonly float[] Pans = { -0.7f, -0.35f, 0, 0.35f, 0.7f };

    private static Sounds? _current;
    public const string VoiceBus = "Voix";
    /// <summary>Imhotep parle : la musique et le chantier baissent.</summary>
    public static bool Speaking { get; set; }
    private static float _duck;

    /// <summary>Morceaux d'un lieu. En boucle à l'accueil et sur la carte ; ailleurs, un morceau puis un long silence habité.</summary>
    private sealed record Playlist(bool Loop, params string[] Pieces);

    // Djéser (IIIe dynastie) n'a pas de harpe : elle n'est attestée qu'à partir de la IVe.
    private static readonly Playlist Home = new(true, "accueil"), Map = new(true, "carte"),
        Djeser = new(false, "haleurs", "plateau"), OldKingdom = new(false, "harpe_de_kheops", "haleurs", "plateau"),
        Valley = new(false, "artisans", "lampes"), Tomb = new(false, "lampes", "artisans");

    private readonly AudioStreamPlayer _music = new() { Bus = MusicBus, VolumeDb = Silent }, _signal = new() { Bus = SignalBus }, _click = new() { Bus = SignalBus };
    private readonly AudioStreamPlayer[] _voices = new AudioStreamPlayer[Voices];
    private readonly Dictionary<string, (AudioStreamPlayer Player, float Goal)> _beds = new();
    private readonly Dictionary<string, AudioStream> _streams = new();
    private readonly Dictionary<string, int> _lastTake = new();
    private readonly Dictionary<string, double> _next = new();
    private readonly Random _rng = new();
    private Playlist? _list;
    private string _playing = "";
    private Node? _scene;
    private int _piece;
    private double _time, _look, _musicAt;
    private bool _leaving, _complete;
    private object? _sim;
    private int _placed;
    private BoatState _boat;

    // ------------------------------------------------------------------ appels

    public static void Start(SceneTree tree)
    {
        if (_current != null) return;
        _current = new Sounds { Name = "Sons", ProcessMode = ProcessModeEnum.Always };
        tree.Root.CallDeferred(Node.MethodName.AddChild, _current);
    }

    /// <summary>Annonce : « bonne_nouvelle », « mauvaise_nouvelle », « decision » ou « monument_acheve ». Baisse un peu la musique.</summary>
    public static void Announce(string name)
    {
        if (_current is not { } s) return;
        // Aux vitesses élevées les nouvelles s'enchaînent : elles ne se coupent pas la parole. Une décision ou un monument passe devant.
        if (s._signal.Playing && name.EndsWith("nouvelle")) return;
        s.Play(s._signal, "musique/" + name, 0);
    }

    /// <summary>Bruit d'interface : « clic », « ouvrir », « fermer », « carte ».</summary>
    public static void Interface(string name) { if (_current is { } s) s.Play(s._click, "interface/" + name, 0); }

    /// <summary>Bruit d'un geste du joueur (atelier), sans place à l'écran.</summary>
    public static void Gesture(string family, int takes, float strength) => _current?.Shot(family, takes, Mathf.Lerp(-16, -4, Mathf.Clamp(strength, 0, 1)), 0);

    // ------------------------------------------------------------------ volumes

    /// <summary>Crée les pistes de mélange ; les réglages du joueur s'y appliquent, que des sons soient joués ou non.</summary>
    private static void MakeBuses()
    {
        if (AudioServer.GetBusIndex(MusicBus) >= 0) return;
        void Bus(string name, string send)
        {
            AudioServer.AddBus();
            AudioServer.SetBusName(AudioServer.BusCount - 1, name);
            AudioServer.SetBusSend(AudioServer.BusCount - 1, send);
        }
        foreach (var name in new[] { MusicBus, SiteBus, SignalBus, VoiceBus }) Bus(name, "Master");
        for (int k = 0; k < Pans.Length; k++)
        {
            Bus(SiteBus + k, SiteBus);
            AudioServer.AddBusEffect(AudioServer.BusCount - 1, new AudioEffectPanner { Pan = Pans[k] });
        }
        // Rien ne doit saturer quand tout joue à la fois.
        AudioServer.AddBusEffect(0, new AudioEffectHardLimiter { CeilingDb = -1, PreGainDb = 5 });
    }

    public static void ApplyVolumes()
    {
        MakeBuses();
        AudioServer.SetBusMute(0, GameSettings.Muted);
        foreach (var (bus, volume) in new[] { (MusicBus, GameSettings.MusicVolume), (SiteBus, GameSettings.SiteVolume), (SignalBus, GameSettings.SignalVolume), (VoiceBus, GameSettings.VoiceVolume) })
        {
            int k = AudioServer.GetBusIndex(bus);
            AudioServer.SetBusMute(k, volume <= 0);
            // L'oreille juge en décibels : à mi-course, le son paraît deux fois moins fort (-10 dB).
            AudioServer.SetBusVolumeDb(k, volume <= 0 ? Silent : 33.2f * MathF.Log10(volume / 100f) + (bus == SiteBus ? _duck : 0));
        }
    }

    // ------------------------------------------------------------------ déroulement

    public override void _Ready()
    {
        ApplyVolumes();
        foreach (var p in new[] { _music, _signal, _click }) AddChild(p);
        for (int k = 0; k < Voices; k++) AddChild(_voices[k] = new AudioStreamPlayer());
        GetTree().NodeAdded += Listen;
    }

    public override void _ExitTree()
    {
        GetTree().NodeAdded -= Listen;
        // Laisse au mélangeur le temps de lâcher les sons : sinon le moteur signale des ressources encore utilisées en quittant.
        foreach (var p in GetChildren().OfType<AudioStreamPlayer>()) p.Stop();
        _streams.Clear();
        OS.DelayMsec(200);
        if (_current == this) _current = null;
    }

    /// <summary>Tout bouton du jeu, présent ou à venir, fait entendre un petit coup de bois.</summary>
    private static void Listen(Node node)
    {
        if (node is not BaseButton b || b.HasMeta("son")) return;
        b.SetMeta("son", true);
        b.Pressed += () => Interface("clic");
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.F10 }) return;
        GameSettings.SetMuted(!GameSettings.Muted);
        GetViewport().SetInputAsHandled();
    }

    public override void _Process(double delta)
    {
        _time += delta;
        _look -= delta;
        if (_look <= 0) { _look = Beat; Look(); }
        float step = (float)delta;
        foreach (var (player, goal) in _beds.Values)
        {
            player.VolumeDb = Mathf.MoveToward(player.VolumeDb, goal, step * (goal > player.VolumeDb ? 24 : 14));
            // Une ambiance éteinte ne coûte plus rien.
            if (goal > Silent && !player.Playing) player.Play();
            else if (goal <= Silent && player.VolumeDb <= Silent && player.Playing) player.Stop();
        }
        Music(step);
    }

    /// <summary>Regarde où l'on est, et règle ambiances et bruits en conséquence.</summary>
    private void Look()
    {
        var scene = GetTree().CurrentScene;
        if (scene == null || !scene.IsNodeReady() || scene is Main { Sim: null }) return; // pendant un chargement, on garde ce qu'on entendait
        if (scene != _scene)
        {
            _scene = scene;
            _sim = null;
            if (scene is CampaignMap) Interface("carte");
            Choose(scene switch
            {
                HomeScreen => Home, CampaignMap => Map, ValleyScene => Valley, TombScene => Tomb,
                Main m => ((IMonumentScene)m).MonumentId.StartsWith("djeser") ? Djeser : OldKingdom,
                _ => null,
            });
        }
        foreach (string bed in _beds.Keys) _beds[bed] = _beds[bed] with { Goal = Silent };
        switch (scene)
        {
            case HomeScreen: Bed("nil", -10); Bed("chantier", -12); break;
            case CampaignMap: Bed("nil", -6); break;
            case ValleyScene: Bed("desert", -2); break;
            case Main m: Site(m); break;
            case TombScene t: InTomb(t); break;
        }
        if (scene is not IMonumentScene site) return;
        if (site.MonumentComplete && !_complete) { Announce("monument_acheve"); _music.Stop(); _musicAt = _time + 15; }
        _complete = site.MonumentComplete;
    }

    // ------------------------------------------------------------------ musique

    private void Choose(Playlist? list)
    {
        if (list == _list) return;
        // La Vallée et ses tombes partagent leurs morceaux : en descendant, celui qui joue continue.
        bool keep = list != null && _music.Playing && list.Pieces.Contains(_playing) && !list.Loop && _list is { Loop: false };
        _list = list;
        _piece = 0;
        if (keep) return;
        _leaving = _music.Playing;
        _musicAt = _time + (list is { Loop: true } ? 0.5 : 5);
    }

    private void Music(float step)
    {
        float duck = Mathf.MoveToward(_duck, Speaking ? -8 : 0, step * 12);
        if (duck != _duck) { _duck = duck; ApplyVolumes(); }
        bool busy = _signal.Playing || Speaking;
        float goal = _leaving ? Silent : busy ? -10 : 0;
        // Fondu de sortie d'environ une seconde et demie ; l'entrée est franche, les morceaux commencent doucement.
        _music.VolumeDb = Mathf.MoveToward(_music.VolumeDb, goal, step * (_leaving ? 40 : 18));
        if (_leaving && _music.VolumeDb <= Silent + 1) { _music.Stop(); _leaving = false; }
        if (_music.Playing || _leaving) return;
        // Un seul morceau en mémoire à la fois, et aucun pendant les silences.
        _music.Stream = null;
        if (_list == null) return;
        if (_musicAt < 0) _musicAt = _time + 60 + 120 * _rng.NextDouble(); // le morceau vient de finir : place au chantier
        if (_time < _musicAt) return;
        _playing = _list.Pieces[_piece++ % _list.Pieces.Length];
        string file = "musique/" + _playing + Stage();
        Play(_music, file, busy ? -10 : 0, _list.Loop);
        if (_music.Stream != null) _streams.Remove(file);
        _musicAt = -1;
    }

    /// <summary>
    /// La musique s'étoffe avec le chantier : peu d'instruments aux débuts (« _1 »), davantage quand le monument monte (« _2 »),
    /// puis le morceau entier. Le changement se fait d'un morceau au suivant, jamais au milieu.
    /// </summary>
    private string Stage()
    {
        float done = _scene switch
        {
            Main { Sim: { } sim } => sim.Blocks.PlacedCount / (float)Math.Max(1, sim.Blocks.Count),
            TombScene { Sim: { } tomb } => tomb.Progress,
            _ => 1,
        };
        return done < 0.25f ? "_1" : done < 0.6f ? "_2" : "";
    }

    // ------------------------------------------------------------------ chantier de pierre

    private void Site(Main main)
    {
        var sim = main.Sim;
        if (_sim != sim) (_sim, _placed, _boat, _complete) = (sim, sim.Blocks.PlacedCount, sim.Site.Boat, sim.IsComplete);
        var view = main.Camera.VisibleWorldRect();
        float near = Near(main.Camera.Zoom.X);
        if (main.Workshop != null) { Bed("desert", -14); Bed("chantier", -16); return; }

        bool inside = main.Underground || main.Cutaway is { View: SiteView.Inside };
        bool working = sim.Speed > 0 && !GetTree().Paused;
        var w = sim.Workers;
        var stone = new Pick(_rng);
        var rubble = new Pick(_rng);
        var pit = new Pick(_rng);
        int seen = 0;
        for (int i = 0; i < w.Count; i++)
        {
            bool below = w.Level[i] != 0;
            if (below != inside || w.State[i] == WorkerState.Aboard) continue;
            var at = Iso.ToScreen(w.X[i], w.Y[i]) - new Vector2(0, w.Z[i] * Iso.BlockLayerH);
            // Sous terre, les appartements sont dessinés à une autre échelle : tout ce qui s'y passe s'entend au milieu.
            if (inside) at = view.GetCenter(); else if (!view.HasPoint(at)) continue;
            seen++;
            Sort(w.State[i], at, stone, rubble, pit);
        }
        if (inside)
        {
            Bed("tombe", 0);
            if (working) { Work("tombe/pic", 5, pit, 0.25f, 1.4f, -9, view); Work("chantier/burin", 5, stone, 0.1f, 0.8f, -14, view); Work("chantier/gravats", 3, rubble, 0.05f, 0.3f, -12, view); }
            return;
        }
        float crowd = Mathf.Clamp(MathF.Log2(1 + seen) / 8, 0, 1); // 255 hommes à l'écran : la rumeur est pleine
        Bed("desert", Mathf.Lerp(Mathf.Lerp(-3, -13, near), 5, main.Wind)); // le vent de sable couvre le reste
        if (seen > 0) Bed("chantier", Mathf.Lerp(-22, 0, crowd * (0.45f + 0.55f * near)) - (working ? 0 : 14));
        // Le fleuve s'entend quand il entre dans l'image, ou presque.
        float shore = Iso.ToScreen(sim.Site.NileX0, sim.Site.EntryY).DistanceTo(view.GetCenter()) / view.Size.X;
        if (shore < 0.9f) Bed("nil", Mathf.Lerp(-4, -24, shore / 0.9f));

        var sl = sim.Sledges;
        var hauled = new Pick(_rng);
        for (int s = 0; s < sl.Count; s++)
        {
            if (sl.State[s] != SledgeState.ToDrop || sl.X[s] == sl.PrevX[s] && sl.Y[s] == sl.PrevY[s]) continue;
            var at = Iso.ToScreen(sl.X[s], sl.Y[s]) - new Vector2(0, sl.Z[s] * Iso.BlockLayerH);
            if (view.HasPoint(at)) hauled.Offer(at);
        }
        if (working)
        {
            if (hauled.Count > 0) Bed("traineau", Mathf.Lerp(-26, -4, near) + Math.Min(4, hauled.Count - 1));
            float far = Mathf.Lerp(-20, 0, near);
            Work("chantier/burin", 5, stone, 0.12f, 2.2f, -9 + far, view);
            Work("chantier/gravats", 3, rubble, 0.02f, 0.35f, -10 + far, view);
            Work("chantier/effort", 4, hauled, 0.09f, 0.35f, -11 + far, view);
            Work("chantier/eau", 2, hauled, 0.05f, 0.15f, -10 + far, view);
            int placed = sim.Blocks.PlacedCount;
            if (placed > _placed) Once("pose", 1.6, () => Shot("chantier/pose", 3, -7 + far, Pan(Iso.ToScreen(sim.Plan.TileX0 + sim.Plan.TileW / 2f, sim.Plan.TileY0 + sim.Plan.TileD / 2f), view)));
            _placed = placed;
            if (sim.Site.Boat == BoatState.Docked && _boat != BoatState.Docked) Once("bateau", 12, () => Shot("chantier/bateau", 0, shore < 0.9f ? -6 + far / 2 : -22, shore < 0.9f ? 0.35f : 0));
            _boat = sim.Site.Boat;
        }
        // Les bêtes du village, rarement et seulement de près.
        if (near > 0.35f && sim.Camp.Count > 0 && sim.Camp.Any(b => view.HasPoint(Iso.ToScreen(b.X, b.Y))))
            Once("betes", 45 + 75 * _rng.NextDouble(), () => Shot(_rng.Next(2) == 0 ? "chantier/boeuf" : "chantier/chevre", 0, -14, Pans[_rng.Next(Pans.Length)]));
    }

    // ------------------------------------------------------------------ tombe

    private void InTomb(TombScene tomb)
    {
        var w = tomb.Sim.Workers;
        if (_sim != tomb.Sim) (_sim, _complete) = (tomb.Sim, tomb.Sim.IsComplete);
        var view = tomb.Camera.VisibleWorldRect();
        // Un temple vu du dehors, ou une statue : le plein air, la rumeur du parvis et le fleuve.
        bool outside = !tomb.View.Inside || tomb.Sim.IsStatue || tomb.Sim.IsBuilt;
        if (outside)
        {
            float near = Near(tomb.Camera.Zoom.X);
            Bed("desert", Mathf.Lerp(-3, -13, near));
            Bed("chantier", Mathf.Lerp(-14, -4, near) - (tomb.Sim.Speed == 0 || tomb.Sim.IsComplete ? 14 : 0));
            Bed("nil", Mathf.Lerp(-14, -9, near));
        }
        else Bed("tombe", 0);
        if (tomb.Sim.Speed == 0 || GetTree().Paused) return;
        var stone = new Pick(_rng);
        var rubble = new Pick(_rng);
        var pit = new Pick(_rng);
        for (int i = 0; i < w.Count; i++)
        {
            var at = Iso.ToScreen(w.X[i], w.Y[i]) + new Vector2(0, (tomb.Sim.DepthAt(w.X[i], w.Y[i]) - w.Z[i]) * TombRenderer.DepthPx);
            if (!view.HasPoint(at) || tomb.Hides(i)) continue;
            if (w.State[i] == WorkerState.CliffWork) { if (w.Role[i] == Role.Digger) pit.Offer(at); else if (w.Role[i] == Role.WallDresser) stone.Offer(at); continue; }
            // Enduire et peindre ne fait pas de bruit ; dresser une paroi, si.
            if (w.State[i] == WorkerState.WallWork) { if (w.Role[i] == Role.WallDresser) stone.Offer(at); }
            else Sort(w.State[i], at, stone, rubble, pit);
        }
        float far = Mathf.Lerp(-12, 0, Near(tomb.Camera.Zoom.X));
        // Karnak et Louxor : huit équipes sur la rampe, les mêmes bruits de halage que sur les pyramides.
        if (tomb.Sim.IsBuilt)
        {
            var hauled = new Pick(_rng);
            for (int k = 0; k < tomb.Sim.SledgeCount; k++)
                if (tomb.Sim.SledgeOf(k) is { Moving: true, Loaded: true } s && Iso.ToScreen(s.X, s.Y) + new Vector2(0, tomb.Sim.DepthAt(s.X, s.Y) * TombRenderer.DepthPx) is var on && view.HasPoint(on)) hauled.Offer(on);
            // Cent soixante hommes et un colosse : un seul traîneau, mais on n'entend que lui.
            if (tomb.Sim.IsGate && tomb.Sim.Convoy is { Phase: not HaulPhase.Waiting } big && Iso.ToScreen(big.X + tomb.Sim.Plan.FacadeAt.X, big.Y + tomb.Sim.Plan.FacadeAt.Y) is var load && view.HasPoint(load)) for (int k = 0; k < 4; k++) hauled.Offer(load);
            if (hauled.Count > 0) Bed("traineau", -6 + far * 1.6f + Math.Min(4, hauled.Count - 1));
            Work("chantier/effort", 4, hauled, 0.09f, 0.35f, -11 + far, view);
            Work("chantier/eau", 2, hauled, 0.05f, 0.15f, -10 + far, view);
        }
        Work("tombe/pic", 5, pit, 0.25f, 1.3f, -9 + far, view);
        Work("chantier/burin", 5, stone, 0.2f, 1.2f, -13 + far, view);
        Work("chantier/gravats", 3, rubble, 0.08f, 0.3f, -12 + far, view);
    }

    // ------------------------------------------------------------------ outils

    /// <summary>De 0 (un homme fait 5 pixels de haut à l'écran) à 1 (60 pixels et plus).</summary>
    private static float Near(float zoom) => Mathf.Clamp(MathF.Log(71 * Iso.Figure * zoom / 5) / MathF.Log(12), 0, 1);

    private static void Sort(WorkerState state, Vector2 at, Pick stone, Pick rubble, Pick pit)
    {
        switch (state)
        {
            case WorkerState.Digging or WorkerState.Sinking: pit.Offer(at); break;
            case WorkerState.Extracting or WorkerState.Dressing or WorkerState.Adjusting or WorkerState.Finishing or WorkerState.Leveling or WorkerState.Trial: stone.Offer(at); break;
            case WorkerState.Dumping or WorkerState.Tipping or WorkerState.Unloading or WorkerState.EmptyingPit or WorkerState.Filling or WorkerState.Clearing or WorkerState.Excavating or WorkerState.LoadingRubble: rubble.Offer(at); break;
        }
    }

    /// <summary>Compte les ouvriers d'un même travail et en tire un au sort.</summary>
    private sealed class Pick(Random rng)
    {
        public int Count { get; private set; }
        public Vector2 At { get; private set; }
        public void Offer(Vector2 at) { if (rng.Next(++Count) == 0) At = at; }
    }

    /// <summary>Bruits d'un travail : « each » par homme et par seconde, « most » au plus.</summary>
    private void Work(string family, int takes, Pick pick, float each, float most, float volume, Rect2 view)
    {
        if (pick.Count == 0 || _rng.NextDouble() > Math.Min(most, each * pick.Count) * Beat) return;
        Shot(family, takes, volume - 5 * (float)_rng.NextDouble(), Pan(pick.At, view));
    }

    private void Once(string what, double every, Action play)
    {
        if (_time < _next.GetValueOrDefault(what)) return;
        _next[what] = _time + every;
        play();
    }

    private static float Pan(Vector2 at, Rect2 view) => Mathf.Clamp((at.X - view.GetCenter().X) / (view.Size.X / 2), -1, 1) * 0.7f;

    /// <summary>Joue une prise de ce bruit, jamais deux fois la même de suite. takes = 0 : un seul fichier, sans numéro.</summary>
    private void Shot(string family, int takes, float volume, float pan)
    {
        if (volume < -34 || Array.Find(_voices, v => !v.Playing) is not { } free) return;
        int last = _lastTake.GetValueOrDefault(family), take = takes < 2 ? 1 : 1 + (last + _rng.Next(1, takes)) % takes;
        _lastTake[family] = take - 1;
        free.Bus = SiteBus + Array.IndexOf(Pans, Pans.MinBy(p => Math.Abs(p - pan)));
        free.PitchScale = 0.94f + 0.12f * (float)_rng.NextDouble();
        Play(free, takes == 0 ? family : $"{family}_{take}", volume);
    }

    private void Bed(string name, float volume)
    {
        if (!_beds.TryGetValue(name, out var bed))
        {
            if (Stream("ambiance/" + name, true) is not { } stream) return;
            bed.Player = new AudioStreamPlayer { Stream = stream, Bus = SiteBus, VolumeDb = Silent };
            AddChild(bed.Player);
        }
        _beds[name] = (bed.Player, Math.Max(volume, Silent + 1));
    }

    private void Play(AudioStreamPlayer player, string name, float volume, bool loop = false)
    {
        if (Stream(name, loop) is not { } stream) return;
        player.Stream = stream;
        player.VolumeDb = volume;
        player.Play();
    }

    /// <summary>Un fichier manquant se signale une fois, et le jeu continue sans ce son.</summary>
    private AudioStream? Stream(string name, bool loop)
    {
        if (_streams.TryGetValue(name, out var stream)) return stream;
        string path = Folder + name + ".ogg";
        stream = ResourceLoader.Exists(path) ? GD.Load<AudioStream>(path) : null;
        if (stream is AudioStreamOggVorbis ogg) ogg.Loop = loop; else GD.PushWarning($"Son introuvable : {path}");
        return _streams[name] = stream!;
    }
}
