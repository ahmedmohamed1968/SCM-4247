
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace ServiceA.Data;

public class WebSocketManager
{
    private readonly ConcurrentDictionary<string, List<WebSocket>> _subscribers = new();

    public void Subscribe(string resourceId, WebSocket socket)
    {
        var sockets = _subscribers.GetOrAdd(
            resourceId,
            _ => new List<WebSocket>()
        );

        lock (sockets)
        {
            sockets.Add(socket);
        }
    }

    public async Task NotifyAsync(string resourceId, object message)
    {
        if (!_subscribers.TryGetValue(resourceId, out var sockets))
            return;

        string json = JsonSerializer.Serialize(message);
        byte[] bytes = Encoding.UTF8.GetBytes(json);

        List<WebSocket> activeSockets;

        lock (sockets)
        {
            sockets.RemoveAll(socket =>
                socket.State != WebSocketState.Open);

            activeSockets = sockets.ToList();
        }

        foreach (var socket in activeSockets)
        {
            if (socket.State == WebSocketState.Open)
            {
                await socket.SendAsync(
                    new ArraySegment<byte>(bytes),
                    WebSocketMessageType.Text,
                    true,
                    CancellationToken.None
                );
            }
        }
    }

    public void Remove(WebSocket socket)
    {
        foreach (var entry in _subscribers)
        {
            lock (entry.Value)
            {
                entry.Value.Remove(socket);
            }
        }
    }
}
