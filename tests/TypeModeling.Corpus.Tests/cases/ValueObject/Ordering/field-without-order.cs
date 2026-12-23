// 複数 field の [Comparable] の値オブジェクトは、順序を持たない型の field を指して拒む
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
    public static Result<Ticket, string> Parse(int number,
        Token token) => Result.Succeeded(new Ticket(number, token)); // #token
}
