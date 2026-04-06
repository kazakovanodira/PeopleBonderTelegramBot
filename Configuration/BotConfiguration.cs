namespace PeopleBonderTelegramBot.Configuration;

public sealed class BotConfiguration
{
    public const string SectionName = "Bot";

    public string Token { get; init; } = string.Empty;
    public string WebhookUrl { get; init; } = string.Empty;
    public string WebhookSecretToken { get; init; } = string.Empty;
    public long GroupChatId { get; init; }
    public long AdminUserId { get; init; }
    public int DailyTaskHourUtc { get; init; } = 9;
    public int DailyTaskMinuteUtc { get; init; } = 0;
}

public sealed class AnthropicConfiguration
{
    public const string SectionName = "Anthropic";

    public string ApiKey { get; init; } = string.Empty;
    public string Model { get; init; } = "claude-sonnet-4-20250514";
}