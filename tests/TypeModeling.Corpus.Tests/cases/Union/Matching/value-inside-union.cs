// union の member の中の Value への照合の this への照合への書き換え
//@ prints cat Tama,dog
//# shared
using System.Runtime.CompilerServices;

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
[Union]
public partial struct Pet
{
    partial void Case(Cat value);
    partial void Case(Dog value);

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
[Union]
public partial struct Pet
{
    partial void Case(Cat value);
    partial void Case(Dog value);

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
