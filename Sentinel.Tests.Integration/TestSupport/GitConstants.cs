namespace Sentinel.Tests.Integration.TestSupport;

internal static class GitConstants
{
    internal const string Program = "git";

    internal const string WindowsProgram = "git.exe";

    internal const string EveryFile = "*";

    internal const string InFolder = "-C";

    internal const string Setting = "-c";

    internal const string UserName = "user.name=";

    internal const string UserEmail = "user.email=";

    internal const string Unsigned = "commit.gpgsign=false";

    internal const string Init = "init";

    internal const string Commit = "commit";

    internal const string UpdateRef = "update-ref";

    internal const string Quiet = "--quiet";

    internal const string AllowEmpty = "--allow-empty";

    internal const string Message = "--message";

    internal const string OriginMain = "refs/remotes/origin/main";

    internal const string Head = "HEAD";

    internal const string Version = "--version";

    internal const string VersionStart = "git version";

    internal const string Variable = "var";

    internal const string AuthorIdentity = "GIT_AUTHOR_IDENT";

    internal const string AuthorName = "GIT_AUTHOR_NAME";

    internal const string AuthorEmail = "GIT_AUTHOR_EMAIL";

    internal const string BlankLine = "\n\n";

    internal const string WindowsNewline = "\r\n";

    internal const int Succeeded = 0;
}
