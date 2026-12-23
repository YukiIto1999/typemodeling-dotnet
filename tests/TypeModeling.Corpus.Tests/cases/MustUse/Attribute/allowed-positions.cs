// MustUse の class・struct・interface・method への一度だけの付与
// 二度目の付与と property への付与の compiler による拒否
//@ expect CS0579 #duplicate
//@ expect CS0592 #property
//# shared
using TypeModeling.Domain;
//# form MustUse
[MustUse]
public interface IHandle { }

[MustUse]
public struct Token { }

[MustUse]
public sealed class Order
{
    [MustUse]
    [MustUse] // #duplicate
    public int Place() => 1;

    [MustUse] // #property
    public int Total => 1;
}
