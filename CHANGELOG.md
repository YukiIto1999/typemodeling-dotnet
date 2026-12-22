# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/),
and this project adheres to [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Added

- `Option<T>` in `TypeModeling.Domain` holds either `Some<T>` or `None`. It is a `readonly struct` union like `Result<TValue, TFailure>`: `default(Option<T>)` holds `None`, `TryGetValue` and `IsNone(out T value)` read the value only after confirming `Some`, `None` orders before `Some`, and `ToString()` shows the case. `Option.Some(value)` and `Option.None` build it. The combinators follow `Result`: `Map`, `Bind`, `And`, `Filter`, `Tap`, `Or`, `OrElse`, `Xor`, `ValueOr`, `Match`, `Exists`, `ForAll`, `Contains`, `Zip` up to eight options, `Unzip`, `Reduce`, `Flatten`, `Sequence`, `Traverse`, `ToEnumerable`, query syntax, and the `…Async` forms over `Task` and `ValueTask`. `ToResult` turns an option into a `Result`, `ToOption` and `ToNullable` convert from and to nullable references and values, and `Result` gains `ToOption`, `ToFailureOption`, and `Transpose` in both directions.
- `Result<TValue, TFailure>` gains the combinators that `Option<T>` has: `And`, `Or` and `OrElse` (which may change the failure type), `ValueOr` with a fixed or computed fallback, `Match` with a value for the failure case, `Tap` and `TapFailure`, `Exists`, `ExistsFailure`, `ForAll`, `Contains`, `Flatten`, `ToEnumerable`, `Traverse` (which stops at the first failure), and the `…Async` forms of `Map`, `Bind`, `MapFailure`, `OrElse`, `ValueOr`, `Match`, `Tap`, `Traverse`, and query syntax over `Task` and `ValueTask`. A success orders before a failure through `IComparable<Result<TValue, TFailure>>` and the comparison operators, and `IntoValue` and `IntoFailure` read a result whose other case is `Never`.
- `TypeModeling` targets `netstandard2.0`, `net10.0`, and `net11.0` instead of `net10.0` alone. On `netstandard2.0` it depends on System.Text.Json 10.0.16, Microsoft.Bcl.AsyncInterfaces 10.0.16, System.Threading.Tasks.Extensions 4.6.3, and Microsoft.Bcl.HashCode 6.0.0. On `net11.0`, `Result<TValue, TFailure>` and `Option<T>` carry the BCL `System.Runtime.CompilerServices.UnionAttribute` and implement its `IUnion`; on the other frameworks they use the internal copies that the union generator embeds. The `netstandard2.0` build compiles with Roslyn 4.14 and the `net10.0` build with Roslyn 5.0.
- `NonEmptyList<T>` gains `Last`, `Tail` (a read-only view of the items after the head that copies nothing), and `Deconstruct(out T head, out IReadOnlyList<T> tail)`, so `var (head, tail) = list;` binds both. It reads and writes JSON as an array through `NonEmptyListJsonConverterFactory`, which its `[JsonConverter]` attribute names, so the items follow the serializer options and a source-generated context needs no extra setup. Reading an empty array or a value that is not an array throws `JsonException`.
- `Never.Absurd<T>()` fits the impossible side of a result to any type, as in `result.Match(value => value, failure => failure.Absurd<int>())` for a `Result<int, Never>`.
- `check-floor` builds `TypeModeling` for `netstandard2.0` with Roslyn 4.14 and `TypeModeling` and `TypeModeling.Testing` for `net10.0` with Roslyn 5.0, the oldest compilers that consumers of each framework use. `verify-push` runs it too.
- `check-contract-changes [--accept-breaking] [next-version]` compares the public contract with the latest release tag before a release. It builds the tag in a temporary worktree and checks the public API of `TypeModeling` and `TypeModeling.Testing` per target framework with the ApiCompat assembly validation, rejects a rewritten section of a shipped release or a missing published diagnostic ID in the analyzer release files, and fails when a breaking change (an API compatibility suppression, a removed target framework, a removed or changed rule, or a removed suppression or build diagnostic ID, or one whose suppressed diagnostic or MSBuild task changed) comes with a version that does not raise the minor version before 1.0 or the major version after it. `--accept-breaking` writes the suppressions for intended API breaks to `src/<project>/CompatibilitySuppressions.<TFM>.xml`. Each target framework is compared with the build of the release that a consumer of that framework used, chosen the way NuGet picks the nearest framework, and the build for a lower target framework of the current version is compared with the build for a higher one, so an API that one framework lacks fails the check.
- `TypeModeling` and `TypeModeling.Testing` record their public API in `PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt` with Microsoft.CodeAnalysis.PublicApiAnalyzers, so an added or removed public member shows up in the change.
- TYPMOD025 (Warning) reports a `switch` statement over a closed type whose `default` section only throws when its case labels leave values of the closed type unhandled, the statement counterpart of CS8509. C# does not check statements for exhaustiveness, so the analyzer lets the compiler judge a `switch` expression built from the statement's case labels, with `when` clauses and stacked labels counted as C# counts them.
- TYPMOD006 also reports a case label of a `switch` statement that the earlier labels make unreachable through a closed type, as it did for `switch` expression arms.
- The analyzer tests check that the specification catalog, `AnalyzerReleases.Shipped.md` and `AnalyzerReleases.Unshipped.md`, and the analyzers' supported diagnostics agree on each ID, default severity, default enablement, configurability, and category. A diagnostic that the catalog declares and no analyzer implements yet is listed in a pending ledger.
- `[MustUse("reason")]` takes the reason why the value must be used, and TYPMOD017 shows it in its message. `MustUseAttribute.Reason` returns it, or `null` for `[MustUse]`.
- TYPMOD029 (Error) reports an expression that makes a value of a type that holds none: `null`, `default`, a cast, or `as` converted to `Never`, and `default` or `new()` of a struct whose every constructor takes such a value, such as `Failed<Never>`. The exhaustiveness checks treat these types as impossible, so a `null` `Never` would reach no arm. A `throw` expression of type `Never` stays allowed.
- TYPMOD050 (Error) reports ordering a `Result<TValue, TFailure>` or an `Option<T>` whose type argument cannot be compared, which throws `ArgumentException` at run time because both types implement `IComparable` for every type argument. It covers the comparison operators, `CompareTo`, a type argument constrained to `IComparable` or `IComparable<T>`, `Comparer<T>.Default`, the LINQ orderings, `Min`, and `Max` by such a key, `List<T>.Sort`, `Array.Sort`, `BinarySearch`, and new `SortedSet`, `SortedList`, `SortedDictionary`, and `PriorityQueue` collections without a comparer, also when the result or option sits inside a nullable or a tuple key. A type argument that holds no value, such as `Never`, counts as comparable, as F# `comparison` constraints and Rust `Ord` bounds treat the impossible case.
- TYPMOD030 (Warning) reports a field that is not `readonly`, and a property or indexer with a `set` accessor that is not `init`, declared on a closed class, a type derived from one, or a case type of a union declared in the same project, because F# record and union cases do not change after they are made. TYPMOD031 (Warning) reports a member of such a `record` that `Equals` compares by reference, an array or a class that neither overrides `Equals(object)` nor implements `IEquatable<T>` of itself, so two values with the same contents are not equal; a `record` that declares its own `Equals` is not reported, nor a member of a type that holds no value, such as `Never`, which holds only `null`.
- A closed class declared `partial` can list its cases inside itself, as F# unions do: a `partial class` (or, from C# 9, a `partial record` inside a closed `record`) nested directly in it that names no base type becomes a `sealed` subtype of the closed class, which the new source generator completes, so `Shape.Circle` is a case that the exhaustiveness checks count, also from another assembly. TYPMOD059 (Error) reports a non-`static` `partial` class, record, or struct nested directly in a closed class that the generator cannot complete: a struct, a `record` in a closed class or a class in a closed `record`, a declaration with another base type, an `abstract` declaration, or one inside a type that is not `partial`, because it would silently stay out of the cases.
- `[ValueObject]` without a type argument marks a `sealed partial class` or a `readonly partial struct` whose underlying type is the parameter type of its one `public static Result<T, TFailure> Parse(U value)`, from C# 7.3. A new source generator adds a private constructor from the underlying value, `Value`, `IEquatable<T>`, `Equals`, `GetHashCode`, `==` and `!=` by the underlying value, and `ToString()` unless the type declares one, so `Parse` is the only way to make a value. A struct also records whether `Parse` made it: the `Value` of a `default` struct throws `InvalidOperationException`, and a `default` struct equals no parsed value. `[Comparable]` adds `IComparable<T>`, `IComparable`, `<`, `<=`, `>` and `>=` by the underlying value, comparing strings ordinally and placing `null` and a `default` struct first. `[Quantity]` on an integer, floating-point, or `decimal` underlying type adds `+` and `-` between two values of the type, `*` and `/` by a plain number, and `/` between two values, which returns the plain number, as F# units of measure allow for one unit; the arithmetic is checked, and a result that `Parse` rejects throws `ArithmeticException`. When System.Text.Json is referenced and the type has no `[JsonConverter]`, the type gets a nested `ValueObjectJsonConverter` and a `[JsonConverter]` naming it: it writes the underlying value and reads through `Parse`, throwing `JsonException` for a value that `Parse` rejects. A JSON `null` reads as `null` for a class and throws `JsonException` for a struct.
- TYPMOD002 also reports a type marked with `[ValueObject]` without a type argument whose `Parse` does not fix one underlying type, and its message says why: no `Parse`, several methods matching the signature, or a first candidate that is not `static`, has type parameters, is not `public`, does not take exactly one parameter by value, or does not return `Result<T, TFailure>` of the type itself.
- TYPMOD032 (Error) reports `default`, `default(T)`, and a parameterless `new T()` of a `[ValueObject]` struct, which make a value that `Parse` did not check and whose `Value` throws `InvalidOperationException`. C# cannot forbid the `default` of an array element or an uninitialized field, so those stay unreported.
- TYPMOD056 (Error) reports `[Quantity]` on a type without `[ValueObject]` or on a value object whose underlying type is not an integer, floating-point, or `decimal` type, where the generator would add no operators and the attribute would have no effect. F# units of measure likewise attach only to numeric types.
- A `switch` expression or statement over a union or a closed class no longer needs an arm for a case that holds no value, such as `Failed<Never>` in `Result<int, Never>` or a closed subtype whose every constructor takes a `Never`. The exhaustiveness suppressions and TYPMOD025 count such a case as handled, and an arm that names it is still allowed, as Rust 1.82 allows. With `LangVersion` 11 or later, list patterns that cover one element and two or more elements of a `NonEmptyList<T>` make the `switch` exhaustive, because the list never has zero elements.

### Changed

- `NonEmptyList.Create` takes its tail as `params T[]` instead of `params IEnumerable<T>`, because compilers below C# 13 do not read a `params` collection as `params`: with `LangVersion` 12 or lower, `NonEmptyList.Create(1)` and `NonEmptyList.Create(1, 2, 3)` failed with CS7036 and CS1501. An overload without `params` still takes the tail as an `IEnumerable<T>`, so a call that passes a sequence as the tail keeps compiling and an assembly compiled against 0.5 keeps running.
- TYPMOD016 also rejects casting the `Value` of an `Option` to `Some<T>` or `None`, which throws for the other case as it does for `Result`. The message names the type and points to `TryGetValue`.
- TYPMOD017 also reports a discarded `new` of a `[MustUse]` type, a call behind `?.`, a call to an override of a `[MustUse]` method, and a call to a method that implements a `[MustUse]` interface method, also when the call goes to the implementing type directly. It no longer reports a discarded `Result<Unit, E>` whose failure type holds no value, such as `Result<Unit, Never>`, because no failure can be lost, nor a call that returns no value, such as an awaited `Task`. The message includes the reason given to `[MustUse]`, and `Result<TValue, TFailure>` gives one.
- `AnalyzerReleases.Shipped.md` lists each diagnostic under the release that shipped it (0.1.0, 0.3.0, 0.4.0, 0.5.0) instead of one release 1.0 that was never published, and `AnalyzerReleases.Unshipped.md` holds only diagnostics that are not released yet.
- The mutation entries use mutation-dotnet `v0.8.0` instead of `v0.5.0` and declare the Git-ignored paths of the repository with `--omit-ignored`, so a mutant that needs source replay is judged instead of left without a verdict when the checkout holds `.devenv` or build outputs.

### Fixed

- With `LangVersion` 8, TYPMOD006 and the TYPMOD101–103 suppressions judged no `switch` expression, because the patterns that cover values a closed type cannot hold use C# 9 syntax. They now judge projects below C# 9 in a copy of the compilation raised to C# 9, which TYPMOD025 and TYPMOD006 on `switch` statements under C# 7.3 use as well.
- With `LangVersion` 7.3, the union generator's internal `IUnion` copy used `#nullable enable` and `object?`, which C# 7.3 rejects with CS8370. The copy now declares `object Value` without annotations below C# 8.
- With Roslyn 4.14, the `EmbeddedAttribute` that the union generator added through `AddEmbeddedAttributeDefinition` had no `// <auto-generated/>` marker, so a consumer's analyzers, such as Sonar S3993, reported it as the consumer's code. The generator now adds its own definition with the marker.

## [0.5.1] - 2026-12-15

### Changed

- `TypeModeling.Testing`, `TypeModeling.Analysis.Tests`, and `TypeModeling.Testing.Tests` read the `DOTNET_HOST_PATH`, `PATH`, and `GIT_DIR` variables through a `BannedSymbols.txt` of their own that omits `Environment.GetEnvironmentVariable(string)` from the root list, instead of `SuppressMessage` attributes for RS0030. `Directory.Build.props` reads a project's own `BannedSymbols.txt` in place of the root list when the project has one. A repository that copies the checkout and rejects suppression attributes in its sources no longer finds them in TypeModeling.

## [0.5.0] - 2026-12-15

### Added

- TYPMOD023 rejects a `[ValueObject<TUnderlying>]` declaration that gives code outside the record another way to build or write a value, so an instance exists only after `Parse`. It is an analyzer that checks the final compilation, so it sees the members that another generator adds to the partial too, which the `[ValueObject]` generator cannot. The record must be a `sealed partial record` without a base type, and it declares no constructor except the generated private one (a primary, copy, or private one included), no second member named `Value`, no property or indexer with `set` or `init`, and no instance field that is not `readonly`. The generated constructor is recognized by its signature. A `[ValueObject]` on a class that is not a record or on a record that is not `partial` is reported too, where it used to be ignored. Like every other TypeModeling diagnostic, it is guarded by TYPMOD022.
- TYPMOD024 rejects a `new` of a `[ValueObject<TUnderlying>]` type outside the members of the value object itself, including code from another generator and code that is marked as generated. Code in other types cannot reach the generated private constructor anyway, so the rule covers the nested types of the record, such as a `Defaults` class whose `Empty => new(Guid.Empty)` skips `Parse`. A `new` inside a member of the record itself is accepted, including a lambda or an initializer there: the generated `Create`, a `public static Generation First { get; } = new(1)`, or a `Next() => new(Value + 1)`. Such a construction cannot fail, so it returns the value instead of a `Result`, and the record and its tests keep the value inside what `Parse` accepts. A member that another generator adds to the partial counts as a member of the record, because the final compilation does not show which declaration a member came from. A `with` copy of a validated value is not a `new` and stays valid. Like every other TypeModeling diagnostic, it is guarded by TYPMOD022.

### Changed

- `verify-push` is the acceptance entry and now runs all of `TypeModeling.Testing.Tests` instead of only the self-audit tests; the closure tests take about one minute.
- `verify-full` is replaced by `mutation-full`, which takes the question that the full mutation analysis answers as its argument, runs only the mutation analysis on a commit whose working tree is clean, and keeps its own time limit and exit status. The tests that `verify-full` repeated are in `verify-push`. Both mutation entries run with `nice -n 19`.
- `tiergate.json` is removed, because no entry read it. Each entry holds its time limit in its command.
- `mutation-changed-lines` now also mutates `TypeModeling.Testing`.
- `mutation-changed-lines` records a pair whose tests changed without a change to its source as not analyzed, and exits with 3.
- The checks outside `tests/` (the analyzer rule and severity settings, the banned API lists, the `Directory.Solution.targets` that applies the solution check to this repository, and the definition of the verification entries in `verification.nix`) are declared with the `judge` attribute in `.gitattributes`.
- The mutation-dotnet tool that the mutation entries build is built with TypeModeling `v0.4.2` beside it instead of `v0.4.0`.

### Fixed

- A value object could be built without `Parse`: a hand-written constructor, including a primary or copy constructor, was accepted next to the generated `Create`, so a `public OrderId() { }` could build an `OrderId` that held `Guid.Empty`. A copy constructor that another generator adds to the partial was reached by `with` without any `new` expression. An indexer with `set` or `init` could write to a `readonly` array inside the instance. A value object that was not sealed or had a base type was accepted too. TYPMOD023 now reports each of these declarations on the final compilation, including the code of other generators. `Create`, normalization in `Parse`, and `with` copies of a validated value are unchanged. Reflection, serializers, and unsafe code are outside the guarantee.
- `mutation-full` lost a new undetected mutant when an earlier full run had an undetected mutant with the same file, mutator, replacement, and source line, such as a second copy of the same line. It compared the keys as a set; it now counts each key, so a run that has more undetected mutants with a key than the previous run records the additional ones.

### Migration

1. Declare each value object as a `sealed partial record` without a base type.
2. Remove declared constructors, a primary parameter list, members named `Value`, and writable instance state. Validate and normalize the input in `Parse`, and let the generated `Create` build the instance.
3. Replace each `new OrderId(...)` in a nested type of the record with a call of `Create`, or move a construction that cannot fail into a member of the record itself. Replace each copy with a `with` expression.
4. Build once, and fix each TYPMOD023 and TYPMOD024 error by removing the cause it names.

## [0.4.2] - 2026-12-10

### Fixed

- `SolutionClosureLoader.LoadAsync` left the solution it built, about 56 MB for this repository, in a `typemodeling-solution-closure-*` directory under the temporary directory after every call, so test runs filled `/tmp`. The directory is now deleted when the process exits, and a directory that a killed process left behind is deleted by the next load. A directory that an earlier version left has no process ID in its name and is not deleted; delete those by hand when no test is running.

## [0.4.1] - 2026-12-09

### Fixed

- The closure check (`SolutionClosureConformance`) failed with a `TimeoutException` after 5 minutes when restoring or building a large solution on a busy machine. The limit for each restore and build is now 30 minutes; it only stops a build that hangs, and the deadline of the check is the `CancellationToken` that the caller passes.
- A `switch` expression over a closed enum or a closed class kept its CS8524 or CS8509 warning when the code around the `switch` had a property, field, parameter, or local with the same name as the closed type, as in `public Stage Stage { get; }` (the C# "Color Color" case). The suppressor tested the switch with extra arms that named the type by its shortest name, which bound to the member instead of the type, so the test arms did not compile and the switch was not treated as exhaustive. The test arms now name types from `global::`, so the same switch is exhaustive wherever it is written.
- A `switch` expression over an `internal` closed class from another assembly kept its CS8509 warning in an assembly that sees the class through `InternalsVisibleTo`, because the generator recorded the number of direct subtypes only for public closed classes. It now records every closed class that an assembly attribute can name: public, internal, and protected internal ones, including nested ones whose containers are also of these kinds, but not private or protected nested classes or file-local classes. A switch in a friend assembly that handles every direct subtype is exhaustive. A subtype that the friend cannot see, such as a private nested one, still keeps the switch not exhaustive, and assemblies that are not friends cannot name the class at all, so they are unaffected.

## [0.4.0] - 2026-11-16

### Added

- `TypeModeling.Analysis.props` attaches the analyzer to every C# project with one import from the consumer's `Directory.Build.props`, so a project no longer declares an analyzer reference of its own. The build fails with TYPMOD201 when the analyzer project is missing from the checkout, with TYPMOD202 when `RunAnalyzers` or `RunAnalyzersDuringBuild` stops the analyzers, and with TYPMOD203 when the analyzer is not among the project's analyzers.
- TYPMOD022 reports a setting that lowers or hides a TypeModeling diagnostic: a lower severity in `.editorconfig` or a global config, `NoWarn`, an unrestored `#pragma warning disable`, and an assembly-wide `SuppressMessage`. It is `NotConfigurable`, so `NoWarn`, `.editorconfig`, a ruleset, and `#pragma` cannot suppress it.
- `TypeModeling.Solution.targets` fails a solution build with TYPMOD204 before it builds anything, and names every C# project that the props do not reach: a project of the solution that sets `ImportDirectoryBuildProps` to `false`, a project under a nested `Directory.Build.props` that does not import its parent, and every project when `ImportDirectoryBuildProps=false` is a global property. The check starts at the C# projects that the solution lists and follows their `ProjectReference` items, in each target framework that a project builds, through every project that the props reach, so a project that the solution does not list but that a listed project references, directly or through other projects, is checked too, and the error names it with the project that references it. A reference that only attaches an analyzer (`OutputItemType="Analyzer"`) is not followed. The solution imports it from a `Directory.Solution.targets`. A build of a single `.csproj` and a project that no listed project references are not checked.
- `TypeModeling.Analysis.Tests` builds repositories that import the props with each weakening in turn, and checks that the build fails with the diagnostic or error above. It runs in `verify-push` and `verify-full`.

### Changed

- The `verify` and `verify-push` time budgets are declared in `tiergate.json` at the repository root. The declaration file was renamed and its keys are unchanged.

### Removed

- The runtime analyzer attachment check is removed from `TypeModeling.Testing`: `AnalyzerAttachmentConformance`, `AnalyzerAttachmentCheck`, `AnalyzerAttachmentRequirement`, `IGuardedFeatureDetector`, `ClosedTypeUsageDetector`, and `GuardedTypeUsageWalk` in `TypeModeling.Testing.Attach`, with their tests. A missing, stopped, or weakened analyzer is now a build error from `TypeModeling.Analysis.props` and TYPMOD022, so no test has to build projects to find it. The closure check (`SolutionClosureConformance`) is unchanged.
- `TypeModeling.Testing` no longer depends on Microsoft.CodeAnalysis.CSharp.

### Fixed

- `SolutionClosureLoader` resolves a `$(Name)` in the `Include` of a `ProjectReference` with the value that MSBuild evaluates for that property in the project, so `SolutionClosureConformance` can read a project that contract-generator emits, whose `ProjectReference Include="$(TypeModelingProjectPath)"` it used to reject as statically unresolvable. A property with an empty value, such as an undefined one, and an expression that is not a plain property are still rejected before the build.

### Migration

1. Import `TypeModeling.Analysis.props` once from the `Directory.Build.props` that covers every project of the repository.
2. Remove the analyzer `ProjectReference` (`OutputItemType="Analyzer"`) from every project. Keep the `ProjectReference` to the runtime library.
3. Delete the test that calls `AnalyzerAttachmentConformance.ViolationsAsync`, with its `AnalyzerAttachmentRequirement`, its detector, and its list of expected projects. The props attach the analyzer to every C# project, so no list of projects that use closed types is needed.
4. Build once. Fix a TYPMOD201, TYPMOD202, TYPMOD203, or TYPMOD022 error by removing the cause it names. The check judged `RunAnalyzers`, `NoWarn`, `.editorconfig`, and `#pragma` in every configuration at once; the build judges the configuration it builds, so build each configuration that you ship.
5. A project that opts out of `Directory.Build.props` or has a nested `Directory.Build.props` that does not import its parent is not reached by the import. Add a `Directory.Solution.targets` that imports `TypeModeling.Solution.targets` so that the solution build fails with TYPMOD204 for such a project.

## [0.3.0] - 2026-11-14

### Added

- `[Closed]` on an enum follows the `closed` enum planned for C# 16. TYPMOD018 requires a member for 0, TYPMOD019 rejects a conversion to the enum from anything but a constant of a declared member, and TYPMOD020 rejects an operator that returns the enum unless its constant operands produce a declared member.
- TYPMOD021 requires a switch expression or statement over a closed class, a closed enum, or the `Value` of a union such as `Result` to name its cases, by rejecting a catch-all arm that accepts a case added later. It is disabled by default, so the C# behavior is unchanged, and a project enables it with `dotnet_diagnostic.TYPMOD021.severity` in its diagnostic configuration. It protects the switch input and each element of a tuple input even when no arm names a case, checks a position inside a case only where an arm names a case of it, and rejects a protected position that it cannot verify inside `not` or a list pattern. A `default:` label identifies each distinct protected family it hides, including a position that another case branched on when the switch input itself is not protected. An arm whose pattern leaves a protected position beneath it unwritten, such as `_` or `var pair` over a tuple input with a protected element, or `Done` where another arm branches on the payload of `Done`, is rejected at that pattern and identifies each distinct protected family it hides. An arm that only tests a type is judged by whether a value of its type can also be a value of the branched case, using the C# identity, reference, boxing, and unboxing conversions in both directions, so variance counts and a sealed class, a struct, or an array does not share a value with an interface it cannot be converted to; numeric and user-defined conversions never count and a type parameter may share a value with any type. Patterns name the same position when they read the same value: a tuple element by position, element name, or `Item1`; a property that a derived type inherits or overrides, written on the derived or the base type; the nested and extended forms of a property pattern; an interface property and the public property that a sealed class or a struct implements it with; and a record's positional parameter and the property of the same name when the compiler generated the record's `Deconstruct` in the same compilation. A property written on two unrelated derived types is one position for each type. A property that a derived type hides with `new`, a property of a class that is not sealed beside the interface property it implements, a public property beside an explicit implementation, and a hand-written or extension `Deconstruct` are never merged with another position. The `Deconstruct` of a record from a referenced assembly is not merged with a property either, because metadata does not show whether the compiler generated it or what it returns.
  Nested closed hierarchies activated at the same position are reported independently of the outer family.
- `Result` composes with query expressions, `Match`, `Sequence`, which stops at the first failure, and `Accumulate` and `Zip`, which collect every failure in a `NonEmptyList<TFailure>`.
- `NonEmptyList<T>` is an immutable list that has at least one item by construction.
- `[MustUse]` marks types and methods whose values must not be discarded, as Rust does with `#[must_use]`, and `Result` carries it. TYPMOD017 warns when a call discards such a value without assigning it to a discard.
- TYPMOD015 rejects an uninitialized `Result` built by `default` or a parameterless construction, and TYPMOD016 rejects casting the `Value` of a `Result` to a case type.
- `[Union]` with partial constructors declares a union in the shape of the C# 15 union declaration. The generator adds the constructor bodies, the `Value` property, `IUnion`, and before C# 15 the implicit conversions from each case type, and it adds embedded `UnionAttribute` and `IUnion` types before .NET 11. C# 15 recognizes the generated type as a language union.
- The exhaustiveness suppressor treats a switch on the `Value` of a union, alone or inside a tuple, as exhaustive when it handles every case type, as C# 15 does for a union. A hand-written union may take its creation members and `Value` from a union member provider, as in C# 15.
- TYPMOD007 to TYPMOD014 check unions with the rules of C# 15: the union declaration shape rejects what CS9373, CS9374, CS9375, and CS9387 reject, counting the backing fields of auto-implemented and `field`-backed properties as instance fields and reading the implementation part of partial members, a hand-written union needs creation members and a `Value` property as CS9385 and CS9386 require, and the declaration shape must be a partial struct inside partial types.
- TYPMOD003 rejects a closed class that is not abstract. C# 15 makes a `closed` class implicitly abstract, and C# 14 expresses it by declaring `abstract`.
- TYPMOD004 rejects a direct subtype of a closed class declared in another assembly, as C# 15 does with CS9382.
- TYPMOD005 rejects a type parameter of a direct subtype that the closed base type does not reference, as C# 15 does with CS9383.
- TYPMOD006 rejects a switch expression arm that every earlier arm already covers through a closed type, as C# 15 does with CS8510.

### Changed

- `verify-push` now runs acceptance checks and repository self-audits without mutation analysis. Changed-line and full mutation analysis remain separate commands with their original reports and exit statuses; survivors, scores, and missing analysis are not approval gates.
- `Result<TValue, TFailure>` is a C# 15 union struct whose case types are `Succeeded<TValue>` and `Failed<TFailure>`, replacing the nested records `Result<TValue, TFailure>.Succeeded` and `Result<TValue, TFailure>.Failed`. Construct it with `Result.Succeeded` and `Result.Failed`, return the failure of another result with `IsFailed`, and match it with `result.Value switch` before C# 15 or `result switch` in C# 15. Its internal tag fixes 0 as uninitialized. Only `HasValue` may query that state and returns `false`; payload and case projections, equality, hashing, and string conversion throw `InvalidOperationException` rather than exposing an empty third case. Equality rejects an uninitialized operand on either side, including comparison of an uninitialized receiver with `null` or an unrelated object. Constructed cases with permitted `null` payloads remain initialized.
- `[ClosedUnion]` is replaced by `[Closed]`, which follows the C# 15 `closed` modifier. Direct subtypes may be declared anywhere in the same assembly, nested or not and sealed or not, and closed classes declared with `[Closed]` in other assemblies are recognized. A class compiled with the C# 15 `closed` modifier is not recognized, because a Roslyn that understands `closed` hides its `IsClosedTypeAttribute` from analyzers. A closed class from another assembly counts as exhausted only when every direct subtype is visible: a generator records the number of direct subtypes of each public closed class as `ClosedSubtypeCountAttribute`, as C# 15 records them in `IsClosedTypeAttribute.DerivedTypes`, so an internal subtype hidden from metadata keeps a switch non-exhaustive.
- The exhaustiveness suppressor lets the compiler itself decide exhaustiveness after covering the values a closed type cannot have, so positional, property, tuple, nested and guarded patterns, generic instantiations, and type parameters constrained to a closed class behave as in C# 15. A switch is not treated as exhaustive when an arm added for the check does not compile, because the compiler may then skip the exhaustiveness check. Its suppressions are renamed to TYPMOD101 for CS8509, TYPMOD102 for CS8524, and TYPMOD103 for CS8846.
- TypeModeling.Testing compiles consumer projects with Microsoft.CodeAnalysis.CSharp 5.9.0, so C# 14 syntax such as partial constructors is accepted, and its attach check counts uses of union types.
- The closed hierarchy check of TypeModeling.Testing reports a direct subtype of a closed class declared outside its assembly, instead of a subtype that is not a nested sealed record.

### Removed

- TYPMOD001, which rejected switch statements over closed types, is removed. C# 15 does not restrict switch statements over closed hierarchies, so the analyzer rejected code that the language accepts.
- The exhaustiveness suppressor no longer treats a `[JsonPolymorphic]` hierarchy as a closed set. C# 15 does not close a hierarchy by its JSON registrations, so a switch that relied on it stopped being exhaustive after migration.

## [0.2.0] - 2026-10-12

### Added

- `AnalyzerAttachmentCheck` bundles several detector checks so that `AnalyzerAttachmentConformance.ViolationsAsync` judges them in one scan of the repository projects, instead of evaluating and compiling every project once per check.
- `cacheDirectory` makes `ViolationsAsync` reuse a detector's verdict while a project's sources, references and build definitions are unchanged, and recompile only the projects that changed. It is optional and off by default.

### Changed

- Verification is split by time budget into `devenv shell verify` (build and in-process tests, within 2 minutes), `verify-push` (adds the self-audit tests and mutation testing of changed lines, within 15 minutes), and `verify-full` (adds all TypeModeling.Testing tests and mutation testing of all source projects, not a gate).
- The mutation gate no longer requires a whole-runtime score of 60; one surviving or uncovered mutant on a line of the runtime or the analyzers changed since the push base fails `verify-push`. TypeModeling.Analyzers and TypeModeling.Testing are now mutation targets as well; TypeModeling.Testing is mutated only by `verify-full`.
- mutation-dotnet is built from the commit of its v0.4.1 release tag pinned in `devenv.yaml` instead of a sibling checkout. `verify-push` generates only the mutants on changed lines with its `--changed-lines` option, and its `changed-lines` command selects the undetected ones.
- Cognitive complexity above 15 (SonarAnalyzer S3776) now fails the build.
- Project inventory and analyzer-attachment self-audits now follow Git's ignore rules, so ignored build and development-environment projects are not treated as repository projects.

## [0.1.1] - 2026-08-25

### Changed

- The mutation-testing gate in `devenv shell verify` now runs [mutation-dotnet](https://github.com/YukiIto1999/mutation-dotnet) instead of Stryker.NET.

## [0.1.0] - 2026-07-24

First version.

### Added

- The TypeModeling core: `[ClosedUnion]`, `[ValueObject<TUnderlying>]`, `Result<TValue, TFailure>`, `Unit`, and `Never`.
- The compile-time engine: TYPMOD001, TYPMOD002, and the exhaustiveness suppressor.
- The setup-obligation executor as the Testing package, with the shipped checks applied to this repository itself.
