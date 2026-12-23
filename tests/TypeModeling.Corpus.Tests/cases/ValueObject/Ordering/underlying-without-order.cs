// [Comparable] の値オブジェクトは、IComparable<T> も IComparable も持たない基底値では並べる順序が無いので拒む
//@ expect TYPMOD055 #token
//# shared
using TypeModeling.Domain;

public sealed class Token
{
}
//# form ComparableValueObject
[ValueObject, Comparable]
public sealed partial class Ticket
{
    public static Result<Ticket, string> Parse(Token value) => Result.Succeeded(new Ticket(value)); // #token
}
