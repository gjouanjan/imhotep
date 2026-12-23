using Godot;

namespace Imhotep.Game;

/// <summary>Annonces qui apparaissent en haut de l'écran et s'effacent seules, sur un chantier comme dans une tombe.</summary>
public partial class Toasts : VBoxContainer
{
    public static Toasts On(Control frame)
    {
        var t = new Toasts { AnchorLeft = 0.5f, AnchorRight = 0.5f, OffsetTop = 100, GrowHorizontal = GrowDirection.Both, MouseFilter = MouseFilterEnum.Ignore };
        frame.AddChild(t);
        return t;
    }

    public void Show(Imhotep.Simulation.Supply.SupplyNews word)
    {
        var picture = WoodStyle.Picture(word.Icon ?? (word.Bad ? "grain" : "stock_grain_1x1_lvl4"), new Vector2(72, 72));
        if (word.Icon != null) picture.SelfModulate = KnowledgeTheme.GoldDark; // signe clair, dessiné pour le bois : il se perdrait sur le papyrus
        Show(picture, word.Title, word.Text, !word.Bad);
    }

    public void Show(Control picture, string title, string text, bool good)
    {
        Sounds.Announce(good ? "bonne_nouvelle" : "mauvaise_nouvelle");
        var card = KnowledgeTheme.Panel(KnowledgeTheme.PapyrusLight, 14);
        card.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        card.MouseFilter = MouseFilterEnum.Ignore;
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 14);
        card.AddChild(row);
        row.AddChild(picture);
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(440, 0) };
        row.AddChild(box);
        box.AddChild(KnowledgeTheme.Label(title, 22, good ? KnowledgeTheme.GoldDark : KnowledgeTheme.Alert, KnowledgeTheme.TitleFont));
        box.AddChild(KnowledgeTheme.Label(text, 18, KnowledgeTheme.Ink, wrap: true));
        AddChild(card);
        var t = card.CreateTween();
        card.Modulate = Colors.Transparent;
        t.TweenProperty(card, "modulate", Colors.White, 0.4);
        t.TweenInterval(8);
        t.TweenProperty(card, "modulate", Colors.Transparent, 0.8);
        t.TweenCallback(Callable.From(card.QueueFree));
    }
}
