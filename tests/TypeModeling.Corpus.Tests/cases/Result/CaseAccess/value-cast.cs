// Value を case 型へ cast すると他の case で例外になるので、null でないと確かめても cast による取り出しは書けない
//@ expect TYPMOD016 #cast
//# shared
using TypeModeling.Domain;

//# form TryGetValue
public static class Probe
{
    public static int Unwrap(Result<int, string> parsed) => parsed.Value == null ? 0 : ((Succeeded<int>)parsed.Value).Value; // #cast
}
