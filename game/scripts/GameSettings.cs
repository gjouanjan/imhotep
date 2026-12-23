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
    /// <summary>Multiplicateur du déplacement de la caméra au clavier.</summary>
    public static float CameraFactor => CameraSpeeds[CameraSpeed].Factor;

    public static void Load()
    {
        var f = new ConfigFile();
        bool full = false, maximized = false;
        if (f.Load(FilePath) == Error.Ok)
        {
            CameraSpeed = Math.Clamp(f.GetValue("camera", "vitesse", 1).AsInt32(), 0, CameraSpeeds.Length - 1);
            Tips = f.GetValue("aide", "tutoriel", true).AsBool();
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

    public static void SetCameraSpeed(int k) { CameraSpeed = k; Save(); }

    private static void Save()
    {
        var f = new ConfigFile();
        f.SetValue("affichage", "plein_ecran", GameWindow.Fullscreen);
        f.SetValue("affichage", "agrandie", GameWindow.Maximized);
        f.SetValue("camera", "vitesse", CameraSpeed);
        f.SetValue("aide", "tutoriel", Tips);
        f.Save(FilePath);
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
            ("F11", "Plein écran ou fenêtre"),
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
