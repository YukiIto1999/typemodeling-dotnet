// MustUse の値を _ への代入で受けたときの報告の無さ(捨てる意図の明示)
//@ prints placed
//# shared
using TypeModeling.Domain;

public static class Order
{
    [MustUse]
    public static int Count() => 1;

    public static Result<int, string> Place() => Result.Succeeded(1);
}
//# form Discard
public static class Probe
{
    public static string Run()
    {
        _ = Order.Place();
        _ = Order.Count();
        return "placed";
    }
}
