// 複数 field の値オブジェクトは、generator が作る field の列を受け取る private コンストラクタだけを持ち、別のコンストラクタを宣言できない
//@ expect TYPMOD023 #constructor
//# shared
using TypeModeling.Domain;

//# form SealedPartialWithoutWritablePaths
[ValueObject]
public sealed partial class Size
{
    public static Result<Size, string> Parse(int width, int height) => Result.Succeeded(new Size(width, height));

    public int Area => this.Width * this.Height;
}

[ValueObject]
public sealed partial class Square // #constructor
{
    public Square(int side)
        : this(side, side)
    {
    }

    public static Result<Square, string> Parse(int width, int height) => Result.Succeeded(new Square(width, height));
}
