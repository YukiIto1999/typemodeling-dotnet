// 型の名前・生成する member と object の member・他の引数と同じ名前になる引数の拒否
// 理由: Parse の引数の名前の先頭を大文字にした複数 field の property の名前
//@ expect TYPMOD051 #type-name
//@ expect TYPMOD051 #generated
//@ expect TYPMOD051 #duplicate
//# shared
using System;
using TypeModeling.Domain;

//# form MultiFieldValueObject
[ValueObject]
public sealed partial class Window
{
    public static Result<Window, string> Parse(int width, int window) => throw new NotSupportedException(); // #type-name
}

[ValueObject]
public sealed partial class Hashed
{
    public static Result<Hashed, string> Parse(int value, int getHashCode) => throw new NotSupportedException(); // #generated
}

[ValueObject]
public sealed partial class Twice
{
    public static Result<Twice, string> Parse(int low, int Low) => throw new NotSupportedException(); // #duplicate
}
