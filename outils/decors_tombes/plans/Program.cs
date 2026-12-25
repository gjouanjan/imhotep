using System.Text.Json;
using Imhotep.Simulation.Excavation;

// Écrit les parois peintes de chaque tombe, telles que le jeu les trace : dotnet run --project outils/decors_tombes/plans -- game/data/monuments outils/decors_tombes/plans.json tombe...
var all = new SortedDictionary<string, object>();
foreach (var id in args.Skip(2))
{
    var def = TombDefinition.FromJson(File.ReadAllText(Path.Combine(args[0], id + ".json")));
    var plan = new TombPlan(def);
    var rooms = new List<object>();
    for (int r = 0; r < def.Rooms.Count; r++)
    {
        var room = def.Rooms[r];
        if (!room.Decorated) continue;
        var cells = plan.RoomCells[r].Select(k => plan.Cells[k]).ToList();
        int x0 = cells.Min(c => c.X), x1 = cells.Max(c => c.X), y0 = cells.Min(c => c.Y), y1 = cells.Max(c => c.Y);
        // Une lettre par mètre, dans l'ordre où la paroi se lit à l'écran : m = mur, p = porte, « . » = rien.
        string Read(int side)
        {
            var line = Enumerable.Repeat('.', side == 0 ? y1 - y0 + 1 : x1 - x0 + 1).ToArray();
            foreach (var c in cells)
            {
                int next = side == 0 ? plan.CellAt[c.Y * plan.Width + c.X - 1] : plan.CellAt[(c.Y - 1) * plan.Width + c.X];
                int at = side == 0 ? y1 - c.Y : c.X - x0;
                bool pillar = plan.Pillars.ContainsKey(side == 0 ? c.Cell - 1 : c.Cell - plan.Width);
                if (c.Gate || pillar) continue;
                if (next < 0) line[at] = 'm';
                else if ((plan.Cells[next].Room != c.Room || plan.Cells[next].Gate) && line[at] == '.') line[at] = 'p';
            }
            return new string(line);
        }
        rooms.Add(new { id = room.Id, nom = room.Name, type = room.Type, decor = room.Decoration, hauteur = cells.Max(c => c.Height), piliers = plan.Pillars.Count(p => p.Value == r), g = Read(0), d = Read(1) });
    }
    all[id] = new { fond = def.Palette.Background, style = def.Palette.Style, salles = rooms };
}
File.WriteAllText(args[1], JsonSerializer.Serialize(all, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }) + "\n");
