using System.Collections.Concurrent;
using System.Text.Json;
using System.Threading.Channels;
using Godot;
using Sarunio.Bridge;

namespace GnomeGarden;

/// <summary>Starts Sarunio, and carries messages between it and the main thread of the game.</summary>
[GlobalClass]
public partial class SarunioLink : Node
{
    private const string Settings = "res://sarunio.cfg";

    private readonly ConcurrentQueue<(int Attempt, HostMessage Message)> _news = new();
    private Channel<GameMessage> _wishes = Channel.CreateUnbounded<GameMessage>();
    private CancellationTokenSource? _stop;
    private int _attempt;

    /// <summary>What Sarunio says, on the main thread.</summary>
    public event Action<HostMessage>? Said;

    /// <summary>How to get a connection, and what has to be disposed of after it. Tests put their own here.</summary>
    public Func<CancellationToken, Task<(BridgeConnection Connection, IAsyncDisposable Owner)>> OpenConnection { get; set; } = StartHostAsync;

    /// <summary>Somebody takes the messages, or will as soon as Sarunio is there.</summary>
    public bool IsOpen => _stop is not null;

    /// <summary>Starts Sarunio, anew when it was there before. It loads nothing before <see cref="Start"/>.</summary>
    public void Begin()
    {
        End();
        _stop = new CancellationTokenSource();
        _wishes = Channel.CreateUnbounded<GameMessage>();
        var (attempt, wishes, ct) = (_attempt, _wishes.Reader, _stop.Token);
        _ = Task.Run(() => RunAsync(attempt, wishes, ct), CancellationToken.None);
    }

    /// <summary>Begins a conversation with this character, which ends the one before.</summary>
    public void Start(string character) => Send(new Start(character, BridgeConnection.Version, Setting("answers", "short") == "short"));

    /// <summary>Says something to Sarunio. Nothing happens when there is no conversation.</summary>
    public void Send(GameMessage message) => _wishes.Writer.TryWrite(message);

    public override void _Process(double delta)
    {
        while (_news.TryDequeue(out var news))
        {
            // What an earlier conversation still had to say is of no interest.
            if (news.Attempt == _attempt)
            {
                Said?.Invoke(news.Message);
            }
        }
    }

    /// <summary>Sarunio ends by itself when the connection is gone.</summary>
    public override void _ExitTree() => End();

    private void End()
    {
        _attempt++;
        _stop?.Cancel();
        _stop = null;
    }

    private async Task RunAsync(int attempt, ChannelReader<GameMessage> wishes, CancellationToken ct)
    {
        void Tell(HostMessage message) => _news.Enqueue((attempt, message));
        try
        {
            var (connection, owner) = await OpenConnection(ct).ConfigureAwait(false);
            await using var _ = owner.ConfigureAwait(false);
            var sending = SendAsync(connection, wishes, ct);
            HostMessage? last = null;
            while (await connection.ReadFromHostAsync(ct).ConfigureAwait(false) is { } message)
            {
                last = message;
                Tell(message);
            }

            if (last is not Problem)
            {
                Tell(new Problem("Sarunio has ended unexpectedly."));
            }
        }
        catch (OperationCanceledException)
        {
            // The game ends, or begins anew.
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            Tell(new Problem(e is JsonException ? "Sarunio said something that this game does not understand. They may not belong together." : e.Message));
        }
    }

    private static async Task SendAsync(BridgeConnection connection, ChannelReader<GameMessage> wishes, CancellationToken ct)
    {
        try
        {
            await foreach (var wish in wishes.ReadAllAsync(ct).ConfigureAwait(false))
            {
                await connection.SendAsync(wish, ct).ConfigureAwait(false);
            }
        }
        catch (Exception e) when (e is IOException or OperationCanceledException or ObjectDisposedException)
        {
            // Whoever reads notices it too, and says so.
        }
    }

    private static async Task<(BridgeConnection Connection, IAsyncDisposable Owner)> StartHostAsync(CancellationToken ct)
    {
        var path = Path.GetFullPath(Setting("host", HostProcess.FileName), ProjectSettings.GlobalizePath("res://"));
        if (!File.Exists(path))
        {
            throw new IOException($"Sarunio is not where the game looks for it: {path}. Build it, or change the path in sarunio.cfg.");
        }

        var host = await HostProcess.StartAsync(path, ct).ConfigureAwait(false);
        return (host.Connection, host);
    }

    /// <summary>From the settings of the game, or from its command line, such as --answers=own.</summary>
    private static string Setting(string name, string otherwise)
    {
        if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith($"--{name}=", StringComparison.Ordinal)) is { } argument)
        {
            return argument[(name.Length + 3)..];
        }

        using var file = new ConfigFile();
        return file.Load(Settings) == Error.Ok ? file.GetValue("sarunio", name, otherwise).AsString() : otherwise;
    }
}
