// 言語の union の宣言の instance の field の禁止
//@ expect CS9373 #state
//@ differs expect CS0282 #declaration 生成の Value の backing field と宣言の field の別の partial の宣言への並びは generator の形にだけある
//# shared
public sealed class Cat { }
public sealed class Dog { }
//# form UnionDeclaration
public union Pet(Cat, Dog)
{
    public int Legs; // #state
}
