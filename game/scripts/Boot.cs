using Godot;

namespace Imhotep.Game;

/// <summary>
/// Scène de démarrage : ouvre la carte de campagne. Les options du chantier (« --bench 40 », « --monument djeser »,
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
        bool site = OS.GetCmdlineUserArgs().Any(a => a.StartsWith("--") && !a.StartsWith("--carte"));
        GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, site ? CampaignSession.SiteScene : CampaignSession.MapScene);
    }
}
