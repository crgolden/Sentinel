namespace Sentinel.Tests.Integration.TestSupport;

internal static class PowerShellConstants
{
    internal const string Program = "pwsh";

    internal const string NoProfile = "-NoProfile";

    internal const string Command = "-Command";

    internal const string EchoSession = "$request = [Console]::In.ReadToEnd() | ConvertFrom-Json; @{ kind = 'completed'; reply = $request.sessionId } | ConvertTo-Json";

    internal const string EchoMessage = "$command = [Console]::In.ReadToEnd() | ConvertFrom-Json; @{ outcome = 'done'; detail = $command.message } | ConvertTo-Json -Compress";

    internal const string HoldAPipeThroughAChild = "$request = [Console]::In.ReadToEnd() | ConvertFrom-Json; pwsh -NoProfile -Command \"`$pipe = [IO.Pipes.NamedPipeClientStream]::new('.', '$($request.source)', 'InOut'); `$pipe.Connect(); `$writer = [IO.StreamWriter]::new(`$pipe); `$writer.WriteLine(`$PID); `$writer.Flush(); [IO.StreamReader]::new(`$pipe).ReadLine()\"";

    internal const string Pass = "$null = [Console]::In.ReadToEnd()";

    internal const string PipeNamePlace = "{0}";

    internal const string AnnounceOnAPipe = "$pipe = [IO.Pipes.NamedPipeClientStream]::new('.', '{0}', 'InOut'); $pipe.Connect(); [IO.StreamReader]::new($pipe).ReadLine()";

    internal const string FailWithInput = "[Console]::Error.Write([Console]::In.ReadToEnd()); exit 1";
}
