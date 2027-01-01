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

    internal OperatorSignature Answer(SessionQuestion question, string answer, DateTimeOffset at) =>
        Sign(new OperatorWords(OperatorWordsKind.Answer, question.SessionId, question.Id, answer, at, new AnsweredQuestion(question.Question, question.Context, question.Recommendation, question.Options)));

    internal OperatorSignature Ask(string sessionId, Guid id, string text, DateTimeOffset at) =>
        Sign(new OperatorWords(OperatorWordsKind.Ask, sessionId, id.ToString(), text, at, null));

    internal OperatorSignature Decision(SessionPermission permission, PermissionDecision decision, DateTimeOffset at) =>
        Sign(new OperatorWords(OperatorWordsKind.Permission, permission.SessionId, permission.Id, PostgresCommands.Name(decision), at, null) { Permission = new RequestedPermission(permission.Tool, permission.Detail) });

    private static RSA Import(string privateKey)
    {
        var key = RSA.Create();
        key.ImportPkcs8PrivateKey(Convert.FromBase64String(privateKey), out _);
        return key;
    }

    private OperatorSignature Sign(OperatorWords words)
    {
        var signed = JsonSerializer.Serialize(words, Json);
        return new OperatorSignature(signed, Convert.ToBase64String(_key.SignData(Encoding.UTF8.GetBytes(signed), HashAlgorithmName.SHA256, RSASignaturePadding.Pss)));
    }
}
