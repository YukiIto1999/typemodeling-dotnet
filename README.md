<!-- The wrapper tells assistive technology the language of this document, which Markdown cannot declare. -->
<div lang="en">

[English](README.md) | [日本語](README.ja.md)

# TypeModeling

TypeModeling brings the type features of C# 15, the closed enums planned for C# 16, and part of the type features of F# and Rust to C# projects on every language version from C# 7.3 to C# 15.
[Limitations](#limitations) lists what it gives only through an alternative form or cannot give.
Each feature has a library form that the oldest language version it needs can write and that keeps its meaning when the project raises `LangVersion`.
Once the language has the feature, a diagnostic points at the library form, and its code fix rewrites the code into the language form, as the table below and the [Migration](#migration) section show.
This README is for developers who use the library in their projects.

## Requirements

- Language: C# 7.3 to C# 15
- Runtime: .NET 8 or later, or .NET Framework 4.6.2 or later (the library targets `netstandard2.0`, `net10.0`, and `net11.0`)
- Compiler: Roslyn 4.14 or later (Visual Studio 17.14, .NET SDK 9.0.300), which runs the analyzers and the generators
- Tests: .NET 10 or later for test projects that use `TypeModeling.Testing`

## Features

| Feature | Library form | Language form | Rewrite |
|---|---|---|---|
| Closed hierarchy | `[Closed] public abstract record Shape` | `public closed record Shape` (C# 15) | TYPMOD303 |
| Closed enum | `[Closed] public enum Color` | `public closed enum Color` (planned for C# 16) | None until a compiler implements it |
| Union declaration | `[Union] public partial struct Pet { partial void Case(Cat value); partial void Case(Dog value); }` | `public union Pet(Cat, Dog);` (C# 15) | TYPMOD301, TYPMOD308 |
| Union matching | `pet.Value switch { Cat cat => ... }` | `pet switch { Cat cat => ... }` (C# 15) | TYPMOD302, TYPMOD306 |
| Union from an interface case | `new Pet(animal)` | `animal` (C# 15) | TYPMOD307 |
| Result and Option | `Result<TValue, TFailure>` and `Option<T>`, matched through `.Value` | The same types, matched directly (C# 15) | TYPMOD302 |
| Structural equality | `[Equatable] public sealed partial class Line` | `public sealed record Line(string Code);` (C# 9) | TYPMOD325 |
| Structural ordering | `[Comparable]` | None | None |
| Value object | `[ValueObject] public sealed partial class OrderId` | None | None |
| Unit of measure | `[ValueObject, Quantity] public readonly partial struct Meters` | None | None |
| Non-empty list | `NonEmptyList<T>` | None | None |
| Unit and Never | `Unit`, `Never` | None | None |
| Must-use value | `[MustUse]` | None | None |
| Non-exhaustive type | `[Closed, NonExhaustive] public abstract class Event` | None | None |

## Installation

Check out the repository into the same workspace and pin the version with a `vX.Y.Z` tag on `main`.
The library is not published to a package registry.
A published tag never moves to another commit, and a fix ships as a new version; a withdrawn version keeps its tag and is listed here with the reason and its replacement.

Import the analysis props once, from the `Directory.Build.props` that covers every project of the repository:

```xml
<Project>
  <Import Project="../typemodeling-dotnet/TypeModeling.Analysis.props" />
</Project>
```

The import attaches the analyzer to every C# project under that `Directory.Build.props`, so no project declares an analyzer reference of its own.
Exhaustiveness, generation, and every diagnostic run in the analyzer.
The props also raise CS8509, CS8524, and CS8846, which the compiler reports for a switch expression that misses a value, to errors, and TYPMOD025 and TYPMOD033 on `switch` statements are errors, so a missing case fails the build as a non-exhaustive `match` does in Rust (E0004).
A project that uses the library references the runtime library as usual:

```xml
<ItemGroup>
  <ProjectReference Include="../typemodeling-dotnet/src/TypeModeling/TypeModeling.csproj" />
</ItemGroup>
```

The build fails with an error when the analysis is missing or weakened:

| ID | Cause |
|---|---|
| TYPMOD201 | The analyzer or code fix project is not in the checkout |
| TYPMOD202 | `RunAnalyzers` is `false`, or `RunAnalyzersDuringBuild` is `false` without `RunAnalyzers` set to `true` |
| TYPMOD203 | The analyzer is not among the project's analyzers, for example because a `ProjectReference` or an `Analyzer` item was removed |
| TYPMOD022 | A setting weakens a TypeModeling diagnostic (see below) |
| TYPMOD204 | A C# project of the solution, or a C# project that a project of the solution references, does not import the props (see below) |
| TYPMOD205 | The compiler is older than Roslyn 4.14 (Visual Studio 17.14, .NET SDK 9.0.300), which cannot load the analyzer and the generators |

The build judges the configuration it builds. A defect that exists only in `Release` is found when `Release` is built, and a `Release` build of any project passes these checks only if the analyzer is attached and not stopped or weakened in `Release`. Build each configuration that you ship.

A project that opts out of `Directory.Build.props` (`ImportDirectoryBuildProps` set to `false` before the SDK props or as a global property), or whose nearest `Directory.Build.props` does not import its parent, is not reached by the import, and the project itself cannot detect that.
To make the solution build detect it, add a `Directory.Solution.targets` next to the solution that imports the solution check:

```xml
<Project>
  <Import Project="../typemodeling-dotnet/TypeModeling.Solution.targets" />
</Project>
```

Before it builds anything, `dotnet build` of the solution fails with TYPMOD204 and names each C# project whose `TypeModelingAnalysisState` target is missing, because only the props define that target.
The check starts at the C# projects that the solution lists and follows their `ProjectReference` items, in each target framework that a project builds, through every project that the props reach.
A project that the solution does not list but that a listed project references, directly or through other projects, is therefore checked too, and the error names it with the project that references it.
A reference that only attaches an analyzer (`OutputItemType="Analyzer"`) is not followed.
A build of a single `.csproj` instead of the solution is not checked, and neither is a project that no listed project references.
Architecture-test projects also reference [TypeModeling.Testing](./src/TypeModeling.Testing/).

## Usage

### Closed hierarchy

```csharp
using TypeModeling.Domain;

[Closed]
public abstract record PaymentState
{
    private PaymentState() { }
    public sealed record Pending : PaymentState;
    public sealed record Settled(DateTimeOffset At) : PaymentState;
}

string text = state switch
{
    PaymentState.Pending => "pending",
    PaymentState.Settled(var at) => $"settled at {at}",
};
```

`[Closed]` corresponds to the C# 15 `closed` modifier.
Direct subtypes may be declared anywhere in the same assembly, nested or not and sealed or not.
A switch expression that handles every direct subtype is exhaustive, whatever the shape of its patterns, as in C# 15.
An arm for the base type after every subtype is unreachable, as in C# 15.
A closed class from another assembly is exhausted only when that assembly attaches the analyzer, which records the number of its direct subtypes, and every direct subtype is visible, as C# 15 requires.
The count is recorded for internal closed classes too, so an assembly that sees one through `InternalsVisibleTo` exhausts it the same way.

A `switch` statement without a `default` section over a closed class, a closed enum, the `Value` of a union, or a C# 15 union or `closed` class handles every case, or TYPMOD033 rejects it, as F# and Rust require every `match` to be exhaustive.
A `default` section states that the statement handles only some cases, as `_ => {}` does in Rust, and TYPMOD025 reports a `default` section that only throws while cases stay unhandled.
The code fix of either diagnostic adds the missing sections after the last section.
A subtype that the statement cannot name, such as a `private` nested subtype seen from outside, still arrives as a value, so it counts as an unhandled case and needs a `default` section.
A `switch` whose patterns nest deeper or contain more subpatterns than the analysis limit is not taken as exhaustive: the statement is reported as leaving cases unhandled, and the `switch` expression keeps its CS8509.

A `partial` closed class can list its cases inside itself, as F# lists the cases of a union:

```csharp
using TypeModeling.Domain;

[Closed]
public abstract partial record Shape
{
    public partial record Circle(double Radius);
    public partial record Square(double Side);
}
```

A `partial class` nested directly in a `partial` closed class, or from C# 9 a `partial record` nested directly in a closed `record`, that names no base type becomes a case: the generator adds `sealed` and the closed class as its base type.
TYPMOD059 reports a nested `partial` declaration that the generator cannot complete, such as a struct, an `abstract` declaration, or one with another base type, because it would stay outside the cases without a message.

An explicit conversion from a closed hierarchy whose types are all sealed or closed to an interface that none of them implements is an error (TYPMOD040), as C# 15 specifies with CS0030.
Roslyn 5.12 does not implement that rule yet, so TYPMOD040 checks `closed` classes as well as `[Closed]` ones.

The compiler marks a `closed` class with `IsClosedTypeAttribute` and its constructors with `CompilerFeatureRequiredAttribute`.
When a project declares a `closed` class and the compiler finds no usable copy of these attributes in the project or its references, the generator adds the missing ones as internal types: `IsClosedTypeAttribute` on `netstandard2.0` and `net10.0`, and `CompilerFeatureRequiredAttribute` on `netstandard2.0`.
The compiler ignores the copy that the generator added to a referenced assembly, even one that is visible through `InternalsVisibleTo`, so each project that declares a `closed` class gets its own.
A generator cannot see what another generator adds, so a polyfill generator that adds the same attribute to the project, such as PolySharp with `CompilerFeatureRequiredAttribute`, makes the build fail with CS0101.
Exclude the attribute from that generator, for PolySharp with `<PolySharpExcludeGeneratedTypes>System.Runtime.CompilerServices.CompilerFeatureRequiredAttribute</PolySharpExcludeGeneratedTypes>`.

### Closed enum

```csharp
using TypeModeling.Domain;

[Closed]
public enum Color
{
    Red,
    Green,
    Blue,
}
```

`[Closed]` on an enum corresponds to the `closed` enum planned for C# 16.
A switch expression that handles every named member is exhaustive.
A closed enum needs a member for 0, converts only from constants of its members, and allows an operator that returns it only over constants that produce a member.
C# 15 has no closed enums, and Roslyn 5.12 rejects `closed enum` even with `LangVersion` `preview`, so the `[Closed]` form stays until a compiler implements them.
If the proposal changes its meaning before then, the `[Closed]` form keeps the meaning of the current proposal, and TYPMOD018, TYPMOD019, and TYPMOD020 keep their conditions.
When a compiler implements closed enums, the meaning, those diagnostics, and a rewrite to `closed enum` are reviewed against it before C# 16 enters the supported range, and the changelog states each difference as a migration note.

### Union

```csharp
using System.Runtime.CompilerServices;

[Union]
public partial struct Pet
{
    partial void Case(Cat value);
    partial void Case(Dog value);
}

Pet pet = new Cat("Tama");
string name = pet.Value switch
{
    Cat cat => cat.Name,
    Dog dog => dog.Name,
};
```

Each `partial void Case(T value);` names a case type, from C# 7.3, and the declaration corresponds to the C# 15 union declaration `public union Pet(Cat, Dog);`.
The generator adds the members of the C# 15 lowering, which are a constructor for each case, the `Value` property, and `IUnion`.
A case type can be `null` when it is a nullable value type such as `int?`, a reference type annotated with `?` or declared outside a nullable annotation context, or a type parameter without a `notnull`, `struct`, or `unmanaged` constraint.
The type of the generated `Value` and the diagnostics on a switch expression on it depend on that, as the following table shows.

| A case type can be `null` | `Value` in C# 7.3 | `Value` from C# 8 | Switch expression on `Value` without a `null` arm | `null` arm after arms for every case type |
|---|---|---|---|---|
| No | `object` | `object` | None | None |
| Yes | `object` | `object?` | TYPMOD028 (Warning, CS8655) | None |

From C# 8, `Value` has the default null state that C# 15 gives it, and C# 7.3 has no nullable annotations, so `Value` is `object` there.
A union with a case of a value type, such as `int` or `int?`, also gets `HasValue` and a `TryGetValue(out T value)` for each case type, the non-boxing access members of C# 15, and reads an `int?` case as `int`.
It holds each value-type case in a field of its own, so `HasValue`, and `TryGetValue` and the C# 15 patterns for a value-type case type, read the case without boxing.
Reading `Value` boxes a value-type case, and so do `TryGetValue` and the C# 15 patterns for a reference case type, such as `IComparable`, when the union holds a value-type case.
A C# 15 union declaration boxes its value-type cases, so a separate diagnostic, TYPMOD308, offers the rewrite of such a union; to keep it from boxing, leave it declared with `Case` in C# 15.
Before C# 15 it also adds an implicit conversion from each case type that C# allows a conversion from, so a union from an interface case is built with `new Pet(animal)`.
It adds no equality, and a union whose cases are all reference types gets no other members, so it keeps its members when it is rewritten to a union declaration.
On `netstandard2.0` and `net10.0`, the generator adds `UnionAttribute` and `IUnion` to each assembly as internal embedded types, and on `net11.0` the union uses the types of the BCL.
Before C# 15, match a union through its `Value`, or read a value-type case through `TryGetValue` to avoid boxing it.
Roslyn 5.12 rejects a property pattern on a union type before C# 15, so TYPMOD027 reports `{ Value: p }` on a union, and a type pattern on the union itself changes its meaning in C# 15, so TYPMOD026 rejects it.
A switch on `Value`, alone or inside a tuple, is exhaustive when it handles every case type.
TYPMOD028 reports such a switch expression that does not handle `null` when a case type can be `null`, as C# 15 reports CS8655.
A `null` arm after arms for every case type stays reachable, because the `Value` of a `default` union is `null`, so TYPMOD006 does not report it, as C# 15 accepts it.
The `default` of a union declared with `Case` or with the C# 15 `union` keyword holds no case when none of its case types can be `null`, so TYPMOD015 rejects `default` and `new Pet()` of it; build such a union from a case value.
The TYPMOD304 code fix turns a type whose case constructor has an attribute that a method cannot take, such as `[JsonConstructor]`, into a custom union with constructors of its own, which is declared with neither `Case` nor `union`, so TYPMOD015 no longer rejects its `default`.
TYPMOD016 rejects a cast of the `Value` of any union to a case type or a narrower type, such as `(Cat)pet.Value`, which throws for another case, and does not report a cast to a common base type or `object`, `as`, or a pattern; match the union instead, or call its `TryGetValue` when it has one.
With C# 15 the same declaration and the same matches compile with the same meaning, and the diagnostics offer the rewrite: TYPMOD301 for a declaration whose cases are all reference types, TYPMOD308 for one with a value-type case, and TYPMOD302 and TYPMOD306 for the matches.

### Non-exhaustive types

```csharp
using TypeModeling.Domain;

[Closed, NonExhaustive]
public abstract class Event { }
public sealed class Started : Event { }
public sealed class Stopped : Event { }

[NonExhaustive]
public sealed class Options
{
    private Options(string name) { Name = name; }

    public static Options Default { get; } = new("default");

    public string Name { get; }
}

// In another assembly
string text = @event switch
{
    Started _ => "started",
    Stopped _ => "stopped",
    _ => "unknown",
};
```

`[NonExhaustive]` corresponds to Rust's `#[non_exhaustive]`: a library that marks a public type with it can add cases and members later without breaking other assemblies.
Outside the assembly that declares it, a match on a closed class, a closed enum, or a union marked `[NonExhaustive]` needs an arm that accepts every value, such as `_ => ...` or a `default` section, even when it names every current case, or TYPMOD034 rejects it.
Outside that assembly, a class or struct marked `[NonExhaustive]` is not built with `new` or `with`, taken apart with `Deconstruct` or a positional pattern, or derived from, or TYPMOD035 rejects it, so other assemblies use the members that it declares to build it.
Inside the declaring assembly the attribute changes nothing.

### Result

```csharp
using TypeModeling.Domain;

Result<Order, OrderFailure> Place(Cart cart)
{
    if (Price(cart).IsFailed(out var failed, out var price))
        return failed;

    return price > Limit
        ? Result.Failed<OrderFailure>(new OrderFailure.OverLimit(price))
        : Result.Succeeded(new Order(cart, price));
}

string text = Place(cart).Value switch
{
    Succeeded<Order>(var order) => order.ToString(),
    Failed<OrderFailure>(var failure) => failure.ToString(),
};
```

`Result<TValue, TFailure>` is a C# 15 union type whose case types are `Succeeded<TValue>` and `Failed<TFailure>`.
`Failed<TFailure>` carries only the failure type, so `IsFailed` passes a failure to a result of another value type unchanged.
`Result.Succeeded` and `Result.Failed` infer the type arguments, and a new failure of a closed hierarchy names its base type, as in `Result.Failed<OrderFailure>(...)`.
C# cannot infer the type of the other side from a value of one case, so a lambda passed to `Bind` that returns both cases states its return type, as in `Result<int, string> (x) => x > 0 ? Result.Succeeded(x) : Result.Failed("negative")` (from C# 10), or a method with a stated return type is passed instead.
`Map`, `Bind`, `MapFailure`, query expressions, and `Match` compose results.
`Sequence` stops at the first failure, while `Accumulate` and `Zip` collect every failure in a `NonEmptyList<TFailure>`.
The internal tag fixes 0 as uninitialized. `HasValue` is the only safe initialization-status query: it returns `false` for a `default` result, not a business failure or an absent payload. Every payload or case projection and semantic observation (`Value`, both `TryGetValue` overloads, `IsFailed`, `Match`, equality, hashing, and string conversion) throws `InvalidOperationException` on an uninitialized result. Equality checks both operands, even when their cases differ; an uninitialized result also rejects comparison with `null` or an unrelated object. A constructed success or failure with a permitted `null` payload remains initialized and keeps its distinct case.
TYPMOD015 rejects `default` and a parameterless construction of a `Result`, and TYPMOD016 rejects a cast of its `Value` to a case type, which throws for the other case.
C# cannot forbid the `default` of an array element or an uninitialized field, so TYPMOD015 does not report them, and observing such a result throws as above.
In C# 15, the `null` pattern (`result is null` or a `null` arm) reads `HasValue` and matches an uninitialized result, while a case pattern and a `switch` with case arms throw, with or without a `_` arm.
A case pattern applies only to an expression whose type is `Result`, so `boxed is Succeeded<int>` is `false` for a result stored in an `object`.

### Option

```csharp
using TypeModeling.Domain;

Option<Customer> Find(CustomerId id)
{
    if (customers.TryGetValue(id, out var customer))
        return Option.Some(customer);

    return Option.None;
}

string name = Find(id).Map(customer => customer.Name).ValueOr("guest");
```

`Option<T>` is a C# 15 union type like `Result`, whose case types are `Some<T>` and `None`.
`Option.Some(value)` returns `Option<T>`, so calls chain as in `Option.Some(5).Map(x => x + 1)`, and `found ? Option.Some(x) : Option.None` has the type `Option<T>`.
`default(Option<T>)` holds `None`, so an option has no uninitialized state.
`TryGetValue` and `IsNone(out var value)` read the value only after they check the case.
The combinators follow `Result`: `Map`, `Bind`, `Filter`, `Or`, `ValueOr`, `Match`, `Zip`, `Traverse`, and query expressions.
`ToResult` turns an option into a `Result`, and `ToOption` and `ToNullable` convert from and to nullable values.

### Value object

```csharp
using TypeModeling.Domain;

[ValueObject]
public sealed partial class OrderId
{
    public static Result<OrderId, OrderIdFailure> Parse(Guid raw)
    {
        if (raw == Guid.Empty)
            return Result.Failed<OrderIdFailure>(new OrderIdFailure.Empty());

        return Result.Succeeded(new OrderId(raw));
    }
}

Result<OrderId, OrderIdFailure> id = OrderId.Parse(input);
```

`[ValueObject]` marks a `sealed partial class` or a `readonly partial struct`, from C# 7.3.
Its one `public static` method `Parse` takes the underlying value and returns a `Result` of the type itself, and its parameter type is the underlying type; TYPMOD002 reports a missing or mismatched `Parse` and says why.
The generator adds a private constructor from the underlying value, a get-only `Value`, `IEquatable<T>`, `Equals`, `GetHashCode`, `==`, and `!=` by the underlying value, and `ToString()` unless the type declares one.
When the project references System.Text.Json and the type has no `[JsonConverter]`, it also adds a JSON converter that writes the bare underlying value and reads it through `Parse`.
The converter takes the JSON metadata of the underlying type from the serializer options, so trimming and native AOT give no warning.
A source-generated `JsonSerializerContext` must also know the underlying type, as in `[JsonSerializable(typeof(string))]`, and must be in another project than the value object, because the System.Text.Json generator does not see the `[JsonConverter]` that this generator adds in the same project.
`Parse` calls the private constructor after it validates the input, so it may normalize the input too.

A `Parse` that takes two or more by-value parameters, such as `Parse(int low, int high)`, makes a multi-field value object, as a private record does in F# and a struct with private fields does in Rust.
`Parse` then guards the invariants between the fields, such as a lower bound that does not exceed the upper bound.
The generator adds a get-only property for each parameter, named in Pascal case (`Low`, `High`), a private constructor from the parameters, `Deconstruct`, equality over all fields, `ToString()` in the record form `Interval { Low = 1, High = 3 }`, and a JSON converter that writes an object of the fields and reads it through `Parse`.
The converter follows `PropertyNamingPolicy` and `PropertyNameCaseInsensitive`, and rejects a missing or unknown property, and a name that repeats within one object at any depth of the value, with `JsonException`.
A multi-field value object has no `Value`, `[Comparable]` orders it by its fields in the order of the parameters, and `[Quantity]` does not apply to it.
TYPMOD051 rejects a parameter whose property would have the name of the type, of a generated or `object` member, or of the property of another parameter.

TYPMOD023 keeps `Parse` the only way to make or change a value.
It checks the final compilation, including the code that another generator adds to the partial, and rejects a declaration that is not a `sealed partial class` or a `readonly partial struct`, that has a base type, that sits in a type that is not `partial`, or that declares a constructor other than the generated one, another member named like the generated `Value` or a field property, or a field, property, or indexer that code can write.
TYPMOD024 rejects a `new` of a value object outside the members of the value object itself, including code from another generator and code that is marked as generated.
Other types cannot reach the private constructor anyway, so the rule covers the nested types: `public static OrderId Empty => new OrderId(Guid.Empty)` in a nested `Defaults` class does not compile.
A `new` inside a member of the type itself is accepted, including a lambda or an initializer there, such as `public static Generation First { get; } = new Generation(1)`.
Such a construction cannot fail, so it returns the value without a `Result`, and the type and its tests keep the value inside what `Parse` accepts.
A struct value object also records whether `Parse` made it: the `Value` of a `default` struct throws `InvalidOperationException`, a `default` struct equals no parsed value, and TYPMOD032 rejects `default` and a parameterless `new` of it.
C# cannot forbid the `default` of an array element or an uninitialized field, so those are not reported.
Reflection and unsafe code can still create an uninitialized instance.

`[Comparable]` on a value object adds `IComparable<T>`, `IComparable`, and the four ordering operators by the underlying value.
`[Quantity]` on a value object whose underlying type is a number adds `+` and `-` of two values, `*` and `/` by a number, and `/` of two values, which returns the bare ratio, as F# units of measure attach to numbers.
Each result that is a value object passes through `Parse`, which makes a rejected result throw `ArithmeticException`.
TYPMOD056 reports `[Quantity]` on a type that is not a value object or whose underlying type is not a number.

The `[ValueObject<T>]` record form of 0.5 is removed; TYPMOD305 rejects it and rewrites it (see [Migration](#migration)).

### Structural equality and ordering

```csharp
using TypeModeling.Domain;

[Equatable, Comparable]
public sealed partial class Line
{
    public Line(string code, int quantity)
    {
        Code = code;
        Quantity = quantity;
    }

    public string Code { get; }
    public int Quantity { get; }
}

Line more = line.WithQuantity(line.Quantity + 1);
```

`[Equatable]` on a concrete `partial class` seals it and derives equality over its members, a record-style `ToString()`, and a `WithX(value)` copy for each get-only auto-property that is not private, as an F# record has them.
From C# 9 a positional `record` gives the same, and TYPMOD325 rewrites such a class to one, together with the closed class it is a case of and the other cases.
TYPMOD057 reports a member that the derived equality compares by reference, such as an array.
When each such member is a one-dimensional array or a list whose items compare by value, the code fix of TYPMOD057, and of TYPMOD031 on the `record` case of a closed class or a union, writes `Equals` and `GetHashCode` that compare the items in order.
`[Comparable]` on a `partial` class, struct, closed class, or union derives `IComparable<T>`, `IComparable`, and the four ordering operators, and gives a class or struct without `[Equatable]` the same structural equality.
Values of one type compare member by member in declaration order, the cases of a closed class by the order of their nested declarations, and the cases of a union by the order of its `Case` declarations, as F# compares union cases by their position.
TYPMOD055 reports a type whose order cannot be derived, such as one with a member without an order or a case declared outside the file of the closed class.

### Other types

`NonEmptyList<T>` is an immutable list that has at least one item by construction, and `NonEmptyList.FromSequence` returns `null` for an empty sequence.
`==` and `!=` compare two lists by their items in order, as `Equals` does.
Its JSON form is an array, reading rejects an empty one, and a source-generated `JsonSerializerContext` must also know the item type.
With native AOT, a list whose items are value types also needs its converter on that context, as in `[JsonSourceGenerationOptions(Converters = [typeof(NonEmptyListJsonConverter<int>)])]`, because native AOT has no code for a converter built at run time; without it, using that list throws a `NotSupportedException`.
On .NET 8 and 9, which use the `netstandard2.0` build, publishing with native AOT also reports IL3050 for that list type.
`var (head, tail) = list;` binds its first item and the rest, and from C# 11 list patterns for one item and for two or more items make a `switch` exhaustive.
`Unit` is the type of a success without a value, and `Never` is a type that has no value.
A `switch` needs no arm for a case that holds `Never`, such as `Failed<Never>` in `Result<int, Never>`, and TYPMOD029 rejects `null`, `default`, and casts that would make a `Never`.
`[MustUse]` on a type or a method makes discarding its value a warning, as `#[must_use]` does in Rust, `[MustUse("reason")]` shows the reason in the warning, and `Result` carries it.
An assertion of TUnit, xUnit, MSTest, or Shouldly that returns the value it checked, as in `await Assert.That(result).IsEqualTo(expected);`, needs no discard.

## Diagnostics

| ID | Severity | Rule | C# counterpart |
|---|---|---|---|
| TYPMOD002 | Error | A value object has one `Parse` with the required signature | None |
| TYPMOD003 | Error | A closed class is declared `abstract` | `closed` is implicitly abstract |
| TYPMOD004 | Error | A direct subtype of a closed class is in the same assembly | CS9382 |
| TYPMOD005 | Error | A direct subtype of a closed class uses every type parameter in its base type | CS9383 |
| TYPMOD006 | Error | No arm or case label follows arms that already exhaust a closed type | CS8510 |
| TYPMOD007 | Error | A union declaration is a partial struct | Union declarations are structs |
| TYPMOD008 | Error | A union declaration has no instance field, auto-property, or field-like event | CS9373 |
| TYPMOD009 | Error | A union declaration has no public non-partial constructor with one parameter | CS9374 |
| TYPMOD010 | Error | A constructor of a union declaration calls another constructor with `this(...)` | CS9375 |
| TYPMOD011 | Error | A union declaration does not use a union member provider | CS9387 |
| TYPMOD012 | Error | A union type has a union creation member | CS9385 |
| TYPMOD013 | Error | A union type has a public `object` property named `Value` | CS9386 |
| TYPMOD014 | Error | The types that contain a union declaration are partial | None |
| TYPMOD015 | Error | A union whose `default` holds no case, such as `Result` or a `[Union]` struct, is not built by `default` or a parameterless construction | None |
| TYPMOD016 | Error | The `Value` of a union, such as `Result`, `Option`, or a `[Union]`, is not cast to a case type | None |
| TYPMOD017 | Warning | A `[MustUse]` value is not discarded by an expression statement | Rust `#[must_use]` |
| TYPMOD018 | Error | A closed enum has a member for 0 | Closed enums (C# 16) |
| TYPMOD019 | Error | A conversion to a closed enum comes from a constant of a member | Closed enums (C# 16) |
| TYPMOD020 | Error | An operator that returns a closed enum produces a member from constants | Closed enums (C# 16) |
| TYPMOD021 | Off by default | A switch over a closed type or a union `Value` names its cases and has no arm that accepts a case added later | None |
| TYPMOD022 | Error | No setting lowers the severity of a TypeModeling diagnostic or suppresses it | None |
| TYPMOD023 | Error | A value object is a `sealed partial class` or a `readonly partial struct` without a base type, inside `partial` types, that declares no constructor, no member named like the generated `Value` or a field property, and no writable field, property, or indexer | None |
| TYPMOD024 | Error | A value object is built with `new` only inside its own members; other code uses `Parse` | None |
| TYPMOD025 | Error | A `switch` statement over a closed type whose `default` section only throws handles every case | CS8509 |
| TYPMOD026 | Error | Before C# 15, a type pattern or an `is` type test does not apply to a union value itself, because C# 15 applies it to the `Value` | None |
| TYPMOD027 | Warning | Before C# 15, a union is not matched with a `{ Value: p }` property pattern, which Roslyn 5.12 rejects | None |
| TYPMOD028 | Warning | A switch expression over the `Value` of a union whose case type can be `null` handles `null` | CS8655 |
| TYPMOD029 | Error | No value of a type that holds none, such as `Never`, is made by `null`, `default`, a cast, or a parameterless construction | None |
| TYPMOD030 | Warning | A closed class, its subtypes, and the case types of a union have no writable field, property, or indexer | None |
| TYPMOD031 | Warning | A `record` that is a case of a closed class or a union has no member that equality compares by reference | None |
| TYPMOD032 | Error | A struct value object is not built by `default` or a parameterless construction | None |
| TYPMOD033 | Error | A `switch` statement without a `default` section over a closed type or a union `Value` handles every case | Rust E0004 |
| TYPMOD034 | Error | Outside its assembly, a match on a `[NonExhaustive]` type has an arm that accepts every value | Rust E0004 |
| TYPMOD035 | Error | Outside its assembly, a `[NonExhaustive]` class or struct is not built, copied with `with`, taken apart, or derived from | Rust E0639 |
| TYPMOD040 | Error | A closed hierarchy is not cast to an interface that none of its types implements | CS0030 |
| TYPMOD050 | Error | A `Result` or an `Option` whose type argument cannot be compared is not ordered | None |
| TYPMOD051 | Error | Each `Parse` parameter of a multi-field value object names a property distinct from the type, the generated and `object` members, and the other parameters | None |
| TYPMOD055 | Error | A `[Comparable]` type has an order for each member and each case | None |
| TYPMOD056 | Error | `[Quantity]` marks a value object whose underlying type is a number | None |
| TYPMOD057 | Warning | An `[Equatable]` type has no member that equality compares by reference | None |
| TYPMOD059 | Error | A nested `partial` case declaration in a closed class can take the closed class as its base type | None |
| TYPMOD101 | Suppression | Removes CS8509 from a switch expression that handles every value of a closed type | CS8509 |
| TYPMOD102 | Suppression | Removes CS8524 from a switch expression that handles every member of a closed enum | CS8524 |
| TYPMOD103 | Suppression | Removes CS8846 from a switch expression whose arms without `when` handle every value of a closed type | CS8846 |
| TYPMOD201 | Error | The checkout contains the analyzer and code fix projects | None |
| TYPMOD202 | Error | The build does not stop the analyzer with `RunAnalyzers` or `RunAnalyzersDuringBuild` | None |
| TYPMOD203 | Error | The analyzer is among the analyzers of the project | None |
| TYPMOD204 | Error | Every C# project that the solution builds imports `TypeModeling.Analysis.props` | None |
| TYPMOD205 | Error | The compiler is Roslyn 4.14 or later | None |
| TYPMOD301 | Info | With C# 15, a `[Union]` struct that lists its cases with `Case` is written as a union declaration | Union declarations |
| TYPMOD302 | Info | With C# 15, a match on the `Value` of a union is written as a match on the union | Union patterns |
| TYPMOD303 | Info | With C# 15, a `[Closed]` abstract class is written with the `closed` modifier | `closed` modifier |
| TYPMOD304 | Error | A `[Union]` struct lists its cases with `partial void Case` instead of the removed partial constructors | None |
| TYPMOD305 | Error | A value object uses `[ValueObject]` instead of the removed `[ValueObject<T>]` record form | None |
| TYPMOD306 | Info | With C# 15, a match on a union inside a case of another union is written as one nested pattern | Union patterns |
| TYPMOD307 | Info | With C# 15, a union built with `new` from a value of an interface case is written as the value | Union conversions |
| TYPMOD308 | Info | With C# 15, a `[Union]` struct with a value-type case is written as a union declaration, which boxes that case | Union declarations |
| TYPMOD325 | Info | With C# 9, an `[Equatable]` class that a positional record can replace, and the closed class it is a case of, are written as records | Positional records |

TYPMOD101, TYPMOD102, and TYPMOD103 are suppressors: they remove the compiler's warning from a switch expression that C# 15 judges exhaustive, and report nothing themselves.

### Weakened diagnostics

TYPMOD022 reports a setting that lowers a TypeModeling diagnostic below its default severity or hides it, so a build cannot pass by switching a diagnostic off.
Settings that cannot take effect, such as a wildcard like `dotnet_diagnostic.TYPMOD*.severity`, are not reported, and the diagnostics they name stay errors.
The diagnostic is `NotConfigurable`, so `NoWarn`, `.editorconfig`, a ruleset, and `#pragma` cannot suppress it.
It reports these settings:

- `dotnet_diagnostic.<id>.severity` in an `.editorconfig` or a global config that lowers the diagnostic, for example to `none`, `silent`, `suggestion`, or `warning` for an error.
- `dotnet_analyzer_diagnostic.severity` or `dotnet_analyzer_diagnostic.category-TypeModeling.severity` set to `none`, `silent`, or `suggestion`.
- `NoWarn` or another compiler setting that suppresses or lowers a diagnostic.
- A `#pragma warning disable` of a TypeModeling diagnostic, or a bare `#pragma warning disable`, also when a `restore` closes it.
- A `SuppressMessage` or `UnconditionalSuppressMessage` of a TypeModeling diagnostic, on the assembly, the module, a type, a member, or a parameter, also when `Scope` and `Target` narrow it.

TYPMOD021 is off by default, so it is not guarded, and a project that enables it may turn it off again in a scope.
A `SuppressMessage` at assembly scope that names TYPMOD022 itself suppresses even this diagnostic, because the compiler applies it to every diagnostic.
A narrower one that names TYPMOD022 is reported without a source location, outside the scope it would hide.

### Explicit cases

C# lets a switch over a closed type end with a catch-all arm, and TypeModeling keeps that behavior by default.
A catch-all arm also accepts a case added later, so the compiler no longer reports the switch as missing a case.
TYPMOD021 rejects such arms, is disabled by default, and is enabled through the standard diagnostic configuration, for example in a `.globalconfig` that the project includes:

```ini
is_global = true
dotnet_diagnostic.TYPMOD021.severity = error
```

TYPMOD021 checks switch expressions and switch statements.
The input of the switch, or an element of a tuple input, is protected when its type is a closed class, a closed enum, a type parameter constrained to a closed class, or the `Value` of a union such as `Result`.
A protected input is checked even when no arm names a case, so `state switch { _ => 1 }` and a `default:` label are rejected.
A tuple switch's `default:` label reports each distinct protected family it hides, rather than choosing one tuple element.
A position inside a case, such as the payload of `Succeeded<T>(var value)` or a property of a case, is checked only where some arm names a case of it, so a payload that the switch does not branch on may be bound or discarded.
An arm is also rejected at its own pattern when the pattern leaves a protected position beneath it unwritten, because it accepts a case added later there.
`_` or `var pair` over a tuple input that has a protected element, and `Done` or `Done { }` where another arm branches on the payload of `Done`, are rejected, once for each distinct protected type they hide.
A `default:` label is judged like `_`, so over an input that is not protected it is rejected when it hides a protected position that another case branched on, and it reports each distinct protected family once.
When a position names cases from nested closed hierarchies, `default:` reports each activated hierarchy, not just the outer family.
An arm that writes the position, such as `Done(var state)`, is judged at that position, and an arm that cannot match the case, such as `Skipped`, is accepted.
An arm that only tests a type, such as `Base` or `IDisposable`, is judged by whether a value of its type can also be a value of the case that another arm branched on, using the C# identity, reference, boxing, and unboxing conversions in both directions.
Variance counts, so `case IOut<object>` after `case Covariant { State: ... }` is rejected when `Covariant` implements `IOut<string>` and `IOut<T>` is covariant.
A class that is not sealed and an interface can share a value, and so can two interfaces, while a sealed class, a struct, or an array and an interface it cannot be converted to cannot, so that arm is accepted.
Numeric and user-defined conversions never count, and a type parameter is treated as able to share a value with any type.
Patterns name the same position when they read the same value, however they are written.
An element of a tuple is one position whether it is written by position, by element name, or as `Item1`.
A property that a derived type inherits or overrides is one position whether it is written on the derived type or on the base type, and `{ A.B: p }` and `{ A: { B: p } }` name the same position.
A record's positional parameter and the property of the same name are one position when the compiler generated the record's `Deconstruct` in the same compilation.
A property written on two unrelated derived types is one position for each type, so naming the cases through one type does not protect the other.
An interface property and the public property that a sealed class or a struct uses to implement it are one position, in either order of writing.
A class that is not sealed can be derived and re-implement the interface, and a public property can differ from an explicit implementation, so those properties stay separate positions, and an arm that writes one and omits an active other is rejected.
A property that a derived type hides with `new`, a hand-written `Deconstruct`, and an extension `Deconstruct` are separate positions, so an arm that writes one and omits an active other is rejected.
The `Deconstruct` of a record from a referenced assembly is treated the same way, even when its parameter names and a `CompilerGenerated` attribute match a property, because metadata does not show whether the compiler generated it or what it returns.
A switch over such a record therefore has to write each position in one form, either `Lamp(Signal.Red, _)` or `{ Light: Signal.Red }`, and an arm that mixes the two forms is rejected.
An arm is rejected when its pattern can accept a case added later, that is, `_`, `var x`, the type itself, a base type of it, `object`, a relational pattern on an enum, `not` of a case, and a property or positional pattern that names no case, alone or combined by `or` and `and`.
Patterns that name cases are accepted, such as `A or B`, `A and { ... }`, `Settled(var at)`, and `null`.
A closed class that contains closed classes counts at each level, so `Circle => ..., Rect.Square => ..., Rect => ...` rejects the last arm.
A switch expression arm with a `when` clause that is not the constant `true` is accepted, because the compiler does not count it toward exhaustiveness and still reports a missing case.
A switch statement has no such compiler check, so a guarded catch-all label is rejected too.
A protected position inside `not` or inside a list pattern, and a list pattern on a protected position, cannot be verified, so they are rejected whenever the switch branches on that position.
Write such cases positively, outside `not` and list patterns.
The diagnostic does not examine `is` expressions and `if` chains, and it recognizes a union only when the switch input is its `Value` expression itself, with C# 15 the union value itself, or a local that is initialized with one of them and is never assigned again or passed by `ref` or `out`.

## Migration

Each rewrite from a library form to a language form, or from a removed form to the current one, is a diagnostic with a code fix.
The Info diagnostics appear once the project's `LangVersion` has the language form, so raising `LangVersion` shows what can be rewritten.
The Error diagnostics report the forms of 0.5 that 0.6.0 removes, and their rewrites keep the language version.

| ID | From | Before | After |
|---|---|---|---|
| TYPMOD304 | C# 7.3 | `[Union]` with `public partial Pet(Cat value);`, also beside `partial void Case(Dog value);` or with an attribute that only constructors take, such as `[JsonConstructor]` | `partial void Case(Cat value);`; a type with such an attribute becomes a custom union whose cases, including the `Case` declarations, are public constructors such as `public Pet(Cat value) => this.Value = value;`, each with an implicit conversion below C# 15, and which declares `public object? Value { get; }` and `IUnion` |
| TYPMOD305 | C# 7.3 | `[ValueObject<Guid>] public sealed partial record OrderId` with `private static Result<Guid, OrderIdFailure> Parse(Guid raw)` | `[ValueObject] public sealed partial class OrderId` with `public static Result<OrderId, OrderIdFailure> Parse(Guid raw) => Validate(raw).Map(validated => new OrderId(validated));`, which wraps the old `Parse` renamed to `Validate`; calls of `Create` become calls of `Parse` |
| TYPMOD325 | C# 9 | `[Equatable] public sealed partial class Line` with get-only properties and a constructor | `public sealed record Line(string Code, int Quantity);`; `line.WithQuantity(2)` becomes `line with { Quantity = 2 }`. When the class is a case of a closed class, the closed class and all its cases become records in one step, and `==` between two values of the closed class becomes `object.ReferenceEquals`, which it meant before |
| TYPMOD301 | C# 15 | `[Union] public partial struct Pet { partial void Case(Cat value); partial void Case(Dog value); }` | `public union Pet(Cat, Dog);` |
| TYPMOD308 | C# 15 | `[Union] public partial struct Id { partial void Case(int value); partial void Case(string value); }`, `id.TryGetValue(out int number)` | `public union Id(int, string);`, `id is int number` |
| TYPMOD302 | C# 15 | `pet.Value switch { Cat cat => ... }` | `pet switch { Cat cat => ... }` |
| TYPMOD306 | C# 15 | `outcome.Value switch { Adopted adopted => adopted.Pet.Value switch { Cat cat => ..., Dog dog => ... }, Error error => ... }` | `outcome switch { Adopted(Cat cat) => ..., Adopted(Dog dog) => ..., Error error => ... }` |
| TYPMOD307 | C# 15 | `new Pet(animal)` | `animal` |
| TYPMOD303 | C# 15 | `[Closed] public abstract record Shape` | `public closed record Shape` |

Some code keeps its form, because the rewrite would change its meaning or the code does not compile in the first place:

- An `[Equatable]` class that a record would compare, print, or copy differently, such as one with a private field, a hand-written `Equals`, a member named `Clone`, an attribute on an accessor, a property that hides one of a base class, a base class that is not a closed class, or a constructor that does more than assign its parameters to properties of the same type, gets no TYPMOD325. Neither does a closed class with a property of its own or with a case that is not such an `[Equatable]` class, because a record and a class cannot derive from each other.
- A declaration that already has an error, such as a `[Closed]` class that is not `abstract` (TYPMOD003) or a `[Union]` struct with an instance field (TYPMOD008), is not rewritten.
- A match on `Value` stays when a union pattern would mean something else or would not compile: a type pattern that no case type is compatible with, a pattern that binds a whole tuple of `Value`s such as `var pair`, a pattern that no value is left for, such as `is not (Cat or Dog or null)`, an `is` in an expression tree, or a match on `base.Value`. A tuple matched by position, as in `(pet.Value, light.Value) switch { (Cat c, On) => ... }`, becomes `(pet, light) switch { (Cat c, On) => ... }`.
- Nested matches stay nested when one pattern would give another result: an inner match that leaves out values which a later arm or the `default` of the outer one would take, or an inner `switch` expression that converts the value of an arm to its own type first, as `1` next to `2L` does.
- Nested matches also stay nested when they contain a directive such as `#if`, when an earlier arm of the outer match already takes a value of an inner arm, or when an inner section uses a local variable of another.
- A type stays as it is when another source generator or tool writes a part of it, because that part would keep the old kind of declaration.

Raising `LangVersion` alone keeps the code compiling with the same meaning, so the rewrite to the language forms can happen at any time.
`dotnet format` applies every fix of the listed diagnostics across the solution in one run.
For example, after raising `LangVersion` to 15:

```sh
dotnet format analyzers App.slnx --diagnostics TYPMOD301 TYPMOD302 TYPMOD303 TYPMOD306 TYPMOD307 TYPMOD308 TYPMOD325 --severity info
```

In a project that builds several target frameworks, the command rewrites a declaration or a match only when every one of them reports it, so no target framework gets syntax that it cannot compile.
For `netstandard2.0;net10.0`, set `LangVersion` for the whole project, and define `System.Runtime.CompilerServices.IsExternalInit` for `netstandard2.0`, which a positional record needs; without it the command leaves the TYPMOD325 classes as they are.

The TYPMOD308 rewrite changes how a union with a value-type case holds it.
A `[Union]` struct holds a value-type case, such as `int`, `int?`, or a type parameter without a `class` constraint, without boxing, and a C# 15 union declaration boxes every case into one `object`.
Leave TYPMOD308 out of the command when a union must not box.
The rewrite turns uses of `HasValue` and `TryGetValue` into `is` patterns, and when a use cannot be written as a pattern, it keeps that member in the body of the union declaration.

The closed enums planned for C# 16 have no rewrite yet, and the `[Closed]` form of an enum stays.

## Consumer checks

A consumer test project references `TypeModeling.Testing` and runs the setup checks from declarations.

### Closure check of closed hierarchies

```csharp
using TypeModeling.Testing.Closure;

var excluded = new Dictionary<string, string>
{
    ["tools/CodeGen/CodeGen.csproj"] = "A generation tool that runs only at build time and stays outside the shipped closure",
};
var closure = await SolutionClosureLoader.LoadAsync(
    new SolutionClosureScan(repoRoot, "App.slnx", "Debug", excluded),
    CancellationToken.None);
await Assert.That(SolutionClosureConformance.InventoryViolations(
    closure, await SolutionClosureConformance.RepoProjectPathsAsync(repoRoot, CancellationToken.None), excluded)).IsEmpty();
await Assert.That(SolutionClosureConformance.ClosedHierarchyViolations(closure)).IsEmpty();
```

The closed hierarchy check reports a direct subtype of a closed class declared outside the assembly of the closed class, and a subtype of a `[JsonPolymorphic]` type that is missing from its `[JsonDerivedType]` registrations.

The loader reads the `ProjectReference` items that each project file declares and replaces each `$(Name)` in an `Include` with the value that MSBuild evaluates for that property in the project.
A reference through a property that a `Directory.Build.props` sets, such as the `$(TypeModelingProjectPath)` in a project that contract-generator emits, is therefore part of the closure.
The loader rejects a property with an empty value and an expression that is not a plain property, because the closure would miss a project.

The loader throws `InvalidOperationException` when restore, build, MSBuild evaluation, or type loading fails, when two projects share an `AssemblyName`, and when the loaded projects differ from the declared closure.
`RepoProjectPathsAsync` throws it when git is not on `PATH`, `git ls-files` fails, or a signal stops git.
The test cannot recover from these and cannot check without the closure, so they are thrown with the tool output in the message and are not returned as values.
The loader throws `TimeoutException` when restore, build, or an MSBuild evaluation takes longer than 30 minutes, after it stops the process tree of `dotnet`.
`RepoProjectPathsAsync` throws `TimeoutException` when `git ls-files` takes longer than 30 minutes, after it stops the process tree of git.
This limit only stops a process that hangs, so pass a token when the check has a deadline.
When the token is canceled, such as one from `CancelAfter`, the loader and `RepoProjectPathsAsync` stop the process tree, wait for it to exit, and then throw `OperationCanceledException`, and a token that is already canceled starts no process.
Before either exception, they also wait for the reads of the standard output and the standard error to finish, and when more than one of the wait for the exit, the reads, and stopping the tree fails, they throw an `AggregateException` that holds every failure.

The loader builds the solution into a new directory under the temporary directory of the system and loads the assemblies from it.
The directory gets a name that ends in random characters and, on Unix, permissions that let only its owner read, write, or list it.
The loaded assemblies may read their dependencies from that directory until the process exits, so the directory is deleted when the process exits.
A directory that a killed process left behind is deleted by the next load in any process.

### Comment label check

```csharp
using TypeModeling.Testing.Labels;

var excluded = new Dictionary<string, string>
{
    ["contracts/generated/"] = "Output that contract-generator writes from the contract definitions",
};
await Assert.That(await CommentLabelConformance.ViolationsAsync(
    repoRoot, excluded, CancellationToken.None)).IsEmpty();
```

The check reads the comments of every file that git does not ignore and reports each Japanese line that is not a noun label, in the form `src/Order.cs:12: 値を返す。 (punctuation, predicate ending)`.
It reports punctuation, a space that stands between two Japanese words in place of a comma, the conjunctions `および` and `または` that bundle two concerns, and an ending in a verb, an adjective, or a polite form.
It does not judge a line without Japanese letters, a heading, a table, a quotation, inline code, or a URL.
The comment marks are those of C#, TypeScript, JavaScript, Java, CSS, SQL, Python, shell, PowerShell, Nix, YAML, TOML, HTML, XML, and similar configuration files; a file whose marks are not known from its name is not read.

An exclusion names a file, or a directory with a trailing `/`, and the check also reports an exclusion that covers no file and one without a reason.
`ViolationsAsync` throws the same exceptions as `RepoProjectPathsAsync`, because it also lists the files with `git ls-files`.

## Dependencies

The runtime `src/TypeModeling/` depends on no other library on `net10.0` and `net11.0`.
The `netstandard2.0` build serves .NET Framework 4.6.2 and later and .NET 8 and 9, the range that its dependencies support.
On `netstandard2.0` it depends on `System.Text.Json` and `Microsoft.Bcl.HashCode`, which add the BCL types that `netstandard2.0` lacks; `System.Text.Json` brings its own dependencies, such as `System.Memory` and `Microsoft.Bcl.AsyncInterfaces`.
`src/TypeModeling.Testing/` references only `src/TypeModeling.Testing.Host/` of this repository, the only project that reads environment variables (`PATH` and `DOTNET_HOST_PATH`, to find the `git` and `dotnet` it starts).

## Limitations

TypeModeling covers only part of F# and Rust.
Its specification, `specification/TypeModeling.Specification`, sorts each feature that it takes from the C# 15 and closed enum proposals, F#, and Rust, for each language version, into one of four kinds: the language gives it, the library gives it, an alternative form gives it with a stated difference, or it is impossible.
The table lists every feature that is an alternative or impossible on some supported language version or runtime, such as units inferred from generic arguments, active patterns, the `?` operator, and the never type; the specification states the difference and the reason for each.
The specification also excludes, each with a reason, what is not type modeling, such as ownership, borrowing, moves and the affine typestate that relies on them, unsafe code, pointers, and numeric conversions, and what it declines, such as `unwrap` and `Option.get`, which take a value out without checking the case.

| Capability | From | Provision |
|---|---|---|
| `AnalysisIntegrity.AnalyzerAttachment` | Rust | alternative (C# 7.3–C# 15) |
| `AnalysisIntegrity.SeverityConfiguration` | Rust | alternative (C# 7.3–C# 15) |
| `AnalysisIntegrity.UnweakenedDiagnostics` | Rust | alternative (C# 7.3–C# 15) |
| `ClosedClass.ForeignDerivation` | C# | alternative (C# 7.3–C# 14); language (C# 15) |
| `DataTypeShape.CopyAndUpdate` | F# | alternative (C# 7.3–C# 15) |
| `DataTypeShape.Derivation` | Rust | alternative (C# 7.3–C# 15) |
| `Exhaustiveness.ActivePattern` | F# | alternative (C# 7.3–C# 15) |
| `Exhaustiveness.Deconstruction` | F#, Rust | impossible (C# 7.3); library (C# 8–C# 15) |
| `Exhaustiveness.OrPattern` | C#, F#, Rust | alternative (C# 7.3–C# 15) |
| `Exhaustiveness.SwitchExpression` | C#, F#, Rust | impossible (C# 7.3); library (C# 8–C# 15) |
| `MustUse.DiscardedValue` | Rust | alternative (C# 7.3–C# 15) |
| `NonEmptyList.FromSequence` | — | alternative (C# 7.3); library (C# 8–C# 15) |
| `NonEmptyList.ListPattern` | F#, Rust | impossible (C# 7.3–C# 10); library (C# 11–C# 15) |
| `Option.EarlyReturn` | Rust | alternative (C# 7.3–C# 15) |
| `Option.Ordering` | F#, Rust | alternative (C# 7.3–C# 15) |
| `Result.DefaultState` | C#, Rust | alternative (C# 7.3–C# 15) |
| `Result.EarlyReturn` | Rust | alternative (C# 7.3–C# 15) |
| `Result.Ordering` | Rust | alternative (C# 7.3–C# 15) |
| `Union.DefaultState` | C#, F#, Rust | alternative (C# 7.3–C# 15) |
| `Union.InterfaceCaseConversion` | C# | alternative (C# 7.3–C# 14); language (C# 15) |
| `Union.MemberProvider` | C# | impossible (C# 7.3); library (C# 8–C# 14, net10.0 and net11.0); impossible (C# 8–C# 14, netstandard2.0); language (C# 15) |
| `Union.NestedMatching` | C#, F#, Rust | alternative (C# 7.3–C# 14); language (C# 15) |
| `UnitAndNever.Absurd` | Rust | alternative (C# 7.3–C# 15) |
| `UnitAndNever.Never` | Rust | alternative (C# 7.3–C# 15) |
| `UnitAndNever.UninhabitedArmsInExpressions` | Rust | impossible (C# 7.3); library (C# 8–C# 15) |
| `ValueObject.GenericUnits` | F# | impossible (C# 7.3–C# 15) |
| `ValueObject.Struct` | F# | alternative (C# 7.3–C# 15) |
| `ValueObject.UnitOfMeasure` | F# | alternative (C# 7.3–C# 15) |

### Changes to the C# proposals

The C# meaning that TypeModeling follows is the C# 15 specification of unions and closed hierarchies and the closed enum proposal in `dotnet/csharplang`.
If one of them changes its meaning while the supported range stays the same, a released version keeps its behavior: its library forms, diagnostics, and rewrites keep the meaning that they were released with.
A change to the C# 15 specification is followed in a new version once a supported compiler implements it, and that version reviews the meaning in the specification, the diagnostics, and the rewrites against the compiler and states each difference under Migration in the changelog.
A change to the closed enum proposal is reviewed when a compiler implements closed enums, as [Closed enum](#closed-enum) describes.

## Contributing and security

Development conventions are in [CONTRIBUTING.md](CONTRIBUTING.md) (Japanese), and released changes in [CHANGELOG.md](CHANGELOG.md).
Report vulnerabilities as described in [SECURITY.md](SECURITY.md), not in public issues.

### Threat model

TypeModeling holds no data and no secrets of its own.
It protects these assets:

- The correctness of the consumer's programs: the generated code and the diagnostics that keep invalid values, missing cases, and weakened checks out of a build.
- The consumer's build and test machine: its files, its credentials, and the network that the compiler, the IDE, and the test process can reach.
- The released source: the commit that each `vX.Y.Z` tag on `main` names.

It assumes these attackers: anyone who can push to this repository or move its tags, a compromised NuGet package that the runtime library depends on, a network attacker between the build and the services it calls, and a source file or JSON input that the consumer did not write, such as a repository opened in an IDE or a request body.

| Trust boundary | Path across it | Threat | Treatment |
|---|---|---|---|
| This repository to the consumer's checkout | The consumer checks out a `vX.Y.Z` tag | A moved tag or a pushed commit that the owner did not make | Published tags never move, and a compromised version is withdrawn at once ([CONTRIBUTING](./CONTRIBUTING.md), in Japanese); a consumer who needs more pins the commit |
| The consumer's compiler and IDE to the analyzers and generators | Roslyn loads them into the compiler and IDE process with its permissions | An analyzer that reads files, the environment, or the network, or that runs code from the source it analyzes | `EnforceExtendedAnalyzerRules` makes RS1035 reject file and environment APIs in the analyzer project at build time, the project references only `Microsoft.CodeAnalysis.CSharp`, and the analyzers and generators only read the compilation |
| The generators to the consumer's assembly | The generated source is compiled into the consumer's assembly | Generated code that skips validation, such as a value object built without `Parse` | The generated members are fixed by the analyzer tests and the corpus, and TYPMOD015, TYPMOD024, and TYPMOD032 reject construction that skips `Parse` or a case |
| Untrusted input to the runtime library | The consumer passes text or JSON to `Parse` or to a generated JSON converter | A value object that holds an unvalidated value | The JSON converter reads through `Parse` and reports a failed `Parse` as a `JsonException`; the value object and `NonEmptyList<T>` converters reject a name that repeats within one object at any depth of the value |
| `TypeModeling.Testing` to the tools it starts | The consumer's test process starts `dotnet` and `git`, found through `PATH` and `DOTNET_HOST_PATH`, builds the solution into a temporary directory, and loads the built assemblies | A substituted `dotnet` or `git` on `PATH`, or a build that runs the consumer's own MSBuild targets | Accepted: the tests run with the consumer's permissions on the consumer's solution, as `dotnet test` does, and the loader stops the process tree at its time limits |
| NuGet to the runtime library | Restore resolves the `netstandard2.0` dependencies | A dependency with a known vulnerability | Restore runs in locked mode against `packages.lock.json`, `scan-dependencies` checks the lock files against OSV before each release, and a weekly GitHub Actions workflow checks the latest tag with read-only permissions |
| External documents to the specification | The maintainer runs `specification/refresh-references.cs`, which fetches the C#, F#, and Rust references over HTTPS | Altered reference text | The script only writes section lists, which the maintainer reviews as a diff before commit, and never runs what it fetches |

Out of scope, with the reason, until the distribution or the system properties below change:

- An attacker who already controls the consumer's machine, SDK, or compiler, because each of them can replace TypeModeling itself.
- A consumer who edits the imported props or the checkout to remove the analysis, because the checks guard against mistakes, not against the owner of the build; TYPMOD201–205 and TYPMOD022 report each weakening that a setting can make.
- Signed tags and reproducible builds, because the source is consumed as a checkout, not as a binary.

## Architecture standard

The architecture standard is [architecture-standard](https://github.com/YukiIto1999/architecture-standard) (Japanese).
Conformance is always judged against the current text of the standard.
Application follows the section 適用のしかた (how to apply) in the standard's README.
The current contracts and reader-facing documents start at this README.

### System properties

The values use the vocabulary of the standard's README.

- 利用者: 不特定多数
- 権限の差: なし
- UI: なし
- 配布: する
- アクセス元: 同じマシン
- 呼び出し元: 同じプロセスだけ
- 永続データ: なし
- 保存義務: なし
- 個人情報: なし
- 法令や契約の要求: なし
- 外部の利用者: いる
- 可用性の合意: なし
- 同時更新: なし
- 寿命: 継続する
- AI モデル: なし
- 金額: 扱わない
- 在庫: 扱わない

TypeModeling is a library and a set of analyzers without a process of their own; they run inside the consumer's process and compiler, and are distributed as release tags of this public repository.
Having no process and no UI of its own, TypeModeling has no value for 実行形態, 計画停止, テナント, ロケール, and 正本の所在; its diagnostics are shown by the consumer's compiler and IDE.
The temporary directories of the closure loader belong to the process that made them, and the cleanup of directories left by killed processes is not counted as a concurrent update of shared state.

## License

[MIT](LICENSE)

</div>
