// null でないと確かめても Value の case 型への cast による取り出しを書けない形
// 理由: 他の case での例外
//@ expect TYPMOD016 #cast
//# shared
using TypeModeling.Domain;

//# form TryGetValue
public static class Probe
{
    public static int Unwrap(Result<int, string> parsed) => parsed.Value == null ? 0 : ((Succeeded<int>)parsed.Value).Value; // #cast
}
