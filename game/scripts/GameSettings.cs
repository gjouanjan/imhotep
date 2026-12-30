using Godot;

namespace Imhotep.Game;

/// <summary>Réglages du joueur, gardés dans user://reglages.cfg.</summary>
public static class GameSettings
{
    private const string FilePath = "user://reglages.cfg";
    public static readonly (string Name, float Factor)[] CameraSpeeds = { ("Lente", 0.6f), ("Normale", 1f), ("Rapide", 1.7f) };

    public static int CameraSpeed { get; private set; } = 1;
    /// <summary>Imhotep guide le joueur : visites, conseils et premiers objectifs.</summary>
    public static bool Tips { get; private set; } = true;
    /// <summary>La caméra s'approche d'elle-même quand un travail important commence.</summary>
    public static bool AutoZoom { get; private set; } = true;
    /// <summary>Volumes, de 0 à 100.</summary>
    public static int MusicVolume { get; private set; } = 60;
    public static int SiteVolume { get; private set; } = 80;
    public static int SignalVolume { get; private set; } = 80;
    public static int VoiceVolume { get; private set; } = 90;
    public static bool Subtitles { get; private set; } = true;
    public static bool Muted { get; private set; }
    /// <summary>Multiplicateur du déplacement de la caméra au clavier.</summary>
    public static float CameraFactor => CameraSpeeds[CameraSpeed].Factor;

    public static void Load()
    {
        var f = new ConfigFile();
        bool full = false, maximized = false;
        if (f.Load(FilePath) == Error.Ok)
        {
            CameraSpeed = Math.Clamp(f.GetValue("camera", "vitesse", 1).AsInt32(), 0, CameraSpeeds.Length - 1);
            AutoZoom = f.GetValue("camera", "zoom_auto", true).AsBool();
            Tips = f.GetValue("aide", "tutoriel", true).AsBool();
            MusicVolume = Math.Clamp(f.GetValue("son", "musique", MusicVolume).AsInt32(), 0, 100);
            SiteVolume = Math.Clamp(f.GetValue("son", "chantier", SiteVolume).AsInt32(), 0, 100);
            SignalVolume = Math.Clamp(f.GetValue("son", "annonces", SignalVolume).AsInt32(), 0, 100);
            VoiceVolume = Math.Clamp(f.GetValue("son", "voix", VoiceVolume).AsInt32(), 0, 100);
            Subtitles = f.GetValue("recit", "sous_titres", true).AsBool();
            Muted = f.GetValue("son", "muet", false).AsBool();
            full = f.GetValue("affichage", "plein_ecran", false).AsBool();
            maximized = f.GetValue("affichage", "agrandie", false).AsBool();
        }
        GameWindow.Start(full, maximized);
        GameWindow.Changed += Save; // la touche F11 et la case des réglages se retiennent de la même façon
    }

    /// <summary>Rallumé, le tutoriel reprend depuis le début.</summary>
    public static void SetTips(bool on)
    {
        Tips = on;
        if (on) Tutorial.Forget();
        Save();
    }

    public static void SetAutoZoom(bool on) { AutoZoom = on; Save(); }
    public static void SetCameraSpeed(int k) { CameraSpeed = k; Save(); }

    public static void SetMusicVolume(int v) { MusicVolume = v; Sounds.ApplyVolumes(); }
    public static void SetSiteVolume(int v) { SiteVolume = v; Sounds.ApplyVolumes(); }
    public static void SetVoiceVolume(int v) { VoiceVolume = v; Sounds.ApplyVolumes(); }
    public static void SetSubtitles(bool on) { Subtitles = on; Save(); }
    public static void SetSignalVolume(int v) { SignalVolume = v; Sounds.ApplyVolumes(); }

    public static void SetMuted(bool on)
    {
        Muted = on;
        Sounds.ApplyVolumes();
        Save();
        if (GodotObject.IsInstanceValid(_mute)) _mute!.SetPressedNoSignal(on); // F10 pendant que le panneau est ouvert
    }

    private static CheckBox? _mute;

    /// <summary>Trois curseurs sur une ligne, et la case muet.</summary>
    private static void FillSound(VBoxContainer box)
    {
        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", 8);
        box.AddChild(line);
        foreach (var (name, tip, value, set) in new (string, string, int, Action<int>)[]
        {
            ("Musique", "Volume de la musique", MusicVolume, SetMusicVolume),
            ("Chantier", "Volume des bruits du chantier et des ambiances", SiteVolume, SetSiteVolume),
            ("Annonces", "Volume des annonces et des boutons", SignalVolume, SetSignalVolume),
        })
        {
            line.AddChild(new Label { Text = name });
            var slider = new HSlider { MaxValue = 100, Step = 5, Value = value, TooltipText = tip, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(90, 30) };
            slider.ValueChanged += v => set((int)v);
            slider.DragEnded += _ => { Save(); if (name == "Annonces") Sounds.Interface("clic"); };
            slider.FocusExited += Save; // réglé au clavier
            line.AddChild(slider);
        }
        _mute = new CheckBox { Text = "Couper le son (F10)", ButtonPressed = Muted };
        _mute.AddThemeFontSizeOverride("font_size", 21);
        _mute.Toggled += SetMuted;
        box.AddChild(_mute);
    }

    private static void Save()
    {
        var f = new ConfigFile();
        f.SetValue("affichage", "plein_ecran", GameWindow.Fullscreen);
        f.SetValue("affichage", "agrandie", GameWindow.Maximized);
        f.SetValue("camera", "vitesse", CameraSpeed);
        f.SetValue("camera", "zoom_auto", AutoZoom);
        f.SetValue("aide", "tutoriel", Tips);
        f.SetValue("son", "musique", MusicVolume);
        f.SetValue("son", "chantier", SiteVolume);
        f.SetValue("son", "annonces", SignalVolume);
        f.SetValue("son", "voix", VoiceVolume);
        f.SetValue("recit", "sous_titres", Subtitles);
        f.SetValue("son", "muet", Muted);
        f.Save(FilePath);
    }

    /// <summary>Réglages d'une visite racontée et de l'accueil ; renvoie le premier contrôle.</summary>
    public static Control FillStory(VBoxContainer box)
    {
        CheckBox Tick(string text, bool on, Action<bool> set)
        {
            var c = new CheckBox { Text = text, ButtonPressed = on };
            c.AddThemeFontSizeOverride("font_size", 21);
            c.Toggled += v => set(v);
            box.AddChild(c);
            return c;
        }
        var full = Tick("Plein écran (F11)", GameWindow.Fullscreen, GameWindow.SetFullscreen);
        void Follow() => full.SetPressedNoSignal(GameWindow.Fullscreen);
        GameWindow.Changed += Follow;
        full.TreeExiting += () => GameWindow.Changed -= Follow;
        Tick("Sous-titres", Subtitles, SetSubtitles);
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 18);
        box.AddChild(grid);
        foreach (var (name, value, set) in new (string, int, Action<int>)[] { ("Voix d'Imhotep", VoiceVolume, SetVoiceVolume), ("Musique", MusicVolume, SetMusicVolume), ("Bruits du chantier", SiteVolume, SetSiteVolume), ("Boutons", SignalVolume, SetSignalVolume) })
        {
            var l = new Label { Text = name };
            l.AddThemeFontSizeOverride("font_size", 21);
            grid.AddChild(l);
            var slider = new HSlider { MaxValue = 100, Step = 5, Value = value, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(330, 34) };
            slider.ValueChanged += v => set((int)v);
            slider.DragEnded += _ => Save();
            slider.FocusExited += Save;
            grid.AddChild(slider);
        }
        _mute = Tick("Couper le son (F10)", Muted, SetMuted);
        box.AddChild(new HSeparator());
        WoodStyle.Caption(box, "Commandes");
        var keys = new GridContainer { Columns = 2 };
        keys.AddThemeConstantOverride("h_separation", 26);
        keys.AddThemeConstantOverride("v_separation", 3);
        box.AddChild(keys);
        foreach (var (key, what) in new[] { ("Espace", "Pause ou reprise"), ("Flèches gauche et droite", "Étape précédente ou suivante"), ("1 à 6", "Aller à un chapitre"), ("Souris : glisser, molette", "Regarder librement autour de soi"),
            ("Entrée", "Revenir à la scène racontée"), ("C et S", "Carnet, sous-titres"), ("Échap", "Quitter la visite") })
        {
            var l = new Label { Text = key };
            l.AddThemeColorOverride("font_color", WoodStyle.Title);
            keys.AddChild(l);
            keys.AddChild(new Label { Text = what });
        }
        return full;
    }

    /// <summary>Remplit un panneau de réglages (accueil et menu d'un chantier) ; renvoie le premier contrôle.</summary>
    public static Control Fill(VBoxContainer box)
    {
        var full = new CheckBox { Text = "Plein écran (F11)", ButtonPressed = GameWindow.Fullscreen };
        full.AddThemeFontSizeOverride("font_size", 21);
        full.Toggled += GameWindow.SetFullscreen;
        void Follow() => full.SetPressedNoSignal(GameWindow.Fullscreen);
        full.TreeEntered += () => GameWindow.Changed += Follow;
        full.TreeExiting += () => GameWindow.Changed -= Follow;
        box.AddChild(full);
        var tips = new CheckBox { Text = "Tutoriel et conseils d'Imhotep", ButtonPressed = Tips, TooltipText = "Cocher de nouveau cette case remontre tout depuis le début, à la prochaine carte ou au prochain chantier." };
        tips.AddThemeFontSizeOverride("font_size", 21);
        tips.Toggled += SetTips;
        box.AddChild(tips);
        var zooms = new CheckBox { Text = "Zooms automatiques sur les moments importants", ButtonPressed = AutoZoom, TooltipText = "La caméra s'approche quelques secondes quand un travail commence : sol, puits, galeries, premières pierres. Toute commande de la caméra rend la main aussitôt." };
        zooms.AddThemeFontSizeOverride("font_size", 21);
        zooms.Toggled += SetAutoZoom;
        box.AddChild(zooms);
        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", 10);
        box.AddChild(line);
        line.AddChild(new Label { Text = "Vitesse de la caméra", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        var group = new ButtonGroup();
        for (int k = 0; k < CameraSpeeds.Length; k++)
        {
            int speed = k;
            var b = WoodStyle.Carve(new Button { Text = CameraSpeeds[k].Name }, false, 18, 8);
            b.AddThemeFontSizeOverride("font_size", 20);
            b.Pressed += () => SetCameraSpeed(speed);
            line.AddChild(b);
            b.ToggleMode = true;
            b.ButtonGroup = group;
            b.SetPressedNoSignal(k == CameraSpeed);
        }
        FillSound(box);
        box.AddChild(new HSeparator());
        WoodStyle.Caption(box, "Commandes");
        var keys = new GridContainer { Columns = 2 };
        keys.AddThemeConstantOverride("h_separation", 26);
        keys.AddThemeConstantOverride("v_separation", 3);
        box.AddChild(keys);
        foreach (var (key, what) in new[]
        {
            ("ZQSD ou flèches", "Déplacer la vue"), ("Molette", "Zoomer"), ("Clic milieu", "Faire glisser la vue du chantier"), ("Espace, 1, 2, 3…", "Pause et vitesses"),
            ("Tab et C", "Changer de vue, ouvrir la pyramide"), ("K, T, P", "Savoir-faire, atelier, panthéon"), ("M", "Carte d'Égypte"), ("F5 et F9", "Sauvegarde rapide, chargement"), ("Échap", "Menu du chantier"), ("H", "Guide du bâtisseur"),
            ("F10 et F11", "Couper le son, plein écran"),
        })
        {
            var l = new Label { Text = key };
            l.AddThemeColorOverride("font_color", WoodStyle.Title);
            keys.AddChild(l);
            keys.AddChild(new Label { Text = what });
        }
        return full;
    }
}
