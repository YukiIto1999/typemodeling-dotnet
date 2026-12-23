// 型の member は宣言の順に依らず、後で宣言する型と自分の型を持てる
//@ prints Ann;Tokyo;0;3
//# shared
public static class Probe
{
    public static string Run()
    {
        var person = new Person("Ann", new Address("Tokyo", new Person[0]));
        var tree = new Node(new Leaf(), new Node(new Leaf(), new Leaf()));
        return person.Name + ";" + person.Address.City + ";" + person.Address.Residents.Length + ";" + Leaves(tree);
    }

    private static int Leaves(Tree tree)
    {
        var node = tree as Node;
        return node == null ? 1 : Leaves(node.Left) + Leaves(node.Right);
    }
}
//# form RecursiveMembers
public sealed class Person
{
    public Person(string name, Address address) { Name = name; Address = address; }

    public string Name { get; }

    public Address Address { get; }
}

public sealed class Address
{
    public Address(string city, Person[] residents) { City = city; Residents = residents; }

    public string City { get; }

    public Person[] Residents { get; }
}

[TypeModeling.Domain.Closed]
public abstract class Tree { }

public sealed class Node : Tree
{
    public Node(Tree left, Tree right) { Left = left; Right = right; }

    public Tree Left { get; }

    public Tree Right { get; }
}

public sealed class Leaf : Tree { }
//# form RecursiveMembers from CSharp9
#if NETSTANDARD2_0
namespace System.Runtime.CompilerServices
{
    // netstandard2.0 は init が求める IsExternalInit を持たないので、利用側の polyfill を置く
    internal static class IsExternalInit
    {
    }
}
#endif

public sealed record Person(string Name, Address Address);

public sealed record Address(string City, Person[] Residents);

[TypeModeling.Domain.Closed]
public abstract record Tree;

public sealed record Node(Tree Left, Tree Right) : Tree;

public sealed record Leaf : Tree;
