// Value の Some への cast による取り出しを書けない形
// 理由: None での例外
//@ expect TYPMOD016 #cast
//# shared
using TypeModeling.Domain;

//# form TryGetValue
public static class Probe
{
    public static int Unwrap(Option<int> found) => ((Some<int>)found.Value).Value; // #cast
}
