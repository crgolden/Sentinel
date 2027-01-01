namespace Sentinel.Tests.Unit.Sessions;

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Sentinel.Sessions;
using Sentinel.Tests.Unit.TestSupport;

[Trait("Category", "Unit")]
public sealed class OperatorSignerTests : IDisposable
{
    private readonly RSA _key = RSA.Create();
    private readonly OperatorSigner _signer;

    public OperatorSignerTests() => _signer = new OperatorSigner(Convert.ToBase64String(_key.ExportPkcs8PrivateKey()));

    [Fact]
    public void Answer_SignsItsWordsAndTheQuestionWithTheKey()
    {
        // Arrange
        var question = SessionFixtures.Question();
        var answer = Generated.NewMessageText();
        var at = Generated.NewUtcTimestamp();

        // Act
        var signature = _signer.Answer(question, answer, at);

        // Assert
        Assert.True(Verifies(signature.Signed, signature.Value));
        var about = new AnsweredQuestion(question.Question, question.Context, question.Recommendation, question.Options);
        Assert.Equivalent(new OperatorWords(OperatorWordsKind.Answer, question.SessionId, question.Id, answer, at, about), JsonSerializer.Deserialize<OperatorWords>(signature.Signed, OperatorSigner.Json), true);
    }

    [Fact]
    public void Ask_SignsItsWordsWithTheKey()
    {
        // Arrange
        var ask = SessionFixtures.Ask();

        // Act
        var signature = _signer.Ask(ask.SessionId, ask.Id, ask.Question, ask.AskedAt);

        // Assert
        Assert.True(Verifies(signature.Signed, signature.Value));
        Assert.Equal(new OperatorWords(OperatorWordsKind.Ask, ask.SessionId, ask.Id.ToString(), ask.Question, ask.AskedAt, null), JsonSerializer.Deserialize<OperatorWords>(signature.Signed, OperatorSigner.Json));
    }

    [Fact]
    public void Decision_SignsItWithWhatWasAskedFor()
    {
        // Arrange
        var permission = SessionFixtures.Permission();
        var at = Generated.NewUtcTimestamp();

        // Act
        var signature = _signer.Decision(permission, PermissionDecision.Allow, at);

        // Assert
        Assert.True(Verifies(signature.Signed, signature.Value));
        var allowed = JsonNamingPolicy.CamelCase.ConvertName(nameof(PermissionDecision.Allow));
        var words = new OperatorWords(OperatorWordsKind.Permission, permission.SessionId, permission.Id, allowed, at, null)
        {
            Permission = new RequestedPermission(permission.Tool, permission.Detail),
        };
        Assert.Equal(words, JsonSerializer.Deserialize<OperatorWords>(signature.Signed, OperatorSigner.Json));
    }

    [Fact]
    public void Ask_OtherWords_DoNotVerifyWithTheSameSignature()
    {
        // Arrange
        var ask = SessionFixtures.Ask();
        var signature = _signer.Ask(ask.SessionId, ask.Id, ask.Question, ask.AskedAt);

        // Act
        var verifies = Verifies(Generated.NewMessageText(), signature.Value);

        // Assert
        Assert.False(verifies);
    }

    public void Dispose()
    {
        _signer.Dispose();
        _key.Dispose();
    }

    private bool Verifies(string words, string signature) =>
        _key.VerifyData(Encoding.UTF8.GetBytes(words), Convert.FromBase64String(signature), HashAlgorithmName.SHA256, RSASignaturePadding.Pss);
}
