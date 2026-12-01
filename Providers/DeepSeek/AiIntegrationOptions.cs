using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Gizmo.Extensibility.Abstractions;

namespace Gizmo.AI;

/// <summary>
/// Configuration of one DeepSeek connection, shown by the generic module form.
/// </summary>
/// <remarks>
/// The form binds scalar values only, so models travel as one comma-separated string.
/// The API key is stored as plaintext in the integration configuration; the sensitive marker masks the form input only.
/// </remarks>
public sealed class AiIntegrationOptions
{
    /// <summary>
    /// Provider identifier.
    /// </summary>
    [JsonPropertyName("provider")]
    [Name("Provider")]
    [ExtendedDescription("AI provider. Only deepseek is supported.")]
    [Required]
    [ModuleConfigAllowedValues(AiIntegration.DeepSeekProvider)]
    public required string Provider { get; set; }

    /// <summary>
    /// Provider API key shared by every model on this connection.
    /// </summary>
    [JsonPropertyName("apiKey")]
    [Name("API key")]
    [ExtendedDescription("Provider API key. Stored as plaintext in the integration configuration.")]
    [Required]
    [ModuleConfigSensitive]
    public required string ApiKey { get; set; }

    /// <summary>
    /// Comma-separated model identifiers, for example <c>deepseek-chat,deepseek-reasoner</c>.
    /// </summary>
    [JsonPropertyName("models")]
    [Name("Models")]
    [ExtendedDescription("Comma-separated model ids available on this connection, for example deepseek-chat,deepseek-reasoner.")]
    [Required]
    [MinLength(1)]
    public required string Models { get; set; }
}
