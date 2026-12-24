using System.Diagnostics;

namespace TypeModeling.Testing.Tests.Closure;

/// <summary>trace の警告の届きと listener の故障の注入に使う listener</summary>
public sealed partial class SolutionClosureMsBuildOutputTests
{
    /// <summary>trace に書かれた message の記録</summary>
    /// <remarks>書き手の thread と待つテストの thread の間の lock による受け渡し</remarks>
    private sealed class RecordingListener : TraceListener
    {
        /// <summary>記録の排他</summary>
        private readonly Lock _gate = new();

        /// <summary>書き終えた message</summary>
        private readonly List<string> _messages = [];

        /// <summary>書き途中の行</summary>
        private string _line = "";

        /// <summary>指定の文字列を含む message の届きの待機</summary>
        /// <param name="text">message に含まれる文字列</param>
        /// <param name="timeout">待つ上限</param>
        /// <returns>上限までに届いた場合の true</returns>
        internal async Task<bool> WaitForAsync(string text, TimeSpan timeout)
        {
            var deadline = DateTime.UtcNow + timeout;
            while (true)
            {
                lock (_gate)
                {
                    if (
                        _messages.Exists(message =>
                            message.Contains(text, StringComparison.Ordinal)
                        )
                    )
                        return true;
                }

                if (DateTime.UtcNow >= deadline)
                    return false;
                await Task.Delay(20);
            }
        }

        /// <inheritdoc />
        public override void Write(string? message)
        {
            lock (_gate)
                _line += message;
        }

        /// <inheritdoc />
        public override void WriteLine(string? message)
        {
            lock (_gate)
            {
                _messages.Add(_line + message);
                _line = "";
            }
        }
    }

    /// <summary>書き込みのたびに例外を投げる listener</summary>
    private sealed class ThrowingListener : TraceListener
    {
        /// <inheritdoc />
        public override void Write(string? message) =>
            throw new InvalidOperationException("listener の故障");

        /// <inheritdoc />
        public override void WriteLine(string? message) =>
            throw new InvalidOperationException("listener の故障");
    }

    /// <summary>解放まで書き込みを止める listener</summary>
    private sealed class BlockingListener : TraceListener
    {
        /// <summary>書き込みの解放</summary>
        private readonly ManualResetEventSlim _released = new();

        /// <summary>止めた書き込みの全ての解放</summary>
        internal void Release() => _released.Set();

        /// <inheritdoc />
        public override void Write(string? message) => _released.Wait();

        /// <inheritdoc />
        public override void WriteLine(string? message) => _released.Wait();

        /// <inheritdoc />
        protected override void Dispose(bool disposing)
        {
            if (disposing)
                _released.Dispose();
            base.Dispose(disposing);
        }
    }
}
