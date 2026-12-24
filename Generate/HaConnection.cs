using System.Diagnostics.CodeAnalysis;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace Generate;

/// <summary>A connection to the Home Assistant websocket API.</summary>
[ExcludeFromCodeCoverage]
public sealed class HaConnection : IAsyncDisposable
{
    private readonly ClientWebSocket _ws = new();
    private int _nextId = 1;

    public static async Task<HaConnection> ConnectAsync(HaSettings settings)
    {
        var connection = new HaConnection();
        var uri = new Uri($"{(settings.Ssl ? "wss" : "ws")}://{settings.Host}:{settings.Port}/api/websocket");
        await connection._ws.ConnectAsync(uri, CancellationToken.None);

        await connection.ReceiveAsync(); // auth_required
        await connection.SendAsync(new Dictionary<string, object?> { ["type"] = "auth", ["access_token"] = settings.Token });
        var auth = await connection.ReceiveAsync();
        if (auth.GetProperty("type").GetString() != "auth_ok")
        {
            throw new InvalidOperationException("Home Assistant refused the token in appsettings.json.");
        }
        return connection;
    }

    /// <summary>Sends a command and returns its result.</summary>
    public async Task<JsonElement> CommandAsync(string type, IReadOnlyDictionary<string, object?>? data = null)
    {
        var id = _nextId++;
        var message = new Dictionary<string, object?> { ["id"] = id, ["type"] = type };
        foreach (var (key, value) in data ?? new Dictionary<string, object?>())
        {
            message[key] = value;
        }
        await SendAsync(message);

        while (true)
        {
            var reply = await ReceiveAsync();
            if (reply.TryGetProperty("id", out var replyId) && replyId.GetInt32() == id)
            {
                if (!reply.GetProperty("success").GetBoolean())
                {
                    throw new InvalidOperationException($"Home Assistant command {type} failed: {reply.GetProperty("error")}");
                }
                return reply.TryGetProperty("result", out var result) ? result : default;
            }
        }
    }

    private Task SendAsync(object message) =>
        _ws.SendAsync(JsonSerializer.SerializeToUtf8Bytes(message), WebSocketMessageType.Text, true, CancellationToken.None);

    private async Task<JsonElement> ReceiveAsync()
    {
        var buffer = new byte[64 * 1024];
        using var stream = new MemoryStream();
        WebSocketReceiveResult result;
        do
        {
            result = await _ws.ReceiveAsync(buffer, CancellationToken.None);
            if (result.MessageType == WebSocketMessageType.Close)
            {
                throw new InvalidOperationException("Home Assistant closed the connection.");
            }
            stream.Write(buffer, 0, result.Count);
        } while (!result.EndOfMessage);
        using var doc = JsonDocument.Parse(Encoding.UTF8.GetString(stream.ToArray()));
        return doc.RootElement.Clone();
    }

    public async ValueTask DisposeAsync()
    {
        if (_ws.State == WebSocketState.Open)
        {
            await _ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "done", CancellationToken.None);
        }
        _ws.Dispose();
    }
}
