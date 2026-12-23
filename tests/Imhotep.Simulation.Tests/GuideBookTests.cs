using System.Text.RegularExpressions;
using Imhotep.Simulation.Knowledge;

namespace Imhotep.Simulation.Tests;

/// <summary>Le tutoriel ne doit rien montrer qui n'existe pas : images, éléments de l'interface et conditions.</summary>
public class GuideBookTests
{
    private static string Game(params string[] path) => Path.Combine(new[] { TestData.RepoRoot, "game" }.Concat(path).ToArray());
    private static readonly GuideBook Book = GuideBook.FromJson(File.ReadAllText(Game("data", "tutoriel.json")));
    private static readonly string Code = string.Join('\n', Directory.GetFiles(Game("scripts"), "*.cs").Select(File.ReadAllText));
    private static IEnumerable<GuideStep> Steps => Book.Tours.Values.Concat(Book.Tips.Values).SelectMany(s => s);

    [Fact]
    public void Every_image_is_present() =>
        Assert.All(Book.Images, i => Assert.True(File.Exists(Game("assets", "tutoriel", i + ".jpg")), i));

    [Fact]
    public void Every_trade_is_known_and_has_its_picture()
    {
        Assert.All(Steps.SelectMany(s => s.Trades).Concat(Book.Pages.SelectMany(p => p.Trades)), t => Assert.Contains(t, Book.Trades.Keys));
        Assert.All(Book.Trades.Keys, t => Assert.True(File.Exists(Game("assets", "tutoriel", $"metier_{t}.png")), t));
        Assert.All(Book.Trades.Keys, t => Assert.Contains(Book.Pages, p => p.Trades.Contains(t)));
    }

    [Fact]
    public void Every_condition_and_task_is_known_by_a_scene()
    {
        var names = Steps.Select(s => s.When).Concat(Steps.SelectMany(s => s.Tasks).Select(t => t.Id)).Concat(Book.Goals.Values.SelectMany(g => g).Select(g => g.Id)).Where(n => n.Length > 0).Distinct();
        Assert.All(names, n => Assert.Contains($"\"{n}\" =>", Code));
    }

    [Fact]
    public void Every_target_is_marked_in_the_interface()
    {
        foreach (var target in Steps.Select(s => s.Target).Where(t => t.Length > 0).Distinct())
        {
            var parts = target.Split(':');
            if (parts[0] == "onglet") Assert.Matches($"(?i)\"{Regex.Escape(parts[1])}\"", Code);
            else if (parts[0] == "outil") Assert.Matches($"Add(Tool|View)\\(\"{parts[1]}\"", Code);
            else Assert.Matches($@"Mark\(.*""{Regex.Escape(target)}""\)", Code);
        }
    }

    [Fact]
    public void Steps_and_pages_have_distinct_names()
    {
        foreach (var list in Book.Tours.Values.Concat(Book.Tips.Values)) Assert.Equal(list.Count, list.Select(s => s.Id).Distinct().Count());
        Assert.Equal(Book.Pages.Count, Book.Pages.Select(p => p.Id).Distinct().Count());
        Assert.All(Book.Tips.Values.SelectMany(t => t), t => Assert.NotEmpty(t.When));
        Assert.All(Book.Pages.SelectMany(p => p.Marks), m => { Assert.InRange(m.X, 0, 1); Assert.InRange(m.Y, 0, 1); });
    }
}
