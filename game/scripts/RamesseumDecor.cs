using Godot;
using Imhotep.Simulation.Excavation;

namespace Imhotep.Game;

/// <summary>Les abords du Ramesséum.</summary>
public partial class RamesseumDecor : ThebanDecor
{
    private const float Bank = 58, OtherBank = 88;
    public void Init(TombSimulation sim, Node2D entities, Vector2 origin)
    {
        Land(sim, origin, Bank, OtherBank);
        Heap(entities, 0, 6);
        _still.Build();
        _far.Build();
    }
    protected override Vector2 Afloat(float along, float across) => new(along, across);
}
