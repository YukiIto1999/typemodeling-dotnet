// Value を Some へ cast すると None で例外になるので、cast による取り出しは書けない
//@ expect TYPMOD016 #cast
//# shared
using TypeModeling.Domain;

//# form TryGetValue
public static class Probe
{
    public static int Unwrap(Option<int> found) => ((Some<int>)found.Value).Value; // #cast
}
