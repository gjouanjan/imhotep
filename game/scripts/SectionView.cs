using Godot;

namespace Imhotep.Game;

public enum SiteView { Outside = 0, Cutaway = 1, Inside = 2 }

/// <summary>Fiche d'une salle : titre, texte, avancement de 0 à 1 et état en une phrase.</summary>
public readonly record struct RoomCard(string Title, string Text, float Progress, string State);

/// <summary>
/// Passage continu entre l'extérieur, la coupe et l'intérieur d'un monument. Cette base conduit la caméra ;
/// <see cref="CutawayView"/> montre des appartements creusés sous le monument, <see cref="ProfileView"/> des salles
/// bâties dans la maçonnerie.
/// </summary>
public abstract partial class SectionView : Node2D
{
    protected Main Main = null!;
    private float _mix, _from;
    private Vector2 _camFrom, _camTo, _outsidePos;
    private float _zoomFrom, _zoomTo, _outsideZoom = 0.75f, _progress = 1;

    public SiteView View { get; private set; }
    /// <summary>La caméra est conduite par le récit : le changement de vue ne la déplace pas.</summary>
    public bool CameraFree { get; set; }
    /// <summary>De 0 (extérieur) à 2 (intérieur).</summary>
    public float Mix => _mix;
    public bool Moving => _progress < 1;

    public abstract int SelectedRoom { get; set; }
    /// <summary>Salle sous un point du monde, -1 si aucune.</summary>
    public abstract int RoomUnder(Vector2 world);
    public abstract int FindRoom(string id);
    public abstract Vector2 RoomCenter(int room);
    public abstract RoomCard Card(int room);
    /// <summary>Phrases d'aide des boutons Coupe et Intérieur, puis du bouton d'ouverture.</summary>
    public abstract (string cutaway, string inside, string open) Tips { get; }

    /// <summary>Cadrage d'une vue, en laissant sa place au panneau de droite.</summary>
    protected abstract (Vector2 pos, float zoom) Frame(SiteView view);
    /// <summary>Applique l'avancement du passage (<see cref="Mix"/>) à la scène.</summary>
    protected abstract void Apply();
    protected abstract void RefreshRooms(double delta, float alpha, int gameSpeed);

    public virtual void Init(Main main) => Main = main;

    /// <summary>Change de vue ; la caméra accompagne le mouvement.</summary>
    public void Go(SiteView view, bool instant = false)
    {
        if (view == View && !instant) return;
        var cam = Main.Camera;
        if (View == SiteView.Outside && !Moving) { _outsidePos = cam.Position; _outsideZoom = cam.TargetZoom; }
        View = view;
        _from = _mix;
        _camFrom = cam.Position; _zoomFrom = cam.Zoom.X;
        (_camTo, _zoomTo) = view == SiteView.Outside ? (_outsidePos, _outsideZoom) : Frame(view);
        _progress = instant ? 1 : 0;
        if (!instant) return;
        _mix = (int)view;
        if (!CameraFree) { cam.Position = _camTo; cam.Zoom = new Vector2(_zoomTo, _zoomTo); cam.TargetZoom = _zoomTo; }
        Apply();
    }

    /// <summary>Change le point que la caméra retrouvera en sortant de la coupe.</summary>
    public void ReturnTo(Vector2 position) => (_camTo, _outsidePos) = (position, position);

    /// <summary>Zoom et centre qui font tenir un rectangle du monde dans la partie libre de l'écran.</summary>
    protected (Vector2 pos, float zoom) Fit(Rect2 r, float min, float max)
    {
        var window = Main.GetViewportRect().Size;
        var free = HudFrame.Free(window);
        float zoom = Mathf.Clamp(Math.Min(free.Size.X / r.Size.X, free.Size.Y / r.Size.Y), min, max);
        return (r.GetCenter() + (window / 2 - free.GetCenter()) / zoom, zoom);
    }

    protected static float Ease(float t) => t * t * (3 - 2 * t);

    public void Refresh(double delta, float alpha, int gameSpeed)
    {
        var cam = Main.Camera;
        if (Moving)
        {
            float span = Mathf.Abs((int)View - _from);
            _progress = Math.Min(1, _progress + (float)delta / Math.Max(0.5f, 1.15f * span));
            float t = Ease(_progress);
            _mix = Mathf.Lerp(_from, (int)View, t);
            if (!CameraFree) cam.Position = _camFrom.Lerp(_camTo, t);
            float z = Mathf.Exp(Mathf.Lerp(Mathf.Log(_zoomFrom), Mathf.Log(_zoomTo), t));
            if (!CameraFree) { cam.Zoom = new Vector2(z, z); cam.TargetZoom = z; }
        }
        Apply();
        RefreshRooms(delta, alpha, gameSpeed);
    }

    /// <summary>Roche brune et nuages d'ombre derrière la dalle.</summary>
    protected sealed class Backdrop
    {
        private readonly Polygon2D _rock, _clouds;
        public Backdrop(Node2D parent)
        {
            _rock = new Polygon2D { Texture = TombArt.Ground(3), Color = new Color(0.30f, 0.23f, 0.21f), TextureRepeat = TextureRepeatEnum.Enabled };
            _clouds = new Polygon2D { Texture = TombArt.Clouds(), TextureScale = new Vector2(0.08f, 0.14f), TextureFilter = TextureFilterEnum.Linear, TextureRepeat = TextureRepeatEnum.Enabled };
            parent.AddChild(_rock); parent.AddChild(_clouds);
        }

        public void Cover(Rect2 v) => _rock.Polygon = _clouds.Polygon = new[] { v.Position, new Vector2(v.End.X, v.Position.Y), v.End, new Vector2(v.Position.X, v.End.Y) };
    }

    /// <summary>Une face verticale de la dalle : lèvre de sable, roche litée, ombre vers le bas.</summary>
    protected static void DrawSlabFace(CanvasItem on, Vector2 p, Vector2 q, float light, float thick, Texture2D strata, float fade = 0.45f)
    {
        Vector2 u = new(0, thick), lip = new(0, 9);
        Color top = new(light, light * 0.95f, light * 0.88f), low = new(light * fade, light * fade * 0.82f, light * fade * 0.73f);
        Vector2 Uv(Vector2 v) => v / new Vector2(512, 256);
        on.DrawPolygon(new[] { p, q, q + u, p + u }, new[] { top, top, low, low }, new[] { Uv(p), Uv(q), Uv(q + u), Uv(p + u) }, strata);
        on.DrawColoredPolygon(new[] { p, q, q + lip, p + lip }, new Color("dcb878").Darkened(1 - light));
        on.DrawLine(p + lip, q + lip, new Color("6b4a30"), 2);
        on.DrawLine(p + u, q + u, new Color("2a1c16"), 4);
    }
}
