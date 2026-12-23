namespace TypeModeling.Testing.Processes;

/// <summary>終了 code で終わった子の process の完了結果</summary>
/// <param name="ExitCode">process の終了 code</param>
/// <param name="StandardOutput">標準出力の全文</param>
/// <param name="StandardError">標準エラー出力の全文</param>
internal readonly record struct ChildProcessResult(
    int ExitCode,
    string StandardOutput,
    string StandardError
);
