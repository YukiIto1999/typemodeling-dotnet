// IComparable<T> も IComparable も持たない基底値の [Comparable] の値オブジェクトの拒否(並べる順序の無さ)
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
