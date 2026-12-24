// 閉じた class から直接派生する generic の class での全ての型引数の基底型の指定への使用
//@ expect CS9383 #unreferenced
//# shared
using System.Collections.Generic;

public sealed class Box<T> : Shape<T> { }
public sealed class Many<T> : Shape<List<T>> { }
public sealed class Pair<T, U> : Shape<T> { } // #unreferenced
//# form ClosedAttribute
[TypeModeling.Domain.Closed]
public abstract class Shape<T> { }
//# form ClosedModifier
public closed class Shape<T> { }
