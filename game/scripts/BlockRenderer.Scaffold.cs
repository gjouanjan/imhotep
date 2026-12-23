using Godot;
using Imhotep.Simulation.World;

namespace Imhotep.Game;

/// <summary>
/// Échafaudages légers des pyramides lisses. Ils servent là où la rampe n'aide plus : autour des dernières assises, montées
/// au levier, puis sur les gradins où les maçons taillent le parement ; ils descendent alors avec eux. Ils ne portent que des hommes.
/// </summary>
public partial class BlockRenderer
{
    private readonly Dictionary<int, List<Piece>> _scaffold = new();
    private (int from, int to, int moved, int cut, int ramp) _scaffoldState;

    /// <summary>Assises échafaudées, bornes comprises ; from > to quand il n'y en a pas.</summary>
    public Func<(int from, int to)>? ScaffoldLayers { get; set; }

    private void RefreshScaffold()
    {
        var (from, to) = ScaffoldLayers?.Invoke() ?? (0, -1);
        // Chaque pierre posée ou taillée compte, gradin d'appui compris.
        var state = from > to ? (0, -1, 0, 0, 0) : (from, to, LayerBlocks(Math.Max(0, from - 1), to).Count(_site.AllPlaced ? IsCut : _blocks.IsInMonument), _cutColumn, _rampVersion);
        if (state == _scaffoldState) return;
        _scaffoldState = state;
        foreach (var (key, list) in _scaffold) if (list.Count > 0) { list.Clear(); _dirty.Add(key); }
        foreach (int id in LayerBlocks(from, to))
        {
            if (!_blocks.Casing[id] || !_blocks.IsInMonument(id)) continue;
            var c = _plan.Courses[_blocks.Course[id]];
            int bx = _blocks.BX[id], by = _blocks.BY[id];
            if (by == c.Y1 - 1) AddScaffold(bx, by + 1, c.Layer, BlockArt.Scaffold(false, bx));
            if (bx == c.X1 - 1) AddScaffold(bx + 1, by, c.Layer, BlockArt.Scaffold(true, by));
        }
    }

    /// <summary>Assises de la forme finale : leurs blocs se suivent dans l'ordre de pose.</summary>
    private IEnumerable<int> LayerBlocks(int from, int to) =>
        from > to ? Enumerable.Empty<int>() : Enumerable.Range(_plan.CourseStart[_plan.Stages[^1][from].Index], _plan.CourseStart[_plan.Stages[^1][to].Index + 1] - _plan.CourseStart[_plan.Stages[^1][from].Index]);

    private bool IsCut(int id) => _blocks.Casing[id] && _blocks.State[id] == BlockState.Finished;

    private void AddScaffold(int bx, int by, int layer, int cell)
    {
        // Une fois taillé, le gradin d'en dessous n'est plus qu'une pente : l'échafaudage qu'il portait est démonté.
        int ledge = _plan.StepAround(layer).From - 1;
        if (ledge >= 0 && _plan.BlockIdAt(bx, by, ledge) is var under && under >= 0 && IsCut(under)) return;
        if (bx >= _cutColumn || _site.RampCovers(bx, by, layer)) return;
        int key = BlockStore.SliceKey(bx, by, layer);
        if (!_scaffold.TryGetValue(key, out var list)) _scaffold[key] = list = new();
        list.Add(new(Iso.BlockSpriteTopLeft(bx, by, layer), Colors.White, cell, 0));
        _dirty.Add(key);
    }
}
