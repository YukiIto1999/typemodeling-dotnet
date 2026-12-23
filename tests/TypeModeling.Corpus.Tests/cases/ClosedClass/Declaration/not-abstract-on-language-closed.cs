// 言語の closed の暗黙の abstract と abstract を併せて書けない制約
// 言語での TYPMOD003 の abstract を求める制約は abstract を書かない形
//@ expect CS9384 #declaration
//@ differs expect CS9384 #declaration 言語の closed は暗黙に abstract で abstract を併せて書く宣言を拒む
//@ differs expect TYPMOD003 #declaration [Closed] の abstract を求める制約は abstract を書かない宣言を報告し言語の形には当たる書き方が無い
//# shared
public sealed class Circle : Shape { }
//# form ClosedModifier
public closed abstract class Shape { } // #declaration
