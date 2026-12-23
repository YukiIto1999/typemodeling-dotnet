// 言語の closed の暗黙の abstract と abstract を併せて書けない制約
// 言語での TYPMOD003 の abstract を求める制約は abstract を書かない形
//@ expect CS9384 #declaration
//@ differs expect CS9384 #declaration 暗黙に abstract の言語の closed の abstract を併せて書く宣言の拒否
//@ differs expect TYPMOD003 #declaration [Closed] の abstract を求める制約の abstract を書かない宣言への報告と言語の形での当たる書き方の不在
//# shared
public sealed class Circle : Shape { }
//# form ClosedModifier
public closed abstract class Shape { } // #declaration
