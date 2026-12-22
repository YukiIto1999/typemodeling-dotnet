// 値オブジェクトは sealed partial class か readonly partial struct で、基底型、宣言したコンストラクタ、書き込める member を持たない。読み取りだけの member は足せる
//@ expect TYPMOD023 #unsealed
//@ expect TYPMOD023 #mutable-struct
//@ expect TYPMOD023 #base
//@ expect TYPMOD023 #constructor
//@ expect TYPMOD023 #field
//@ expect TYPMOD023 #setter
//# shared
using TypeModeling.Domain;

public abstract class Entity
{
}
//# form SealedPartialWithoutWritablePaths
[ValueObject]
public sealed partial class Conforming
{
    public static Result<Conforming, string> Parse(int value) => Result.Succeeded(new Conforming(value));

    public int Doubled => this.Value * 2;
}

[ValueObject]
public partial class Unsealed // #unsealed
{
    public static Result<Unsealed, string> Parse(int value) => Result.Succeeded(new Unsealed(value));
}

[ValueObject]
public partial struct Mutable // #mutable-struct
{
    public static Result<Mutable, string> Parse(int value) => Result.Succeeded(new Mutable(value));
}

[ValueObject]
public sealed partial class Derived : Entity // #base
{
    public static Result<Derived, string> Parse(int value) => Result.Succeeded(new Derived(value));
}

[ValueObject]
public sealed partial class Constructed // #constructor
{
    public Constructed(string text)
        : this(text.Length)
    {
    }

    public static Result<Constructed, string> Parse(int value) => Result.Succeeded(new Constructed(value));
}

[ValueObject]
public sealed partial class WithField // #field
{
    public int Count;

    public static Result<WithField, string> Parse(int value) => Result.Succeeded(new WithField(value));
}

[ValueObject]
public sealed partial class WithSetter // #setter
{
    public string Label { get; set; } = "";

    public static Result<WithSetter, string> Parse(int value) => Result.Succeeded(new WithSetter(value));
}
