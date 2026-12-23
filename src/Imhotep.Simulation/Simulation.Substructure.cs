using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.World;

namespace Imhotep.Simulation;

/// <summary>Appartements souterrains : plan de creusement salle par salle, puis parure des salles qui en reçoivent une.</summary>
public sealed partial class Simulation
{
    private const float AdornTime = 6f;

    /// <summary>Cases à parer après le creusement, dans l'ordre des salles.</summary>
    public readonly List<int> FinishPlan = new();
    private readonly List<int> _finishRoom = new();
    public int FinishNext { get; internal set; }

    /// <summary>Cases de chaque salle (souterrain) ; la descenderie occupe la dernière place.</summary>
    public readonly List<List<int>> RoomCells = new();
    /// <summary>Cases du caveau de granit, au milieu du puits : jamais creusées, on tourne autour.</summary>
    public readonly List<int> VaultCells = new();

    private void PlanSubstructure(SubstructureDef def)
    {
        int cx = Plan.TileX0 + Plan.TileW / 2, cy = Plan.TileY0 + Plan.TileD / 2;
        int Cell(int x, int y) => Grid.Index(x, y, Grid.Underground);
        FinishPlan.Clear(); _finishRoom.Clear(); RoomCells.Clear(); VaultCells.Clear();

        var pit = def.Rooms[0];
        if (pit.Width >= 4 && pit.Depth >= 4)
            for (int y = 0; y < 2; y++)
                for (int x = 0; x < 2; x++)
                {
                    int c = Cell(cx + pit.X + pit.Width / 2 - 1 + x, cy + pit.Y + pit.Depth / 2 - 1 + y);
                    VaultCells.Add(c);
                    Grid.Cells[c] = Terrain.Building;
                }
        VaultStones = def.PitFirst ? VaultCells.Count * StonesPerVaultCell : 0;

        var ramp = new List<int>();
        for (int y = ShaftY + 1; y < cy + pit.Y; y++) ramp.Add(Cell(ShaftX, y));
        DigPlan.AddRange(ramp);
        foreach (var r in def.Rooms)
        {
            // Chaque salle se creuse de proche en proche, depuis ce qui est déjà ouvert.
            var todo = new List<int>();
            for (int y = 0; y < r.Depth; y++)
                for (int x = 0; x < r.Width; x++)
                    if (Cell(cx + r.X + x, cy + r.Y + y) is var c && !VaultCells.Contains(c)) todo.Add(c);
            RoomCells.Add(new List<int>(todo));
            var open = new HashSet<int>(DigPlan) { Cell(ShaftX, ShaftY) };
            while (todo.Count > 0)
            {
                int k = todo.FindIndex(c => open.Contains(c - 1) || open.Contains(c + 1) || open.Contains(c - Grid.Width) || open.Contains(c + Grid.Width));
                if (k < 0) k = 0; // exclu par la validation
                DigPlan.Add(todo[k]);
                open.Add(todo[k]);
                todo.RemoveAt(k);
            }
        }
        PitCells = def.PitFirst ? ramp.Count + RoomCells[0].Count : 0;
        for (int r = 0; r < def.Rooms.Count; r++)
            if (def.Rooms[r].Adorned)
                foreach (int c in RoomCells[r]) { FinishPlan.Add(c); _finishRoom.Add(r); }
        RoomCells.Add(ramp);
    }

    /// <summary>Prochaine case à creuser, puis à parer ; -1 s'il n'y a rien à faire pour l'instant.</summary>
    private int NextUndergroundTask()
    {
        if (PitCells > 0 && !GroundReady(0)) return -1; // le terrain d'abord
        if (VaultNext < VaultStones && PitDug) return DigPlan.Count + FinishPlan.Count + VaultNext++;
        if (DigPlanNext < DigPlan.Count) return DigPlanNext++;
        if (FinishNext >= FinishPlan.Count || RoomLock(_finishRoom[FinishNext]) >= 0) return -1;
        return DigPlan.Count + FinishNext++;
    }

    /// <summary>Connaissance qui manque pour parer une salle ; -1 si aucune.</summary>
    public int RoomLock(int room)
    {
        var rooms = Config.Monument.Substructure!.Rooms;
        if (Skills == null || room >= rooms.Count || rooms[room].Requires.Length == 0) return -1;
        int k = Skills.Catalogue.IndexOf(rooms[room].Requires);
        return k >= 0 && !Skills.Has(k) ? k : -1;
    }

    /// <summary>Part creusée et part parée d'une salle.</summary>
    public (float Dug, float Adorned) RoomState(int room)
    {
        int dug = 0, done = 0;
        foreach (int c in RoomCells[room])
        {
            if (Grid.Cells[c] != Terrain.Rock) dug++;
            if (Grid.Cells[c] == Terrain.Adorned) done++;
        }
        float n = Math.Max(1, RoomCells[room].Count);
        return (dug / n, done / n);
    }

    /// <summary>Tous les appartements sont creusés et parés.</summary>
    public bool SubstructureComplete => DigPlan.All(c => Grid.Cells[c] != Terrain.Rock) && FinishPlan.All(c => Grid.Cells[c] == Terrain.Adorned);
}
