// union の宣言の instance の field の禁止
// C# 15 の CS9373 に当たる TYPMOD008
// C# 11 からの確認
// 理由: C# 11 より前の生成のコンストラクタが field を代入しない CS0171
// 生成の Value の backing field と宣言の field の別の partial の宣言への並びの CS0282
//@ requires CSharp11
//@ expect CS9373 #state
//@ expect CS0282 #declaration
//@ no-migration InvalidDeclaration instance の field を持つ宣言の前の形での error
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
