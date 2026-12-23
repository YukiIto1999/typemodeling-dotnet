// union の宣言は引数一つの公開のコンストラクタを明示しない。TYPMOD009 は C# 15 の CS9374 に当たる
//@ expect CS9374 #constructor
//@ no-migration InvalidDeclaration 引数一つの公開コンストラクタは union 宣言でも error なので、TYPMOD301 は報告しない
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
