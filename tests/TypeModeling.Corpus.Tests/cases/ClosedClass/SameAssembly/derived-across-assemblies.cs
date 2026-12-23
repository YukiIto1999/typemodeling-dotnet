// 閉じた class から直接派生する class を置ける閉じた class と同じ assembly
//@ expect CS9382 #derive
//# shared
public sealed class Triangle : Shape { } // #derive
//# form ClosedAttribute
//# library
[TypeModeling.Domain.Closed]
public abstract class Shape { }
public sealed class Circle : Shape { }
//# form ClosedModifier
//# library
public closed class Shape { }
public sealed class Circle : Shape { }
