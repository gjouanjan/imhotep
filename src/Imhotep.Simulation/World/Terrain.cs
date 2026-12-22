namespace Imhotep.Simulation.World;

/// <summary>Type de case de la grille logique. Valeurs stockées sur un octet.</summary>
public enum Terrain : byte
{
    Rock = 0,        // roche pleine (souterrain non creusé) : bloquant
    Sand = 1,        // sable : praticable
    Water = 2,       // Nil : bloquant
    Quarry = 3,      // carrière : praticable
    Gallery = 4,     // galerie creusée : praticable
    Monument = 5,    // emprise du monument : bloquant
    Dump = 6,        // tas de gravats et déblais : praticable
    Shaft = 7,       // puits reliant surface et souterrain : praticable
    Yard = 8,        // entrepôt de blocs à ciel ouvert : praticable
    Quay = 9,        // quai de débarquement sur le Nil : praticable
    RampZone = 10,   // couloir réservé à la rampe : on n'y entre que par son pied
}

public static class TerrainExt
{
    public static bool IsWalkable(this Terrain t) =>
        t is Terrain.Sand or Terrain.Quarry or Terrain.Gallery or Terrain.Dump or Terrain.Shaft or Terrain.Yard or Terrain.Quay;
}
