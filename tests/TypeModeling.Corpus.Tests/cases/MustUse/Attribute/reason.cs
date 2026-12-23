// MustUse の型と method への理由の文を添えた付与と理由を省いた付与
// Reason での理由の読み出し
//@ prints 失敗を捨てると検証が抜ける,none,控えが残らない
//# shared
using System.Linq;
using System.Reflection;
using TypeModeling.Domain;

public static class Probe
{
    public static string Run() =>
        Reason(Method("Place")) + "," + Reason(Method("Cancel")) + "," + Reason(typeof(Receipt));

    private static MemberInfo Method(string name) => typeof(Order).GetMethods().Single(method => method.Name == name);

    private static string Reason(MemberInfo member) =>
        member.GetCustomAttributes(typeof(MustUseAttribute), false).OfType<MustUseAttribute>().Single().Reason ?? "none";
}
//# form MustUse
public sealed class Order
{
    [MustUse("失敗を捨てると検証が抜ける")]
    public Result<int, string> Place() => Result.Succeeded(1);

    [MustUse]
    public bool Cancel() => true;
}

[MustUse("控えが残らない")]
public sealed class Receipt { }
