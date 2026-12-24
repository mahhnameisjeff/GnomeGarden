using Godot;
using Sarunio.Bridge;

namespace GnomeGarden;

/// <summary>The conversation with the one the player is with: keys, bubbles, and what he does meanwhile.</summary>
[GlobalClass]
public partial class Talk : CanvasLayer
{
    /// <summary>He stays with the player for so long after the last word, and then goes about his day.</summary>
    private const double Attention = 15;

    private const double NoteTime = 9;

    private readonly Ears _ears = new();
    private Bubble _bubble = null!;
    private Label _hint = null!;
    private Label _heard = null!;
    private Label _note = null!;
    private LineEdit _line = null!;
    private Control _problem = null!;
    private Surroundings? _seen;

    /// <summary>Whom Sarunio was asked for, until he is ready.</summary>
    private Inhabitant? _called;

    /// <summary>What there is to wait for.</summary>
    private string _loading = "";
    private double _quietFor;
    private double _noteFor;
    private bool _isReady;
    private bool _isPressed;

    [Export]
    public View View { get; set; } = null!;

    /// <summary>Begins as soon as the garden is there. Off for tests that need no conversation.</summary>
    [Export]
    public bool StartsByItself { get; set; } = true;

    public SarunioLink Link { get; private set; } = null!;

    /// <summary>Whom the player is with.</summary>
    public Inhabitant With { get; private set; } = null!;

    /// <summary>The player writes something.</summary>
    public bool IsWriting => _line.Visible;

    /// <summary>The player can talk with him.</summary>
    public bool IsAwake => _isReady;

    /// <summary>He says the first words, because nobody has said anything yet.</summary>
    public bool HasBegun { get; private set; }

    public TalkState State { get; private set; }

    /// <summary>He is with the player instead of going about his day.</summary>
    public bool IsTogether { get; private set; }

    private Gnome Gnome => With.Gnome;

    private Wander Wander => With.Wander;

    private Deeds Deeds => With.Deeds;

    public override void _Ready()
    {
        (_bubble, _hint, _heard, _note) = (GetNode<Bubble>("Bubble"), GetNode<Label>("Hint"), GetNode<Label>("Heard"), GetNode<Label>("Note"));
        (_line, _problem, Link) = (GetNode<LineEdit>("Line"), GetNode<Control>("Problem"), GetNode<SarunioLink>("Link"));
        (_line.Visible, _problem.Visible, _heard.Text, _note.Text) = (false, false, "", "");
        _line.TextSubmitted += Say;
        _line.FocusExited += () => _line.Visible = false;
        GetNode<Button>("Problem/Lines/Again").Pressed += Begin;
        Link.Said += Hear;
    }

    /// <summary>The player turns to somebody: from now on the words, the keys and the bubble are his.</summary>
    public void TurnTo(Inhabitant somebody)
    {
        if (With is not null)
        {
            LetGo();
        }

        With = somebody;
        Gnome.Stopped += Settle;
        Deeds.Happened += Report;
        _line.PlaceholderText = $"Write to {With.Title}, then press Enter";
        if (_problem.Visible)
        {
            // What went wrong can be his alone, for example that he is not in Sarunio.
            Begin();
        }
        else if (Link.IsOpen)
        {
            Call();
        }
    }

    /// <summary>He falls silent in the middle of a word, and goes about his day, unless he was told to wait or is on an errand.</summary>
    private void LetGo()
    {
        Gnome.Stopped -= Settle;
        Deeds.Happened -= Report;
        (_isPressed, _isReady, HasBegun) = (false, false, false);
        _line.ReleaseFocus();
        _bubble.Clear();
        Follow(TalkState.Idle);
        Part();
        if (Wander.IsFollowing)
        {
            Wander.GoAbout();
        }
    }

    /// <summary>
    /// Asks Sarunio for him. Only one after another: when somebody is ready, Sarunio does not say after which <see cref="Start"/>. So whoever
    /// is still being waited for gets ready first, even when the player has turned away from him already.
    /// </summary>
    private void Call()
    {
        _isReady = false;
        _loading = $"Waking {With.Title} up.";
        if (_called is null)
        {
            _called = With;
            Link.Start(With.Id);
            Link.Send(Deeds.List());
            _seen = null;
            Look();
        }

        ShowHint();
    }

    private void Settle(bool hasArrived)
    {
        if (IsTogether && Wander.At is null)
        {
            Turn();
        }
    }

    private void Report(Happened what)
    {
        if (_isReady)
        {
            Look();
            Link.Send(what);
        }
    }

    /// <summary>Tells him what is around him, when that has changed.</summary>
    private void Look()
    {
        if (Deeds.Describe() is var now && now != _seen)
        {
            _seen = now;
            Link.Send(now);
        }
    }

    /// <summary>The player says something: he has to know where they both are.</summary>
    private void Tell(GameMessage words)
    {
        Deeds.Remember();
        Look();
        Link.Send(words);
    }

    /// <summary>The game goes first, so Sarunio fits its models into the graphics memory that is left.</summary>
    public void Begin()
    {
        (_problem.Visible, _called) = (false, null);
        Link.Begin();
        Call();
    }

    private void ShowHint() => _hint.Text = State switch
    {
        _ when !_isReady => $"{_loading}  You can look around already.",
        TalkState.Listening => $"{With.Title} listens. Let go of Space when you have said it.",
        TalkState.Thinking or TalkState.Speaking => "Hold Space or press Esc: interrupt him",
        _ => $"Hold Space: talk with {With.Title}    Enter: write    Click: send him there{(With.Next == With ? "" : $"    Tab or click on him: go to {With.Next.Title}")}    Right mouse button: look around",
    };

    public override void _Process(double delta)
    {
        _bubble.Head = Gnome.AboveHead;
        if (_isReady && _ears.Listen(View.Camera, Gnome.HeadPlace.Origin) is { } place)
        {
            Link.Send(place);
        }

        if ((_noteFor -= delta) <= 0)
        {
            _note.Text = "";
        }

        if (State != TalkState.Idle || _line.Visible)
        {
            _quietFor = 0;
        }
        else if ((_quietFor += delta) > Attention && IsTogether)
        {
            Part();
        }
    }

    public override void _Notification(int what)
    {
        // Nobody hears about the key when it goes up over another window.
        if (what == NotificationApplicationFocusOut)
        {
            Release();
        }
    }

    public override void _UnhandledKeyInput(InputEvent input)
    {
        if (input is not InputEventKey key || !_isReady)
        {
            return;
        }

        switch (key.Keycode)
        {
            case Key.Space when key.Pressed && !key.Echo:
                (_isPressed, _heard.Text) = (true, "");
                Link.Send(new PressTalk());
                Meet();
                break;

            case Key.Space when !key.Pressed:
                Release();
                break;

            case Key.Enter or Key.KpEnter when key.Pressed && !key.Echo:
                (_line.Text, _line.Visible) = ("", true);
                _line.GrabFocus();
                Meet();
                break;

            case Key.Escape when key.Pressed && State is TalkState.Thinking or TalkState.Speaking:
                Link.Send(new Interrupt());
                break;

            default:
                return;
        }

        GetViewport().SetInputAsHandled();
    }

    /// <summary>While the player writes, only this key means something else.</summary>
    public override void _Input(InputEvent input)
    {
        if (_line.Visible && input is InputEventKey { Pressed: true, Keycode: Key.Escape })
        {
            _line.ReleaseFocus();
            GetViewport().SetInputAsHandled();
        }
    }

    private void Release()
    {
        if (_isPressed)
        {
            _isPressed = false;
            Tell(new ReleaseTalk());
        }
    }

    private void Say(string text)
    {
        _line.ReleaseFocus();
        if (!string.IsNullOrWhiteSpace(text))
        {
            Tell(new Say(text.Trim()));
        }
    }

    private void Hear(HostMessage message)
    {
        // Until he is ready, everything else belongs to the one before.
        if (!_isReady && message is not (Loading or Ready _ or Note or Problem))
        {
            return;
        }

        switch (message)
        {
            case Loading loading:
                _loading = _called == With ? loading.Text : $"{With.Title} is next. {loading.Text}";
                ShowHint();
                break;

            case Ready _ when (_called ?? With) != With:
                // The player has turned to somebody else meanwhile.
                _called = null;
                Call();
                break;

            case Ready ready:
                (_called, _isReady, HasBegun) = (null, true, ready.SpeaksFirst);
                _ears.Forget();
                ShowHint();
                if (ready.SpeaksFirst)
                {
                    Meet();
                }

                break;

            case StateChanged { State: var state }:
                Follow(state);
                break;

            case Words { IsPlayer: true } words:
                _heard.Text = $"You: {words.Text}";
                break;

            case WordsRemoved:
                _bubble.Clear();
                break;

            case Sentence sentence:
                Speak(sentence);
                break;

            case Act act:
                Deeds.Do(act.Action);
                break;

            case Note note:
                (_note.Text, _noteFor) = (note.Text, NoteTime);
                break;

            case Problem problem:
                Follow(TalkState.Idle);
                Part();
                (_isReady, _isPressed, _problem.Visible, _hint.Text) = (false, false, true, "");
                GetNode<Label>("Problem/Lines/Title").Text = $"{With.Title} cannot talk right now";
                GetNode<Label>("Problem/Lines/Text").Text = problem.Text;
                break;
        }
    }

    private void Follow(TalkState state)
    {
        State = state;
        ShowHint();
        Gnome.Face.Bearing = state switch
        {
            TalkState.Listening or TalkState.Transcribing => Bearing.Listening,
            TalkState.Thinking => Bearing.Thinking,
            _ => Bearing.Normal,
        };
        switch (state)
        {
            case TalkState.Listening:
                _bubble.Clear();
                Gnome.Face.StopTalking();
                break;

            case TalkState.Transcribing or TalkState.Thinking:
                _bubble.Think();
                Gnome.Face.StopTalking();
                Turn();
                break;

            case TalkState.Idle:
                _bubble.Finish();
                Gnome.Face.StopTalking();
                if (Deeds.IsLeaving)
                {
                    Deeds.IsLeaving = false;
                    Part();
                    Wander.GoAbout();
                }

                break;
        }
    }

    private void Speak(Sentence sentence)
    {
        Turn();
        _bubble.Say(sentence.Text, sentence.Seconds);

        // While somebody else tells what happens, his mouth stays closed.
        Gnome.Face.Say(sentence.IsNarration ? [] : sentence.Loudness, Sentence.LoudnessPerSecond, sentence.Seconds, sentence.Mood is null ? Gnome.Face.Mood : Moods.Of(sentence.Mood));
    }

    /// <summary>Whoever talks to him has his attention: he stops and turns around, unless he does what he was asked for.</summary>
    private void Meet()
    {
        if (!Wander.IsBusy)
        {
            Gnome.Stop();
        }

        Turn();
    }

    /// <summary>He looks at the player, unless he was sent somewhere meanwhile. Then he talks on the way.</summary>
    private void Turn()
    {
        (IsTogether, Wander.Waits, View.IsClose, _quietFor) = (true, true, true, 0);
        if (!Gnome.IsWalking)
        {
            Gnome.Watch(View.Camera, fully: true);
        }
    }

    private void Part()
    {
        (IsTogether, Wander.Waits, View.IsClose, _heard.Text) = (false, false, false, "");
        Gnome.Face.CalmDown();
        if (!Gnome.IsWalking)
        {
            Gnome.Watch(null);
        }
    }
}
