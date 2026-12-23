// [Closed] の class は abstract で宣言する(言語の closed は暗黙に abstract で、abstract を書けない)
//@ expect TYPMOD003 #declaration
//# shared
public sealed class Circle : Shape { }
//# form ClosedAttribute
[TypeModeling.Domain.Closed]
public class Shape { } // #declaration
