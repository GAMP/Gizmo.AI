using System.ClientModel;
using System.ClientModel.Primitives;
using Gizmo.Extensibility.Abstractions;
using Gizmo.Server.Extensibility;
using Microsoft.Extensions.AI;
using OpenAI;

namespace Gizmo.AI;

internal static class OpenAiCompatibleChatClient
{
    internal static IChatClient Create(string apiKey, Uri endpoint, string modelId)
    {
        var client = new OpenAIClient(
            new ApiKeyCredential(apiKey),
            new OpenAIClientOptions
            {
                Endpoint = endpoint,
                // A failed provider call is reported once; the host decides about any retry.
                RetryPolicy = new ClientRetryPolicy(0),
            });

        return client.GetChatClient(modelId).AsIChatClient();
    }

    internal static AIChatStatus? MapError(Exception exception) =>
        exception is ClientResultException result ? MapStatus(result.Status) : null;

    private static AIChatStatus MapStatus(int httpStatus) => httpStatus switch
    {
        401 or 403 => AIChatStatus.Unauthorized,
        404 => AIChatStatus.ModelNotFound,
        429 => AIChatStatus.RateLimited,
        0 or 408 or 500 or 502 or 503 or 504 => AIChatStatus.Unavailable,
        _ => AIChatStatus.Failed,
    };
}
