// 配列と参照で比べる class への警告
// 除外: 等価を手書きした型と等価も生成される別の型の member
//@ expect TYPMOD057 #array
//@ expect TYPMOD057 #reference
//@ no-migration ChangesMeaning record の等価と合わない手書きの Equals と初期化子を持つ property
//# shared
using TypeModeling.Domain;

public sealed class Tag { }
[Equatable]
public partial class Example
{
    public int[] Items { get; } = new int[0]; // #array
    public readonly Tag Label = new Tag(); // #reference
    public Custom Other { get; } = new Custom();
}

//# form EquatableClass
[Equatable]
public partial class Custom
{
    public int[] Data { get; } = new int[0];
    public bool Equals(Custom other) => !(other is null) && Data.Length == other.Data.Length;
    public override int GetHashCode() => Data.Length;
}
//# form EquatableClass from CSharp8
[Equatable]
public partial class Custom
{
    public int[] Data { get; } = new int[0];
    public bool Equals(Custom? other) => !(other is null) && Data.Length == other.Data.Length;
    public override int GetHashCode() => Data.Length;
}
