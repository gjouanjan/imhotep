namespace Imhotep.Simulation.Agents;

/// <summary>Métiers du chantier (§7.1). Le joueur les répartit depuis l'interface.</summary>
public enum Role : byte
{
    Reserve = 0,     // manœuvres disponibles, au camp
    Quarryman = 1,   // carriers : extraction et taille
    Hauler = 2,      // haleurs : tirent les traîneaux
    Mason = 3,       // maçons : positionnement, ajustement, pose, finition
    RampBuilder = 4, // remblayeurs : élèvent puis démontent la rampe
    Digger = 5,      // terrassiers : creusent les galeries souterraines
    // Équipe de la Tombe (monuments de genre « excavation »)
    RubblePorter = 6, // porteurs de déblais : sortent la roche abattue
    WallDresser = 7,  // tailleurs : dressent parois, plafonds et piliers
    Plasterer = 8,    // plâtriers : posent l'enduit
    Painter = 9,      // dessinateurs et peintres
    // Tous les chantiers à ciel ouvert
    Baker = 10,       // boulangers et brasseurs : préparent les rations au village
    Boatman = 11,     // haleurs embarqués pour Tourah le temps de la crue
    Envoy = 12,       // hommes prêtés à un autre ouvrage du roi, ou bâtisseurs du temple
}

public enum WorkerState : byte
{
    Idle = 0,
    // Terrassiers
    ToFace = 1, Digging = 2, ToDump = 3, Dumping = 4,
    // Carriers
    ToQuarryFace = 5, Extracting = 6, Dressing = 7,
    // Haleurs
    ToSledge = 8, InTeam = 9,
    // Maçons
    ToBlock = 10, Adjusting = 11, Finishing = 12,
    // Remblayeurs
    ToHeap = 13, Filling = 14, ToRampColumn = 15, Tipping = 16, ToRampDig = 17, Excavating = 18, ToHeapReturn = 19, Unloading = 20,
    // Tous
    Walking = 21,
    // Tombes : porteurs de déblais
    ToRubble = 22, LoadingRubble = 23,
    // Tombes : tailleurs, plâtriers, peintres
    ToStore = 24, TakingSupplies = 25, ToWall = 26, WallWork = 27,
    // Essais : ouvriers de la réserve qui mettent au point une technique
    ToTrial = 28, Trial = 29,
    // Maçons : attendre le bloc en haut de la rampe, puis le pousser jusqu'à sa place
    Receiving = 30, Pushing = 31,
    // Boulangers et brasseurs
    ToBakery = 32, Baking = 33,
    // Bateliers : ils marchent jusqu'au quai, puis ne sont plus sur le chantier
    ToBoat = 34, Aboard = 35,
    // Préparation du terrain : remblayeurs qui dégagent le sable, maçons qui nivellent la roche
    ToGround = 36, Clearing = 37, ToLevel = 38, Leveling = 39,
    // Façade d'un temple rupestre : gagner le sentier, y monter ou en descendre, aller à son poste, y travailler
    ToCliff = 40, Climbing = 41, OnCliff = 42, CliffWork = 43,
    // Grand puits : gagner sa place au bord, l'échelle, piocher au fond, tirer la corde, souffler, porter un panier au tas et l'y vider
    ToPit = 44, OnLadder = 45, Sinking = 46, Hoisting = 47, PitRest = 48, FromPit = 49, EmptyingPit = 50,
}

/// <summary>Personnages en structure de tableaux (voir <see cref="Movers"/>).</summary>
public sealed class WorkerStore : Movers
{
    public readonly Role[] Role;
    public readonly WorkerState[] State;
    public readonly float[] Timer;
    /// <summary>Ce que porte l'ouvrier : -1 = rien, -2 = panier de gravats ou de déblais.</summary>
    public readonly int[] Carry;
    /// <summary>Objet de la tâche : bloc, traîneau, colonne de rampe ou case du plan de creusement ; -1 = aucune.</summary>
    public readonly int[] Task;
    /// <summary>Métier demandé par le joueur, appliqué dès que l'ouvrier finit sa tâche (255 = aucun).</summary>
    public readonly byte[] PendingRole;

    /// <summary>Chemins A* (terrassiers, souterrain). Sauvegardés, car un chemin recalculé plus tard peut différer.</summary>
    public readonly List<int>[] Path;
    public readonly int[] PathPos;
    public readonly bool[] NeedsPath;

    public WorkerStore(int count) : base(count)
    {
        Role = new Role[count];
        State = new WorkerState[count];
        Timer = new float[count];
        Carry = new int[count];
        Task = new int[count];
        PendingRole = new byte[count];
        Path = new List<int>[count];
        PathPos = new int[count];
        NeedsPath = new bool[count];
        for (int i = 0; i < count; i++)
        {
            Path[i] = new List<int>(64);
            Carry[i] = -1;
            Task[i] = -1;
            PendingRole[i] = 255;
        }
    }

    public bool IsMoving(int i) => State[i] is WorkerState.ToFace or WorkerState.ToDump or WorkerState.ToQuarryFace
        or WorkerState.ToSledge or WorkerState.ToBlock or WorkerState.ToHeap or WorkerState.ToRampColumn
        or WorkerState.ToRampDig or WorkerState.ToHeapReturn or WorkerState.Walking
        or WorkerState.ToRubble or WorkerState.ToStore or WorkerState.ToWall or WorkerState.ToTrial or WorkerState.ToBakery
        or WorkerState.ToGround or WorkerState.ToLevel or WorkerState.ToBoat
        or WorkerState.ToCliff or WorkerState.Climbing or WorkerState.OnCliff && Task[i] >= 0
        || State[i] is WorkerState.ToPit or WorkerState.FromPit || State[i] == WorkerState.Sinking && StepTarget[i] >= 0
        || State[i] == WorkerState.Receiving && HasRoute(i);

    public bool IsWorking(int i) => State[i] is WorkerState.Digging or WorkerState.Dumping or WorkerState.Extracting
        or WorkerState.Dressing or WorkerState.Adjusting or WorkerState.Finishing or WorkerState.Filling
        or WorkerState.Tipping or WorkerState.Excavating or WorkerState.Unloading
        or WorkerState.LoadingRubble or WorkerState.TakingSupplies or WorkerState.WallWork or WorkerState.Trial or WorkerState.Baking
        or WorkerState.Clearing or WorkerState.Leveling or WorkerState.CliffWork
        or WorkerState.Hoisting or WorkerState.EmptyingPit || State[i] == WorkerState.Sinking && StepTarget[i] < 0;

    public static string RoleLabel(Role r) => r switch
    {
        Agents.Role.Reserve => "Réserve",
        Agents.Role.Quarryman => "Carriers",
        Agents.Role.Hauler => "Haleurs",
        Agents.Role.Mason => "Maçons",
        Agents.Role.RampBuilder => "Remblayeurs",
        Agents.Role.Digger => "Terrassiers",
        Agents.Role.RubblePorter => "Porteurs de déblais",
        Agents.Role.WallDresser => "Tailleurs de parois",
        Agents.Role.Plasterer => "Plâtriers",
        Agents.Role.Painter => "Dessinateurs et peintres",
        Agents.Role.Baker => "Boulangers et brasseurs",
        Agents.Role.Boatman => "Bateliers",
        Agents.Role.Envoy => "Hommes prêtés",
        _ => r.ToString(),
    };

    public static string StateLabel(WorkerState s) => s switch
    {
        WorkerState.Idle => "attend une tâche",
        WorkerState.ToFace => "descend au front de taille",
        WorkerState.ToCliff => "gagne le sentier de la falaise",
        WorkerState.Climbing => "est sur le sentier de la falaise",
        WorkerState.OnCliff => "rejoint son poste sur la façade",
        WorkerState.CliffWork => "travaille à la façade",
        WorkerState.ToPit => "gagne sa place au bord du puits",
        WorkerState.OnLadder => "est sur l'échelle du puits",
        WorkerState.Sinking => "pioche le fond du puits",
        WorkerState.Hoisting => "remonte un panier à la corde",
        WorkerState.PitRest => "souffle avant de prendre la relève",
        WorkerState.FromPit => "porte les déblais du puits au tas",
        WorkerState.EmptyingPit => "vide son panier",
        WorkerState.Digging => "creuse la galerie",
        WorkerState.ToDump => "remonte les déblais",
        WorkerState.Dumping => "vide son panier",
        WorkerState.ToQuarryFace => "va au front de carrière",
        WorkerState.Extracting => "extrait un bloc",
        WorkerState.Dressing => "taille le bloc",
        WorkerState.ToSledge => "rejoint son traîneau",
        WorkerState.InTeam => "tire le traîneau",
        WorkerState.ToBlock => "va au bloc à poser",
        WorkerState.Adjusting => "ajuste et pose le bloc",
        WorkerState.Receiving => "attend le bloc en haut de la rampe",
        WorkerState.Pushing => "pousse le bloc vers sa place",
        WorkerState.Finishing => "dresse le parement",
        WorkerState.ToHeap => "va au tas de gravats",
        WorkerState.Filling => "remplit son panier",
        WorkerState.ToRampColumn => "monte des gravats sur la rampe",
        WorkerState.Tipping => "déverse et tasse les gravats",
        WorkerState.ToRampDig => "va démonter la rampe",
        WorkerState.Excavating => "démonte la rampe",
        WorkerState.ToHeapReturn => "redescend les gravats",
        WorkerState.Unloading => "vide son panier",
        WorkerState.Walking => "se déplace",
        WorkerState.ToRubble => "va chercher des déblais",
        WorkerState.LoadingRubble => "remplit son panier",
        WorkerState.ToStore => "va au dépôt",
        WorkerState.TakingSupplies => "prend ses fournitures",
        WorkerState.ToWall => "rejoint sa paroi",
        WorkerState.WallWork => "travaille la paroi",
        WorkerState.ToTrial => "rejoint l'aire d'essai",
        WorkerState.Trial => "mène un essai",
        WorkerState.ToBakery => "va aux fours du village",
        WorkerState.ToGround => "va dégager le terrain",
        WorkerState.Clearing => "remplit un panier de déblais",
        WorkerState.ToLevel => "va niveler la roche",
        WorkerState.Leveling => "nivelle la roche",
        WorkerState.ToBoat => "quitte le chantier",
        WorkerState.Baking => "prépare le pain et la bière",
        _ => s.ToString(),
    };
}
