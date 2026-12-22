using Godot;

namespace Imhotep.Game;

/// <summary>Réglages du joueur, gardés dans user://reglages.cfg.</summary>
public static class GameSettings
{
    private const string FilePath = "user://reglages.cfg";
    public static readonly (string Name, float Factor)[] CameraSpeeds = { ("Lente", 0.6f), ("Normale", 1f), ("Rapide", 1.7f) };

    public static bool Fullscreen { get; private set; }
    public static int CameraSpeed { get; private set; } = 1;
    /// <summary>Multiplicateur du déplacement de la caméra au clavier.</summary>
    public static float CameraFactor => CameraSpeeds[CameraSpeed].Factor;

    public static void Load()
    {
        var f = new ConfigFile();
        if (f.Load(FilePath) != Error.Ok) return;
        CameraSpeed = Math.Clamp(f.GetValue("camera", "vitesse", 1).AsInt32(), 0, CameraSpeeds.Length - 1);
        if (f.GetValue("affichage", "plein_ecran", false).AsBool()) SetFullscreen(true, save: false);
    }

    public static void SetFullscreen(bool on, bool save = true)
    {
        Fullscreen = on;
        DisplayServer.WindowSetMode(on ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);
        if (save) Save();
    }

    public static void SetCameraSpeed(int k) { CameraSpeed = k; Save(); }

    private static void Save()
    {
        var f = new ConfigFile();
        f.SetValue("affichage", "plein_ecran", Fullscreen);
        f.SetValue("camera", "vitesse", CameraSpeed);
        f.Save(FilePath);
    }
}
