using Godot;
using Sarunio.Bridge;

namespace GnomeGarden;

public partial class Check
{
    /// <summary>Two who live in the garden: how they get along, and how the player turns from one to the other.</summary>
    /// <remarks>With a window it also takes pictures.</remarks>
    private async Task MeetOthers()
    {
        var (gnorbert, alwin) = (_somebody, _somebody.Next);
        Expect((gnorbert.Id, gnorbert.Title, alwin.Id, alwin.Title, alwin.Next) == ("gnorbert", "Gnorbert", "alwin", "Alwin", gnorbert), "Somebody else lives in the garden.");
        Expect(_garden.With == gnorbert && gnorbert.Gnome.IsInView && !alwin.Gnome.IsInView, "The player is not with the first one.");
        if (HasWindow)
        {
            await PhotographBoth(gnorbert, alwin);
        }

        Hurry();
        await ShareTheGarden(gnorbert, alwin);
        await TurnToEachOther(gnorbert, alwin);

        // The next part is about Gnorbert again.
        gnorbert.Wander.SetProcess(true);
        (Engine.TimeScale, Engine.PhysicsTicksPerSecond) = (1, 60);
    }

    private static bool HasWindow => DisplayServer.GetName() != "headless";

    private async Task PhotographBoth(Inhabitant gnorbert, Inhabitant alwin)
    {
        await Photo("others-start", _view.Angle, _view.Distance);
        gnorbert.Wander.SetProcess(false);
        var bench = Places().First(p => p.Title == "bench");
        foreach (var one in new[] { gnorbert, alwin })
        {
            one.Gnome.GlobalPosition = bench.GlobalPosition + new Vector3(one == alwin ? 1.5f : -1.5f, 0, -1.5f);
            one.Wander.Visit(bench);
        }

        await Until(() => gnorbert.Wander.At == bench && alwin.Wander.At == bench, 15, "They do not both come to the bench");
        await Seconds(1);
        await Photo("others-bench", new(200, 16), 5);
    }

    private async Task ShareTheGarden(Inhabitant gnorbert, Inhabitant alwin)
    {
        float Apart() => Flat(gnorbert.Gnome.GlobalPosition, alwin.Gnome.GlobalPosition);

        // How close they come to each other until something is so.
        async Task<float> Watch(Func<bool> isIt, double seconds, string problem)
        {
            var closest = float.MaxValue;
            await Until(() => (closest = Mathf.Min(closest, Apart())) < 0 || isIt(), seconds, problem);
            return closest;
        }

        // Each finds something to do by himself.
        gnorbert.Wander.SetProcess(true);
        alwin.Wander.SetProcess(true);
        var seen = new HashSet<(string Who, string Where)>();
        var together = float.MaxValue;
        var walking = await Watch(() =>
        {
            foreach (var one in new[] { gnorbert, alwin })
            {
                if (one.Wander.At is { } at)
                {
                    seen.Add((one.Title, at.Title));
                }
            }

            together = gnorbert.Gnome.IsWalking || alwin.Gnome.IsWalking ? together : Mathf.Min(together, Apart());
            return seen.GroupBy(s => s.Who).Count(g => g.Count() >= 3) == 2;
        }, 150, "They do not both walk around");
        GD.Print($"by themselves: {string.Join(", ", seen.Select(s => $"{s.Who} {s.Where}"))}; {together:F1} apart when both stand, {walking:F1} at the closest");
        Expect(together > 0.6f && walking > 0.4f, "They stand in each other.");

        // Sent to the same place, they stand beside each other and both look at it.
        gnorbert.Wander.SetProcess(false);
        alwin.Wander.SetProcess(false);
        foreach (var place in Places())
        {
            // From a few steps away, one behind the other.
            var back = ((place.GlobalPosition - place.Sight!.GlobalPosition) with { Y = 0 }).Normalized();
            (gnorbert.Gnome.GlobalPosition, alwin.Gnome.GlobalPosition) = (place.GlobalPosition + (back * 1.2f), place.GlobalPosition + (back * 2.2f));
            gnorbert.Wander.Visit(place);
            alwin.Wander.Visit(place);
            await Until(() => gnorbert.Wander.At == place && alwin.Wander.At == place, 60, $"They do not both come to the {place.Title}");
            await Seconds(1.5);
            var turns = new[] { gnorbert, alwin }.Max(o => LookingAway(o.Gnome, place.Sight.GlobalPosition));
            GD.Print($"both at the {place.Title}: {Apart():F2} apart, they look at most {turns:F0} degrees past it");
            Expect(Apart() is > 0.6f and < 2.5f && turns < 25, $"They do not share the {place.Title}.");
        }

        // Towards each other on the same line, and past one who stands on it.
        var (here, there) = (new Vector3(1.5f, 0, -1.8f), new Vector3(8, 0, -1.6f));
        foreach (var alwinWalks in new[] { true, false })
        {
            (gnorbert.Gnome.GlobalPosition, alwin.Gnome.GlobalPosition) = (here, here.Lerp(there, alwinWalks ? 0.8f : 0.5f));
            gnorbert.Wander.GoTo(there);
            if (alwinWalks)
            {
                alwin.Wander.GoTo(here);
            }

            await Seconds(0.2);
            var closest = await Watch(() => !gnorbert.Gnome.IsWalking && !alwin.Gnome.IsWalking, 40, "They block each other");
            GD.Print($"past one who {(alwinWalks ? "walks" : "stands")}: {closest:F2} at the closest, he is {Flat(gnorbert.Gnome.GlobalPosition, there):F2} from where he was sent");
            Expect(closest > 0.45f && Flat(gnorbert.Gnome.GlobalPosition, there) < 0.5f, "They do not pass each other.");
        }

        // He has stopped where the other one is going.
        alwin.Gnome.GlobalPosition = there + new Vector3(-0.5f, 0, 0);
        gnorbert.Wander.GoTo(here);
        await Seconds(1);
        alwin.Gnome.GlobalPosition = here;
        await Until(() => !gnorbert.Gnome.IsWalking, 40, "He does not arrive beside him");
        Expect(Apart() is > 0.6f and < 1.6f, $"He stops {Apart():F2} from somebody who was faster.");
    }

    /// <summary>With a stand-in for Sarunio, which is late with everything.</summary>
    private async Task TurnToEachOther(Inhabitant gnorbert, Inhabitant alwin)
    {
        await using var fake = new FakeSarunio();
        Talk.Link.OpenConnection = fake.ConnectAsync;
        var hint = Talk.GetNode<Label>("Hint");
        var (note, notes) = (Talk.GetNode<Label>("Note"), 0);
        string Called() => string.Join(" ", fake.Heard.OfType<Start>().Select(s => s.Character));

        // Something that counts at any time, so that everything before it has arrived when it has.
        async Task Send(params HostMessage[] messages)
        {
            var last = $"This is note {++notes}.";
            foreach (var message in messages.Append(new Note(last)))
            {
                await fake.Connection.SendAsync(message);
            }

            await Until(() => note.Text == last, 5, "A note does not arrive");
        }

        void Turn()
        {
            Press(Key.Tab, true);
            Press(Key.Tab, false);
        }

        void Click(Inhabitant somebody)
        {
            var on = _view.Camera.UnprojectPosition(somebody.Gnome.GlobalPosition + (Vector3.Up * 0.6f));
            GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = on, GlobalPosition = on }, inLocalCoords: true);
        }

        // What somebody still says and does after the player has turned away from him, and before the next one is ready.
        async Task ComeLate(string who)
        {
            await Send(new StateChanged(TalkState.Speaking), new Words(7, true, "What?", true), new Sentence("Nobody may hear this.", 2, Syllables(1.8), "grumpy"), new Act("jump"), new Act("pond"), new Act("leave"));
            var highest = 0f;
            for (var end = Time.GetTicksMsec() + 300; Time.GetTicksMsec() < end;)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                highest = Mathf.Max(highest, Mathf.Max(gnorbert.Gnome.GlobalPosition.Y, alwin.Gnome.GlobalPosition.Y));
            }

            Expect(!Talk.IsAwake && Talk.State == TalkState.Idle && !Bubble.Visible && Talk.GetNode<Label>("Heard").Text == "", $"The words of {who} count for the next one.");
            Expect(highest < 0.1f && !gnorbert.Gnome.IsWalking && !alwin.Gnome.IsWalking, $"What {who} wanted to do, the next one does.");
        }

        // Before the first one is ready. He gets ready all the same, but it does not count any more.
        (gnorbert.Gnome.GlobalPosition, alwin.Gnome.GlobalPosition) = (new(1, 0, -2), new(3.4f, 0, -2));
        Talk.Begin();
        await Until(() => fake.All is [Start { Character: "gnorbert" }, Abilities, Surroundings], 5, "It does not begin with Gnorbert");
        Turn();
        Expect(_garden.With == alwin && Talk.With == alwin && _view.Followed == alwin.Gnome && alwin.Gnome.IsInView && !gnorbert.Gnome.IsInView, "Tab does not turn to Alwin.");
        await Send(new Loading("Waking up Gnorbert…"));
        Expect(hint.Text.StartsWith("Alwin is next. Waking up Gnorbert…"), $"While Gnorbert is loaded, it says: {hint.Text}");
        await ComeLate("Gnorbert");
        await Send(new Ready("Gnorbert", true));
        await Until(() => Called() == "gnorbert alwin", 5, "It does not ask for Alwin");
        await ComeLate("Gnorbert");
        await Until(() => fake.All is [Start, Abilities, Surroundings, Start { Character: "alwin" }, Abilities { Actions.Count: > 0 }, Surroundings { Text: var told }] && told.Contains(" Gnorbert is right next to you.") != told.Contains(" Gnorbert is a few steps away from you."), 5, "Alwin does not get to know what he can do and sees");
        GD.Print($"Alwin sees: {fake.All.OfType<Surroundings>().Last().Text}");
        await Send(new Ready("Alwin", false));
        GD.Print($"hint: {hint.Text}");
        if (HasWindow)
        {
            await Seconds(6);
            await Photo("others-hint");
        }

        Expect(Talk.IsAwake && hint.Text.Contains("talk with Alwin") && hint.Text.Contains("go to Gnorbert"), $"It does not say whom one talks with: {hint.Text}");
        gnorbert.Gnome.GlobalPosition = Places().First(p => p.Title == "pond").GlobalPosition;
        Expect(alwin.Deeds.Describe().Text.EndsWith(" Gnorbert is at the pond."), $"Alwin does not know where Gnorbert is: {alwin.Deeds.Describe().Text}");

        // Clicks and keys are for him now.
        alwin.Wander.GoTo(new(1.5f, 0, -2.6f));
        Press(Key.Space, true);
        Expect(Talk.IsTogether && alwin.Wander.Waits && !gnorbert.Wander.Waits && !alwin.Gnome.IsWalking, "The talk key is not for Alwin.");
        await Send(new Act("bench"));
        Expect(alwin.Gnome.IsWalking && !gnorbert.Gnome.IsWalking, "Alwin does not do what he is asked for.");

        // A click turns to the other one. The key is still down, and nobody hears about it when it goes up. The errand goes on, without a word about it.
        gnorbert.Gnome.GlobalPosition = alwin.Gnome.GlobalPosition + new Vector3(2, 0, 0.5f);
        _view.Jump(new(0, 40), 14);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        var (from, way) = (_view.GlobalPosition, Flat(_view.GlobalPosition, gnorbert.Gnome.GlobalPosition));
        Click(gnorbert);
        Expect(_garden.With == gnorbert && gnorbert.Gnome.IsInView && !alwin.Gnome.IsInView && !gnorbert.Gnome.IsWalking, "A click does not turn to Gnorbert.");
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Expect(_view.GlobalPosition.DistanceTo(from) < way * 0.5f, "The camera jumps.");
        Press(Key.Space, false);
        await Until(() => Called() == "gnorbert alwin gnorbert", 5, "It does not ask for Gnorbert again");
        Expect(fake.Heard is [Start, Start, PressTalk, Start], "The key belongs to nobody any more, and still counts.");
        await Until(() => Flat(_view.GlobalPosition, gnorbert.Gnome.GlobalPosition) < 0.2f, 5, "The camera does not go over to Gnorbert");
        await Until(() => alwin.Wander.At?.Title == "bench", 60, "Alwin forgets his errand");
        Expect(!fake.All.OfType<Happened>().Any(), "Gnorbert is told that Alwin has arrived.");
        await ComeLate("Alwin");

        // The right one says it, and moves his beard.
        await Send(new Ready("Gnorbert", true), new StateChanged(TalkState.Speaking), new Sentence("My cousin again.", 6, Syllables(5.7), "grumpy"));
        var (loudest, other) = (0f, 0f);
        for (var end = Time.GetTicksMsec() + 500; Time.GetTicksMsec() < end;)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            (loudest, other) = (Mathf.Max(loudest, gnorbert.Gnome.Face.Mouth), Mathf.Max(other, alwin.Gnome.Face.Mouth));
        }

        Expect(Bubble.Words == "My cousin again." && loudest > 0.4f && other < 0.05f && gnorbert.Gnome.Face.Mood == Mood.Angry && alwin.Gnome.Face.Mood == Mood.Calm, "The wrong one talks.");
        await ListenFrom(gnorbert, fake);
        await Send(new Act("follow"));
        Expect(gnorbert.Wander.IsFollowing, "Gnorbert does not follow.");

        // Turned away from in the middle of a sentence, he is silent and follows nobody any more.
        Turn();
        await Seconds(0.4);
        Expect(!Bubble.Visible && gnorbert.Gnome.Face.Mouth < 0.2f && !gnorbert.Wander.IsFollowing && !gnorbert.Wander.Waits && !_view.IsClose, "Gnorbert does not notice that the player has turned away.");
        await ChangeQuickly(fake);

        // What is wrong with one is not wrong with the other.
        await fake.Connection.SendAsync(new Problem("There is no such character."));
        var problem = Talk.GetNode<Control>("Problem");
        await Until(() => problem.Visible, 5, "It does not tell what went wrong");
        Expect(Talk.GetNode<Label>("Problem/Lines/Title").Text.StartsWith(_garden.With.Title), "It does not tell who cannot talk.");
        await using var second = new FakeSarunio();
        Talk.Link.OpenConnection = second.ConnectAsync;
        Turn();
        await Until(() => second.Heard is [Start { Character: var id }] && id == _garden.With.Id && !problem.Visible, 5, "It does not begin again with the other one");
        _garden.TurnTo(gnorbert);
    }

    /// <summary>The voice comes from where he is in the picture.</summary>
    private async Task ListenFrom(Inhabitant somebody, FakeSarunio fake)
    {
        List<VoicePlace> Told() => [.. fake.All.OfType<VoicePlace>()];
        async Task<VoicePlace> Hear(float distance, float right)
        {
            // The camera stays, and he is moved in front of it.
            var camera = _view.Camera.GlobalTransform;
            somebody.Gnome.GlobalPosition = (camera.Origin + (camera.Basis.X * right) - (camera.Basis.Z with { Y = 0 }).Normalized() * distance) with { Y = 0 };
            await Seconds(1.2);
            var place = Told().Last();
            GD.Print($"{distance} in front and {right} to the right: volume {place.Volume:F2}, side {place.Side:F2}");
            return place;
        }

        somebody.Gnome.SetPhysicsProcess(false);
        _view.Jump(new(90, 10), 4);
        _view.SetProcess(false);
        var (middle, right, left) = (await Hear(4, 0), await Hear(3, 3), await Hear(3, -3));
        Expect(middle.Volume > 0.95 && Math.Abs(middle.Side) < 0.1, "In front of the player he is not close and in the middle.");
        Expect(Math.Abs(right.Side - 0.707) < 0.08 && Math.Abs(left.Side + 0.707) < 0.08, "The voice comes from the wrong side.");
        var (near, far, farthest) = (await Hear(7, 0), await Hear(12, 0), await Hear(30, 0));
        Expect(middle.Volume > near.Volume && near.Volume > far.Volume && far.Volume > farthest.Volume && farthest.Volume == 0.25, "The voice does not get quieter with the distance.");

        var before = Told().Count;
        await Seconds(2);
        Expect(Told().Count == before, "It tells where the voice is although nothing changes.");
        var (from, began) = (somebody.Gnome.GlobalPosition, Time.GetTicksMsec());
        while (Time.GetTicksMsec() - began < 1000)
        {
            somebody.Gnome.GlobalPosition = from + (Vector3.Forward * 20 * Mathf.Sin(Time.GetTicksMsec() * 0.01f)) + (Vector3.Left * 20);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        GD.Print($"in a second of moving fast, it tells {Told().Count - before} times where the voice is");
        Expect(Told().Count - before is > 5 and <= 21, "It tells too often or too seldom where the voice is.");
        somebody.Gnome.GlobalPosition = new(1, 0, -2);
        somebody.Gnome.SetPhysicsProcess(true);
        _view.SetProcess(true);
    }

    /// <summary>Ten times one after another, faster than Sarunio can follow, and then once more.</summary>
    private async Task ChangeQuickly(FakeSarunio fake)
    {
        var (isOver, answered) = (false, fake.Heard.OfType<Start>().Count() - 1);
        async Task Answer()
        {
            while (!isOver)
            {
                if (fake.Heard.OfType<Start>().ElementAtOrDefault(answered) is { } start)
                {
                    answered++;
                    await Seconds(0.3);
                    var name = start.Character == "alwin" ? "Alwin" : "Gnorbert";
                    await fake.Connection.SendAsync(new Ready(name, true));
                    await fake.Connection.SendAsync(new StateChanged(TalkState.Speaking));
                    await fake.Connection.SendAsync(new Sentence($"I am {name}.", 30, [], "warm"));
                }

                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }

        void Listen() => Expect(!Bubble.Visible || Bubble.Words == $"I am {_garden.With.Title}.", $"{_garden.With.Title} says: {Bubble.Words}");
        GetTree().ProcessFrame += Listen;
        var answering = Answer();
        foreach (var changes in new[] { 10, 1 })
        {
            var expected = changes % 2 == 0 ? _garden.With : _garden.With.Next;
            for (var i = 0; i < changes; i++)
            {
                Press(Key.Tab, true);
                await Seconds(0.13);
            }

            await Until(() => Talk.IsAwake && Bubble.Words == $"I am {expected.Title}.", 10, $"After {changes} quick changes, {expected.Title} says nothing");
            Expect(_garden.With == expected && fake.Heard.OfType<Start>().Last().Character == expected.Id, $"After {changes} quick changes, Sarunio has somebody else than {expected.Title}.");
            GD.Print($"after {changes} quick changes: {_garden.With.Title}, and Sarunio was asked {fake.Heard.OfType<Start>().Count()} times in all");
        }

        GetTree().ProcessFrame -= Listen;
        isOver = true;
        await answering;
    }
}
