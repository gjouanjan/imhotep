using System.Text.Json;
using Imhotep.Simulation.Knowledge;

namespace Imhotep.Simulation.Tests;

/// <summary>Chaque cartouche posé dans un monument s'ouvre sur un nom, une traduction et une image.</summary>
public class RoyalNameTests
{
    private static string Game()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !Directory.Exists(Path.Combine(d.FullName, "game", "data"))) d = d.Parent;
        return Path.Combine(d!.FullName, "game");
    }

    private static readonly string Root = Game();
    private static readonly Dictionary<string, RoyalName> Names = RoyalName.FromJson(File.ReadAllText(Path.Combine(Root, "data", "cartouches.json")));

    [Fact]
    public void ChaqueRoiASesDeuxNomsEtLeursImages()
    {
        Assert.Equal(22, Names.Count);
        foreach (var (key, name) in Names)
        {
            string king = key[..^2];
            Assert.True(Names.ContainsKey(king + ":1") && Names.ContainsKey(king + ":2"), key);
            Assert.False(string.IsNullOrWhiteSpace(name.King) || string.IsNullOrWhiteSpace(name.Reading) || string.IsNullOrWhiteSpace(name.Meaning) || string.IsNullOrWhiteSpace(name.Signs), key);
            Assert.True(File.Exists(Path.Combine(Root, "assets", "cartouches", key.Replace(':', '_') + ".webp")), key);
        }
    }

    [Fact]
    public void ToutCartoucheDessineEstConnuEtTientDansSaParoi()
    {
        var files = Directory.GetFiles(Path.Combine(Root, "assets", "tombes"), "*_noms.json").Append(Path.Combine(Root, "assets", "cartouches", "places.json")).ToList();
        Assert.True(files.Count >= 11);
        int seen = 0;
        foreach (var file in files)
        {
            using var json = JsonDocument.Parse(File.ReadAllText(file));
            foreach (var face in json.RootElement.EnumerateObject())
                foreach (var q in face.Value.EnumerateArray())
                {
                    seen++;
                    Assert.True(Names.ContainsKey(q[4].GetString()!), $"{Path.GetFileName(file)} {face.Name} {q[4]}");
                    Assert.True(q[2].GetSingle() > q[0].GetSingle() && q[3].GetSingle() > q[1].GetSingle(), $"{Path.GetFileName(file)} {face.Name}");
                }
        }
        Assert.True(seen > 300, $"{seen} cartouches");
    }

    [Theory]
    [InlineData("kv17", "sethi_ier")]
    [InlineData("kv62", "toutankhamon")]
    [InlineData("kv9", "ramses_vi")]
    [InlineData("abou_simbel", "ramses_ii")]
    public void UneTombePorteLeNomDeSonRoi(string tomb, string king) =>
        Assert.Contains($"\"{king}:", File.ReadAllText(Path.Combine(Root, "assets", "tombes", tomb + "_noms.json")));
}
