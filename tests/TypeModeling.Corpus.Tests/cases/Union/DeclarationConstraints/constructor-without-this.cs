// union の宣言の明示のコンストラクタの this(...) での生成のコンストラクタへの委譲
// C# 15 の CS9375 に当たる TYPMOD010
//@ expect CS9375 #constructor
//@ no-migration InvalidDeclaration union 宣言でも error の this(...) に委ねないコンストラクタへの TYPMOD301 の報告の対象外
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
