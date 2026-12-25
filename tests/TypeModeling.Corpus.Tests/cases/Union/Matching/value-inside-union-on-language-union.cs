// 言語の union の member の中の Value への照合の this への照合への書き換え
//@ requires CSharp15
//@ prints cat Tama,dog
//# shared
public sealed class Cat
{
    public Cat(string name) { Name = name; }

    public string Name { get; }
}

public sealed class Dog { }

public static class Probe
{
    public static string Run() => new Pet(new Cat("Tama")).Kind() + "," + new Pet(new Dog()).Kind();
}
//# form ValueMatching
public union Pet(Cat, Dog)
{
    public string Kind()
    {
        switch (Value)
        {
            case Cat c:
                return "cat " + c.Name;
            case Dog _:
                return "dog";
            default:
                return "none";
        }
    }
}
//# form UnionMatching
public union Pet(Cat, Dog)
{
    public string Kind()
    {
        switch (this)
        {
            case Cat c:
                return "cat " + c.Name;
            case Dog _:
                return "dog";
            default:
                return "none";
        }
    }
}
