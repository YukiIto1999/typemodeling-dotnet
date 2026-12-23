// 言語の closed の暗黙の abstract と abstract を併せて書けない制約
// 言語での TYPMOD003 の abstract を求める制約は abstract を書かない形
//@ expect CS9384 #declaration
//# shared
public sealed class Circle : Shape { }
//# form ClosedModifier
public closed abstract class Shape { } // #declaration
