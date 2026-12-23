// 式文で捨てた MustUse の型の値と MustUse の method の値を報告する。new、?. の先の呼び出し、await の後の型、MustUse の interface の型の値も報告し、変数に受けた値は報告しない
//@ expect TYPMOD017 #method
//@ expect TYPMOD017 #type
//@ expect TYPMOD017 #creation
//@ expect TYPMOD017 #conditional
//@ expect TYPMOD017 #await
//@ expect TYPMOD017 #interface-type
//# shared
using System.Threading.Tasks;
using TypeModeling.Domain;

[MustUse]
public interface IHandle { }

[MustUse("控えが残らない")]
public sealed class Receipt { }

public sealed class Order : IHandle
{
    [MustUse("数を捨てると在庫がずれる")]
    public int Count() => 1;

    public Result<int, string> Place() => Result.Succeeded(1);

    public Task<Result<int, string>> PlaceAsync() => Task.FromResult(Place());

    public IHandle Open() => this;
}
//# form DiscardedValue
public static class Use
{
    public static async Task<int> Discard(Order order, Order other)
    {
        order.Count(); // #method
        order.Place(); // #type
        new Receipt(); // #creation
        other?.Place(); // #conditional
        await order.PlaceAsync(); // #await
        order.Open(); // #interface-type
        var kept = order.Count();
        return kept;
    }
}
