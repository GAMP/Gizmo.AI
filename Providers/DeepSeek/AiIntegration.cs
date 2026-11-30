using Gizmo.Extensibility.Abstractions;
using Gizmo.Server.Extensibility;
using Microsoft.Extensions.Logging;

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

    private static readonly Uri DeepSeekEndpoint = new("https://api.deepseek.com", UriKind.Absolute);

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
    public Task<IReadOnlyList<AIModelInfo>> GetModelsAsync(CancellationToken cancellationToken = default) =>
        ChatProcessor.GetModelsAsync(ReadConfiguration());

    /// <inheritdoc />
    public async Task<AIChatResult> ProcessAsync(AIChatContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        var configuration = ReadConfiguration();

        return await ChatProcessor.ProcessAsync(
            context,
            configuration,
            _context,
            _logger,
            modelId => OpenAiCompatibleChatClient.Create(configuration.ApiKey, DeepSeekEndpoint, modelId),
            OpenAiCompatibleChatClient.MapError,
            cancellationToken).ConfigureAwait(false);
    }

    private ChatConnectionConfiguration ReadConfiguration()
    {
        var configuration = _context.Configuration;

        var provider = configuration["provider"]?.Trim();
        if (!string.Equals(provider, DeepSeekProvider, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Gizmo.AI connection configuration field 'provider' must be 'deepseek'.");
        }

        return ChatConnectionConfiguration.Parse(configuration["apiKey"], configuration["models"]);
    }
}
