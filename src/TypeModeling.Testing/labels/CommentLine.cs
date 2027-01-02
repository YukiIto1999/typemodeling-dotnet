namespace TypeModeling.Testing.Labels;

/// <summary>コメントの一行</summary>
/// <param name="Line">1 から数えた行の番号</param>
/// <param name="Text">コメントの記号と書式の記号を外した本文</param>
internal sealed record CommentLine(int Line, string Text);
