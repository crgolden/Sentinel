namespace Sentinel.Components.Shared;

using Sentinel.Sessions;

public sealed record QuestionAnswered(SessionQuestion Question, string Answer);
