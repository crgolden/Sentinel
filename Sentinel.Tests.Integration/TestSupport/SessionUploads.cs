namespace Sentinel.Tests.Integration.TestSupport;

using System.Text.Json;
using System.Text.Json.Serialization;
using Sentinel.Sessions;

internal static class SessionUploads
{
    internal static JsonSerializerOptions Json { get; } = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.KebabCaseLower) },
    };

    internal static string JsonName(string member) => JsonNamingPolicy.CamelCase.ConvertName(member);

    internal static SessionUpload Empty() => new(Generated.NewMessageText(), Generated.NewUtcTimestamp(), Generated.NewUtcTimestamp(), null);

    internal static QuestionUpload Question() => new(
        Generated.NewLettersOnlyToken(),
        Generated.NewMessageText(),
        Generated.NewMessageText(),
        Generated.NewMessageText(),
        Generated.NewMessageText(),
        Generated.NewUtcTimestamp(),
        null,
        null)
    {
        Options = [Generated.NewDisplayName(), Generated.NewDisplayName()],
    };

    internal static SessionQuestion Shown(string sessionId, QuestionUpload question) => new(
        sessionId,
        question.Id,
        question.Question,
        question.Context,
        question.Recommendation,
        question.Options,
        question.Authority,
        question.AskedAt,
        question.WithdrawnAt,
        question.WithdrawnReason,
        null,
        null);

    internal static SessionPermission Shown(string sessionId, PermissionUpload permission) => new(
        sessionId,
        permission.Id,
        permission.Tool,
        permission.Detail,
        permission.RequestedAt,
        permission.ClosedAt,
        null,
        null);

    internal static SessionItem Item(string? questionId = null) => new(
        Generated.NewLettersOnlyToken(),
        Generated.NewLettersOnlyToken(),
        Generated.NewMessageText(),
        ItemState.Open,
        questionId,
        JsonSerializer.SerializeToElement(new Dictionary<string, string>(StringComparer.Ordinal) { [Generated.NewJsonPropertyName()] = Generated.NewText() }),
        Generated.NewUtcTimestamp());

    internal static LogEntry LogEntry() => new(Generated.NewLettersOnlyToken(), Generated.NewUtcTimestamp(), Generated.NewMessageText(), Generated.NewMessageText());

    internal static CommitMessage CommitMessage() => new(
        Generated.NewLettersOnlyToken(),
        Generated.NewLettersOnlyToken(),
        Generated.NewMessageText(),
        true,
        JsonSerializer.SerializeToElement(Array.Empty<string>()),
        Generated.NewUtcTimestamp(),
        null);
}
