// union の宣言の明示のコンストラクタは this(...) で生成のコンストラクタへ委ねる。TYPMOD010 は C# 15 の CS9375 に当たる
//@ expect CS9375 #constructor
//@ no-migration InvalidDeclaration this(...) に委ねないコンストラクタは union 宣言でも error なので、TYPMOD301 は報告しない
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

    public Pet(Cat value, string name) // #constructor
    {
        Value = value;
    }
}
//# form UnionDeclaration
public union Pet(Cat, Dog)
{
    public Pet(Cat value, string name) { } // #constructor
}
