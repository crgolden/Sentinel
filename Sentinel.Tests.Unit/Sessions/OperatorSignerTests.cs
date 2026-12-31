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
    public void Sign_Answer_SignsItsWordsWithTheKey()
    {
        // Arrange
        var question = SessionFixtures.Question() with { Answer = Generated.NewMessageText(), AnsweredAt = Generated.NewUtcTimestamp() };

        // Act
        var signed = _signer.Sign(new OperatorChanges(Generated.NewCount(), [question], [], []));

        // Assert
        var signature = Assert.IsType<OperatorSignature>(Assert.Single(signed.Answered).Signature);
        Assert.True(Verifies(signature.Signed, signature.Value));
        var about = new AnsweredQuestion(question.Question, question.Context, question.Recommendation, question.Options);
        Assert.Equivalent(new OperatorWords(OperatorWordsKind.Answer, question.SessionId, question.Id, question.Answer, question.AnsweredAt.Value, about), JsonSerializer.Deserialize<OperatorWords>(signature.Signed, OperatorSigner.Json), true);
    }

    [Fact]
    public void Sign_Message_SignsItsWordsWithTheKey()
    {
        // Arrange
        var ask = SessionFixtures.Ask();

        // Act
        var signed = _signer.Sign(new OperatorChanges(Generated.NewCount(), [], [ask], []));

        // Assert
        var signature = Assert.IsType<OperatorSignature>(Assert.Single(signed.Asked).Signature);
        Assert.True(Verifies(signature.Signed, signature.Value));
        Assert.Equal(new OperatorWords(OperatorWordsKind.Ask, ask.SessionId, ask.Id.ToString(), ask.Question, ask.AskedAt, null), JsonSerializer.Deserialize<OperatorWords>(signature.Signed, OperatorSigner.Json));
    }

    [Fact]
    public void Sign_OtherWords_DoNotVerifyWithTheSameSignature()
    {
        // Arrange
        var signed = _signer.Sign(new OperatorChanges(Generated.NewCount(), [], [SessionFixtures.Ask()], []));
        var signature = Assert.IsType<OperatorSignature>(Assert.Single(signed.Asked).Signature);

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
