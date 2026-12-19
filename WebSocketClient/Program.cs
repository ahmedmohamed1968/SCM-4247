
using System.Net.WebSockets;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

const string baseUrl = "http://localhost:5098";
const string resourceId = "4247-R1";

using var httpClient = new HttpClient();

Console.WriteLine("=== SCM-4247 WebSocket Client ===");

// 1. Login and get JWT
var loginResponse = await httpClient.PostAsJsonAsync(
    $"{baseUrl}/api/auth/login",
    new { username = "admin", password = "admin123" }
);

if (!loginResponse.IsSuccessStatusCode)
{
    Console.WriteLine($"Login failed: {loginResponse.StatusCode}");
    return;
}

var loginJson = await loginResponse.Content.ReadAsStringAsync();

using var loginDocument = JsonDocument.Parse(loginJson);

var token = loginDocument.RootElement
    .GetProperty("token")
    .GetString();

if (string.IsNullOrWhiteSpace(token))
{
    Console.WriteLine("Could not retrieve JWT.");
    return;
}

Console.WriteLine("Login successful.");

// 2. Connect using JWT
using var socket = new ClientWebSocket();

var wsUri = new Uri(
    $"ws://localhost:5098/ws?access_token={Uri.EscapeDataString(token)}"
);

try
{
    await socket.ConnectAsync(wsUri, CancellationToken.None);
    Console.WriteLine("WebSocket connected.");

    // 3. Subscribe to resource
    var subscribeMessage = JsonSerializer.Serialize(new
    {
        action = "subscribe",
        resourceId = resourceId
    });

    var messageBytes = Encoding.UTF8.GetBytes(subscribeMessage);

    await socket.SendAsync(
        new ArraySegment<byte>(messageBytes),
        WebSocketMessageType.Text,
        true,
        CancellationToken.None
    );

    Console.WriteLine($"Subscribed to {resourceId}.");
    Console.WriteLine("Waiting for notifications. Press Ctrl+C to stop.");

    // 4. Keep receiving messages
    var buffer = new byte[4096];

    while (socket.State == WebSocketState.Open)
    {
        using var messageStream = new MemoryStream();

        WebSocketReceiveResult result;

        do
        {
            result = await socket.ReceiveAsync(
                new ArraySegment<byte>(buffer),
                CancellationToken.None
            );

            if (result.MessageType == WebSocketMessageType.Close)
            {
                Console.WriteLine("Server closed the connection.");
                break;
            }

            messageStream.Write(buffer, 0, result.Count);

        } while (!result.EndOfMessage);

        if (result.MessageType == WebSocketMessageType.Close)
            break;

        var receivedMessage = Encoding.UTF8.GetString(
            messageStream.ToArray()
        );

        Console.WriteLine($"\nReceived: {receivedMessage}");
    }
}
catch (Exception ex)
{
    Console.WriteLine($"WebSocket error: {ex.Message}");
}
finally
{
    if (socket.State == WebSocketState.Open)
    {
        await socket.CloseAsync(
            WebSocketCloseStatus.NormalClosure,
            "Client stopped",
            CancellationToken.None
        );
    }
}

