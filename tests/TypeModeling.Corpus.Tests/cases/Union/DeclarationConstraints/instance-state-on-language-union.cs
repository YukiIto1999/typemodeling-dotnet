// 言語の union の宣言も instance の field を持たない
//@ expect CS9373 #state
//# shared
public sealed class Cat { }
public sealed class Dog { }
//# form UnionDeclaration
public union Pet(Cat, Dog)
{
    public int Legs; // #state
}
