namespace Proxilience.Models;

public sealed class LogEntry
{
    public string Time { get; init; } = string.Empty;
    public string Text { get; init; } = string.Empty;
    public string Kind { get; init; } = "info";
}
