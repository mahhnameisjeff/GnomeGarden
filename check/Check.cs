using Godot;
using Sarunio.Bridge;

namespace GnomeGarden;

/// <summary>
/// Tries the garden out by itself: godot --path . res://check/Check.tscn -- [folder for pictures] [parts].
/// The parts are photos, faces, speed, places, limits, alone, hands, talk, deeds, others, figures and real. All but the first three and the last also work with --headless.
/// Most of them are about Gnorbert, and the others stand still meanwhile. The part "others" is about all of them.
/// The part "real" talks through the real Sarunio, with the models of whoever runs it; see --host in SarunioLink.
/// Ends with 0 when everything worked.
/// </summary>
public partial class Check : Node
{
    private readonly List<string> _problems = [];
    private Garden _garden = null!;
    private Inhabitant _somebody = null!;
    private Gnome _gnome = null!;
    private View _view = null!;
    private Wander _wander = null!;
    private string _folder = "";

    public override async void _Ready()
    {
        try
        {
            var arguments = OS.GetCmdlineUserArgs();
            _folder = arguments.Length > 0 ? arguments[0] : "user://";
            _garden = GD.Load<PackedScene>("res://Garden.tscn").Instantiate<Garden>();
            _garden.GetNode<Talk>("Talk").StartsByItself = false;
            AddChild(_garden);
            _view = _garden.GetNode<View>("View");
            _somebody = _garden.GetNode<Inhabitant>("Gnorbert");
            (_gnome, _wander) = (_somebody.Gnome, _somebody.Wander);
            foreach (var other in _somebody.Others)
            {
                other.Wander.SetProcess(false);
            }

            var began = Time.GetTicksMsec();
            await Until(() => _garden.IsReady, 10, "The garden was not ready");
            GD.Print($"ready after {Time.GetTicksMsec() - began} ms");
            foreach (var part in arguments.Skip(1).Where(a => !a.StartsWith("--", StringComparison.Ordinal)))
            {
                await (part switch
                {
                    "photos" => TakePhotos(),
                    "speed" => MeasureSpeed(),
                    "places" => VisitPlaces(),
                    "limits" => TryLimits(),
                    "alone" => LeaveAlone(),
                    "hands" => UseHands(),
                    "talk" => TalkWithoutModels(),
                    "faces" => MakeFaces(),
                    "deeds" => DoDeeds(),
                    "others" => MeetOthers(),
                    "figures" => TryFigures(),
                    "real" => TalkForReal(),
                    _ => throw new ArgumentException($"There is no part {part}."),
                });
            }
        }
        catch (Exception e)
        {
            _problems.Add(e.ToString());
        }

        GD.Print(_problems.Count == 0 ? "ALL GOOD" : "PROBLEMS:\n  " + string.Join("\n  ", _problems));
        GetTree().Quit(_problems.Count == 0 ? 0 : 1);
    }

    private async Task TakePhotos()
    {
        await Seconds(0.5);
        await Photo("1-start", _view.Angle, _view.Distance);
        await Photo("2-whole", new(20, 42), 20);
        _wander.Visit(Places().First(p => p.Title == "pond"));
        await Seconds(1.2);
        await Photo("3-walking-side", new(_gnome.RotationDegrees.Y + 90, 8), 3.2f);
        await Photo("4-walking-front", new(_gnome.RotationDegrees.Y + 160, 10), 3);
        await Photo("5-behind", new(_gnome.RotationDegrees.Y + 10, 16), 6);

        // The player's place, where the mouse points: beside him, on the free side.
        await Photo("5-ring", new(_gnome.RotationDegrees.Y + 200, 24), 5);
        var size = GetViewport().GetVisibleRect().Size;
        var mouse = new Vector2(size.X * 0.3f, size.Y * 0.72f);
        GetViewport().PushInput(new InputEventMouseMotion { Position = mouse, GlobalPosition = mouse }, inLocalCoords: true);
        await Photo("5-ring");
        foreach (var (title, number) in new[] { ("apple tree", 6), ("house", 7) })
        {
            var place = Places().First(p => p.Title == title);
            _gnome.GlobalPosition = place.GlobalPosition;
            _wander.Visit(place);
            await Until(() => _wander.At == place, 5, $"He is not at the {title}");
            await Seconds(1);
            await Photo($"{number}-{title}", new(_gnome.RotationDegrees.Y + 215, 14), 5);
            await Photo($"{number}-{title}-blocked", new(_gnome.RotationDegrees.Y + 180, 24), 9);
        }
    }

    private Talk Talk => _garden.GetNode<Talk>("Talk");

    private Bubble Bubble => Talk.GetNode<Bubble>("Bubble");

    private static float[] Syllables(double seconds) => [.. Enumerable.Range(0, (int)(seconds * Sentence.LoudnessPerSecond)).Select(i => (i / 4) % 2 == 0 ? 0.9f : 0.15f)];

    private void Press(Key key, bool isDown) => GetViewport().PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = isDown });

    private void Expect(bool isSo, string problem)
    {
        if (!isSo)
        {
            _problems.Add(problem);
        }
    }

    /// <summary>A whole conversation over a real pipe, with a stand-in for Sarunio.</summary>
    private async Task TalkWithoutModels()
    {
        await using var fake = new FakeSarunio();
        Talk.Link.OpenConnection = fake.ConnectAsync;
        var hint = Talk.GetNode<Label>("Hint");
        Talk.Begin();
        await Until(() => fake.Heard is [Start { Version: BridgeConnection.Version }], 5, "The game did not begin");
        Press(Key.Space, true);
        Press(Key.Space, false);
        await fake.Connection.SendAsync(new Loading("Waking up Gnorbert…"));
        await Until(() => hint.Text.StartsWith("Waking up Gnorbert"), 5, "It does not say what is loaded");
        Expect(fake.Heard.Count == 1, "The keys work before he is there.");

        // He begins, and turns to the player for that.
        await fake.Connection.SendAsync(new Ready("Gnorbert", true));
        await fake.Connection.SendAsync(new StateChanged(TalkState.Thinking));
        await Until(() => Talk.IsTogether && !_gnome.IsWalking && Bubble.Visible && Bubble.Words == "", 5, "He does not begin to think");
        await fake.Connection.SendAsync(new StateChanged(TalkState.Speaking));
        await fake.Connection.SendAsync(new Sentence("Who opened my gate?", 2, Syllables(1.7), "suspicious, grumpy"));
        await Until(() => Bubble.Words == "Who opened my gate?" && Bubble.Size.Y < 60 && _gnome.Face.Mood == Mood.Angry, 5, "He does not say his first words");
        var (lowest, highest) = (1f, 0f);
        for (var until = Time.GetTicksMsec() + 1500; Time.GetTicksMsec() < until;)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            (lowest, highest) = (Mathf.Min(lowest, _gnome.Face.Mouth), Mathf.Max(highest, _gnome.Face.Mouth));
        }

        var turn = LookingAway(_view.Camera.GlobalPosition);
        GD.Print($"talking: the beard moves between {lowest:F2} and {highest:F2}, he looks {turn:F0} degrees past the player");
        Expect(highest - lowest > 0.4f, "The beard does not follow the voice.");
        Expect(turn < 25, "He does not look at the player.");
        await fake.Connection.SendAsync(new StateChanged(TalkState.Idle));
        await Until(() => !Bubble.Visible && _gnome.Face.Mouth < 0.05f, 6, "The bubble stays");

        // With the talk button. Holding a key repeats it, and that must not begin anew.
        Press(Key.Space, true);
        GetViewport().PushInput(new InputEventKey { Keycode = Key.Space, Pressed = true, Echo = true });
        await fake.Connection.SendAsync(new StateChanged(TalkState.Listening));
        await Until(() => hint.Text.StartsWith("Gnorbert listens"), 5, "It does not show that he listens");
        Press(Key.Space, false);
        await Until(() => fake.Heard is [Start, PressTalk, ReleaseTalk], 5, "The talk button does not work");
        await fake.Connection.SendAsync(new Words(1, true, "How old are you?", true));
        await Until(() => Talk.GetNode<Label>("Heard").Text == "You: How old are you?", 5, "It does not show what he understood");

        // In writing, with a Space and an Enter that mean something else there.
        Press(Key.Enter, true);
        var line = Talk.GetNode<LineEdit>("Line");
        Expect(line.Visible && line.HasFocus(), "Enter does not open the line to write in.");
        foreach (var letter in "Hi you")
        {
            GetViewport().PushInput(new InputEventKey { Keycode = letter == ' ' ? Key.Space : Key.None, Unicode = letter, Pressed = true });
        }

        Press(Key.Enter, true);
        await Until(() => fake.Heard is [Start, PressTalk, ReleaseTalk, Say { Text: "Hi you" }], 5, "Writing does not work");
        Expect(!line.Visible, "The line stays open.");
        await fake.Connection.SendAsync(new StateChanged(TalkState.Speaking));
        await fake.Connection.SendAsync(new Sentence("A long time ago, when the fence was still a hedge and the pond was a puddle, somebody planted an oak right here, and it grew.", 3, Syllables(2.7)));
        await Until(() => Bubble.Size.Y is > 90 and < 150, 5, $"The bubble does not fit a long sentence");
        await fake.Connection.SendAsync(new Sentence("The oak falls.", 3, Syllables(2.7), null, IsNarration: true));
        await Until(() => Bubble.Words == "The oak falls." && Bubble.Size.Y < 60, 5, "The narrator is not shown");
        await Seconds(0.4);
        Expect(_gnome.Face.Mouth < 0.1f, "He moves his beard to the words of the narrator.");
        Press(Key.Escape, true);
        await Until(() => fake.Heard[^1] is Interrupt, 5, "Esc does not interrupt him");
        await fake.Connection.SendAsync(new WordsRemoved(2));
        await Until(() => !Bubble.Visible, 5, "What he did not say stays in the bubble");
        await fake.Connection.SendAsync(new StateChanged(TalkState.Idle));

        // Sent away, he goes, and when nobody says anything more, he goes about his day.
        _wander.Visit(Places().First(p => p.Title == "well"));
        await fake.Connection.SendAsync(new StateChanged(TalkState.Speaking));
        await fake.Connection.SendAsync(new Sentence("I am going!", 1, Syllables(0.8), "cheerful"));
        await Until(() => _gnome.Face.Mood == Mood.Happy, 5, "The mood does not change");
        Expect(_gnome.IsWalking, "Talking stops him on his way.");
        await fake.Connection.SendAsync(new StateChanged(TalkState.Idle));
        Hurry();
        await Until(() => !Talk.IsTogether && !_wander.Waits && _gnome.Face.Mood == Mood.Calm, 40, "He waits for the player forever");
        await Until(() => _gnome.IsWalking, 40, "He does not go about his day again");
        (Engine.TimeScale, Engine.PhysicsTicksPerSecond) = (1, 60);

        // Something goes wrong, and it can begin again.
        await fake.Connection.SendAsync(new Problem("The graphics card is gone."));
        var problem = Talk.GetNode<Control>("Problem");
        await Until(() => problem.Visible, 5, "It does not tell what went wrong");
        Expect(Talk.GetNode<Label>("Problem/Lines/Text").Text == "The graphics card is gone.", "It tells something else.");
        await using var second = new FakeSarunio();
        Talk.Link.OpenConnection = second.ConnectAsync;
        Talk.GetNode<Button>("Problem/Lines/Again").EmitSignal(BaseButton.SignalName.Pressed);
        await Until(() => second.Heard.Count == 1 && fake.IsLeft && !problem.Visible, 5, "It does not begin again");
        await second.DisposeAsync();
        await Until(() => problem.Visible && Talk.GetNode<Label>("Problem/Lines/Text").Text.Contains("unexpectedly"), 5, "It does not notice that Sarunio is gone");
    }

    /// <summary>Everything he can be asked for, with a stand-in for Sarunio that chooses it.</summary>
    private async Task DoDeeds()
    {
        await using var fake = new FakeSarunio();
        Talk.Link.OpenConnection = fake.ConnectAsync;
        var visitor = _garden.GetNode<Visitor>("Visitor");
        Talk.Begin();
        await Until(() => fake.All is [Start, Abilities, Surroundings, ..], 5, "The game does not say what he can do");
        var actions = fake.All.OfType<Abilities>().Single().Actions;
        GD.Print($"he can: {string.Join("; ", actions.Select(a => a.Text))}");
        Expect(actions.All(a => a.Text.Length <= GameAction.LongestText) && actions.DistinctBy(a => a.Id).Count() == actions.Count, "Sarunio would not take these actions.");
        await fake.Connection.SendAsync(new Ready("Gnorbert", false));
        Hurry();
        string Seen() => fake.All.OfType<Surroundings>().Last().Text;

        // Asks for something, as the player and Sarunio would. He does it before he answers, and what he wants to do himself while he says so.
        async Task Ask(string words, string action, bool isHisIdea = false)
        {
            var before = fake.Heard.Count;
            Press(Key.Enter, true);
            var line = Talk.GetNode<LineEdit>("Line");
            line.EmitSignal(LineEdit.SignalName.TextSubmitted, words);
            await Until(() => fake.Heard.Count > before, 5, $"\"{words}\" does not arrive");
            GD.Print($"\"{words}\" at {_gnome.GlobalPosition:F1}, he sees: {Seen()}");
            var answer = new List<HostMessage> { new StateChanged(TalkState.Thinking), new StateChanged(TalkState.Speaking), new Sentence("Fine.", 0.5, Syllables(0.4), "grumpy"), new StateChanged(TalkState.Idle) };
            answer.Insert(isHisIdea ? 3 : 1, new Act(action));
            foreach (var message in answer)
            {
                await fake.Connection.SendAsync(message);
            }
        }

        void Point(Vector3 at)
        {
            var on = _view.Camera.UnprojectPosition(at);
            GetViewport().PushInput(new InputEventMouseMotion { Position = on, GlobalPosition = on }, inLocalCoords: true);
        }

        // To every place, and he says when he is there. Asked again, he stays where he is.
        foreach (var place in Places())
        {
            var told = fake.All.OfType<Happened>().Count();
            await Ask($"Go to the {place.Title}!", actions.First(a => a.Text.Contains(place.Title)).Id);
            await Until(() => fake.All.OfType<Happened>().Count() > told && _wander.At == place && !_gnome.IsWalking, 60, $"He does not say that he is at the {place.Title}");
            Expect(Seen().StartsWith($"You are standing at the {place.Title}. There you see: {place.ToFind}."), $"At the {place.Title} he sees: {Seen()}");
        }

        var arrivals = fake.All.OfType<Happened>().Count();
        await Ask("Go there!", actions.First(a => a.Text.Contains(_wander.At!.Title)).Id);
        await Seconds(2);
        Expect(!_gnome.IsWalking && fake.All.OfType<Happened>().Count() == arrivals, "He goes where he is already.");

        // On the way, talking does not stop him, but "stop" does.
        await Ask("Go to the pond!", "pond");
        await Until(() => _gnome.IsWalking, 5, "He does not go");
        await Seconds(2);
        Press(Key.Space, true);
        await Seconds(0.5);
        Expect(_gnome.IsWalking, "The talk button stops him on his errand.");
        Press(Key.Space, false);
        await Ask("Wait!", "stay");
        await Until(() => !_gnome.IsWalking && _wander.Stays, 5, "He does not stop");
        await Seconds(60);
        Expect(!_gnome.IsWalking && !Talk.IsTogether, "He does not wait where he was told to.");

        // He waits there, also when he talks about the place he waits at.
        Expect(Talk.With.Deeds.Describe().Text.StartsWith("You are waiting at the bench,"), $"He waits, but sees: {Talk.With.Deeds.Describe().Text}");
        await Ask("How are you?", "bench", isHisIdea: true);
        await Seconds(2);
        Expect(!_gnome.IsWalking && Talk.With.Deeds.Describe().Text.StartsWith("You are waiting at the bench,"), $"He does not go on waiting. He sees: {Talk.With.Deeds.Describe().Text}");

        // Comes to where the mouse was when the player said it.
        _view.Jump(new(0, 40), 14);
        await Seconds(0.5);
        var meeting = new Vector3(1.5f, 0, -2);
        Point(meeting);
        await Seconds(0.2);
        Expect(visitor.Spot.DistanceTo(meeting) < 0.4f, $"The mouse points at {visitor.Spot:F1} instead of {meeting:F1}.");
        await Ask("Come here!", "come");
        GetViewport().PushInput(new InputEventMouseMotion { Position = new(3, 700), GlobalPosition = new(3, 700) }, inLocalCoords: true);
        await Until(() => _gnome.IsWalking, 5, "He does not come");
        await Until(() => !_gnome.IsWalking, 60, "He comes for ever");
        GD.Print($"he comes to {Flat(_gnome.GlobalPosition, meeting):F1} from there");
        Expect(Flat(_gnome.GlobalPosition, meeting) < Wander.Near + 0.5f, "He does not come to the player.");

        // Follows the mouse, also when the conversation is over, until he is told to stay.
        await Ask("Follow me!", "follow");
        foreach (var target in new[] { new Vector3(-2, 0, 3), new Vector3(8, 0, -1.6f) })
        {
            var from = _gnome.GlobalPosition;
            for (var end = Time.GetTicksMsec() + 40000; Time.GetTicksMsec() < end && Flat(_gnome.GlobalPosition, target) > 2;)
            {
                Point(target);
                await Seconds(0.2);
            }

            GD.Print($"he follows from {from:F1} to {_gnome.GlobalPosition:F1}, the mouse is at {target:F1}");
            Expect(Flat(_gnome.GlobalPosition, target) <= 2, "He does not follow the mouse.");
        }

        await Ask("How are you?", "nothing he knows");
        Expect(Seen().StartsWith("You are following {{user}}") && _wander.IsFollowing, $"He forgets to follow, and sees: {Seen()}");

        // Jumps on the spot, and goes about his day when he is sent away.
        await Ask("Wait here.", "stay");
        await Until(() => !_gnome.IsWalking, 10, "He does not stay");
        await Ask("How are you now?", "jump", isHisIdea: true);
        var highest = 0f;
        for (var end = Time.GetTicksMsec() + 1500; Time.GetTicksMsec() < end;)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            highest = Mathf.Max(highest, _gnome.GlobalPosition.Y);
        }

        GD.Print($"he jumps {highest:F2} high");
        Expect(highest is > 0.25f and < 0.8f && _gnome.GlobalPosition.Y < 0.05f, "He does not jump and come down again.");
        await Ask("Go away!", "leave");
        await Until(() => !Talk.IsTogether && _gnome.IsWalking, 30, "He does not go away");
        (Engine.TimeScale, Engine.PhysicsTicksPerSecond) = (1, 60);
    }

    /// <summary>Pictures of him in every mood, and portraits for Sarunio, with a stand-in for it.</summary>
    private async Task MakeFaces()
    {
        await using var fake = new FakeSarunio();
        Talk.Link.OpenConnection = fake.ConnectAsync;
        Talk.Begin();
        _view.Jump(new(330, 12), 3);
        await fake.Connection.SendAsync(new Ready("Gnorbert", true));
        await fake.Connection.SendAsync(new Words(1, true, "Hello! Is this your garden?", true));
        await fake.Connection.SendAsync(new StateChanged(TalkState.Thinking));
        await Seconds(1.6);
        await Photo("face-thinking");
        await fake.Connection.SendAsync(new StateChanged(TalkState.Idle));
        Talk.Visible = false;
        await Seconds(1);
        await Photo("portrait", new(330, 6), 1.9f);
        _view.Jump(new(330, 12), 3);
        Talk.Visible = true;
        await fake.Connection.SendAsync(new StateChanged(TalkState.Listening));
        await Seconds(1);
        await Photo("face-listening");
        await fake.Connection.SendAsync(new StateChanged(TalkState.Speaking));
        foreach (var (word, text) in new[] { ("calm", "It is."), ("warm", "You may sit on the bench, if you like."), ("grumpy", "But do not step on my cabbages! The last one who did that is still sorry, and that was in 1911."), ("sad", "My old oak fell last winter."), ("surprised", "You brought cake?"), ("teasing", "And you ate half of it."), ("tired", "It was a long day.") })
        {
            await fake.Connection.SendAsync(new Sentence(text, 1.6, [.. Enumerable.Repeat(0.8f, 48)], word));
            await Seconds(1.2);
            await Photo($"face-{word}");
        }

        // The other portrait for Sarunio, in front of his flowers.
        var alwin = _garden.With.Next;
        alwin.Gnome.GlobalPosition = new Vector3(-0.3f, 0, -4.5f);
        _garden.TurnTo(alwin);
        await fake.Connection.SendAsync(new Ready("Alwin", true));
        await fake.Connection.SendAsync(new StateChanged(TalkState.Speaking));
        await fake.Connection.SendAsync(new Sentence("Are they not lovely?", 0.5, [0, 0], "warm"));
        Talk.Visible = false;
        _view.Jump(new(350, 6), 1.9f);
        await Seconds(1.2);
        await Photo("portrait-alwin", new(350, 6), 1.9f);
    }

    /// <summary>A short conversation through the real Sarunio, and whether the picture stutters meanwhile.</summary>
    private async Task TalkForReal()
    {
        if (OS.GetCmdlineUserArgs().Contains("--measure"))
        {
            // As many pictures as possible, which is a heavy load beside the models.
            DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        }

        var (began, spoke, photos) = (Time.GetTicksMsec(), false, 0);
        ulong asked = 0;
        Talk.Link.Said += message =>
        {
            if (message is not (Words or StateChanged))
            {
                GD.Print(message is Sentence s ? $"    [{s.Mood}] -> {Moods.Of(s.Mood)}, {s.Seconds:F1} s: {s.Text}" : $"    {message}");
            }

            if (message is Sentence && asked > 0)
            {
                GD.Print($"  first sound after {(Time.GetTicksMsec() - asked) / 1000.0:F1} s");
                asked = 0;
            }

            spoke |= message is Sentence;
        };
        var (state, times) = ("loading", new Dictionary<string, List<double>>());
        void Measure() => (times.TryGetValue(state, out var list) ? list : times[state] = []).Add(GetProcessDeltaTime() * 1000);
        GetTree().ProcessFrame += Measure;
        Talk.Begin();
        _view.Jump(new(330, 14), 5);
        await Until(() => Talk.IsAwake || Talk.GetNode<Control>("Problem").Visible, 60, "He did not wake up");
        if (Talk.GetNode<Control>("Problem").Visible)
        {
            _problems.Add("There is no conversation.");
            return;
        }

        GD.Print($"awake after {(Time.GetTicksMsec() - began) / 1000.0:F1} s, graphics memory of the game {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed) / 1048576} MB");
        var texts = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--say=", StringComparison.Ordinal))?[6..] ?? "Your cabbages are the most beautiful ones I have ever seen!|Go to the pond, please!";
        _wander.Reached += place => GD.Print($"  he is at the {place.Title}, after {(Time.GetTicksMsec() - began) / 1000.0:F0} s");
        foreach (var text in texts.Split('|').Prepend(""))
        {
            if (text.Length > 0)
            {
                GD.Print($"{text}   (he sees: {Talk.With.Deeds.Describe().Text})");
                (asked, spoke) = (Time.GetTicksMsec(), false);
                state = "thinking";
                Press(Key.Enter, true);
                Talk.GetNode<LineEdit>("Line").EmitSignal(LineEdit.SignalName.TextSubmitted, text);
            }
            else if (!Talk.HasBegun)
            {
                // An old conversation goes on, and there he waits for the player.
                continue;
            }

            await Until(() => spoke, 30, "He does not answer");
            state = "speaking";
            await Seconds(1);
            await Photo($"real-{++photos}");
            await Until(() => Talk.State == TalkState.Idle, 40, "He does not stop talking");
            if (_wander.Goal is { } goal)
            {
                // On the way, and then he says something about it.
                spoke = false;
                await Photo($"real-{photos}-on-the-way");
                await Until(() => spoke, 40, $"He says nothing at the {goal.Title}");
                await Seconds(1);
                await Photo($"real-{photos}-there");
                await Until(() => Talk.State == TalkState.Idle, 40, "He does not stop talking");
            }

            state = "quiet";
            await Seconds(1);
        }

        GetTree().ProcessFrame -= Measure;
        foreach (var (what, list) in times)
        {
            list.Sort();
            GD.Print($"{what}: {list.Count} pictures, half of them within {list[list.Count / 2]:F1} ms, 99 of 100 within {list[list.Count * 99 / 100]:F1} ms, the slowest {list[^1]:F1} ms, over 33 ms: {list.Count(ms => ms > 33)}");
        }
    }

    private List<Place> Places() => [.. GetTree().GetNodesInGroup(Place.Group).OfType<Place>()];

    /// <summary>Four times as fast as in the game, with steps of the same length.</summary>
    private static void Hurry() => (Engine.TimeScale, Engine.PhysicsTicksPerSecond, Engine.MaxPhysicsStepsPerFrame) = (4, 240, 64);

    private async Task VisitPlaces()
    {
        Hurry();
        _wander.SetProcess(false);
        bool? arrived = null;
        _gnome.Stopped += isThere => arrived = isThere;
        foreach (var place in Places())
        {
            arrived = null;
            _wander.Visit(place);
            await Until(() => arrived is not null, 60, $"He did not stop on the way to the {place.Title}");
            var off = Flat(_gnome.GlobalPosition, place.GlobalPosition);
            await Seconds(1.5);
            var turn = LookingAway(place.Sight!.GlobalPosition);
            GD.Print($"{place.Title}: arrived {arrived}, {off:F2} from the spot, looks {turn:F0} degrees past it");
            if (arrived != true || off > 0.5f || turn > 25 || _wander.At != place)
            {
                _problems.Add($"The {place.Title} did not work.");
            }
        }

    }

    private async Task TryLimits()
    {
        Hurry();
        _wander.SetProcess(false);
        bool? arrived = null;
        _gnome.Stopped += isThere => arrived = isThere;
        foreach (var (name, point) in new[] { ("into the pond", new Vector3(4.6f, 0, 2.6f)), ("over the fence", new Vector3(15, 0, 0)), ("into the house", new Vector3(-6.6f, 0, -5)), ("where he stands", Vector3.Inf) })
        {
            arrived = null;
            _wander.GoTo(point == Vector3.Inf ? _gnome.GlobalPosition : point);
            await Until(() => arrived is not null, 60, $"He did not stop when sent {name}");
            GD.Print($"{name}: arrived {arrived} at {_gnome.GlobalPosition:F1}");
            if (Mathf.Abs(_gnome.GlobalPosition.X) > 10.8f || Mathf.Abs(_gnome.GlobalPosition.Z) > 8.8f || Mathf.Abs(_gnome.GlobalPosition.Y) > 0.1f)
            {
                _problems.Add($"Sent {name}, he is somewhere he should not be.");
            }
        }

    }

    private async Task UseHands()
    {
        _wander.SetProcess(false);
        await MeasureFeet();
        var (angle, distance) = (_view.Angle, _view.Distance);
        GetViewport().PushInput(new InputEventMouseMotion { ButtonMask = MouseButtonMask.Right, Relative = new Vector2(100, 50) }, inLocalCoords: true);
        GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.WheelUp, Pressed = true }, inLocalCoords: true);
        GD.Print($"camera: from {angle} and {distance:F1} to {_view.Angle} and {_view.Distance:F1}");
        if (!_view.Angle.IsEqualApprox(angle + new Vector2(-30, 15)) || _view.Distance >= distance)
        {
            _problems.Add("The mouse does not move the camera.");
        }

        // A real click on the well, and a new wish on the way.
        Hurry();
        _view.Jump(new(0, 40), 14);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        var well = Places().First(p => p.Title == "well");
        var point2 = GetViewport().GetCamera3D().UnprojectPosition(well.Sight!.GlobalPosition);
        GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = point2, GlobalPosition = point2 }, inLocalCoords: true);
        await Until(() => _wander.At == well, 60, "The click on the well did not bring him there");
        _wander.Visit(Places().First(p => p.Title == "bench"));
        await Seconds(1);
        _wander.Visit(Places().First(p => p.Title == "house"));
        await Until(() => _wander.At?.Title == "house", 60, "A new wish on the way did not work");

    }

    /// <summary>A foot on the ground should stay where it is while the body goes on.</summary>
    private async Task MeasureFeet()
    {
        var skeleton = (Skeleton3D)_gnome.FindChildren("*", nameof(Skeleton3D), owned: false)[0];
        var feet = new[] { skeleton.FindBone("left_foot"), skeleton.FindBone("right_foot") };
        Vector3[] Now() => [.. feet.Select(f => skeleton.GlobalTransform * skeleton.GetBoneGlobalPose(f).Origin)];
        _wander.GoTo(new Vector3(8, 0, -1.6f));
        await Seconds(1.5);
        var direction = (_gnome.Velocity with { Y = 0 }).Normalized();
        var moments = new List<(Vector3 Body, Vector3[] Feet)>();
        for (var until = Time.GetTicksMsec() + 5000; Time.GetTicksMsec() < until;)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            moments.Add((_gnome.GlobalPosition, Now()));
        }

        // Each time that a foot is down, from the first to the last moment.
        var (slid, walked, steps) = (0f, 0f, 0);
        for (var foot = 0; foot < 2; foot++)
        {
            var lowest = moments.Min(m => m.Feet[foot].Y);
            for (var i = 0; i < moments.Count; i++)
            {
                var first = i;
                while (i < moments.Count && moments[i].Feet[foot].Y < lowest + 0.015f)
                {
                    i++;
                }

                if (i - first >= 5)
                {
                    slid += (moments[i - 1].Feet[foot] - moments[first].Feet[foot]).Dot(direction);
                    walked += (moments[i - 1].Body - moments[first].Body).Dot(direction);
                    steps++;
                }
            }
        }

        var share = slid / Mathf.Max(walked, 0.01f);
        GD.Print($"feet: in {steps} steps, a foot on the ground moves {share:P0} of what the body does");
        if (steps < 4 || Mathf.Abs(share) > 0.35f)
        {
            _problems.Add("The feet slide over the ground.");
        }
    }

    private async Task MeasureSpeed()
    {
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        _view.Jump(new(20, 30), 20);
        await Seconds(1);
        var (from, frames, slowest) = (Time.GetTicksUsec(), 0, 0.0);
        while (Time.GetTicksUsec() - from < 4_000_000)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            frames++;
            slowest = Math.Max(slowest, GetProcessDeltaTime());
        }

        GD.Print($"speed: {frames / 4} pictures per second at {GetViewport().GetVisibleRect().Size}, the slowest took {slowest * 1000:F1} ms, graphics memory {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed) / 1048576} MB");
    }

    /// <summary>Left alone, he finds something to do.</summary>
    private async Task LeaveAlone()
    {
        Hurry();
        var seen = new HashSet<string>();
        await Until(() => (_wander.At is { } at && seen.Add(at.Title) && false) || seen.Count >= 3, 150, "Left alone, he did not walk around");
        GD.Print("by himself: " + string.Join(", ", seen));
    }

    private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();

    /// <summary>In degrees, between where his face points and where the thing is, seen from above.</summary>
    private float LookingAway(Vector3 thing) => LookingAway(_gnome, thing);

    private static float LookingAway(Gnome gnome, Vector3 thing)
    {
        var head = gnome.HeadPlace;
        var wanted = thing - head.Origin;
        return Mathf.Abs(Mathf.RadToDeg(new Vector2(head.Basis.X.X, head.Basis.X.Z).AngleTo(new Vector2(wanted.X, wanted.Z))));
    }

    private Task Photo(string name, Vector2 angle, float distance)
    {
        _view.Jump(angle, distance);
        return Photo(name);
    }

    private async Task Photo(string name)
    {
        for (var i = 0; i < 3; i++)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        }

        GetViewport().GetTexture().GetImage().SavePng(_folder.PathJoin(name + ".png"));
    }

    private SignalAwaiter Seconds(double seconds) => ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);

    private async Task<bool> Until(Func<bool> isIt, double seconds, string problem)
    {
        for (var left = seconds; left > 0; left -= GetProcessDeltaTime())
        {
            if (isIt())
            {
                return true;
            }

            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        _problems.Add($"{problem} within {seconds} s.");
        return false;
    }
}
