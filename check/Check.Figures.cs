using Godot;
using Sarunio.Bridge;

namespace GnomeGarden;

public partial class Check
{
    /// <summary>
    /// Other 3D models instead of the gnome: people of boxes, made as different programs make them, saved to a .glb and loaded
    /// again. The gnome and Alwin have to do the same things.
    /// </summary>
    private async Task TryFigures()
    {
        TryNames();
        var told = new Listener();
        OS.AddLogger(told);
        _wander.SetProcess(false);
        Talk.Visible = false;
        Actor[] actors =
        [
            // Large, one animation without a name, and it really walks away in it.
            new("Mixamo", 1.4f, new BoxPerson { Name = (side, part) => $"mixamorig_{side}{part}", Units = 100, Animations = ["mixamo.com"], WalksAway = true, HeadLean = 15 }),

            // It faces the other way, and has blend shapes for the face.
            new("VRoid", 1.7f, new BoxPerson { Name = (side, part) => $"J_Bip_{(side == "" ? "C" : side[..1])}_{part}", Front = -1, Animations = ["Idle", "Idle_Gun", "Walk_Back", "Walking_A"], HasShapes = true }),

            // In the file z is up, the bone of the head lies on its side, and nothing is animated. It has a jaw.
            new("3ds Max", 1.4f, new BoxPerson { Name = (side, part) => $"Bip001 {(side == "" ? "" : side[..1] + " ")}{part}", IsLying = true, HasJaw = true, HeadRoll = 90 }),
            new("no bones", 1, new BoxPerson { HasBones = false }),
            new("gnome", 1.4f, null) { Body = _gnome },
            new("Alwin", 1.47f, null) { Body = Enter(GD.Load<Figure>("res://figures/alwin.tres")) },
        ];
        foreach (var actor in actors)
        {
            if (actor.Person is { } person)
            {
                var model = person.SaveAndLoad(_folder.PathJoin($"{actor.Title}.glb"));
                Expect(Mathf.Abs(HeightOf(model) - (1.8f * person.Units)) < 0.01f * person.Units, $"The file of {actor.Title} has a height of {HeightOf(model)}.");
                actor.Body = Enter(new Figure { Model = model, Height = actor.Height });
            }

            actor.Watch();
        }

        await Seconds(0.5);
        Array.ForEach(actors, CheckSize);
        await CheckWalk(actors);
        await CheckTalk(actors);
        Expect(told.All.Count == 0, "There were problems: " + string.Join(" | ", told.All));
        CheckWarnings(told.All);
        OS.RemoveLogger(told);
        if (TakesPictures)
        {
            await ShowCousins(actors);
        }

        Array.ForEach(actors[..4], a => a.Body.QueueFree());
        actors[5].Body.QueueFree();
    }

    private static bool TakesPictures => DisplayServer.GetName() != "headless";

    /// <summary>The names that programs and collections of models really use.</summary>
    private void TryNames()
    {
        void Finds(string? wanted, string all, params string[] words) => Expect(Names.Find(all.Split(','), words) == wanted, $"Of {all} it takes {Names.Find(all.Split(','), words)}.");
        void Feet(string left, string right, string all) => Expect(Names.FindPair(all.Split(','), "foot", "ankle") == (left, right), $"Of {all} it takes the feet {Names.FindPair(all.Split(','), "foot", "ankle")}.");
        Finds("mixamorig_Head", "mixamorig_HeadTop_End,mixamorig_Head,mixamorig_Neck", "head", "neck");
        Finds("Bip001 Head", "Bip001 HeadNub,Bip001 Neck,Bip001 Head", "head", "neck");
        Finds("neck_01", "spine_03,neck_01", "head", "neck");
        Finds(null, "Bone,Bone.001", "head", "neck");
        Finds("Armature|Walk", "Armature|Idle,Armature|Walk,Armature|WalkBack", "walk", "run");
        Finds("Walk_Forward", "Walk_Back,Walk_Forward,Walk_Left", "walk", "run");
        Finds("CharacterArmature|Run", "CharacterArmature|Run,CharacterArmature|Idle", "walk", "run");
        Feet("mixamorig_LeftFoot", "mixamorig_RightFoot", "mixamorig_Hips,mixamorig_RightFoot,mixamorig_LeftFoot");
        Feet("Bip001 L Foot", "Bip001 R Foot", "Bip001 L Foot,Bip001 R Foot,Bip001 Pelvis");
        Feet("foot_l", "foot_r", "ball_l,foot_l,ball_r,foot_r");
        Feet("DEF-foot.L", "DEF-foot.R", "DEF-foot.L,DEF-foot.R,DEF-shin.L");
        Feet("FootL", "FootR", "FootL,FootR,HipL,HipR");
    }

    private float HeightOf(PackedScene scene)
    {
        var model = scene.Instantiate<Node3D>();
        AddChild(model);
        var height = Extent.Of(model)!.Value.Size.Y;
        model.Free();
        return height;
    }

    /// <summary>On its feet, above the place where it is, and as high as wanted.</summary>
    private void CheckSize(Actor actor)
    {
        var box = Extent.Of(actor.Body)!.Value;
        var beside = Flat(box.GetCenter(), Vector3.Zero);
        var solid = (CapsuleShape3D)actor.Body.GetNode<CollisionShape3D>("Solid").Shape;
        GD.Print($"{actor.Title}: {box.Size.Y:F2} high, the feet at {box.Position.Y:F2}, the middle {beside:F2} beside its place, the head at {actor.Body.HeadPlace.Origin.Y:F2}, solid up to {solid.Height:F2}");
                // Breathing makes the gnomes a little lower.
        Expect(Mathf.Abs(box.Size.Y - actor.Height) < 0.05f && Mathf.Abs(box.Position.Y) < 0.02f && beside < 0.05f, $"{actor.Title} does not stand there as it should.");
        Expect(Mathf.Abs(actor.Body.AboveHead.Y - actor.Body.GlobalPosition.Y - actor.Height - 0.1f) < 0.001f, $"The bubble is not above {actor.Title}.");
        if (actor.Person is not null)
        {
            var paint = (ShaderMaterial)actor.Body.FindChildren("*", nameof(MeshInstance3D), owned: false).Cast<MeshInstance3D>().First().GetActiveMaterial(0);
            Expect(paint.GetShaderParameter("fine_picture").AsGodotObject() is Texture2D && paint.GetShaderParameter("lift").AsSingle() == 1, $"{actor.Title} has lost its colors.");
        }
    }

    /// <summary>Everybody goes to another place, at the same time.</summary>
    private async Task CheckWalk(Actor[] actors)
    {
        Hurry();
        var places = Places();
        for (var i = 0; i < actors.Length; i++)
        {
            var actor = actors[i];
            actor.Body.GlobalPosition = new Vector3(-3.4f + (0.9f * i), 0, -0.6f);
            actor.Body.Stopped += isThere => actor.HasArrived = isThere;
            actor.Goal = places[i % places.Count].GlobalPosition;
            actor.Body.GoTo(actor.Goal);
        }

        for (var left = 60.0; left > 0 && actors.Any(a => a.HasArrived is null); left -= 0.1)
        {
            await Seconds(0.1);
            foreach (var actor in actors.Where(a => a.HasArrived is null && a.Body.IsWalking))
            {
                actor.Turns.Add(Mathf.RadToDeg((actor.Body.Velocity with { Y = 0 }).AngleTo(actor.Front with { Y = 0 })));
                actor.Speeds.Add(actor.Animations?.SpeedScale ?? 0);
            }
        }

        (Engine.TimeScale, Engine.PhysicsTicksPerSecond) = (1, 60);
        foreach (var actor in actors)
        {
            // On most of the way. In a bend, the body is a little behind.
            var (turn, speed) = (actor.Turns.Order().ElementAt(actor.Turns.Count / 2), actor.Speeds.Order().ElementAt(actor.Speeds.Count / 2));
            var off = Flat(actor.Body.GlobalPosition, actor.Goal);
            GD.Print($"{actor.Title}: arrived {actor.HasArrived}, {off:F2} from there, walked {turn:F0} degrees beside its front, the animation {speed:F3} times as fast");
            Expect(actor.HasArrived == true && off < 0.5f, $"{actor.Title} does not arrive.");
            Expect(turn < 8, $"{actor.Title} does not face the way it walks.");
            if (actor.Person is { Animations.Length: > 0 } person)
            {
                // How far its legs really get.
                var feet = speed * person.Stride * actor.Height / 1.8f;
                Expect(Mathf.Abs((feet / actor.Body.Speed) - 1) < 0.1f, $"The feet of {actor.Title} go {feet:F2} fast, and itself {actor.Body.Speed:F2}.");
            }
        }

        // From before there were other figures.
        Expect(Mathf.Abs(actors[4].Speeds.Max() - (0.85f / (1.45f * 0.75f))) < 0.001f, "The gnome does not walk as he did.");
    }

    /// <summary>Side by side in front of the player, they look there and talk.</summary>
    private async Task CheckTalk(Actor[] actors)
    {
        var player = new Node3D();
        AddChild(player);
        player.GlobalPosition = new Vector3(1.6f, 1.4f, -1);
        int[] order = [0, 1, 4, 5, 2, 3];
        for (var i = 0; i < order.Length; i++)
        {
            var body = actors[order[i]].Body;
            body.GlobalPosition = new Vector3(-0.2f + (0.75f * i), 0, -4.2f);
            body.Watch(player, fully: true);
        }

        await Seconds(1.5);
        foreach (var actor in actors)
        {
            var head = actor.Body.HeadPlace;
            var (past, nose) = (Mathf.RadToDeg((head.Basis.X with { Y = 0 }).AngleTo((player.GlobalPosition - head.Origin) with { Y = 0 })), Mathf.RadToDeg(actor.Nose.AngleTo(player.GlobalPosition - head.Origin)));
            GD.Print($"{actor.Title}: looks {past:F0} degrees past the player, and its nose points {nose:F0} degrees past");

            // Without a neck, nobody can look up.
            Expect(past < 9 && (nose < 5 || actor.Person is { HasBones: false }), $"{actor.Title} does not look at the player.");
            actor.Body.Face.Say(Syllables(2), Sentence.LoudnessPerSecond, 2, Mood.Angry);
        }

        for (var until = Time.GetTicksMsec() + 1500; Time.GetTicksMsec() < until;)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Array.ForEach(actors, a => a.Mouth.Add(a.OpenNow));
        }

        if (TakesPictures)
        {
            _view.Jump(new(0, 9), 5);
            _view.GlobalPosition += Vector3.Right * 0.4f;
            await Photo("figures-1-talking");
        }

        foreach (var actor in actors)
        {
            GD.Print($"{actor.Title}: the mouth is open from {actor.Mouth.Min():F2} to {actor.Mouth.Max():F2}");
            Expect(actor.Mouth.Max() - actor.Mouth.Min() > 0.02f && actor.Body.Face.Mood == Mood.Angry, $"{actor.Title} does not move its mouth.");
        }

        Expect(actors[1].Shape("Fcl_BRW_Angry") > 0.9f && actors[1].Shape("Fcl_BRW_Surprised") < 0.1f, "The brows do not show the mood.");
        Array.ForEach(actors, a => a.Body.Watch(null));
        player.QueueFree();
    }

    /// <summary>Whatever is wrong with a figure is told once, and the gnome is there instead.</summary>
    private void CheckWarnings(List<string> told)
    {
        told.Clear();
        var (empty, nothing) = (new PackedScene(), new Node3D());
        empty.Pack(nothing);
        nothing.Free();
        foreach (var figure in new[] { new Figure(), new Figure(), new Figure { Model = empty }, new Figure { Model = GD.Load<PackedScene>("res://gnome/gnome.glb"), Walk = "stroll" } })
        {
            var somebody = Enter(figure);
            Expect(somebody.FindChildren("*", nameof(Skeleton3D), owned: false).Count == 1 && somebody.Height == 1.4f, "The gnome is not there instead.");
            somebody.Free();
        }

        GD.Print("told: " + string.Join("\n      ", told));
        Expect(told.Count == 3, $"It told {told.Count} problems instead of 3.");
    }

    /// <summary>The gnome and Alwin next to each other.</summary>
    private async Task ShowCousins(Actor[] actors)
    {
        Array.ForEach(actors[..4], a => a.Body.Visible = false);
        var (gnome, alwin) = (actors[4].Body, actors[5].Body);
        gnome.Face.Say([], 1, 3, Mood.Calm);
        alwin.Face.Say([], 1, 3, Mood.Happy);
        await Seconds(1.2);
        _view.Jump(new(0, 8), 2.8f);
        _view.GlobalPosition += Vector3.Right * 0.4f;
        await Photo("figures-2-cousins");
        await Photo("figures-3-cousins-behind", new(150, 14), 3);
        gnome.GoTo(gnome.GlobalPosition + new Vector3(4, 0, 1.6f));
        alwin.GoTo(alwin.GlobalPosition + new Vector3(4, 0, 1.6f));
        await Seconds(1.3);
        await Photo("figures-4-cousins-walking", new(20, 10), 3.4f);
    }

    private Gnome Enter(Figure figure)
    {
        var somebody = GD.Load<PackedScene>("res://gnome/Gnome.tscn").Instantiate<Gnome>();
        (somebody.Figure, somebody.IsInView) = (figure, false);
        _garden.AddChild(somebody);
        return somebody;
    }

    /// <summary>Somebody who is tried out, and what is known about the model without asking the game.</summary>
    /// <param name="person">Null for a gnome.</param>
    private sealed class Actor(string title, float height, BoxPerson? person)
    {
        private Basis _head = Basis.Identity;
        private float _turned;

        public string Title { get; } = title;

        public float Height { get; } = height;

        public BoxPerson? Person { get; } = person;

        public Gnome Body { get; set; } = null!;

        public Vector3 Goal { get; set; }

        public bool? HasArrived { get; set; }

        public List<float> Turns { get; } = [];

        public List<double> Speeds { get; } = [];

        public List<float> Mouth { get; } = [];

        public AnimationPlayer? Animations => Body.FindChildren("*", nameof(AnimationPlayer), owned: false).Cast<AnimationPlayer>().FirstOrDefault();

        /// <summary>Where the front of the model is. The gnome was drawn along x.</summary>
        public Vector3 Front => Person is null ? Skeleton.GlobalBasis.X : ((Node3D)Body.FindChild(BoxPerson.Title, owned: false)).GlobalBasis.Z * Person.Front;

        /// <summary>Where the nose points, after everything that turns the head.</summary>
        public Vector3 Nose => _head * (Person switch
        {
            null => Vector3.Right,
            { HasBones: false } => Skeleton.GlobalBasis.Inverse() * Front,
            { IsLying: true } => Skeleton.GetBoneGlobalRest(Head).Basis.Inverse() * Vector3.Down,
            _ => Skeleton.GetBoneGlobalRest(Head).Basis.Inverse() * (Vector3.Back * Person.Front),
        });

        /// <summary>The blend shape, or how far the jaw, the beard or the head has turned.</summary>
        public float OpenNow => Person is { HasShapes: true } ? Shape("Fcl_MTH_A") : _turned;

        private Skeleton3D Skeleton => Body.FindChildren("*", nameof(Skeleton3D), owned: false).Cast<Skeleton3D>().First();

        private int Head => Math.Max(0, Array.FindIndex(BonesOf(Skeleton), b => b.EndsWith("Head", StringComparison.Ordinal) || b == "head_2"));

        public float Shape(string name)
        {
            var part = Body.FindChildren("*", nameof(MeshInstance3D), owned: false).Cast<MeshInstance3D>().First(m => m.FindBlendShapeByName(name) >= 0);
            return part.GetBlendShapeValue(part.FindBlendShapeByName(name));
        }

        /// <summary>What the face changes can be seen only at the moment when the skeleton is ready.</summary>
        public void Watch()
        {
            var (skeleton, head) = (Skeleton, Head);
            var mouth = Array.FindIndex(BonesOf(skeleton), b => b is "beard_2" or "Bip001 Jaw") is >= 0 and var bone ? bone : head;
            skeleton.SkeletonUpdated += () =>
            {
                _head = (skeleton.GlobalTransform * skeleton.GetBoneGlobalPose(head)).Basis;
                _turned = skeleton.GetBoneRest(mouth).Basis.GetRotationQuaternion().AngleTo(skeleton.GetBonePoseRotation(mouth));
            };
        }

        private static string[] BonesOf(Skeleton3D skeleton) => [.. Enumerable.Range(0, skeleton.GetBoneCount()).Select(skeleton.GetBoneName)];
    }

    /// <summary>Hears the warnings and errors of Godot.</summary>
    private sealed partial class Listener : Logger
    {
        public List<string> All { get; } = [];

        public override void _LogError(string function, string file, int line, string code, string rationale, bool editorNotify, int errorType, Godot.Collections.Array<ScriptBacktrace> scriptBacktraces)
        {
            lock (All)
            {
                All.Add(rationale.Length > 0 ? rationale : code);
            }
        }
    }
}

/// <summary>Somebody made of boxes, 1.8 m high, whose bones are named and turned the way one of the usual programs does it.</summary>
internal sealed class BoxPerson
{
    public const string Title = "Person";

    private const float Step = 0.7f;
    private const float Leg = 0.8f;
    private const double Round = 1;

    private readonly List<(string Name, string Parent, Transform3D Place)> _bones = [];
    private readonly List<Vector3> _points = [];
    private readonly List<Vector3> _normals = [];
    private readonly List<Vector2> _spots = [];
    private readonly List<int> _owners = [];
    private readonly List<Vector3> _opened = [];
    private readonly List<Vector3> _frowned = [];

    /// <summary>What a bone is called: the side is "Left", "Right" or empty.</summary>
    public Func<string, string, string> Name { get; init; } = (side, part) => side + part;

    /// <summary>For a meter.</summary>
    public float Units { get; init; } = 1;

    /// <summary>1 faces z, and -1 the other way.</summary>
    public int Front { get; init; } = 1;

    public string[] Animations { get; init; } = [];

    public bool WalksAway { get; init; }

    public bool HasBones { get; init; } = true;

    public bool HasShapes { get; init; }

    public bool HasJaw { get; init; }

    /// <summary>The skeleton has z up, and the node above it puts that right.</summary>
    public bool IsLying { get; init; }

    /// <summary>In degrees: how the bone of the head lies in the head.</summary>
    public float HeadLean { get; init; }

    public float HeadRoll { get; init; }

    /// <summary>How far it gets in a second of its walk animation, in meters. Each leg pushes the ground back once in each round.</summary>
    public float Stride => (float)(2 * Step / Round);

    /// <summary>The way from the file as Blender would have saved it, through Godot, to a scene.</summary>
    public PackedScene SaveAndLoad(string file)
    {
        var made = Build();
        var (writer, written) = (new GltfDocument(), new GltfState());
        writer.AppendFromScene(made, written);
        writer.WriteToFilesystem(written, file);
        made.Free();
        var (reader, read) = (new GltfDocument(), new GltfState());
        reader.AppendFromFile(file, read);
        var loaded = reader.GenerateScene(read);
        loaded.Name = Title;
        foreach (var node in loaded.FindChildren("*", owned: false))
        {
            node.Owner = loaded;
        }

        var scene = new PackedScene();
        scene.Pack(loaded);
        loaded.Free();
        return scene;
    }

    private Node3D Build()
    {
        var root = new Node3D { Name = Title };
        var lying = new Basis(Vector3.Right, IsLying ? Mathf.Pi / 2 : 0);
        var armature = new Node3D { Name = "Armature", Basis = lying.Inverse() };
        root.AddChild(armature);

        Bone("", "Hips", "", new(0, 0.9f, 0));
        Bone("", "Spine", "Hips", new(0, 1, 0));
        Bone("", "Head", "Spine", new(0, 1.5f, 0), new Basis(Vector3.Right, Mathf.DegToRad(HeadLean)) * new Basis(Vector3.Back, Mathf.DegToRad(HeadRoll)));
        Bone("", "HeadTop_End", "Head", new(0, 1.8f, 0));
        if (HasJaw)
        {
            Bone("", "Jaw", "Head", new(0, 1.58f, 0));
        }

        Box("Hips", new(0, 0.95f, 0), new(0.34f, 0.2f, 0.2f), 2);
        Box("Spine", new(0, 1.25f, 0), new(0.4f, 0.4f, 0.22f), 1);
        Box("Head", new(0, 1.66f, 0), new(0.26f, 0.2f, 0.26f), 0);
        Box("Head", new(0, 1.78f, 0), new(0.28f, 0.04f, 0.28f), 3);
        Box("Head", new(0, 1.65f, 0.15f), new(0.05f, 0.06f, 0.06f), 4);
        Box(HasJaw ? "Jaw" : "Head", new(0, 1.53f, 0.02f), new(0.2f, 0.06f, 0.24f), 4, opens: 0.06f);
        foreach (var x in new[] { -0.06f, 0.06f })
        {
            Box("Head", new(x, 1.71f, 0.135f), new(0.07f, 0.02f, 0.02f), 5, frowns: 0.02f);
            Box("Head", new(x, 1.68f, 0.13f), new(0.03f, 0.03f, 0.02f), 5);
        }

        foreach (var (side, x) in new[] { ("Left", 1), ("Right", -1) })
        {
            Bone(side, "UpLeg", "Hips", new(0.1f * x, 0.9f, 0));
            Bone(side, "Leg", side + "UpLeg", new(0.1f * x, 0.5f, 0));
            Bone(side, "Foot", side + "Leg", new(0.1f * x, 0.9f - Leg, 0));
            Bone(side, "Arm", "Spine", new(0.24f * x, 1.4f, 0));
            Box(side + "UpLeg", new(0.1f * x, 0.7f, 0), new(0.13f, 0.4f, 0.14f), 2);
            Box(side + "Leg", new(0.1f * x, 0.3f, 0), new(0.11f, 0.4f, 0.12f), 2);
            Box(side + "Foot", new(0.1f * x, 0.05f, 0.05f), new(0.12f, 0.1f, 0.26f), 3);
            Box(side + "Arm", new(0.27f * x, 1.15f, 0), new(0.1f, 0.5f, 0.1f), x > 0 ? 0 : 1);
        }

        Node3D holder = armature;
        Skin? skin = null;
        if (HasBones)
        {
            var skeleton = new Skeleton3D { Name = "Skeleton3D" };
            armature.AddChild(skeleton);
            skin = new Skin();
            for (var i = 0; i < _bones.Count; i++)
            {
                var (name, parent, place) = _bones[i];
                var (at, above) = (Lay(place, lying), parent == "" ? Transform3D.Identity : Lay(_bones.Find(b => b.Name == parent).Place, lying));
                skeleton.AddBone(name);
                skeleton.SetBoneParent(i, parent == "" ? -1 : _bones.FindIndex(b => b.Name == parent));
                skeleton.SetBoneRest(i, above.AffineInverse() * at);
                skeleton.ResetBonePose(i);
                skin.AddBind(i, at.AffineInverse());
            }

            holder = skeleton;
        }

        var part = new MeshInstance3D { Name = "Body", Mesh = MakeMesh(lying), Skin = skin };
        holder.AddChild(part);
        part.Skeleton = HasBones ? ".." : "";
        if (Animations.Length > 0)
        {
            var library = new AnimationLibrary();
            foreach (var name in Animations)
            {
                library.AddAnimation(name, Animate(name, lying));
            }

            var player = new AnimationPlayer { Name = "AnimationPlayer" };
            root.AddChild(player);
            player.AddAnimationLibrary("", library);
        }

        foreach (var node in root.FindChildren("*", owned: false))
        {
            node.Owner = root;
        }

        return root;
    }

    private static Transform3D Lay(Transform3D place, Basis lying) => new Transform3D(lying, Vector3.Zero) * place;

    private Vector3 Put(Vector3 at) => new Vector3(at.X * Front, at.Y, at.Z * Front) * Units;

    private string Called(string part)
    {
        var side = part.StartsWith("Left", StringComparison.Ordinal) ? "Left" : part.StartsWith("Right", StringComparison.Ordinal) ? "Right" : "";
        return Name(side, part[side.Length..]);
    }

    private void Bone(string side, string part, string parent, Vector3 at, Basis? turned = null) =>
        _bones.Add((Name(side, part), parent == "" ? "" : Called(parent), new Transform3D(turned ?? Basis.Identity, Put(at))));

    /// <param name="color">Which stripe of the picture.</param>
    private void Box(string part, Vector3 middle, Vector3 size, int color, float opens = 0, float frowns = 0)
    {
        foreach (var normal in new[] { Vector3.Right, Vector3.Left, Vector3.Up, Vector3.Down, Vector3.Back, Vector3.Forward })
        {
            var (a, b) = (new Vector3(normal.Y, normal.Z, normal.X), new Vector3(normal.Z, normal.X, normal.Y));
            foreach (var (x, y) in new[] { (-1, -1), (1, -1), (1, 1), (-1, -1), (1, 1), (-1, 1) })
            {
                var at = middle + ((normal + (a * x) + (b * y)) * size / 2);
                _points.Add(Put(at));
                _opened.Add(Put(at + (Vector3.Down * opens)));
                _frowned.Add(Put(at + (Vector3.Down * frowns)));
                _normals.Add(new Vector3(normal.X * Front, normal.Y, normal.Z * Front));
                _spots.Add(new Vector2((color + 0.5f) / 6, 0.5f));
                _owners.Add(HasBones ? _bones.FindIndex(o => o.Name == Called(part)) : 0);
            }
        }
    }

    private ArrayMesh MakeMesh(Basis lying)
    {
        Godot.Collections.Array Arrays(List<Vector3> points)
        {
            var all = new Godot.Collections.Array();
            all.Resize((int)Mesh.ArrayType.Max);
            all[(int)Mesh.ArrayType.Vertex] = points.Select(p => lying * p).ToArray();
            all[(int)Mesh.ArrayType.Normal] = _normals.Select(n => lying * n).ToArray();
            return all;
        }

        var whole = Arrays(_points);
        whole[(int)Mesh.ArrayType.TexUV] = _spots.ToArray();
        if (HasBones)
        {
            whole[(int)Mesh.ArrayType.Bones] = _owners.SelectMany(o => new[] { o, 0, 0, 0 }).ToArray();
            whole[(int)Mesh.ArrayType.Weights] = _owners.SelectMany(_ => new[] { 1f, 0, 0, 0 }).ToArray();
        }

        var mesh = new ArrayMesh { BlendShapeMode = Mesh.BlendShapeMode.Normalized };
        Godot.Collections.Array<Godot.Collections.Array> shapes = [];
        if (HasShapes)
        {
            foreach (var (name, points) in new[] { ("Fcl_MTH_A", _opened), ("Fcl_BRW_Angry", _frowned), ("Fcl_BRW_Surprised", _points) })
            {
                mesh.AddBlendShape(name);
                shapes.Add(Arrays(points));
            }
        }

        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, whole, shapes);
        var picture = Image.CreateEmpty(192, 32, false, Image.Format.Rgb8);
        Color[] colors = [new("f0b890"), new("c8434f"), new("3f5b8c"), new("5d4030"), new("e08a6a"), new("2a2028")];
        for (var i = 0; i < colors.Length; i++)
        {
            picture.FillRect(new Rect2I(i * 32, 0, 32, 32), colors[i]);
        }

        mesh.SurfaceSetMaterial(0, new StandardMaterial3D { AlbedoTexture = ImageTexture.CreateFromImage(picture), CullMode = BaseMaterial3D.CullModeEnum.Disabled });
        return mesh;
    }

    /// <summary>The leg on the ground is straight and goes back, and the other one is bent and comes forward.</summary>
    private Animation Animate(string name, Basis lying)
    {
        var animation = new Animation { Length = Round, LoopMode = Animation.LoopModeEnum.Linear };
        var isIdle = name.StartsWith("Idle", StringComparison.Ordinal);
        foreach (var (side, late) in new[] { ("Left", 0f), ("Right", Mathf.Pi) })
        {
            // First back over the ground, always equally fast, and then forward.
            Swinging(side + "UpLeg", t => isIdle ? 0 : -Mathf.Asin(Step / 2 / Leg * (1 - (Mathf.PingPong((t + late) / Mathf.Pi, 1) * 2))));
            Swinging(side + "Leg", t => isIdle ? 0 : 0.9f * Mathf.Max(0, -Mathf.Sin(t + late)));
            Swinging(side + "Arm", t => isIdle ? 0.05f * Mathf.Sin(t) : 0.4f * Mathf.Cos(t + late));
        }

        if (WalksAway)
        {
            var track = animation.AddTrack(Animation.TrackType.Position3D);
            animation.TrackSetPath(track, $"Armature/Skeleton3D:{Called("Hips")}");
            animation.PositionTrackInsertKey(track, 0, lying * Put(new Vector3(0, 0.9f, 0)));
            animation.PositionTrackInsertKey(track, Round, lying * Put(new Vector3(0, 0.9f, Stride * (float)Round)));
        }

        return animation;

        void Swinging(string part, Func<float, float> angle)
        {
            var track = animation.AddTrack(Animation.TrackType.Rotation3D);
            animation.TrackSetPath(track, $"Armature/Skeleton3D:{Called(part)}");
            for (var i = 0; i <= 24; i++)
            {
                // Around the axis from one side to the other. Only the hips and the spine are above these bones, and those are not turned.
                var turn = new Basis(Vector3.Right * Front, angle(Mathf.Tau * i / 24));
                animation.RotationTrackInsertKey(track, Round * i / 24, turn.GetRotationQuaternion());
            }
        }
    }
}
