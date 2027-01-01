namespace Sentinel.Tests.Unit.Machine;

using Sentinel.Machine;

[Trait("Category", "Unit")]
public sealed class SessionFilesTests
{
    private readonly string _file = Generated.NewLettersOnlyToken();

    [Theory]
    [InlineData(SessionFiles.RestoreFolder, true)]
    [InlineData(SessionFiles.ReportsFolder, true)]
    [InlineData(SessionFiles.OperatorFolder, false)]
    [InlineData(SessionFiles.SyncFolder, false)]
    public void IsWrittenByTheAgent_FileInAFolder_IsTrueExceptForTheServicesOwn(string folder, bool expected)
    {
        // Act
        var written = SessionFiles.IsWrittenByTheAgent(Path.Combine(folder, _file));

        // Assert
        Assert.Equal(expected, written);
    }

    [Fact]
    public void IsWrittenByTheAgent_Record_IsTrue()
    {
        // Act
        var written = SessionFiles.IsWrittenByTheAgent(_file);

        // Assert
        Assert.True(written);
    }
}
