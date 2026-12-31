namespace Sentinel.Sessions;

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

public sealed class OperatorSigner(string privateKey) : IDisposable
{
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.KebabCaseLower) },
    };

    private readonly RSA _key = Import(privateKey);

    public void Dispose() => _key.Dispose();

    internal OperatorChanges Sign(OperatorChanges changes) =>
        changes with { Answered = [.. changes.Answered.Select(Sign)], Asked = [.. changes.Asked.Select(Sign)] };

    internal StoredSession Sign(StoredSession session) =>
        session with { Answered = [.. session.Answered.Select(Sign)], Asked = [.. session.Asked.Select(Sign)] };

    private static RSA Import(string privateKey)
    {
        var key = RSA.Create();
        key.ImportPkcs8PrivateKey(Convert.FromBase64String(privateKey), out _);
        return key;
    }

    private SessionQuestion Sign(SessionQuestion question) =>
        question is { Answer: { } answer, AnsweredAt: { } answeredAt }
            ? question with { Signature = Sign(new OperatorWords(OperatorWordsKind.Answer, question.SessionId, question.Id, answer, answeredAt, new AnsweredQuestion(question.Question, question.Context, question.Recommendation, question.Options))) }
            : question;

    private SessionAsk Sign(SessionAsk ask) =>
        ask with { Signature = Sign(new OperatorWords(OperatorWordsKind.Ask, ask.SessionId, ask.Id.ToString(), ask.Question, ask.AskedAt, null)) };

    private OperatorSignature Sign(OperatorWords words)
    {
        var signed = JsonSerializer.Serialize(words, Json);
        return new OperatorSignature(signed, Convert.ToBase64String(_key.SignData(Encoding.UTF8.GetBytes(signed), HashAlgorithmName.SHA256, RSASignaturePadding.Pss)));
    }
}
