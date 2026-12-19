using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using System.Text.Json.Nodes;

namespace ServiceA.Services;

public static class OpenApiExamples
{
    public static Task Transform(
        OpenApiOperation operation,
        OpenApiOperationTransformerContext context,
        CancellationToken cancellationToken)
    {
        string path = context.Description.RelativePath?
            .TrimStart('/')
            .ToLowerInvariant() ?? "";

        string method = context.Description.HttpMethod?
            .ToUpperInvariant() ?? "";

        // Request examples
        string? requestExample = GetRequestExample(path, method);

        if (requestExample != null &&
            operation.RequestBody is OpenApiRequestBody requestBody)
        {
            foreach (var content in requestBody.Content.Values)
            {
                if (content is OpenApiMediaType mediaType)
                {
                    mediaType.Example = JsonNode.Parse(requestExample);
                }
            }
        }

        // Response examples
        string? responseExample = GetResponseExample(path, method);

        if (responseExample != null)
        {
            if (path == "api/transactions" && method == "POST")
            {
                operation.Responses.Remove("200");

                operation.Responses["201"] = new OpenApiResponse
                {
                    Description = "Created",
                    Content = new Dictionary<string, IOpenApiMediaType>
                    {
                        ["application/json"] = new OpenApiMediaType
                        {
                            Example = JsonNode.Parse(responseExample)
                        }
                    }
                };
            }
            else
            {
                SetResponseExample(
                    operation,
                    "200",
                    responseExample);
            }
        }

        return Task.CompletedTask;
    }

    private static string? GetRequestExample(string path, string method)
    {
        if (path == "api/auth/login" && method == "POST")
        {
            return """
            {
              "username": "admin",
              "password": "admin123"
            }
            """;
        }

        if (path == "api/inventory/reserve" && method == "POST")
        {
            return """
            {
              "transactionId": "TX-EXAMPLE-001",
              "resourceId": "4247-R1",
              "quantity": 5
            }
            """;
        }

        if (path == "api/inventory/adjust" && method == "PUT")
        {
            return """
            {
              "transactionId": "TX-EXAMPLE-001",
              "resourceId": "4247-R1",
              "quantity": 3
            }
            """;
        }

        if (path == "api/transactions" && method == "POST")
        {
            return """
            {
              "transactionId": "TX-EXAMPLE-002",
              "resourceId": "4247-R1",
              "quantity": 5
            }
            """;
        }

        if (path == "api/transactions/{transactionid}" && method == "PUT")
        {
            return """
            {
              "transactionId": "TX-EXAMPLE-002",
              "resourceId": "4247-R1",
              "quantity": 3
            }
            """;
        }

        return null;
    }

    private static string? GetResponseExample(string path, string method)
    {
        if (path == "api/auth/login" && method == "POST")
        {
            return """
            {
              "token": "<JWT token generated at login>",
              "username": "admin",
              "role": "Admin",
              "expiresInMinutes": 60
            }
            """;
        }

        if (path == "api/inventory/{resourceid}" && method == "GET")
        {
            return """
            {
              "resourceId": "4247-R1",
              "capacity": 4267,
              "remaining": 4262
            }
            """;
        }

        if (path.StartsWith("api/inventory/") &&
            (method == "POST" || method == "PUT" || method == "DELETE"))
        {
            return """
            {
              "success": true,
              "message": "Operation completed successfully",
              "remaining": 4262
            }
            """;
        }

        if (path == "api/transactions" && method == "POST")
        {
            return """
            {
              "transactionId": "TX-EXAMPLE-002",
              "resourceId": "4247-R1",
              "quantity": 5,
              "status": "Active",
              "createdAt": "2026-12-19T12:00:00Z",
              "updatedAt": "2026-12-19T12:00:00Z"
            }
            """;
        }

        if (path == "api/transactions" && method == "GET")
        {
            return """
            [
              {
                "transactionId": "TX-EXAMPLE-002",
                "resourceId": "4247-R1",
                "quantity": 5,
                "status": "Active",
                "createdAt": "2026-12-19T12:00:00Z",
                "updatedAt": "2026-12-19T12:00:00Z"
              }
            ]
            """;
        }

        if (path == "api/transactions/{transactionid}" &&
            (method == "GET" || method == "PUT" || method == "DELETE"))
        {
            return """
            {
              "transactionId": "TX-EXAMPLE-002",
              "resourceId": "4247-R1",
              "quantity": 5,
              "status": "Active",
              "createdAt": "2026-12-19T12:00:00Z",
              "updatedAt": "2026-12-19T12:00:00Z"
            }
            """;
        }

        return null;
    }

    private static void SetResponseExample(
        OpenApiOperation operation,
        string statusCode,
        string example)
    {
        if (!operation.Responses.TryGetValue(statusCode, out var response))
        {
            return;
        }

        if (response is not OpenApiResponse concreteResponse)
        {
            return;
        }

        concreteResponse.Content ??=
            new Dictionary<string, IOpenApiMediaType>();

        if (!concreteResponse.Content.TryGetValue(
            "application/json", out var mediaType) ||
            mediaType is not OpenApiMediaType concreteMediaType)
        {
            concreteMediaType = new OpenApiMediaType();

            concreteResponse.Content["application/json"] =
                concreteMediaType;
        }

        concreteMediaType.Example = JsonNode.Parse(example);
    }
}