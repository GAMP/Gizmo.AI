using Gizmo.Extensibility.Abstractions;
using Gizmo.Server.Extensibility;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace Gizmo.AI;

internal static class ChatProcessor
{
    internal static Task<IReadOnlyList<AIModelInfo>> GetModelsAsync(ChatConnectionConfiguration configuration)
    {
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

    internal static async Task<AIChatResult> ProcessAsync(
        AIChatContext context,
        ChatConnectionConfiguration configuration,
        ModuleContext moduleContext,
        ILogger logger,
        Func<string, IChatClient> createClient,
        Func<Exception, AIChatStatus?> mapProviderError,
        CancellationToken cancellationToken)
    {
        if (!configuration.ModelIds.Contains(context.ModelId, StringComparer.Ordinal))
        {
            return Failure(AIChatStatus.ModelNotFound, "Model is not configured on this connection.");
        }

        var messages = ToChatMessages(context);

        try
        {
            using var client = createClient(context.ModelId);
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
        catch (Exception exception)
        {
            var status = exception is HttpRequestException or OperationCanceledException
                ? AIChatStatus.Unavailable
                : mapProviderError(exception);

            if (status is null)
            {
                throw;
            }

            // Do not log provider messages, credentials or endpoints.
            logger.LogWarning(
                "[Gizmo.AI] Connection {ConnectionId} request failed ({ErrorType}, {Status}).",
                moduleContext.PublicId,
                exception.GetType().Name,
                status.Value);

            return Failure(status.Value, $"Provider request failed ({exception.GetType().Name}).");
        }
    }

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
}
