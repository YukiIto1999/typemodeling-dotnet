// 閉じた class の member の case ごとの比べ方の判定
// 全ての case が値で比べる閉じた class への警告の無さと参照で比べる case を持つ閉じた class への警告
//@ expect TYPMOD057 #member
//@ no-migration ChangesMeaning record の表示に出る閉じた class の公開の property と位置引数にならない private の field
//# shared
[TypeModeling.Domain.Closed]
public abstract partial class Compared
{
    private Compared() { }

    public bool IsKnown => true;

    [TypeModeling.Domain.Equatable]
    public partial class Circle
    {
        public int Radius { get; }
        public Circle(int radius) { Radius = radius; }
    }

    [TypeModeling.Domain.Closed]
    public abstract class Inner : Compared { }
}

[TypeModeling.Domain.Equatable]
public sealed partial class Square : Compared.Inner
{
    public int Side { get; }
    public Square(int side) { Side = side; }
}

[TypeModeling.Domain.Closed]
public abstract partial class Referenced
{
    private Referenced() { }

    [TypeModeling.Domain.Equatable]
    public partial class Named
    {
        public int Id { get; }
        public Named(int id) { Id = id; }
    }

    public partial class Plain { }
}
//# form EquatableClass
[TypeModeling.Domain.Equatable]
public sealed partial class Holder
{
    private readonly int id;
    public Compared Compared { get; }
    public Referenced Referenced { get; } // #member
    public Holder(Compared compared, Referenced referenced) { id = 0; Compared = compared; Referenced = referenced; }
}
