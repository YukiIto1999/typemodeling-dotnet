namespace TypeModeling.Corpus.Tests;

/// <summary>file の出現を上限の到来とする時計</summary>
/// <param name="path">出現を待つ file</param>
/// <remarks>理由: 起動の遅れに依らない process が動き始めた後の時間切れ</remarks>
internal sealed class TimeAfterFile(string path) : TimeProvider
{
    /// <summary>file の出現を確かめる間隔</summary>
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(50);

    /// <inheritdoc/>
    public override ITimer CreateTimer(
        TimerCallback callback,
        object? state,
        TimeSpan dueTime,
        TimeSpan period
    ) =>
        base.CreateTimer(
            _ =>
            {
                if (File.Exists(path))
                {
                    callback(state);
                }
            },
            null,
            Interval,
            Interval
        );
}
