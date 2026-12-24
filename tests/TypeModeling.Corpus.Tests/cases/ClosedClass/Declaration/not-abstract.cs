// [Closed] の class の abstract の宣言(言語の closed は暗黙に abstract で abstract を書けない形)
//@ expect TYPMOD003 #declaration
//@ no-migration InvalidDeclaration abstract でない [Closed] の前の形での error
//# shared
public sealed class Circle : Shape { }
//# form ClosedAttribute
[TypeModeling.Domain.Closed]
public class Shape { } // #declaration
