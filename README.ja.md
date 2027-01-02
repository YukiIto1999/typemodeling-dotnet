<!-- Markdown で宣言できない文書の言語を支援技術に伝えるための囲み -->
<div lang="ja">

[English](README.md) | [日本語](README.ja.md)

# TypeModeling

TypeModeling は、C# 15 の型機能、C# 16 で予定されている閉じた enum、F# と Rust の型機能の一部を、C# 7.3 から C# 15 までのどの言語の版の C# project にも提供する。
代替の形でだけ提供するものと提供できないものは[制約](#制約)が挙げる。
各機能には、その機能が要る最も古い言語の版で書けるライブラリの形があり、project が `LangVersion` を上げてもその意味は変わらない。
言語がその機能を持つと、診断がライブラリの形を指し、その code fix がコードを言語の形へ書き換える。
書き換えは下の表と[移行](#移行)の節が示す。
この README の読み手は、自分のプロジェクトでこのライブラリを使う開発者である。

## 必要なもの

- 言語: C# 7.3 から C# 15
- 実行時: .NET 8 以降か .NET Framework 4.6.2 以降（ライブラリの対象は `netstandard2.0`、`net10.0`、`net11.0`）
- compiler: analyzer と generator を動かす Roslyn 4.14 以降（Visual Studio 17.14、.NET SDK 9.0.300）
- テスト: `TypeModeling.Testing` を使う test project では .NET 10 以降

## 機能

| 機能 | ライブラリの形 | 言語の形 | 書き換え |
|---|---|---|---|
| 閉じた階層 | `[Closed] public abstract record Shape` | `public closed record Shape`(C# 15) | TYPMOD303 |
| 閉じた enum | `[Closed] public enum Color` | `public closed enum Color`(C# 16 で予定) | compiler が実装するまでなし |
| union 宣言 | `[Union] public partial struct Pet { partial void Case(Cat value); partial void Case(Dog value); }` | `public union Pet(Cat, Dog);`(C# 15) | TYPMOD301、TYPMOD308 |
| union の照合 | `pet.Value switch { Cat cat => ... }` | `pet switch { Cat cat => ... }`(C# 15) | TYPMOD302、TYPMOD306 |
| interface の case からの union | `new Pet(animal)` | `animal`(C# 15) | TYPMOD307 |
| Result と Option | `Result<TValue, TFailure>` と `Option<T>` を `.Value` で照合する | 同じ型を直接照合する(C# 15) | TYPMOD302 |
| 構造の等価 | `[Equatable] public sealed partial class Line` | `public sealed record Line(string Code);`(C# 9) | TYPMOD325 |
| 構造の順序 | `[Comparable]` | なし | なし |
| 値オブジェクト | `[ValueObject] public sealed partial class OrderId` | なし | なし |
| 測定の単位 | `[ValueObject, Quantity] public readonly partial struct Meters` | なし | なし |
| 空でない並び | `NonEmptyList<T>` | なし | なし |
| Unit と Never | `Unit`、`Never` | なし | なし |
| 使う必要のある値 | `[MustUse]` | なし | なし |
| 後から足せる型 | `[Closed, NonExhaustive] public abstract class Event` | なし | なし |

## 導入

リポジトリを同じワークスペースにチェックアウトし、`main` の `vX.Y.Z` タグで版を固定する。
パッケージレジストリへは公開していない。
公開したタグは別のコミットへ動かさず、修正は新しい版で出し、取り下げた版はタグを残したまま理由と代わりの版をここに挙げる。

repository の全ての project を覆う `Directory.Build.props` から、analysis props を 1 か所で import する。

```xml
<Project>
  <Import Project="../typemodeling-dotnet/TypeModeling.Analysis.props" />
</Project>
```

この import は、その `Directory.Build.props` の下にある全ての C# project に analyzer を届けるので、project ごとに analyzer への参照を書かない。
網羅の判定、生成、全ての診断は analyzer で動く。
props は、値を取りこぼす switch 式に compiler が報告する CS8509、CS8524、CS8846 を error に上げ、switch 文の TYPMOD025 と TYPMOD033 も error なので、Rust で網羅しない `match` が error(E0004)になるのと同じく、扱わない case があると build が失敗する。
ライブラリを使う project は、実行時のライブラリを従来どおり参照する。

```xml
<ItemGroup>
  <ProjectReference Include="../typemodeling-dotnet/src/TypeModeling/TypeModeling.csproj" />
</ItemGroup>
```

analysis が欠けるか弱められると、build は error で失敗する。

| ID | 原因 |
|---|---|
| TYPMOD201 | analyzer か code fix の project が checkout に無い |
| TYPMOD202 | `RunAnalyzers` が `false` か、`RunAnalyzers` が `true` でないまま `RunAnalyzersDuringBuild` が `false` である |
| TYPMOD203 | analyzer が project の analyzer に含まれない。たとえば `ProjectReference` や `Analyzer` の item を外している |
| TYPMOD022 | TypeModeling の診断を弱める設定がある(下の節) |
| TYPMOD204 | solution の C# project か、solution の project が参照する C# project が props を取り込んでいない(下の説明) |
| TYPMOD205 | compiler が analyzer と generator を読み込めない Roslyn 4.14(Visual Studio 17.14、.NET SDK 9.0.300)より古い |

build は、build する構成だけを判定する。
`Release` だけにある欠陥は、`Release` を build した時に見つかる。
いずれの project の `Release` の build も、`Release` で analyzer が attach され、止められず、弱められていない場合にだけ通る。
出荷する構成は、それぞれ build する。

`Directory.Build.props` を取り込まない project(SDK の props より前か global property で `ImportDirectoryBuildProps` を `false` にしたもの)や、最も近い `Directory.Build.props` が親を import しない project には、この import が届かず、その project 自身は検出できない。
solution の build で検出するには、solution の隣に `Directory.Solution.targets` を置いて、solution の検査を import する。

```xml
<Project>
  <Import Project="../typemodeling-dotnet/TypeModeling.Solution.targets" />
</Project>
```

solution の `dotnet build` は、何かを build する前に、props だけが定義する `TypeModelingAnalysisState` の target を持たない C# project を挙げて、TYPMOD204 で失敗する。
検査は solution に載っている C# project から始め、取り込みが届いた project の `ProjectReference` を、project が build する target framework ごとにたどる。
solution に載せていなくても、載っている project が直接または他の project を経て参照する project は検査され、エラーはその project を参照元と合わせて挙げる。
analyzer だけを届ける参照(`OutputItemType="Analyzer"`)はたどらない。
solution でなく単独の `.csproj` を build した場合と、載っている project のどれからも参照されない project は検査されない。
arch test の project は [TypeModeling.Testing](./src/TypeModeling.Testing/) も参照する。

## 使い方

### 閉じた階層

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

`[Closed]` は C# 15 の `closed` 修飾子に対応する。
直接の派生は、入れ子かどうかも sealed かどうかも問わず、同じ assembly のどこに宣言してもよい。
全ての直接の派生を扱う switch 式は、C# 15 と同じく pattern の形を問わず網羅になる。
全ての派生の後の基底型の arm は、C# 15 と同じく到達できない。
別の assembly の閉じた class は、その assembly が直接の派生の数を記録する analyzer を attach し、C# 15 と同じく全ての直接の派生が見える場合にだけ尽くされる。
派生の数は internal な閉じた class にも記録するので、`InternalsVisibleTo` でそれが見える assembly でも同じく尽くされる。

閉じた class、閉じた enum、union の `Value`、C# 15 の union と `closed` の class に対する、`default` 節の無い switch 文は全ての case を扱う。
F# と Rust が全ての `match` に網羅を求めるのと同じく、扱わない case を残す switch 文は TYPMOD033 が拒否する。
一部の case だけを扱う意図は、Rust の `_ => {}` と同じく `default` 節で書き、`default` 節が `throw` だけで case を残す switch 文は TYPMOD025 が報告する。
どちらの診断の code fix も、足りない節を最後の節の後に足す。
外側から見た `private` の入れ子の派生のように文の位置から名指せない派生も値としては届くので、扱わない case に数え、`default` 節が要る。
pattern の入れ子の深さか部分 pattern の数が判定の上限を超える `switch` は網羅したとみなさず、switch 文は扱わない case を残す文として報告し、switch 式は CS8509 を残す。

`partial` の閉じた class は、F# が union の case を並べるように、case を自分の中に並べられる。

```csharp
using TypeModeling.Domain;

[Closed]
public abstract partial record Shape
{
    public partial record Circle(double Radius);
    public partial record Square(double Side);
}
```

`partial` の閉じた class の直下に入れ子にした `partial class` と、C# 9 からは閉じた `record` の直下に入れ子にした `partial record` は、基底型を書かなければ case になる。
generator はそれに `sealed` と、基底型としての閉じた class を足す。
TYPMOD059 は、struct、`abstract` の宣言、別の基底型を持つ宣言のように、generator が補えない入れ子の `partial` の宣言を報告する。
そのままでは何も報せずに case の外に残るからである。

全ての型が sealed か閉じた class である閉じた階層から、どの型も実装しない interface への明示の変換は、C# 15 が CS0030 で定めるのと同じく error になる(TYPMOD040)。
Roslyn 5.12 はこの規則をまだ実装していないので、TYPMOD040 は `[Closed]` の class と合わせて `closed` の class も検査する。

compiler は `closed` の class に `IsClosedTypeAttribute` を付け、そのコンストラクタに `CompilerFeatureRequiredAttribute` を付ける。
project が `closed` の class を宣言し、compiler が使えるこれらの属性の写しがその project にも参照する assembly にも見つからないとき、generator は欠けている属性を internal な型として足す。
`netstandard2.0` と `net10.0` には `IsClosedTypeAttribute` を、`netstandard2.0` には `CompilerFeatureRequiredAttribute` を足す。
generator が参照先の assembly に足した写しは、`InternalsVisibleTo` で見えていても compiler が使わないので、`closed` の class を宣言する project はそれぞれ自分の写しを持つ。
generator は他の generator が足したものを見られないので、PolySharp の `CompilerFeatureRequiredAttribute` のように同じ属性を project に足す polyfill の generator があると、build は CS0101 で失敗する。
その generator からはこの属性を外す。
PolySharp では `<PolySharpExcludeGeneratedTypes>System.Runtime.CompilerServices.CompilerFeatureRequiredAttribute</PolySharpExcludeGeneratedTypes>` を設定する。

### 閉じた enum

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

enum に付けた `[Closed]` は、C# 16 で予定されている `closed` enum に対応する。
全ての名前付きの member を扱う switch 式は網羅になる。
閉じた enum は、0 に当たる member を持ち、member に当たる定数からだけ変換でき、member になる定数どうしの演算だけで自分の型を返す。
C# 15 は閉じた enum を持たず、Roslyn 5.12 は `LangVersion` が `preview` でも `closed enum` を拒否するので、compiler が実装するまで `[Closed]` の形を使う。
それまでに提案の意味が変わっても、`[Closed]` の形は今の提案の意味を保ち、TYPMOD018、TYPMOD019、TYPMOD020 の条件を変えない。
compiler が閉じた enum を実装したら、C# 16 を対応の範囲に入れる前に、意味、それらの診断、`closed enum` への書き換えをその実装に照らして見直し、違いは CHANGELOG に移行の注意として書く。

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

`partial void Case(T value);` の一つ一つが C# 7.3 から書ける case 型の宣言であり、この宣言は C# 15 の union 宣言 `public union Pet(Cat, Dog);` に対応する。
generator は、case ごとのコンストラクタ、`Value` property、`IUnion` という C# 15 の lowering の member を足す。
case 型が `null` を取りうるのは、`int?` のような nullable の値型、`?` を付けたか nullable の注釈の文脈の外で宣言した参照型、`notnull`・`struct`・`unmanaged` の制約の無い型引数のときである。
生成する `Value` の型と、それへの switch 式の診断は、次の表のとおりそれで決まる。

| case 型の `null` | C# 7.3 の `Value` | C# 8 からの `Value` | `null` の arm の無い `Value` への switch 式 | 全ての case 型の arm の後の `null` の arm |
|---|---|---|---|---|
| 取らない | `object` | `object` | なし | なし |
| 取りうる | `object` | `object?` | TYPMOD028 (Warning, CS8655) | なし |

C# 8 からの `Value` は C# 15 が `Value` に与える既定の null 状態を持ち、nullable の注釈を書けない C# 7.3 では `object` である。
`int` や `int?` のような値型の case を持つ union には、C# 15 の boxing しない読み出しの member に当たる `HasValue` と case 型ごとの `TryGetValue(out T value)` も足し、`int?` の case は `int` で読む。
値型の case は case ごとの field に保持するので、`HasValue` と、値型の case 型への `TryGetValue` と C# 15 の pattern は case を box せずに読む。
値型の case を box するのは、`Value` を読むときと、`IComparable` のような参照型の case 型への `TryGetValue` と C# 15 の pattern が値型の case を持つ union から読むときである。
C# 15 の union 宣言は値型の case を box するので、この union の書き換えは TYPMOD301 と別の診断 TYPMOD308 が提示し、box しない形を選ぶなら C# 15 でも `Case` の宣言のまま使う。
C# 15 より前では、C# が変換を許す case 型からの暗黙の変換も足すので、interface の case からの union は `new Pet(animal)` で作る。
等価は足さず、case が全て参照型の union にはそれ以外の member も足さないので、union 宣言へ書き換えても型の member は変わらない。
`netstandard2.0` と `net10.0` では、generator が `UnionAttribute` と `IUnion` を internal な埋め込みの型として assembly ごとに足し、`net11.0` では union は BCL の型を使う。
C# 15 より前は、union を `Value` で照合し、値型の case を box せずに読むときは `TryGetValue` を使う。
Roslyn 5.12 は C# 15 より前の union 型への property pattern を拒否するので、TYPMOD027 は union への `{ Value: p }` を報告する。
union そのものへの型の pattern は C# 15 で意味が変わるので、TYPMOD026 が拒否する。
`Value` への switch は、単独でもタプルの中でも、全ての case 型を扱えば網羅になる。
TYPMOD028 は、case 型が `null` を取りうるのに `null` を扱わないそのような switch 式を、C# 15 が CS8655 を報告するのと同じく報告する。
`default` の union の `Value` は `null` なので、全ての case 型の arm の後の `null` の arm は到達できるまま残り、C# 15 が受け入れるのと同じく TYPMOD006 は報告しない。
`Case` か C# 15 の `union` で宣言した union は、case 型が `null` を取らなければ `default` がどの case も持たないので、TYPMOD015 がその `default` と `new Pet()` を拒否し、そのような union は case の値から作る。
TYPMOD304 の code fix は、method に付けられない属性(`[JsonConstructor]` など)を case のコンストラクタに持つ型を自前のコンストラクタを持つ custom union に書き換え、その型は `Case` でも `union` でも宣言しないので、TYPMOD015 はその `default` を拒否しなくなる。
TYPMOD016 は、他の case で例外を投げる、全ての union の `Value` の case 型かそれより狭い型への cast(`(Cat)pet.Value` など)を拒否し、共通の基底型か `object` への cast、`as`、pattern は報告しないので、union を照合するか、union が持てば `TryGetValue` で取り出す。
C# 15 では同じ宣言と同じ照合が同じ意味で compile でき、宣言には、case が全て参照型なら TYPMOD301 が、値型の case があれば TYPMOD308 が、照合には TYPMOD302 と TYPMOD306 が書き換えを提示する。

### 後から足せる型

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

// 別の assembly
string text = @event switch
{
    Started _ => "started",
    Stopped _ => "stopped",
    _ => "unknown",
};
```

`[NonExhaustive]` は Rust の `#[non_exhaustive]` に当たり、公開する型にこれを付けたライブラリは、他の assembly を壊さずに後から case と member を足せる。
宣言した assembly の外では、`[NonExhaustive]` を付けた閉じた class、閉じた enum、union 型への照合は、今の case を全て挙げても `_ => ...` や `default` 節のような全ての値を受ける arm が要り、無ければ TYPMOD034 が拒否する。
宣言した assembly の外では、`[NonExhaustive]` を付けた class と struct を `new` や `with` で作ること、`Deconstruct` や位置の pattern で分解すること、派生することを TYPMOD035 が拒否するので、他の assembly はその型が宣言する member で値を作る。
宣言した assembly の中では、この属性は何も変えない。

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

`Result<TValue, TFailure>` は、`Succeeded<TValue>` と `Failed<TFailure>` を case 型に持つ C# 15 の union 型である。
`Failed<TFailure>` は失敗の型だけを持つので、`IsFailed` は失敗を成功の型が違う結果へそのまま渡せる。
`Result.Succeeded` と `Result.Failed` は型引数を推論し、閉じた階層の新しい失敗は `Result.Failed<OrderFailure>(...)` のように基底型を書いて作る。
C# は片方の case の値から反対側の型を推論できないので、`Bind` に渡す lambda が両方の case を返すときは、`Result<int, string> (x) => x > 0 ? Result.Succeeded(x) : Result.Failed("negative")` のように戻り値の型を書く(C# 10 から)か、戻り値の型を書いた method を渡す。
`Map`、`Bind`、`MapFailure`、query 式、`Match` が結果を組み合わせる。
`Sequence` は最初の失敗で止まり、`Accumulate` と `Zip` は全ての失敗を `NonEmptyList<TFailure>` に集める。
内部の tag は 0 を未初期化に固定する。
`HasValue` だけが未初期化でも安全に使える初期化状態の問い合わせであり、`default` の結果には `false` を返す。
この `false` は業務上の失敗や payload の欠如を表さない。
payload や case の取り出しと意味的な観測（`Value`、両方の `TryGetValue`、`IsFailed`、`Match`、等価比較、ハッシュ値、文字列変換）は、未初期化の結果に対して `InvalidOperationException` を送出する。
等価比較は case が違っても両辺の初期化を確認し、未初期化の結果は `null` や無関係な型の object との比較も拒否する。
型が許す `null` payload で構築した成功や失敗は初期化済みであり、それぞれの case を保つ。
TYPMOD015 は `Result` の `default` と引数なしの構築を拒否し、TYPMOD016 は他方の case で例外を投げる、`Value` の case 型への cast を拒否する。
C# は配列の要素と初期化しない field の `default` を禁じられないので、TYPMOD015 はそれらを報告せず、そのような結果の観測は上と同じく例外を投げる。
C# 15 の `null` の pattern（`result is null` と `null` の arm）は `HasValue` を読んで未初期化の結果に一致し、case の pattern と case の arm を持つ `switch` は `_` の arm の有無によらず例外を投げる。
case の pattern は型が `Result` の式にだけ当たるので、`object` に入れた結果への `boxed is Succeeded<int>` は `false` になる。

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

`Option<T>` は `Result` と同じく C# 15 の union 型であり、`Some<T>` と `None` を case 型に持つ。
`Option.Some(value)` は `Option<T>` を返すので、`Option.Some(5).Map(x => x + 1)` のように続けて書け、`found ? Option.Some(x) : Option.None` の型も `Option<T>` に決まる。
`default(Option<T>)` は `None` を持つので、option に未初期化の状態はない。
`TryGetValue` と `IsNone(out var value)` は、case を確かめてから値を読む。
組み合わせの method は `Result` にならい、`Map`、`Bind`、`Filter`、`Or`、`ValueOr`、`Match`、`Zip`、`Traverse`、query 式がある。
`ToResult` は option を `Result` に変え、`ToOption` と `ToNullable` は null 許容の値との間で変換する。

### 値オブジェクト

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

`[ValueObject]` は、C# 7.3 から書ける `sealed partial class` か `readonly partial struct` に付ける。
型は `public static` の `Parse` を一つだけ持ち、`Parse` は基底値を受け取って自分の型の `Result` を返す。
引数の型が基底値の型になる。
TYPMOD002 は、`Parse` の欠落と署名の不適合を理由とともに報告する。
generator は、基底値からの private のコンストラクタ、get だけの `Value`、基底値による `IEquatable<T>`、`Equals`、`GetHashCode`、`==`、`!=` を足し、型が `ToString()` を宣言しなければそれも足す。
project が System.Text.Json を参照し、型に `[JsonConverter]` がなければ、基底値をそのまま書き、`Parse` を通して読む JSON の converter も足す。
converter は基底値の型の JSON の情報を serializer の options から引くので、trim と native AOT でも警告は出ない。
source generator の `JsonSerializerContext` を使うときは、`[JsonSerializable(typeof(string))]` のように基底値の型も登録し、context を値オブジェクトとは別の project に置く。
同じ project では、この generator が足す `[JsonConverter]` が System.Text.Json の generator から見えない。
`Parse` は入力を検証してから private のコンストラクタを呼ぶので、入力を正規化してもよい。

`Parse(int low, int high)` のように値で受け取る引数を二つ以上持つ `Parse` は、複数 field の値オブジェクトを作る。
F# の private な record や、Rust の private な field を持つ struct に当たる。
このとき `Parse` は、下限が上限を超えないといった field の間の不変を守る。
generator は、引数ごとに Pascal case の名前を持つ get だけの property(`Low`、`High`)、引数からの private のコンストラクタ、`Deconstruct`、全ての field による等価、record と同じ形の `Interval { Low = 1, High = 3 }` を返す `ToString()`、field の object を書いて `Parse` を通して読む JSON の converter を足す。
converter は `PropertyNamingPolicy` と `PropertyNameCaseInsensitive` に従い、property の欠けと未知の名前、値のどの深さでも一つの object の中で重なる名前を `JsonException` にする。
複数 field の値オブジェクトは `Value` を持たず、`[Comparable]` は引数の順に field で並べ、`[Quantity]` は付けられない。
TYPMOD051 は、property の名前が型の名前、生成する member と `object` の member、別の引数の property と同じになる引数を拒否する。

TYPMOD023 は、`Parse` のほかに値を作る道も変える道もない状態を保つ。
検査の対象は、別の generator が partial に足した code を含む最終の compilation である。
拒否するのは、`sealed partial class` でも `readonly partial struct` でもない宣言、基底型を持つ宣言、`partial` でない型の中にある宣言と、生成したもの以外のコンストラクタ、生成する `Value` や field の property と同じ名前の別の member、コードが書き込める field、property、indexer のどれかを宣言する宣言である。
TYPMOD024 は、別の generator が出した code や生成 code と印を付けた code を含め、値オブジェクト自身の member の外にある値オブジェクトの `new` を拒否する。
他の型は private のコンストラクタにもともと届かないので、この規則が塞ぐのは入れ子の型であり、入れ子の `Defaults` class に書いた `public static OrderId Empty => new OrderId(Guid.Empty)` は compile できない。
型自身の member の中の `new` は、その中の lambda や初期化子も含めて許し、`public static Generation First { get; } = new Generation(1)` がこれに当たる。
この組み立ては失敗しないので `Result` を介さずに値を返し、値が `Parse` の受け入れる範囲に収まることは型とそのテストが保つ。
struct の値オブジェクトは、`Parse` が作ったかどうかも記録する。
`default` の struct の `Value` は `InvalidOperationException` を投げ、`default` の struct は `Parse` が作ったどの値とも等しくならず、TYPMOD032 はその `default` と引数なしの `new` を拒否する。
C# は配列の要素と初期化しない field の `default` を禁じられないので、それらは報告しない。
reflection と unsafe code は、なお未初期化の instance を作れる。

値オブジェクトに付けた `[Comparable]` は、基底値による `IComparable<T>`、`IComparable`、四つの順序の演算子を足す。
基底値が数である値オブジェクトに付けた `[Quantity]` は、F# の測定の単位が数に付くのと同じく、二つの値の `+` と `-`、数との `*` と `/`、比をそのまま返す二つの値の `/` を足す。
値オブジェクトになる結果はそれぞれ `Parse` を通るので、`Parse` が拒否した結果は `ArithmeticException` を投げる。
TYPMOD056 は、値オブジェクトでない型と、基底値が数でない型に付けた `[Quantity]` を報告する。

0.5 の `[ValueObject<T>]` の record の形は取り除いたので、TYPMOD305 が拒否して書き換える([移行](#移行)を参照)。

### 構造の等価と順序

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

具象の `partial class` に付けた `[Equatable]` は、F# の record と同じく、その class を sealed にし、member による等価、record と同じ形の `ToString()`、private でない get だけの自動実装 property ごとの複製 `WithX(value)` を導く。
C# 9 からは位置引数の `record` が同じものを与え、TYPMOD325 はそのような class を、それを case に持つ閉じた class と他の case と一緒に record へ書き換える。
TYPMOD057 は、配列のように、導いた等価が参照で比べる member を報告する。
その member がどれも要素を値で比べる 1 次元の配列か list なら、TYPMOD057 と、閉じた class と union の case の `record` への TYPMOD031 の code fix は、要素を順に比べる `Equals` と `GetHashCode` を書く。
`partial` の class、struct、閉じた class、union に付けた `[Comparable]` は、`IComparable<T>`、`IComparable`、四つの順序の演算子を導き、`[Equatable]` のない class と struct には同じ構造の等価も与える。
同じ型の値は宣言の順に member ごとに比べ、閉じた class の case は入れ子の宣言の順、union の case は `Case` の宣言の順で比べる。
F# が union の case を位置で比べるのと同じである。
TYPMOD055 は、順序を持たない member を持つ型や、閉じた class の file の外で宣言した case を持つ型のように、順序を導けない型を報告する。

### その他の型

`NonEmptyList<T>` は構築の時点で少なくとも一つの要素を持つ不変の並びであり、`NonEmptyList.FromSequence` は空の並びに `null` を返す。
`==` と `!=` は `Equals` と同じく、二つの並びを要素の順に比べる。
JSON では配列で表し、空の配列は読み込みを拒む。
source generator の `JsonSerializerContext` には要素の型も登録する。
native AOT には実行時に組み立てる converter の code が無いので、要素が値型の並びは `[JsonSourceGenerationOptions(Converters = [typeof(NonEmptyListJsonConverter<int>)])]` のように converter も context に登録する。
登録が無ければ、その並びを使う時に `NotSupportedException` になる。
`netstandard2.0` 用の build を使う .NET 8 と 9 では、native AOT の publish がこの並びの型について IL3050 も出す。
`var (head, tail) = list;` は最初の要素と残りを束縛し、C# 11 からは要素一つと二つ以上の list pattern で `switch` が網羅になる。
`Unit` は値のない成功の型であり、`Never` は値を持たない型である。
`Result<int, Never>` の `Failed<Never>` のように `Never` を持つ case には `switch` の arm が要らず、TYPMOD029 は `Never` を作ることになる `null`、`default`、cast を拒否する。
型か method に付けた `[MustUse]` は、Rust の `#[must_use]` と同じくその値を捨てることを警告にし、`[MustUse("reason")]` は警告に理由を示す。
`Result` もこの属性を持つ。
`await Assert.That(result).IsEqualTo(expected);` のように、確かめた値をそのまま返す TUnit、xUnit、MSTest、Shouldly のアサーションは、捨てても警告しない。

## 診断

| ID | 重大度 | 規則 | C# の対応 |
|---|---|---|---|
| TYPMOD002 | Error | 値オブジェクトの `Parse` の欠落と署名の不適合の禁止 | なし |
| TYPMOD003 | Error | `abstract` でない閉じた class の禁止 | `closed` は暗黙に abstract |
| TYPMOD004 | Error | 別の assembly の閉じた class からの直接の派生の禁止 | CS9382 |
| TYPMOD005 | Error | 閉じた基底型が参照しない派生の型引数の禁止 | CS9383 |
| TYPMOD006 | Error | 閉じた型の網羅で到達できない arm の禁止 | CS8510 |
| TYPMOD007 | Error | struct でない union 宣言の形の禁止 | union 宣言は struct |
| TYPMOD008 | Error | union 宣言の形の instance の状態の禁止 | CS9373 |
| TYPMOD009 | Error | union 宣言の形の case でない引数一つの公開コンストラクタの禁止 | CS9374 |
| TYPMOD010 | Error | union 宣言の形の `this` 初期化子の無いコンストラクタの禁止 | CS9375 |
| TYPMOD011 | Error | union 宣言の形の union member provider の禁止 | CS9387 |
| TYPMOD012 | Error | union の作成の member の無い union 型の禁止 | CS9385 |
| TYPMOD013 | Error | `Value` の無い union 型の禁止 | CS9386 |
| TYPMOD014 | Error | `partial` でない型に入れ子の union 宣言の形の禁止 | なし |
| TYPMOD015 | Error | `default` と引数なしの構築による、case を持たない union の値の禁止 | なし |
| TYPMOD016 | Error | union の `Value` の case 型への cast による取り出しの禁止 | なし |
| TYPMOD017 | Warning | `MustUse` の型と method の値を式文で捨てること | Rust の `#[must_use]` |
| TYPMOD018 | Error | 0 に当たる member の無い閉じた enum の禁止 | closed enum(C# 16) |
| TYPMOD019 | Error | 名前付きの member に当たらない値の閉じた enum への変換の禁止 | closed enum(C# 16) |
| TYPMOD020 | Error | 名前付きの member に当たらない値を作る閉じた enum の演算の禁止 | closed enum(C# 16) |
| TYPMOD021 | 既定で無効 | 閉じた型の case を挙げず、後から足す case を受け取る arm の禁止 | なし |
| TYPMOD022 | Error | TypeModeling の診断を設定、`#pragma`、`SuppressMessage` で弱めることの禁止 | なし |
| TYPMOD023 | Error | `Parse` を経ない構築と書込の経路を持つ値オブジェクトの宣言の禁止 | なし |
| TYPMOD024 | Error | 値オブジェクトの宣言の外での `new` による構築の禁止 | なし |
| TYPMOD025 | Error | `default` 節が `throw` だけの switch 文で、閉じた型の扱わない値を残すこと | CS8509 |
| TYPMOD026 | Error | C# 15 より前の版での union の値への型の pattern の禁止 | なし |
| TYPMOD027 | Warning | C# 15 より前の版での union への `Value` の property pattern | なし |
| TYPMOD028 | Warning | `null` を取りうる case 型を持つ union の照合で `null` を扱わないこと | CS8655 |
| TYPMOD029 | Error | `Never` と値を持たない struct の値を `null`、`default`、cast、引数なしの構築で作ることの禁止 | なし |
| TYPMOD030 | Warning | 閉じた型と union の case 型の書き込める field、property、indexer | なし |
| TYPMOD031 | Warning | 閉じた型と union の case の record が参照で比べる member を持つこと | なし |
| TYPMOD032 | Error | struct の値オブジェクトの `default` と引数なしの構築の禁止 | なし |
| TYPMOD033 | Error | `default` 節の無い閉じた型の値の switch 文で、扱わない case を残すこと | Rust の E0004 |
| TYPMOD034 | Error | 外の assembly で `[NonExhaustive]` を付けた型の、残りの arm の無い照合の禁止 | Rust の E0004 |
| TYPMOD035 | Error | 外の assembly で `[NonExhaustive]` を付けた class と struct の構築と分解の禁止 | Rust の E0639 |
| TYPMOD040 | Error | 閉じた階層のどの型も実装しない interface への変換の禁止 | CS0030 |
| TYPMOD050 | Error | 比較できない型引数を持つ `Result` と `Option` の順序の比較 | なし |
| TYPMOD051 | Error | 複数 field の値オブジェクトの、property の名前にならない `Parse` の引数 | なし |
| TYPMOD055 | Error | `[Comparable]` の型の、順序を持たない member と宣言の順を持たない case | なし |
| TYPMOD056 | Error | 数でない基底値を持つ `[Quantity]` の値オブジェクトの禁止 | なし |
| TYPMOD057 | Warning | `[Equatable]` の型が参照で比べる member を持つこと | なし |
| TYPMOD059 | Error | 閉じた型の中の、基底型を補えない入れ子の `partial` の case の宣言 | なし |
| TYPMOD101 | 抑止 | 閉じた型の全ての値を扱う switch 式への CS8509 の抑止 | CS8509 |
| TYPMOD102 | 抑止 | 閉じた enum の全ての member を扱う switch 式への CS8524 の抑止 | CS8524 |
| TYPMOD103 | 抑止 | 閉じた型の全ての値を `when` の無い arm が扱う switch 式への CS8846 の抑止 | CS8846 |
| TYPMOD201 | Error | checkout に analyzer か code fix の project が無い build の禁止 | なし |
| TYPMOD202 | Error | `RunAnalyzers` か `RunAnalyzersDuringBuild` で analyzer を止めた build の禁止 | なし |
| TYPMOD203 | Error | project の analyzer に TypeModeling の analyzer が無い build の禁止 | なし |
| TYPMOD204 | Error | `TypeModeling.Analysis.props` を取り込まない C# の project を含む solution の build の禁止 | なし |
| TYPMOD205 | Error | 対応の下限の Roslyn 4.14 より古いコンパイラでの build の禁止 | なし |
| TYPMOD301 | Info | C# 15 の union 宣言に書き換えられる `[Union]` の宣言 | union 宣言 |
| TYPMOD302 | Info | C# 15 の union の照合に書き換えられる `Value` への照合 | union の照合 |
| TYPMOD303 | Info | C# 15 の `closed` に書き換えられる `[Closed]` `abstract` の宣言 | `closed` 修飾子 |
| TYPMOD304 | Error | 撤去した `partial` コンストラクタの union 宣言の形 | なし |
| TYPMOD305 | Error | 撤去した `[ValueObject<T>]` の record の値オブジェクトの形 | なし |
| TYPMOD306 | Info | C# 15 の一つの pattern に書き換えられる入れ子の union への照合 | union の照合 |
| TYPMOD307 | Info | C# 15 の union 変換に書き換えられる interface の case からの `new` による構築 | union 変換 |
| TYPMOD308 | Info | 値型の case を box する C# 15 の union 宣言に書き換えられる `[Union]` の宣言 | union 宣言 |
| TYPMOD325 | Info | C# 9 の record に書き換えられる `[Equatable]` の class とそれを case に持つ閉じた class | 位置引数の record |

TYPMOD101、TYPMOD102、TYPMOD103 は抑止であり、C# 15 が網羅と判定する switch 式から compiler の警告を外し、自分では何も報告しない。

### 弱められた診断

TYPMOD022 は、TypeModeling の診断を既定の重大度より下げる設定や、診断を隠す設定を報告する。
診断を切って build を通すことはできない。
compiler が解釈しないので効かない設定、たとえば `dotnet_diagnostic.TYPMOD*.severity` の wildcard は報告せず、それが指す診断は error のままである。
この診断は `NotConfigurable` なので、`NoWarn`、`.editorconfig`、ruleset、`#pragma` では抑止できない。
次の設定を報告する。

- error の診断を `none`、`silent`、`suggestion`、`warning` にするような、`.editorconfig` や global config の `dotnet_diagnostic.<id>.severity` が診断を下げる設定。
- `dotnet_analyzer_diagnostic.severity` と `dotnet_analyzer_diagnostic.category-TypeModeling.severity` を `none`、`silent`、`suggestion` にする設定。
- 診断を抑止するか下げる `NoWarn` などの compiler の設定。
- TypeModeling の診断の `#pragma warning disable` と、診断を指定しない `#pragma warning disable`。
  `restore` で範囲を閉じても報告する。
- TypeModeling の診断を抑止する `SuppressMessage` と `UnconditionalSuppressMessage`。
  assembly、module、型、member、引数のどれに付けても、`Scope` と `Target` で範囲を絞っても報告する。

既定で無効な TYPMOD021 は守らないので、有効にした project が範囲を決めて戻してよい。
assembly 全体を対象にして TYPMOD022 自身を挙げる `SuppressMessage` は、compiler が全ての診断に適用するので、この診断も抑止する。
それより狭い範囲で TYPMOD022 を挙げる属性は、隠す範囲の外に、source の位置を持たずに報告する。

### case の明示

C# は閉じた型への switch の末尾に catch-all の arm を置くことを許し、TypeModeling は既定でこの挙動を変えない。
catch-all の arm は後から足した case も受け取るので、compiler は switch の case の欠落を報せなくなる。
TYPMOD021 はその arm を拒否する診断であり、既定で無効で、標準の診断設定で有効にする。
次は、プロジェクトが取り込む `.globalconfig` の例である。

```ini
is_global = true
dotnet_diagnostic.TYPMOD021.severity = error
```

TYPMOD021 は switch 式と switch 文を検査する。
switch の入力と、組の入力の要素は、型が閉じた class、閉じた enum、閉じた class に制約された型引数、`Result` のような union の `Value` のどれかなら、守る位置になる。
守る入力は、どの arm も case を挙げていなくても検査するので、`state switch { _ => 1 }` と `default:` は拒否される。
組への switch の `default:` は、一つの要素だけでなく、隠してしまう守る型の集まりをそれぞれ重複なく診断する。
case の中の位置、たとえば `Succeeded<T>(var value)` の中身や case の property は、どれかの arm がその位置の case を挙げて分岐するときだけ検査するので、switch が分岐しない中身は束縛しても discard してもよい。
pattern が下の守る位置を書かないときは、その位置でも後から足す case を受け取るので、その pattern で arm が拒否される。
守る要素を持つ組の入力への `_` と `var pair`、別の arm が `Done` の中身で分岐しているときの `Done` と `Done { }` が該当し、隠す守る型ごとに一度診断する。
`default:` は `_` と同じに判定するので、守らない入力でも、他の case が分岐した守る位置を隠すときは拒否され、隠す守る型の集まりを一つずつ重複なく診断する。
一つの位置で閉じた型の階層が入れ子になっている場合は、`default:` が case の明示した各階層を診断する。
位置を書く arm、たとえば `Done(var state)` はその位置で判定し、case に当たらない arm、たとえば `Skipped` は許される。
`Base` や `IDisposable` のように型だけを調べる arm は、他の arm が分岐した case の値が、その型の値でもありうるかで判定する。
判定には、C# の同一変換、参照変換、boxing 変換、unboxing 変換を、両方の向きで使う。
`Covariant` が共変の `IOut<T>` の `IOut<string>` を実装するとき、variance も数えるので、`case Covariant { State: ... }` の後の `case IOut<object>` は拒否される。
sealed でない class と interface は同じ値になりうる。
interface 同士も同じ値になりうる。
sealed な class、値型、配列は、変換できない interface と同じ値にならないので、その arm は許される。
数値変換とユーザー定義変換は数えず、型引数はどの型とも同じ値になりうるものとして扱う。
pattern は、同じ値を読むなら書き方によらず同じ位置になる。
組の要素は、位置、要素名、`Item1` のどれで書いても一つの位置になる。
派生の型が継承または override した property は、派生の型で書いても基底の型で書いても一つの位置になり、`{ A.B: p }` と `{ A: { B: p } }` は同じ位置を指す。
compiler が同じコンパイルで作った record の `Deconstruct` の引数は、同じ名前の property と一つの位置になる。
継承で重ならない二つの派生の型で書いた同じ property は、型ごとに別の位置になるので、一方の型で case を挙げても他方の型は守られない。
interface の property と、sealed な class か値型がそれを実装する public な property は、書く順によらず一つの位置になる。
sealed でない class は派生が interface を再実装でき、public な property は明示実装と別の値を返しうるので、それらの property は別の位置のままで、一方を書いて分岐中の他方を書かない arm は拒否される。
派生の型が `new` で隠した property、自分で書いた `Deconstruct`、拡張 `Deconstruct` は別の位置なので、一方を書いて分岐中の他方を書かない arm は拒否される。
別の assembly の record の `Deconstruct` も、引数の名前や `CompilerGenerated` が property と一致しても、compiler が作ったか返す値かを metadata から確かめられないので、同じ扱いになる。
そのような record への switch は、`Lamp(Signal.Red, _)` か `{ Light: Signal.Red }` のどちらか一方の書き方で各位置を書く必要があり、二つの書き方を混ぜた arm は拒否される。
pattern が後から足す case を受け取りうる arm は拒否される。
具体的には、`_`、`var x`、型そのもの、その基底型、`object`、enum への relational pattern、case への `not`、case を挙げない property pattern と positional pattern が、単独でも `or` と `and` の組合せでも該当する。
case を挙げる pattern は、`A or B`、`A and { ... }`、`Settled(var at)`、`null` のように許される。
閉じた class を含む閉じた class は各段で数えるので、`Circle => ..., Rect.Square => ..., Rect => ...` では最後の arm が拒否される。
定数 `true` でない `when` を持つ switch 式の arm は、compiler が網羅に数えず case の欠落を報せ続けるので許される。
switch 文には compiler のその検査がないので、guard を持つ catch-all の label も拒否される。
`not` の内側と list pattern の内側にある守る位置、および守る位置に当てた list pattern は、受け取る範囲を確かめられないので、switch がその位置で分岐するときは拒否される。
そのような case は、`not` と list pattern の外で肯定形に書く。
この診断は `is` 式と `if` の連なりを検査せず、union は switch の入力が `Value` の式そのものか、C# 15 では union の値そのもの、またはそのどちらかで初期化し、再代入も `ref` と `out` での受け渡しもしない局所変数であるときだけ認識する。

## 移行

ライブラリの形から言語の形への書き換えと、取り除いた形から現在の形への書き換えは、それぞれ code fix を持つ診断である。
Info の診断は project の `LangVersion` が言語の形を持つと現れるので、`LangVersion` を上げると書き換えられる箇所が分かる。
Error の診断は、0.6.0 が取り除いた 0.5 の形を報告し、その書き換えは言語の版を変えない。

| ID | 言語の版 | 前 | 後 |
|---|---|---|---|
| TYPMOD304 | C# 7.3 | `public partial Pet(Cat value);` を持つ `[Union]`(`partial void Case(Dog value);` との混在や、`[JsonConstructor]` のようにコンストラクタにだけ付く属性を含む) | `partial void Case(Cat value);`。そのような属性を持つ型は、`Case` の宣言を含む全ての case を `public Pet(Cat value) => this.Value = value;` のような公開のコンストラクタ(C# 15 より前では case ごとの暗黙の変換を伴う)にし、`public object? Value { get; }` と `IUnion` を持つ custom union になる |
| TYPMOD305 | C# 7.3 | `private static Result<Guid, OrderIdFailure> Parse(Guid raw)` を持つ `[ValueObject<Guid>] public sealed partial record OrderId` | `Validate` に名を変えた旧い `Parse` の結果を包む `public static Result<OrderId, OrderIdFailure> Parse(Guid raw) => Validate(raw).Map(validated => new OrderId(validated));` を持つ `[ValueObject] public sealed partial class OrderId`。`Create` の呼び出しは `Parse` の呼び出しになる |
| TYPMOD325 | C# 9 | get だけの property とコンストラクタを持つ `[Equatable] public sealed partial class Line` | `public sealed record Line(string Code, int Quantity);`。`line.WithQuantity(2)` は `line with { Quantity = 2 }` になる。閉じた class の case なら、閉じた class と全ての case を一度に record にし、閉じた class の値どうしの `==` は、元の意味と同じ `object.ReferenceEquals` になる |
| TYPMOD301 | C# 15 | `[Union] public partial struct Pet { partial void Case(Cat value); partial void Case(Dog value); }` | `public union Pet(Cat, Dog);` |
| TYPMOD308 | C# 15 | `[Union] public partial struct Id { partial void Case(int value); partial void Case(string value); }`、`id.TryGetValue(out int number)` | `public union Id(int, string);`、`id is int number` |
| TYPMOD302 | C# 15 | `pet.Value switch { Cat cat => ... }` | `pet switch { Cat cat => ... }` |
| TYPMOD306 | C# 15 | `outcome.Value switch { Adopted adopted => adopted.Pet.Value switch { Cat cat => ..., Dog dog => ... }, Error error => ... }` | `outcome switch { Adopted(Cat cat) => ..., Adopted(Dog dog) => ..., Error error => ... }` |
| TYPMOD307 | C# 15 | `new Pet(animal)` | `animal` |
| TYPMOD303 | C# 15 | `[Closed] public abstract record Shape` | `public closed record Shape` |

書き換えると意味が変わるコードと、そもそも compile できないコードは、形を変えずに残す。

- private の field、手書きの `Equals`、`Clone` という名前の member、accessor に付けた属性、基底の class の property を隠す property、閉じた class でない基底の class、引数を同じ型の property に代入するだけでないコンストラクタを持つ class のように、record にすると等価、表示、複製が変わる `[Equatable]` の class には TYPMOD325 を報告しない。
- record と class は互いに継承できないので、自身の property を持つ閉じた class と、そのような `[Equatable]` の class でない case を持つ閉じた class にも報告しない。
- `abstract` でない `[Closed]` の class(TYPMOD003)や instance の field を持つ `[Union]` の struct(TYPMOD008)のように、すでに error のある宣言は書き換えない。
- どの case 型とも互換でない型の pattern、`var pair` のように `Value` の組全体を束縛する pattern、`is not (Cat or Dog or null)` のようにどの値にも合わない pattern、式木の中の `is`、`base.Value` への照合のように、union の pattern にすると意味が変わるか compile できない照合は `Value` への照合のまま残し、位置で照合する組は、`(pet.Value, light.Value) switch { (Cat c, On) => ... }` を `(pet, light) switch { (Cat c, On) => ... }` に書き換える。
- 扱わない値が外側の後の arm か `default` に進むことになる内側の照合や、`2L` と並ぶ `1` のように arm の値を自身の型に変換する内側の `switch` 式のように、一つの pattern にすると結果が変わる入れ子の照合は、入れ子のまま残す。
- `#if` のような前処理の指示を含む入れ子の照合、内側の arm の値を外側の前の arm がすでに扱う入れ子の照合、内側の節が他の節の局所変数を使う入れ子の照合も、入れ子のまま残す。
- 他の source generator や道具が書いた partial の宣言を持つ型は、その宣言だけが元の種類のまま残るので書き換えない。

`LangVersion` を上げただけでもコードは同じ意味で compile でき、言語の形への書き換えはいつ行ってもよい。
`dotnet format` は、並べた診断の全ての fix を solution 全体に一度に適用する。
たとえば `LangVersion` を 15 に上げた後に次を実行する。

```sh
dotnet format analyzers App.slnx --diagnostics TYPMOD301 TYPMOD302 TYPMOD303 TYPMOD306 TYPMOD307 TYPMOD308 TYPMOD325 --severity info
```

複数の target framework を build する project では、その全てが報告した宣言と照合だけを書き換えるので、compile できない構文がどの target framework にも入らない。
`netstandard2.0;net10.0` なら、`LangVersion` を project 全体に設定し、位置引数の record に要る `System.Runtime.CompilerServices.IsExternalInit` を `netstandard2.0` 用に定義する。
定義が無い間、コマンドは TYPMOD325 の class を書き換えずに残す。

TYPMOD308 の書き換えは、値型の case を持つ union の保持の仕方を変える。
`[Union]` の struct は `int`、`int?`、`class` 制約の無い型引数のような値型の case を box せずに保持し、C# 15 の union 宣言は全ての case を一つの `object` に box する。
box を避けたい union があるなら、TYPMOD308 をコマンドから外す。
書き換えは `HasValue` と `TryGetValue` の利用を `is` の照合に直し、照合で書けない利用があれば、その member を union 宣言の本体に残す。

C# 16 で予定されている閉じた enum にはまだ書き換えがなく、enum の `[Closed]` の形はそのまま残る。

## 消費側の検査

消費側の test project は `TypeModeling.Testing` を参照し、設営義務の検査を宣言だけで実行する。

### 閉じた階層の閉包検査

```csharp
using TypeModeling.Testing.Closure;

var excluded = new Dictionary<string, string>
{
    ["tools/CodeGen/CodeGen.csproj"] = "build 時にだけ動く生成 tool で出荷閉包の外に置く",
};
var closure = await SolutionClosureLoader.LoadAsync(
    new SolutionClosureScan(repoRoot, "App.slnx", "Debug", excluded),
    CancellationToken.None);
await Assert.That(SolutionClosureConformance.InventoryViolations(
    closure, await SolutionClosureConformance.RepoProjectPathsAsync(repoRoot, CancellationToken.None), excluded)).IsEmpty();
await Assert.That(SolutionClosureConformance.ClosedHierarchyViolations(closure)).IsEmpty();
```

閉じた階層の検査は、閉じた class の直接の派生のうち閉じた class の assembly の外にあるものと、`[JsonPolymorphic]` の型の派生のうち `[JsonDerivedType]` に登録されていないものを報告する。

loader は、各 project の file に書かれた `ProjectReference` を読み、`Include` の `$(Name)` を、その project で MSBuild が評価した property の値に置き換える。
`Directory.Build.props` が設定する property を使う参照も閉包に入り、contract-generator が出す project の `$(TypeModelingProjectPath)` がそれに当たる。
値が空の property と、単純な property でない式は、閉包から project が漏れるので拒否する。

loader は、restore、build、MSBuild の評価、型のロードが失敗したとき、二つの project が同じ `AssemblyName` を持つとき、ロードした project が宣言された閉包と食い違うときに `InvalidOperationException` を投げる。
`RepoProjectPathsAsync` は、`PATH` に git が無いとき、`git ls-files` が失敗したとき、git が signal で止められたときに投げる。
テストはこれらから回復できず、閉包が無ければ検査できないので、値として返さず、道具の出力を message に入れて投げる。
restore、build、MSBuild の評価のどれかが 30 分を超えると、loader は `dotnet` の process の木を止めてから `TimeoutException` を投げる。
`git ls-files` が 30 分を超えると、`RepoProjectPathsAsync` は git の process の木を止めてから `TimeoutException` を投げる。
この上限は止まった process を止めるためだけのものなので、検査に期限があるときは token を渡す。
`CancelAfter` などで与えた token が取り消されると、loader と `RepoProjectPathsAsync` は process の木を止めて終了を待ってから `OperationCanceledException` を投げ、取り消し済みの token では process を起動しない。
どちらの例外の前にも標準出力と標準エラー出力の読み取りの終わりを待ち、終了の待機、読み取り、木の停止のうち二つ以上が失敗したときは、全ての失敗を持つ `AggregateException` を投げる。

loader は solution を system の一時 directory の下の新しい directory へ build し、そこから assembly をロードする。
directory の名前の末尾は予測できない文字列であり、Unix では所有者だけが読み書きと列挙をできる権限で作る。
ロードした assembly は process が終わるまでその directory から依存を読むことがあるので、directory は process の終了時に消す。
kill された process が残した directory は、どの process でも次のロードが消す。

### コメントのラベルの検査

```csharp
using TypeModeling.Testing.Labels;

var excluded = new Dictionary<string, string>
{
    ["contracts/generated/"] = "contract-generator が契約の定義から書く出力",
};
await Assert.That(await CommentLabelConformance.ViolationsAsync(
    repoRoot, excluded, CancellationToken.None)).IsEmpty();
```

検査は、git が除外しない全ての file のコメントを読み、体言止めのラベルでない日本語の行を `src/Order.cs:12: 値を返す。 (punctuation, predicate ending)` の形で報告する。
報告するのは、句読点、読点の代わりに日本語の語の間に置いた空白、二つの関心を束ねる `および` と `または`、用言か「です」「ます」で終わる行である。
日本語の文字の無い行、見出し、表、引用、コード、URL は判定しない。
読むのは C#、TypeScript、JavaScript、Java、CSS、SQL、Python、shell、PowerShell、Nix、YAML、TOML、HTML、XML と設定の file のコメントであり、名前からコメントの記号が分からない file は読まない。

除外には file か、`/` で終わる directory を書き、どの file も覆わない除外と理由の無い除外も報告する。
`ViolationsAsync` も `git ls-files` で file を列挙するので、`RepoProjectPathsAsync` と同じ例外を投げる。

## 依存

本体 `src/TypeModeling/` は、`net10.0` と `net11.0` では他のライブラリに依存しない。
`netstandard2.0` 用の build は、依存する package が対応する .NET Framework 4.6.2 以降と、.NET 8 と 9 で使われる。
`netstandard2.0` では、`netstandard2.0` に無い BCL の型を足す `System.Text.Json` と `Microsoft.Bcl.HashCode` に依存し、`System.Text.Json` は `System.Memory` や `Microsoft.Bcl.AsyncInterfaces` のような自身の依存を持ち込む。
`src/TypeModeling.Testing/` が参照するのは、この repository の `src/TypeModeling.Testing.Host/` だけであり、環境変数を読むのはその project だけである。
読むのは、起動する `git` と `dotnet` を探すための `PATH` と `DOTNET_HOST_PATH` である。

## 制約

TypeModeling が提供するのは F# と Rust の型機能の一部である。
仕様(`specification/TypeModeling.Specification`)は、C# 15 と閉じた enum の提案、F#、Rust から採った各機能を、言語の版ごとに、言語が与える、ライブラリが与える、違いを明示した代替の形が与える、不可能、の四つに分ける。
次の表は、対応するいずれかの言語の版か実行時で代替か不可能になる機能を全て挙げる。
型引数からの単位の推論、active pattern、`?` 演算子、never 型などがこれに当たり、仕様が各機能の違いと理由を書く。
仕様は、所有、借用、move とそれに頼る affine な typestate、unsafe、pointer、数値の変換のような型のモデル化でないものと、case を確かめずに値を取り出す `unwrap` や `Option.get` のような意図して与えないものも、それぞれの理由とともに除く。

| 能力 | 由来 | 提供 |
|---|---|---|
| `AnalysisIntegrity.AnalyzerAttachment` | Rust | 代替(C# 7.3–C# 15) |
| `AnalysisIntegrity.SeverityConfiguration` | Rust | 代替(C# 7.3–C# 15) |
| `AnalysisIntegrity.UnweakenedDiagnostics` | Rust | 代替(C# 7.3–C# 15) |
| `ClosedClass.ForeignDerivation` | C# | 代替(C# 7.3–C# 14)、言語(C# 15) |
| `DataTypeShape.CopyAndUpdate` | F# | 代替(C# 7.3–C# 15) |
| `DataTypeShape.Derivation` | Rust | 代替(C# 7.3–C# 15) |
| `Exhaustiveness.ActivePattern` | F# | 代替(C# 7.3–C# 15) |
| `Exhaustiveness.Deconstruction` | F#, Rust | 不可能(C# 7.3)、ライブラリ(C# 8–C# 15) |
| `Exhaustiveness.OrPattern` | C#, F#, Rust | 代替(C# 7.3–C# 15) |
| `Exhaustiveness.SwitchExpression` | C#, F#, Rust | 不可能(C# 7.3)、ライブラリ(C# 8–C# 15) |
| `MustUse.DiscardedValue` | Rust | 代替(C# 7.3–C# 15) |
| `NonEmptyList.FromSequence` | — | 代替(C# 7.3)、ライブラリ(C# 8–C# 15) |
| `NonEmptyList.ListPattern` | F#, Rust | 不可能(C# 7.3–C# 10)、ライブラリ(C# 11–C# 15) |
| `Option.EarlyReturn` | Rust | 代替(C# 7.3–C# 15) |
| `Option.Ordering` | F#, Rust | 代替(C# 7.3–C# 15) |
| `Result.DefaultState` | C#, Rust | 代替(C# 7.3–C# 15) |
| `Result.EarlyReturn` | Rust | 代替(C# 7.3–C# 15) |
| `Result.Ordering` | Rust | 代替(C# 7.3–C# 15) |
| `Union.DefaultState` | C#, F#, Rust | 代替(C# 7.3–C# 15) |
| `Union.InterfaceCaseConversion` | C# | 代替(C# 7.3–C# 14)、言語(C# 15) |
| `Union.MemberProvider` | C# | 不可能(C# 7.3)、ライブラリ(C# 8–C# 14、net10.0 と net11.0)、不可能(C# 8–C# 14、netstandard2.0)、言語(C# 15) |
| `Union.NestedMatching` | C#, F#, Rust | 代替(C# 7.3–C# 14)、言語(C# 15) |
| `UnitAndNever.Absurd` | Rust | 代替(C# 7.3–C# 15) |
| `UnitAndNever.Never` | Rust | 代替(C# 7.3–C# 15) |
| `UnitAndNever.UninhabitedArmsInExpressions` | Rust | 不可能(C# 7.3)、ライブラリ(C# 8–C# 15) |
| `ValueObject.GenericUnits` | F# | 不可能(C# 7.3–C# 15) |
| `ValueObject.Struct` | F# | 代替(C# 7.3–C# 15) |
| `ValueObject.UnitOfMeasure` | F# | 代替(C# 7.3–C# 15) |

### C# の提案の変更

TypeModeling が従う C# の意味は、`dotnet/csharplang` の C# 15 の union と閉じた class の階層の仕様、閉じた enum の提案である。
対応の範囲が変わらないまま、そのどれかの意味が変わっても、公開した版は挙動を保ち、そのライブラリの形、診断、書き換えは公開したときの意味を変えない。
C# 15 の仕様の変更は、対応する compiler がそれを実装した後の新しい版で取り込み、その版は仕様の意味、診断、書き換えをその compiler と照らして見直し、違いを CHANGELOG の Migration に書く。
閉じた enum の提案の変更は、[閉じた enum](#閉じた-enum)に書くとおり、compiler が閉じた enum を実装したときに見直す。

## 開発とセキュリティ

開発の規則は [CONTRIBUTING.md](CONTRIBUTING.md)、リリースごとの変更は [CHANGELOG.md](CHANGELOG.md)（英語）にある。
脆弱性は公開の issue に書かず、[SECURITY.md](SECURITY.md#セキュリティポリシー) の方法で報告する。

### 脅威モデル

TypeModeling は自分のデータと秘密を持たない。
守るものは次である。

- 生成コードと、不正な値、扱わない case、弱めた検査を build から締め出す診断が守る、利用側のプログラムの正しさ。
- compiler、IDE、テストの process が届く file、資格情報、ネットワークからなる、利用側の build とテストの機械。
- `main` の各 `vX.Y.Z` タグが指す commit である、公開した source。

想定する攻撃者は、このリポジトリへ push できる者かタグを動かせる者、本体が依存する NuGet の package を侵害した者、build と build が呼ぶサービスの間のネットワークの攻撃者、利用者が書いていない source file と JSON の入力（IDE で開いた他人のリポジトリ、要求の本文）である。

| 信頼の境界 | 越える経路 | 脅威 | 扱い |
|---|---|---|---|
| このリポジトリから利用側の checkout | 利用側が `vX.Y.Z` タグを checkout する | 動かしたタグか、所有者が作っていない commit | 公開したタグは動かさず、侵害した版は直ちに取り下げる（[CONTRIBUTING](./CONTRIBUTING.md)）。それ以上が要る利用側は commit で固定する |
| 利用側の compiler と IDE から analyzer と generator | Roslyn が compiler と IDE の process にその権限で読み込む | file、環境変数、ネットワークを読むか、解析する source のコードを動かす analyzer | `EnforceExtendedAnalyzerRules` により RS1035 が analyzer の project の file と環境変数の API を build の時に拒否し、その project は `Microsoft.CodeAnalysis.CSharp` だけを参照し、analyzer と generator は compilation だけを読む |
| generator から利用側の assembly | 生成した source が利用側の assembly に compile される | `Parse` を経ずに作る値オブジェクトのような、検証を飛ばす生成コード | 生成する member は analyzer のテストと corpus が固定し、TYPMOD015、TYPMOD024、TYPMOD032 が `Parse` か case を経ない構築を拒否する |
| 信頼しない入力から本体 | 利用側が文字列か JSON を `Parse` か生成した JSON converter に渡す | 検証を経ない値を持つ値オブジェクト | JSON converter は `Parse` を経て読み、`Parse` の失敗を `JsonException` にする。値オブジェクトと `NonEmptyList<T>` の converter は、値のどの深さでも一つの object の中で重なる名前を拒否する |
| `TypeModeling.Testing` から起動する道具 | 利用側のテストの process が `PATH` と `DOTNET_HOST_PATH` で探した `dotnet` と `git` を起動し、solution を一時 directory へ build して、build した assembly を読み込む | `PATH` 上の差し替えた `dotnet` か `git`、利用側自身の MSBuild の target を動かす build | 受け入れる。テストは `dotnet test` と同じく利用側の権限で利用側の solution に対して動き、loader は上限の時間で process の木を止める |
| NuGet から本体 | restore が `netstandard2.0` の依存を解決する | 既知脆弱性のある依存 | restore は `packages.lock.json` に対する locked mode で動き、`scan-dependencies` がリリースの前に lock file を OSV と照合し、GitHub Actions の毎週の workflow が読み取りだけの権限で最新のタグを照合する |
| 外部の文書から仕様 | 保守者が `specification/refresh-references.cs` を実行し、C#、F#、Rust の参照を HTTPS で取得する | 改ざんした参照の本文 | script は節の一覧を書くだけで、保守者が commit の前に差分を読み、取得したものを実行しない |

次は範囲外とし、配布の仕方か下のシステムの性質が変わるときに見直す。

- 利用側の機械、SDK、compiler を既に握った攻撃者(どれも TypeModeling 自体を差し替えられる)。
- 取り込んだ props か checkout を書き換えて解析を外す利用者(検査は誤りを防ぐもので build の所有者を防ぐものでなく、設定でできる弱め方は TYPMOD201〜205 と TYPMOD022 がそれぞれ報告する)。
- 署名したタグと再現できる build(source を binary でなく checkout で使う)。

## アーキテクチャの標準

アーキテクチャの標準は [architecture-standard](https://github.com/YukiIto1999/architecture-standard) にある。
準拠の基準は、常に現在の標準本文である。
適用は、標準の README の「適用のしかた」に従う。
現在の契約と読者向け文書の入口は、この README にある。

### システムの性質

値は、標準の README の前提の語彙で書く。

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

TypeModeling は自分のプロセスを持たず、利用側のプロセスとコンパイラの中で動くライブラリと analyzer であり、公開リポジトリのリリースタグで配る。
自分のプロセスと UI を持たないので、実行形態、計画停止、テナント、ロケール、正本の所在の値を持たない。
診断は利用側のコンパイラと IDE が表示する。
閉包の loader の一時 directory は作った process のものであり、kill された process が残した directory の片付けは、共有の状態の同時更新に数えない。

## ライセンス

[MIT](LICENSE)

</div>
