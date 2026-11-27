using System.ClientModel;
using System.ClientModel.Primitives;
using Gizmo.Extensibility.Abstractions;
using Gizmo.Server.Extensibility;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using OpenAI;

namespace Gizmo.AI;

/// <summary>
/// DeepSeek chat model connection for Gizmo's built-in conversations.
/// </summary>
/// <remarks>
/// The module GUID is the one of the earlier plugin build so existing Integration rows keep working; the plugin
/// and this built-in module must never be deployed together, because both would claim the same type GUID.
/// </remarks>
[ModuleMetadata("Gizmo AI", ModuleGuid)]
[ModuleOptions(typeof(AiIntegrationOptions))]
public sealed class AiIntegration : IAIChatModelProvider
{
    internal const string ModuleGuid = "241528D5-2927-43F8-A3DA-B818304398AD";
    internal const string DeepSeekProvider = "deepseek";

    private const string DeepSeekBaseUrl = "https://api.deepseek.com";

    private readonly ModuleContext _context;
    private readonly ILogger<AiIntegration> _logger;

    public AiIntegration(ModuleContext context, ILogger<AiIntegration> logger)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(logger);

        _context = context;
        _logger = logger;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<AIModelInfo>> GetModelsAsync(CancellationToken cancellationToken = default)
    {
        var configuration = ReadConfiguration();

        // Tools are not wired yet, so no model is advertised as tool-capable.
        IReadOnlyList<AIModelInfo> models =
        [
            .. configuration.ModelIds.Select(id => new AIModelInfo
            {
                Id = id,
                DisplayName = id,
                SupportsTools = false,
            }),
        ];

        return Task.FromResult(models);
    }

    /// <inheritdoc />
    public async Task<AIChatResult> ProcessAsync(AIChatContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        var configuration = ReadConfiguration();
        if (!configuration.ModelIds.Contains(context.ModelId, StringComparer.Ordinal))
        {
            return Failure(AIChatStatus.ModelNotFound, "Model is not configured on this connection.");
        }

        var messages = ToChatMessages(context);

        try
        {
            var openAiClient = new OpenAIClient(
                new ApiKeyCredential(configuration.ApiKey),
                new OpenAIClientOptions
                {
                    Endpoint = new Uri(DeepSeekBaseUrl, UriKind.Absolute),
                    // A failed provider call is reported once; the host decides about any retry.
                    RetryPolicy = new ClientRetryPolicy(0),
                });

            using var client = openAiClient.GetChatClient(context.ModelId).AsIChatClient();

            var response = await client.GetResponseAsync(messages, cancellationToken: cancellationToken).ConfigureAwait(false);

            var usage = ToUsage(response.Usage);
            if (response.FinishReason == ChatFinishReason.ContentFilter)
            {
                return new AIChatResult { Status = AIChatStatus.Refused, Usage = usage };
            }

            return new AIChatResult
            {
                Status = AIChatStatus.Succeeded,
                Reply = response.Text ?? string.Empty,
                Usage = usage,
            };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (exception is ClientResultException or HttpRequestException or OperationCanceledException)
        {
            // Only the exception type and HTTP status are logged: no key, endpoint or provider message.
            var status = exception is ClientResultException result ? MapStatus(result.Status) : AIChatStatus.Unavailable;
            _logger.LogWarning(
                "[Gizmo.AI] Connection {ConnectionId} request failed ({ErrorType}, {Status}).",
                _context.PublicId,
                exception.GetType().Name,
                status);

            return Failure(status, $"Provider request failed ({exception.GetType().Name}).");
        }
    }

    private static AIChatStatus MapStatus(int httpStatus) => httpStatus switch
    {
        401 or 403 => AIChatStatus.Unauthorized,
        404 => AIChatStatus.ModelNotFound,
        429 => AIChatStatus.RateLimited,
        0 or 408 or 500 or 502 or 503 or 504 => AIChatStatus.Unavailable,
        _ => AIChatStatus.Failed,
    };

    private static AIChatResult Failure(AIChatStatus status, string message) =>
        new() { Status = status, ErrorMessage = message };

    private static AIChatUsage? ToUsage(UsageDetails? usage) => usage is null
        ? null
        : new AIChatUsage
        {
            InputTokens = ToInt(usage.InputTokenCount),
            OutputTokens = ToInt(usage.OutputTokenCount),
        };

    private static int? ToInt(long? value) => value is null ? null : (int)Math.Min(value.Value, int.MaxValue);

    private static List<ChatMessage> ToChatMessages(AIChatContext context)
    {
        var messages = new List<ChatMessage>(context.Instructions.Count + context.History.Count);

        foreach (var instruction in context.Instructions)
        {
            messages.Add(new ChatMessage(ChatRole.System, instruction.Text));
        }

        foreach (var message in context.History)
        {
            // Tool results and unknown part types are skipped: this connection offers no tools.
            if (message.Role == AIChatRole.Tool)
            {
                continue;
            }

            var text = string.Concat(message.Parts.OfType<AITextPart>().Select(part => part.Markdown));
            if (text.Length == 0)
            {
                continue;
            }

            if (message.Role == AIChatRole.Assistant)
            {
                messages.Add(new ChatMessage(ChatRole.Assistant, text));
                continue;
            }

            var labeled = string.IsNullOrWhiteSpace(message.AuthorLabel) ? text : $"[{message.AuthorLabel}] {text}";
            messages.Add(new ChatMessage(ChatRole.User, labeled));
        }

        return messages;
    }

    private ConnectionConfiguration ReadConfiguration()
    {
        var configuration = _context.Configuration;

        var provider = configuration["provider"]?.Trim();
        if (!string.Equals(provider, DeepSeekProvider, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Gizmo.AI connection configuration field 'provider' must be 'deepseek'.");
        }

        var apiKey = configuration["apiKey"]?.Trim();
        if (string.IsNullOrEmpty(apiKey))
        {
            throw new InvalidOperationException("Gizmo.AI connection configuration field 'apiKey' is missing.");
        }

        var modelIds = (configuration["models"] ?? string.Empty)
            .Split(',', StringSplitOptions.TrimEntries)
            .ToArray();

        if (modelIds.Length == 0 || modelIds.Any(string.IsNullOrEmpty) || modelIds.Distinct(StringComparer.Ordinal).Count() != modelIds.Length)
        {
            throw new InvalidOperationException("Gizmo.AI connection configuration field 'models' must list unique, non-empty model ids.");
        }

        return new ConnectionConfiguration(apiKey, modelIds);
    }

    private sealed record ConnectionConfiguration(string ApiKey, IReadOnlyList<string> ModelIds);
}
