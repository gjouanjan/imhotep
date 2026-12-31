using Godot;
using Imhotep.Simulation.Construction;
using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.World;

namespace Imhotep.Game;

/// <summary>
/// Dessine les blocs posés ET la rampe par lots : un MultiMeshInstance2D par tranche de profondeur
/// (même x + y + assise). Le tri est exact : la rampe s'appuie sur les gradins et les personnages
/// s'intercalent entre les tranches, devant ou derrière chaque bloc.
/// Une tranche n'est reconstruite que lorsqu'un de ses blocs change d'état ou que la rampe bouge.
/// Un bloc dont les trois faces visibles sont couvertes par ses voisins n'est pas dessiné.
/// </summary>
public partial class BlockRenderer : Node
{
    private BlockStore _blocks = null!;
    private ConstructionSite _site = null!;
    private MonumentPlan _plan = null!;
    private Node2D _ySortParent = null!;
    private readonly Dictionary<int, MultiMeshInstance2D> _slices = new();
    private readonly Dictionary<int, List<Piece>> _ramp = new();
    private readonly List<int> _dirty = new();
    private readonly HashSet<int> _toRebuild = new();
    private readonly List<Piece> _voxels = new();
    /// <summary>Une image à dessiner ; « cut » : faces qui taillent la pierre en biais, « skin » : dessin de cette face (voir blocs.gdshader).</summary>
    private readonly record struct Piece(Vector2 pos, Color color, int cell, int light, int cut = 0, int skin = 0);
    private int _rampVersion = -1, _coursesPerStep = 1;
    private ArrayMesh _quad = null!;
    private Texture2D _texture = null!;
    private ShaderMaterial _material = null!;
    private bool _smooth;
    private bool _bonded; // à l'échelle réelle : blocs en vraies pierres, quatre fois plus finement dessinés
    private int _granite = -1;
    /// <summary>Granit d'Assouan dressé, posé en voile sur la pierre des grandes faces : le même rose sombre partout, y compris dans une partie commencée avant.</summary>
    private static readonly Color DressedGranite = new("d0a5a0");
    private Color[] _stoneTints = Array.Empty<Color>(); // par matériau : un calcaire local peut tirer sur le rouge

    /// <summary>Teinte d'un gradin que le soleil et le sable ont bruni (vue « aujourd'hui »).</summary>
    public Color Patina { get; init; } = Colors.White;

    public int SliceCount => _slices.Count;
    public int LastRebuiltSlices { get; private set; }
    /// <summary>Blocs et tronçons de rampe réellement dessinés (les blocs enfouis sont exclus).</summary>
    public int DrawnVoxels => _slices.Values.Sum(s => s.Multimesh.VisibleInstanceCount);

    public void Init(BlockStore blocks, ConstructionSite site, MonumentPlan plan, Node2D ySortParent)
    {
        _blocks = blocks;
        _site = site;
        _plan = plan;
        _ySortParent = ySortParent;
        _coursesPerStep = plan.Definition.Steps.Max(s => s.Courses);
        _smooth = plan.Definition.Smooth;
        _bonded = _smooth || plan.Definition.BlockMeters != null;
        _texture = SpriteBank.Mipmapped(_bonded ? "blocs_lisse" : "blocs");
        _stoneTints = plan.MaterialKeys.Select(k => plan.Definition.Materials[k].Tint is { } t ? new Color(t) : Colors.White).ToArray();
        _granite = plan.MaterialKeys.ToList().FindIndex(k => k.StartsWith("granit"));
        _material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/blocs.gdshader") };
        _material.SetShaderParameter("atlas", new Vector2(BlockArt.Columns, _bonded ? BlockArt.RowsSmooth : BlockArt.RowsPlain) * BlockArt.Pitch);
        if (plan.Definition.Faces is { FineUnit: > 0 } fine) _material.SetShaderParameter("pente", new Vector3(fine.FineUnit, fine.Start, fine.Steep));
        _material.SetShaderParameter("granit", new Vector3(DressedGranite.R, DressedGranite.G, DressedGranite.B));
        _quad = MakeQuad(Iso.BlockW, Iso.BlockSpriteH);
        blocks.MarkAllDirty();
        Refresh();
    }

    /// <summary>Reconstruit les tranches modifiées. À appeler une fois par image.</summary>
    public void Refresh()
    {
        LastRebuiltSlices = 0;
        _blocks.TakeDirtySlices(_dirty);
        if (_site.RampVersion != _rampVersion)
        {
            _rampVersion = _site.RampVersion;
            RebuildRamp();
            _dirty.AddRange(_ramp.Keys);
        }
        if (_smooth) RefreshScaffold();
        if (_dirty.Count == 0) return;
        // Un bloc posé enfouit des blocs de la tranche juste derrière la sienne et change l'ombre de ceux qu'il surmonte.
        _toRebuild.Clear();
        foreach (int key in _dirty) for (int d = 0; d <= Math.Max(1, _coursesPerStep - 1); d++) _toRebuild.Add(key - d);
        foreach (int key in _toRebuild) { Rebuild(key); Loading.Pulse(); }
    }

    /// <summary>Teinte de chaque projet sur la tranche ouverte : mastaba, quatre gradins, six gradins.</summary>
    public static readonly Color[] StageTints = { new("ffb893"), new("ffe39a"), new("f4f6f6") };
    public static Color StageTint(int stage, int stages) => StageTints[Math.Clamp(stage + StageTints.Length - stages, 0, StageTints.Length - 1)];

    private int _cutRow = int.MaxValue;
    /// <summary>Monument ouvert : les blocs dont BY atteint cette rangée ne sont plus dessinés, et la tranche montre les projets successifs.</summary>
    public int CutRow
    {
        get => _cutRow;
        set { if (_cutRow != value) { _cutRow = value; _blocks.MarkAllDirty(); } }
    }

    private int _cutColumn = int.MaxValue;
    /// <summary>Pyramide lisse ouverte : les blocs dont BX atteint cette colonne ne sont plus dessinés, et la tranche montre la coupe nord-sud.</summary>
    public int CutColumn
    {
        get => _cutColumn;
        set { if (_cutColumn != value) { _cutColumn = value; _rampVersion = -1; _blocks.MarkAllDirty(); } }
    }

    private float _bedrock = 1;
    /// <summary>La butte de roche, de 0 (encore sous le sable) à 1 (dégagée).</summary>
    public float Bedrock
    {
        get => _bedrock;
        set { value = MathF.Round(value * 24) / 24; if (_bedrock != value) { _bedrock = value; _rampVersion = -1; } }
    }

    private bool IsSolid(int bx, int by, int layer)
    {
        if (bx >= _cutColumn) return false;
        if (_smooth && layer < _plan.BedrockAt(bx, by)) return true;
        if (IsWrap(bx, by, layer)) return true;
        return IsStone(bx, by, layer);
    }

    private bool IsWrap(int bx, int by, int layer) =>
        _plan.Wrap is { } wrap && wrap.ColumnAt(bx, by) is var w && w >= 0 && layer >= wrap.BaseAt(bx, by)
            // Le haut d'une pente laisse voir la pierre derrière lui.
            && layer < _site.WrapTopAt(bx, by) - (wrap.Columns[w].Step >= 0 && _site.WrapDone(w) ? 1 : 0);

    /// <summary>Bloc posé ou rampe frontale.</summary>
    private bool IsStone(int bx, int by, int layer)
    {
        int c = bx - _site.RampMinX;
        if (c >= 0 && c < _site.RampColumns && by >= _site.BandY0 && by < _site.BandY0 + _site.BandWidth
            && layer >= _site.RampBase[c] && layer < _site.RampTop[c]) return true;
        if (by >= _cutRow) return false;
        int id = _plan.BlockIdAt(bx, by, layer);
        // Un parement en biais ne cache pas tout à fait ses voisins.
        return id >= 0 && _blocks.IsInMonument(id) && !(_smooth && _blocks.Casing[id] && _blocks.State[id] == BlockState.Finished);
    }

    /// <summary>Vrai si le dessus et les deux faces tournées vers la caméra sont couverts.</summary>
    private bool IsBuried(int bx, int by, int layer) =>
        IsSolid(bx + 1, by, layer) && IsSolid(bx, by + 1, layer) && IsSolid(bx, by, layer + 1);

    /// <summary>Vrai si le gradin de gauche domine cette pile ; toutes les assises d'un même gradin partagent la même ombre.</summary>
    private bool InShade(int bx, int by, int layer)
    {
        int top = layer;
        for (int k = 1; k < _coursesPerStep && IsStone(bx, by, top + 1); k++) top++;
        return IsStone(bx - 1, by, top + 1) || IsStone(bx - 2, by, top + 2);
    }

    private void RebuildRamp()
    {
        foreach (var l in _ramp.Values) l.Clear(); // on garde les clés : une tranche vidée doit être redessinée
        for (int c = 0; c < _site.RampColumns; c++)
        {
            int bx = _site.RampMinX + c;
            if (bx >= _cutColumn) break;
            for (int by = _site.BandY0; by < _site.BandY0 + _site.BandWidth; by++)
                for (int layer = _site.RampBase[c]; layer < _site.RampTop[c]; layer++)
                {
                    int key = BlockStore.SliceKey(bx, by, layer);
                    if (!_ramp.TryGetValue(key, out var list)) _ramp[key] = list = new();
                    if (IsBuried(bx, by, layer)) continue;
                    int wedge = layer == _site.RampTop[c] - 1 && _site.RampWedge(bx, out int w) ? w : -1;
                    int piece = BlockArt.RampPiece(c, by - _site.BandY0, _site.BandWidth, wedge, _site.RampRun, _bonded);
                    list.Add(new(Iso.BlockSpriteTopLeft(bx, by, layer), Colors.White, piece, 0));
                    // Un poteau de chaque côté à chaque assise gravie.
                    int row = by - _site.BandY0;
                    if (_bonded && _site.Design.Posts && wedge == 0 && (row == 0 || row == _site.BandWidth - 1))
                        list.Add(new(Iso.BlockSpriteTopLeft(bx, by, layer) - new Vector2(0, Iso.BlockLayerH * 0.5f / _site.RampRun), Colors.White, BlockArt.Post + (row == 0 ? 0 : 1), 0));
                }
        }
        if (_smooth) RebuildBedrockAndWrap();
    }

    private void AddPiece(int bx, int by, int layer, int cell, int light = 0, float alpha = 1)
    {
        if (alpha <= 0) return;
        int key = BlockStore.SliceKey(bx, by, layer);
        if (!_ramp.TryGetValue(key, out var list)) _ramp[key] = list = new();
        list.Add(new(Iso.BlockSpriteTopLeft(bx, by, layer), new Color(1, 1, 1, alpha), cell, light));
    }

    private void RebuildBedrockAndWrap()
    {
        for (int by = _plan.OriginBY; by < _plan.OriginBY + _plan.Definition.Base.Depth; by++)
            for (int bx = _plan.OriginBX; bx < _plan.OriginBX + _plan.Definition.Base.Width && bx < _cutColumn; bx++)
                for (int layer = 0; layer < _plan.BedrockAt(bx, by); layer++) AddPiece(bx, by, layer, BlockArt.Rock(bx, by, layer), 0, _bedrock);
        if (_plan.Wrap is not { } wrap) return;
        for (int c = 0; c < wrap.Columns.Count; c++)
        {
            if (_site.WrapLoad[c] == 0) continue;
            var col = wrap.Columns[c];
            bool done = _site.WrapDone(c);
            bool corner = col.InX != 0 && col.InY != 0, odd = col.Top % 2 == 1;
            // Place dans la montée de deux assises, au bout de laquelle la pyramide a reculé d'un bloc.
            int place = col.Step < 0 ? 6 + col.Top % 2 : (col.Top - 1) % 2 * 3 + Math.Min(2, col.Step * 3 / _plan.Definition.Ramp.Wrap!.Run);
            void Pile((int x, int y) at, int top, Func<bool, int> piece)
            {
                if (at.x >= _cutColumn) return;
                for (int layer = wrap.BaseAt(at.x, at.y); layer < top; layer++) AddPiece(at.x, at.y, layer, piece(done && layer == top - 1));
            }
            int reached = col.Cells.Max(b => _site.WrapTopAt(b.BX, b.BY));
            for (int lane = 0; lane <= wrap.Width; lane++)
            {
                var at = wrap.Cell(col.Face, col.Along, col.Inset - 1 - lane);
                int art = lane == wrap.Width ? 3 : Math.Min(lane, 2);
                Pile(at, lane == wrap.Width ? reached : _site.WrapTopAt(at.x, at.y), top => corner && lane < wrap.Width ? BlockArt.WrapGround : BlockArt.WrapPiece(col.Face, art, place, top));
            }
            // Au bout d'un virage : l'épaulement du côté suivant, et le coin.
            if (!corner || c + 1 < wrap.Columns.Count && wrap.Columns[c + 1].Face == col.Face) continue;
            for (int k = 1; k <= wrap.Width; k++) Pile(wrap.Cell(col.Face, col.Along + 1, col.Inset - k), reached, top => BlockArt.WrapPiece((col.Face + 1) % 4, 3, place, top));
            Pile(wrap.Cell(col.Face, col.Along + 1, col.Inset - 1 - wrap.Width), reached, _ => BlockArt.WrapCorner(col.Face, odd));
        }
    }

    private MultiMeshInstance2D NodeFor(int key)
    {
        if (_slices.TryGetValue(key, out var node)) return node;
        node = new MultiMeshInstance2D
        {
            Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform2D, UseColors = true, UseCustomData = true, Mesh = _quad },
            Texture = _texture,
            Material = _material,
            // Même clé de tri que les personnages : (x + y + hauteur) × 16 px, au centre du bloc.
            Position = new Vector2(0, (key + 1) * Iso.BlockTopH / 2f),
            Name = $"Tranche_{key}",
            Visible = _visible,
        };
        _slices[key] = node;
        _ySortParent.AddChild(node);
        return node;
    }

    private void Rebuild(int key)
    {
        _voxels.Clear();
        foreach (int id in _blocks.BlocksInSlice(key))
        {
            if (_blocks.BY[id] >= _cutRow || _blocks.BX[id] >= _cutColumn || !_blocks.IsInMonument(id) || IsBuried(_blocks.BX[id], _blocks.BY[id], _blocks.Layer[id])) continue;
            float q = _blocks.Quality[id] / 255f;
            int bx = _blocks.BX[id], by = _blocks.BY[id], layer = _blocks.Layer[id];
            bool finished = _blocks.State[id] == BlockState.Finished;
            if (_smooth) { AddSmooth(id, bx, by, layer, q, finished); continue; }
            var tint = Patina.Darkened((1f - q) * 0.16f);
            if (by == _cutRow - 1) tint *= StageTint(_plan.Courses[_blocks.Course[id]].Stage, _plan.Stages.Count);
            // Le parement garde une taille grossière tant qu'il n'est pas dressé.
            var course = _plan.Courses[_blocks.Course[id]];
            var (dx, dy) = FreeSides(course, bx, by, layer);
            int cell = _bonded
                ? BlockArt.BondedStone(bx, by, layer, _blocks.Casing[id], finished, dx, by == _cutRow - 1 ? 0 : dy)
                : BlockArt.Stone(bx, by, layer, _blocks.Casing[id], finished);
            _voxels.Add(new(Iso.BlockSpriteTopLeft(bx, by, layer), tint, cell, by != _cutRow - 1 && InShade(bx, by, layer) ? 1 : 0));
        }
        if (_ramp.TryGetValue(key, out var ramp)) _voxels.AddRange(ramp);
        if (_scaffold.TryGetValue(key, out var poles)) _voxels.AddRange(poles);
        if (_voxels.Count == 0 && !_slices.ContainsKey(key)) return;

        var node = NodeFor(key);
        var mm = node.Multimesh;
        if (mm.InstanceCount < _voxels.Count) mm.InstanceCount = Math.Max(_voxels.Count, _blocks.BlocksInSlice(key).Count);
        for (int n = 0; n < _voxels.Count; n++)
        {
            mm.SetInstanceTransform2D(n, new Transform2D(0f, _voxels[n].pos - node.Position));
            mm.SetInstanceColor(n, _voxels[n].color);
            mm.SetInstanceCustomData(n, new Color(_voxels[n].cell, _voxels[n].light, _voxels[n].cut, _voxels[n].skin));
        }
        mm.VisibleInstanceCount = _voxels.Count;
        node.Visible = _visible && _voxels.Count > 0;
        LastRebuiltSlices++;
    }

    /// <summary>Côtés libres d'un bloc dans son assise : -1, 1, ou 0 au milieu. L'angle d'un projet antérieur, une fois enveloppé, n'en est plus un.</summary>
    private (int dx, int dy) FreeSides(Course c, int bx, int by, int layer)
    {
        int dx = Side(bx, c.X0, c.X1), dy = Side(by, c.Y0, c.Y1);
        return (dx != 0 && IsStone(bx + dx, by, layer) ? 0 : dx, dy != 0 && IsStone(bx, by + dy, layer) ? 0 : dy);
    }

    private static int Side(int at, int from, int to) => at == from ? -1 : at == to - 1 ? 1 : 0;

    private void AddSmooth(int id, int bx, int by, int layer, float quality, bool finished)
    {
        var course = _plan.Courses[_blocks.Course[id]];
        bool cut = bx == _cutColumn - 1;
        int dx = Side(bx, course.X0, course.X1), dy = Side(by, course.Y0, course.Y1);
        int slant = _plan.Definition.Faces is { } faces ? Slant(faces, course, bx, by) : 0;
        // La face entame parfois le rang d'en dedans : elle garde la pierre et la taille du parement qui la porte.
        int face = slant == 0 || _blocks.Casing[id] ? id : _plan.BlockIdAt(slant % 5 == 2 ? bx + 1 : slant % 5 == 4 ? bx - 1 : bx, slant % 5 is 2 or 4 ? by : slant / 5 % 5 == 2 ? by + 1 : by - 1, layer);
        bool pink = slant > 0 && _blocks.Material[face] == _granite;
        bool rough = pink && _plan.Definition.Granite is { } g && _plan.LeavesRough(_blocks, face, g.Face);
        if (slant > 0 && !cut)
        {
            var light = new Color(0.965f, 0.94f, 0.89f).Lerp(Colors.White, Mathf.Sqrt((layer + 1f) / _plan.Layers)).Darkened((1f - quality) * 0.05f);
            if (pink) light *= DressedGranite;
            _voxels.Add(new(Iso.BlockSpriteTopLeft(bx, by, layer), light, BlockArt.BondedStone(bx, by, layer, true, true, 0, 0), rough ? 3 : 0, slant, BlockArt.Slope(bx, by, layer, 0, 1, 0)));
            return;
        }
        if (finished && _blocks.Casing[id] && _plan.Definition.Faces == null)
        {
            // Un seul grand pan de lumière : la teinte ne change que très peu d'une pierre à l'autre, et se réchauffe vers la base.
            var sun = new Color(0.965f, 0.94f, 0.89f).Lerp(Colors.White, Mathf.Sqrt((layer + 1f) / _plan.Layers)).Darkened((1f - quality) * 0.05f);
            _voxels.Add(new(Iso.BlockSpriteTopLeft(bx, by, layer), sun, BlockArt.Slope(bx, by, layer, dx, dy, layer % 2), 0));
            return;
        }
        var tint = Colors.White.Darkened((1f - quality) * (cut ? 0.22f : 0.12f));
        if (cut && _plan.Stages.Count > 1) tint *= StageTint(course.Stage, _plan.Stages.Count);
        bool granite = _blocks.Material[id] == _granite;
        if (!granite) tint *= _stoneTints[_blocks.Material[id]]; // la pierre brute de granit est déjà dessinée rose
        int cell = granite ? BlockArt.GraniteBeam(bx, by, layer) : BlockArt.BondedStone(bx, by, layer, _blocks.Casing[id], false, cut ? 0 : dx, dy);
        _voxels.Add(new(Iso.BlockSpriteTopLeft(bx, by, layer), tint, cell, cut ? rough ? 5 : pink ? 4 : 2 : InShade(bx, by, layer) ? 1 : 0, slant, BlockArt.Slope(bx, by, layer, 0, 1, 0)));
    }

    /// <summary>
    /// Faces déjà dressées qui passent dans ce bloc, pour le shader. Le parement d'une assise recule d'une fraction de bloc par
    /// assise : la face entame aussi, vers le haut, la pierre du rang d'en dedans.
    /// </summary>
    private int Slant(FacesDef faces, Course c, int bx, int by)
    {
        if (c.Stage != _plan.Stages.Count - 1) return 0;
        int phase = faces.Recess(c.Layer) % faces.Grain, slope = faces.Slope(c.Layer);
        bool Cut(int x, int y) => _plan.BlockIdAt(x, y, c.Layer) is var o && o >= 0 && IsCut(o);
        int Side(int at, int from, int to, Func<int, bool> cut)
        {
            if (at == to - 1 && cut(at)) return 1;
            if (at == from && cut(at)) return 3;
            if (phase + slope <= faces.Grain) return 0;
            return at == to - 2 && cut(to - 1) ? 2 : at == from + 1 && cut(from) ? 4 : 0;
        }
        int x = bx == _cutColumn - 1 ? 0 : Side(bx, c.X0, c.X1, k => Cut(k, by)), y = Side(by, c.Y0, c.Y1, k => Cut(bx, k));
        return x + y == 0 ? 0 : faces.FineUnit > 0 ? x + 5 * y + 25 * c.Layer : x + 5 * y + 25 * phase + 225 * (slope - 1);
    }

    /// <summary>Le plan a changé en cours de chantier : tout se redessine.</summary>
    public void Replan()
    {
        _coursesPerStep = _plan.Definition.Steps.Max(s => s.Courses);
        _blocks.MarkAllDirty();
    }

    /// <summary>Opacité du monument (vue en coupe qui plonge vers le souterrain).</summary>
    public float Opacity { set => _material.SetShaderParameter("opacite", value); }

    private bool _visible = true;

    public void SetVisible(bool visible)
    {
        _visible = visible;
        foreach (var node in _slices.Values) node.Visible = visible && node.Multimesh.VisibleInstanceCount > 0;
    }

    private static ArrayMesh MakeQuad(float w, float h)
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = new[] { new Vector2(0, 0), new Vector2(w, 0), new Vector2(w, h), new Vector2(0, h) };
        arrays[(int)Mesh.ArrayType.TexUV] = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
        arrays[(int)Mesh.ArrayType.Index] = new[] { 0, 1, 2, 0, 2, 3 };
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
