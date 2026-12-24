using System.IO.Pipes;
using Sarunio.Bridge;

namespace GnomeGarden;

/// <summary>Stands in for Sarunio at the other end of a real pipe, without models. A test says what it says.</summary>
public sealed class FakeSarunio : IAsyncDisposable
{
    private readonly NamedPipeServerStream _pipe;
    private readonly string _name = $"garden-check-{Guid.NewGuid():N}";
    private readonly List<GameMessage> _heard = [];

    public FakeSarunio()
    {
        _pipe = new NamedPipeServerStream(_name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 65536, 65536);
        Connection = new BridgeConnection(_pipe);
        _ = Task.Run(ListenAsync);
    }

    public BridgeConnection Connection { get; }

    /// <summary>The game went away.</summary>
    public bool IsLeft { get; private set; }

    /// <summary>What the player does.</summary>
    public IReadOnlyList<GameMessage> Heard => [.. All.Where(m => m is not (Abilities or Surroundings or Happened or VoicePlace))];

    /// <summary>Everything, also what the game tells about its world.</summary>
    public IReadOnlyList<GameMessage> All
    {
        get
        {
            lock (_heard)
            {
                return [.. _heard];
            }
        }
    }

    public async Task<(BridgeConnection, IAsyncDisposable)> ConnectAsync(CancellationToken ct)
    {
        var connection = await BridgeConnection.ConnectAsync(_name, TimeSpan.FromSeconds(5), ct);
        return (connection, connection);
    }

    public ValueTask DisposeAsync() => Connection.DisposeAsync();

    private async Task ListenAsync()
    {
        await _pipe.WaitForConnectionAsync();
        while (await Connection.ReadFromGameAsync() is { } message)
        {
            lock (_heard)
            {
                _heard.Add(message);
            }
        }

        IsLeft = true;
    }
}
