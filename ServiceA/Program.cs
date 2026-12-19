
using ServiceA.Data;
using ServiceB;
using Microsoft.Extensions.DependencyInjection;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using SoapCore;
using ServiceA.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Grpc.Core;

var builder = WebApplication.CreateBuilder(args);

var jwtSettings = builder.Configuration.GetSection("Jwt");

var jwtKey = jwtSettings["Key"]
    ?? throw new InvalidOperationException("JWT Key is missing.");

var jwtIssuer = jwtSettings["Issuer"]
    ?? throw new InvalidOperationException("JWT Issuer is missing.");

var jwtAudience = jwtSettings["Audience"]
    ?? throw new InvalidOperationException("JWT Audience is missing.");

builder.Services.AddControllers();

builder.Services.AddSoapCore();
builder.Services.AddSingleton<AvailabilitySoapService>();
builder.Services.AddSingleton<TransactionStore>();
builder.Services.AddSingleton<ServiceA.Data.WebSocketManager>();

var inventoryAddress = builder.Configuration["InventoryGrpc:Address"]
    ?? "https://localhost:7091";

builder.Services.AddGrpcClient<InventoryService.InventoryServiceClient>(options =>
{
    options.Address = new Uri(inventoryAddress);
});

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,

            ValidateAudience = true,
            ValidAudience = jwtAudience,

            ValidateLifetime = true,

            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwtKey)),

            ClockSkew = TimeSpan.Zero
        };

        // Read JWT from query string for WebSocket connections
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var token = context.Request.Query["access_token"];

                if (!string.IsNullOrEmpty(token) &&
                    context.HttpContext.Request.Path.StartsWithSegments("/ws"))
                {
                    context.Token = token;
                }

                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization();

// OpenAPI with request and response examples
builder.Services.AddOpenApi(options =>
{
    options.AddOperationTransformer(OpenApiExamples.Transform);
});

var app = builder.Build();

// OpenAPI is available in all environments
app.MapOpenApi();

app.UseWebSockets();

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.UseEndpoints(endpoints =>
{
    endpoints.UseSoapEndpoint<AvailabilitySoapService>(
        "/AvailabilityService.asmx",
        new SoapEncoderOptions(),
        SoapSerializer.XmlSerializer
    );
});

// WebSocket Endpoint
app.Map("/ws", async context =>
{
    if (!context.User.Identity?.IsAuthenticated ?? true)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return;
    }

    if (!context.WebSockets.IsWebSocketRequest)
    {
        context.Response.StatusCode = 400;
        return;
    }

    var manager = context.RequestServices
        .GetRequiredService<ServiceA.Data.WebSocketManager>();

    using var socket = await context.WebSockets.AcceptWebSocketAsync();

    var buffer = new byte[4096];

    try
    {
        while (socket.State == WebSocketState.Open)
        {
            var result = await socket.ReceiveAsync(
                new ArraySegment<byte>(buffer),
                CancellationToken.None
            );

            if (result.MessageType == WebSocketMessageType.Close)
                break;

            if (result.MessageType != WebSocketMessageType.Text)
                continue;

            string message = Encoding.UTF8.GetString(
                buffer,
                0,
                result.Count
            );

            try
            {
                using var document = JsonDocument.Parse(message);

                var root = document.RootElement;

                if (!root.TryGetProperty("action", out var actionProperty) ||
                    !root.TryGetProperty("resourceId", out var resourceProperty))
                {
                    await SendError(socket, "Missing action or resourceId");
                    continue;
                }

                string? action = actionProperty.GetString();
                string? resourceId = resourceProperty.GetString();

                if (action == "subscribe" &&
                    !string.IsNullOrWhiteSpace(resourceId))
                {
                    try
                    {
                        var inventoryClient = context.RequestServices
                            .GetRequiredService<InventoryService.InventoryServiceClient>();

                        await inventoryClient.GetAvailabilityAsync(
                            new AvailabilityRequest { ResourceId = resourceId });

                        manager.Subscribe(resourceId, socket);

                        var response = JsonSerializer.Serialize(new
                        {
                            type = "subscribed",
                            resourceId = resourceId,
                            message = "Subscription successful"
                        });

                        byte[] responseBytes = Encoding.UTF8.GetBytes(response);

                        await socket.SendAsync(
                            new ArraySegment<byte>(responseBytes),
                            WebSocketMessageType.Text,
                            true,
                            CancellationToken.None
                        );
                    }
                    catch (RpcException ex) when (ex.StatusCode == Grpc.Core.StatusCode.NotFound)
                    {
                        await SendError(socket, "Resource not found");
                    }
                    catch (RpcException)
                    {
                        await SendError(socket, "Inventory service unavailable");
                    }
                }
                else
                {
                    await SendError(socket, "Invalid action or resourceId");
                }
            }
            catch (JsonException)
            {
                await SendError(socket, "Invalid JSON message");
            }
        }
    }
    finally
    {
        manager.Remove(socket);

        if (socket.State == WebSocketState.Open ||
            socket.State == WebSocketState.CloseReceived)
        {
            await socket.CloseAsync(
                WebSocketCloseStatus.NormalClosure,
                "Connection closed",
                CancellationToken.None
            );
        }
    }
});

app.MapControllers();

app.Run();

static async Task SendError(WebSocket socket, string message)
{
    var error = JsonSerializer.Serialize(new
    {
        type = "error",
        message = message
    });

    byte[] bytes = Encoding.UTF8.GetBytes(error);

    await socket.SendAsync(
        new ArraySegment<byte>(bytes),
        WebSocketMessageType.Text,
        true,
        CancellationToken.None
    );
}
