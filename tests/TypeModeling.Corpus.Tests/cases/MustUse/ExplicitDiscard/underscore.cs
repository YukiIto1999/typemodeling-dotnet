// MustUse の値を _ への代入で受けると、捨てる意図を示したので報告しない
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
