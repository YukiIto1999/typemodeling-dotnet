// 言語の closed は暗黙に abstract で、abstract を併せて書けない。TYPMOD003 の abstract を求める制約は、言語では abstract を書かないことになる
//@ expect CS9384 #declaration
//# shared
public sealed class Circle : Shape { }
//# form ClosedModifier
public closed abstract class Shape { } // #declaration
