using Godot;

namespace GnomeGarden;

/// <summary>The whole garden: finds out where one can walk, lets the grass grow, knows whom the player is with, and passes on clicks.</summary>
[GlobalClass]
public partial class Garden : Node3D
{
    private const float ClickReach = 100;

    private View _view = null!;
    private Talk _talk = null!;

    /// <summary>The ways are known and the grass has grown.</summary>
    public bool IsReady { get; private set; }

    /// <summary>Whom the player is with. The camera follows him, and clicks and words are for him. The others go about their day.</summary>
    public Inhabitant With { get; private set; } = null!;

    public override async void _Ready()
    {
        (_view, _talk) = (GetNode<View>("View"), GetNode<Talk>("Talk"));
        var everybody = Inhabitant.AllIn(GetTree());
        everybody.ForEach(i => i.Deeds.Visitor = GetNode<Visitor>("Visitor"));
        TurnTo(everybody[0]);
        var land = GetNode<NavigationRegion3D>("Land");
        land.BakeNavigationMesh(onThread: false);
        KeepOnTheGround(land.NavigationMesh);

        // The map takes the new ways over with the next step of the physics.
        var map = land.GetNavigationMap();
        while (NavigationServer3D.MapGetIterationId(map) == 0 || NavigationServer3D.MapGetPath(map, Vector3.Zero, Vector3.Right, false).Length == 0)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }

        var path = GetNode("Path").GetChildren().OfType<Node3D>().Select(s => s.GlobalPosition with { Y = 0 }).ToList();
        GetNode<Meadow>("Meadow").Grow(map, GetNode<Fence>("Land/Fence").Size, path);
        IsReady = true;
        if (_talk.StartsByItself)
        {
            _talk.Begin();
        }
    }

    /// <summary>Takes out the tops of things: they are flat too, but nobody can get up there.</summary>
    private static void KeepOnTheGround(NavigationMesh ways)
    {
        var corners = ways.GetVertices();
        var ground = Enumerable.Range(0, ways.GetPolygonCount()).Select(ways.GetPolygon).Where(p => p.All(i => corners[i].Y < 0.4f)).ToList();
        ways.ClearPolygons();
        ground.ForEach(ways.AddPolygon);
    }

    /// <summary>The player turns to somebody.</summary>
    public void TurnTo(Inhabitant somebody)
    {
        if (somebody == With)
        {
            return;
        }

        With = somebody;
        foreach (var one in Inhabitant.AllIn(GetTree()))
        {
            one.Gnome.IsInView = one == somebody;
        }

        _view.Follow(somebody.Gnome);
        _talk.TurnTo(somebody);
    }

    public override void _UnhandledKeyInput(InputEvent input)
    {
        // In the line to write in, the key does not throw away what is there.
        if (input is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Tab } && !_talk.IsWriting)
        {
            TurnTo(With.Next);
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click)
        {
            Click(click.Position);
        }
    }

    /// <summary>Turns to whoever is at this point of the screen, or sends the one the player is with there: to a place with a name, or just to the ground.</summary>
    private void Click(Vector2 point)
    {
        var camera = GetViewport().GetCamera3D();
        var from = camera.ProjectRayOrigin(point);
        var ray = PhysicsRayQueryParameters3D.Create(from, from + (camera.ProjectRayNormal(point) * ClickReach), collisionMask: 1 | Inhabitant.Bodies | View.BlocksView);

        // He is in the middle of the picture, and the ground behind him can be meant as well.
        ray.Exclude = [With.Gnome.GetRid()];
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(ray);
        if (hit.Count == 0)
        {
            return;
        }

        var thing = hit["collider"].As<Node>();
        if (thing.GetParent() is Inhabitant somebody)
        {
            TurnTo(somebody);
        }
        else if ((thing.GetNodeOrNull<Place>("Place") ?? thing.GetParent().GetNodeOrNull<Place>("Place")) is { } place)
        {
            // The crown of the tree is a part of the tree.
            With.Wander.Visit(place);
        }
        else
        {
            With.Wander.GoTo(hit["position"].AsVector3());
        }
    }
}
