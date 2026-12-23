// union の宣言は instance の field を持たない。TYPMOD008 は C# 15 の CS9373 に当たる
// C# 11 より前は、生成のコンストラクタが field を代入しない CS0171 も出るので、C# 11 から確かめる
// 生成の Value の backing field と宣言の field が別の partial の宣言に並ぶので、CS0282 も出る
//@ requires CSharp11
//@ expect CS9373 #state
//@ expect CS0282 #declaration
//@ no-migration InvalidDeclaration instance の field を持つ宣言は前の形で error になる
//# shared
using System.Runtime.CompilerServices;

public sealed class Cat { }
public sealed class Dog { }
//# form CaseDeclaration
[Union]
public partial struct Pet // #declaration
{
    public int Legs; // #state

    partial void Case(Cat value);
    partial void Case(Dog value);
}
