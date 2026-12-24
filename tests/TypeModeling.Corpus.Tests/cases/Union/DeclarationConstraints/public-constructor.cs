// union の宣言の引数一つの公開のコンストラクタの明示の禁止
// C# 15 の CS9374 に当たる TYPMOD009
//@ expect CS9374 #constructor
//@ no-migration InvalidDeclaration union 宣言でも error の引数一つの公開コンストラクタへの TYPMOD301 の報告の対象外
//# shared
using System.Runtime.CompilerServices;

public sealed class Cat { }
public sealed class Dog { }
//# form CaseDeclaration
[Union]
public partial struct Pet
{
    partial void Case(Cat value);
    partial void Case(Dog value);

    public Pet(string name) // #constructor
        : this(new Cat()) { }
}
//# form UnionDeclaration
public union Pet(Cat, Dog)
{
    public Pet(string name) // #constructor
        : this(new Cat()) { }
}
