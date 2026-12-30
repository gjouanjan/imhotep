using Godot;

namespace Imhotep.Game;

/// <summary>
/// Scène de démarrage : ouvre l'écran d'accueil. Les options du chantier (« --bench 40 », « --monument djeser »,
/// « --screenshot … ») ouvrent directement le chantier ; celles de la carte commencent toutes par « --carte ».
/// </summary>
public partial class Boot : Node
{
    public override void _Ready()
    {
        var args = Main.ParseArgs(OS.GetCmdlineUserArgs());
        if (args.TryGetValue("mesures", out var seconds))
        {
            GetTree().Root.CallDeferred(Node.MethodName.AddChild, new SceneBench(float.TryParse(seconds, System.Globalization.CultureInfo.InvariantCulture, out float s) ? s : 5));
            return;
        }
        if (args.TryGetValue("memoire", out var visited))
        {
            GetTree().Root.CallDeferred(Node.MethodName.AddChild, new MemoryBench(visited));
            return;
        }
        GetTree().Root.CallDeferred(Node.MethodName.AddChild, new GameWindow { Name = "Fenetre" });
        SizeTour.On(GetTree().Root);
        // Mesures et captures choisissent leur fenêtre : les réglages du joueur ne valent que pour le jeu lancé normalement.
        if (args.Count == 0) GameSettings.Load();
        // Mesures et captures restent muettes, sauf demande.
        if (args.Count == 0 || args.ContainsKey("son")) Sounds.Start(GetTree());
        args.Remove("son");
        StorySession.Read(args);
        string scene = args.Count == 0 || args.Keys.Any(k => k.StartsWith("accueil")) ? HomeScreen.ScenePath
            : args.Keys.All(k => k.StartsWith("carte")) ? CampaignSession.MapScene : CampaignSession.SiteScene;
        if (scene == HomeScreen.ScenePath && args.Count == 0) CampaignSession.ReturnHome(GetTree(), "Bienvenue en Égypte");
        else GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, scene);
    }
}
