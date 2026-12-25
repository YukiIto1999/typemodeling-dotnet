; Shipped analyzer releases
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

## Release 0.1.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
TYPMOD001 | TypeModeling | Warning | ClosedUnion、JsonPolymorphic、closed enum の variant を case pattern または when guard の is・constant・built-in equality/inequality で判別する switch statement の禁止。算術演算を含む式は対象外
TYPMOD002 | TypeModeling | Error | ValueObject の Parse 欠落と引数型、返却型、アクセシビリティを含む署名不適合の禁止

## Release 0.3.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
TYPMOD003 | TypeModeling | Error | abstract でない閉じた class の禁止
TYPMOD004 | TypeModeling | Error | 別の assembly の閉じた class からの直接の派生の禁止(C# 15 の CS9382 に対応)
TYPMOD005 | TypeModeling | Error | 閉じた基底型で参照しない型引数の禁止(C# 15 の CS9383 に対応)
TYPMOD006 | TypeModeling | Error | 閉じた型の網羅で到達できない arm の禁止(C# 15 の CS8510 に対応)
TYPMOD007 | TypeModeling | Error | struct でない union 宣言の形の禁止
TYPMOD008 | TypeModeling | Error | union 宣言の形の instance field、自動実装 property、field 形式の event の禁止(C# 15 の CS9373 に対応)
TYPMOD009 | TypeModeling | Error | union 宣言の形の partial でない引数一つの公開コンストラクタの禁止(C# 15 の CS9374 に対応)
TYPMOD010 | TypeModeling | Error | union 宣言の形の this 初期化子のないコンストラクタの禁止(C# 15 の CS9375 に対応)
TYPMOD011 | TypeModeling | Error | union 宣言の形の union member provider の禁止(C# 15 の CS9387 に対応)
TYPMOD012 | TypeModeling | Error | union 構築子のない union 型の禁止(C# 15 の CS9385 に対応)
TYPMOD013 | TypeModeling | Error | Value のない union 型の禁止(C# 15 の CS9386 に対応)
TYPMOD014 | TypeModeling | Error | partial でない型に入れ子の union 宣言の形の禁止
TYPMOD015 | TypeModeling | Error | default と引数なしの構築による未初期化の Result の禁止
TYPMOD016 | TypeModeling | Error | Result の Value の case 型への cast による取り出しの禁止
TYPMOD017 | TypeModeling | Warning | MustUse を付けた型と method の値を式文で捨てることの警告
TYPMOD018 | TypeModeling | Error | 0 に当たる member のない閉じた enum の禁止(C# 16 の closed enum に対応)
TYPMOD019 | TypeModeling | Error | 名前付きの member に当たらない値の閉じた enum への変換の禁止(C# 16 の closed enum に対応)
TYPMOD020 | TypeModeling | Error | 名前付きの member に当たらない値を作る閉じた enum の演算の禁止(C# 16 の closed enum に対応)
TYPMOD021 | TypeModeling | Disabled | 閉じた型の case を挙げず、後から足す case を受け取る arm の禁止(診断の設定で有効にする)

### Removed Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
TYPMOD001 | TypeModeling | Warning | ClosedUnion、JsonPolymorphic、closed enum の variant を case pattern または when guard の is・constant・built-in equality/inequality で判別する switch statement の禁止。算術演算を含む式は対象外

## Release 0.4.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
TYPMOD022 | TypeModeling | Error | TypeModeling の診断を NoWarn、editorconfig、#pragma、SuppressMessage で弱める設定の禁止(NotConfigurable で、設定では下げられない)

## Release 0.5.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
TYPMOD023 | TypeModeling | Error | ValueObject の宣言の形の不適合の禁止(partial の sealed な record でない宣言、基底型、generator が出力する一つを除くコンストラクタ、Value の宣言、書き込める field と property と indexer による検証を経ない構築と書込の経路の禁止。別の generator の出力を含めて検査する)
TYPMOD024 | TypeModeling | Error | ValueObject の型を自身の宣言の外で new で構築する式の禁止(値オブジェクト自身の member の中の new と with の複製を許す)

## Release 0.6.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
TYPMOD025 | TypeModeling | Error | default 節が throw だけの switch 文で、閉じた型の扱わない値を残すことの禁止(C# の switch 式の CS8509 に対応)
TYPMOD026 | TypeModeling | Error | C# 15 より前の版での union の値への型の pattern の禁止(C# 15 で Value に当たる意味に変わる)
TYPMOD027 | TypeModeling | Warning | C# 15 より前の版での union への Value の property pattern の警告(Roslyn 5.12 が error にする)
TYPMOD028 | TypeModeling | Warning | null を取りうる case 型を持つ union の Value の照合で、null を扱わないことの警告(C# 15 の union の照合の CS8655 に対応)
TYPMOD029 | TypeModeling | Error | Never と値を持たない struct の値を null、default、cast、引数なしの構築で作ることの禁止
TYPMOD030 | TypeModeling | Warning | 閉じた型と union の case 型の書き込める field、property、indexer の警告(F# の record と union の case の不変に対応)
TYPMOD031 | TypeModeling | Warning | 閉じた型と union の case の record が参照で比べる member を持つことの警告(F# の record と union の構造の等価に対応)
TYPMOD032 | TypeModeling | Error | struct の値オブジェクトの、Parse を経ない default と引数なしの構築の禁止
TYPMOD033 | TypeModeling | Error | default 節の無い閉じた型の値の switch 文で、扱わない case を残すことの禁止(Rust の match の E0004 と F# の網羅に対応。一部の case だけを扱う意図は default 節で書く)
TYPMOD034 | TypeModeling | Error | 外の assembly で [NonExhaustive] を付けた閉じた class、閉じた enum、union 型の、残りの arm の無い照合の禁止(Rust の non_exhaustive の enum の外での照合に対応)
TYPMOD035 | TypeModeling | Error | 外の assembly で [NonExhaustive] を付けた class と struct の構築、with、Deconstruct による分解、派生の禁止(Rust の non_exhaustive の struct の外での構築に対応)
TYPMOD040 | TypeModeling | Error | 閉じた階層のどの型も実装しない interface への明示の変換の禁止(C# 15 の閉じた class の仕様の CS0030 に対応)
TYPMOD050 | TypeModeling | Error | 比較できない型引数を持つ Result と Option の順序の比較の禁止(F# の comparison の制約と Rust の Ord の境界に対応)
TYPMOD051 | TypeModeling | Error | 複数 field の値オブジェクトの、property の名前にならない Parse の引数の禁止(型の名前、生成する member、他の引数と同じ名前)
TYPMOD055 | TypeModeling | Error | [Comparable] の型の、順序を持たない member と宣言の順を持たない case の禁止
TYPMOD056 | TypeModeling | Error | 数でない基底値を持つ型と、[ValueObject] の無い型への [Quantity] の禁止(F# の単位が数の型にだけ付くことに対応)
TYPMOD057 | TypeModeling | Warning | [Equatable] の型が参照で比べる member を持つことの警告
TYPMOD059 | TypeModeling | Error | 閉じた型の中の、generator が sealed と基底型を補えない入れ子の partial の宣言の禁止(F# の union の型の中に並べる case に対応)
TYPMOD301 | TypeModeling | Info | C# 15 の union 宣言に書き換えられる [Union] の Case の宣言(code fix が union 宣言に書き換える)
TYPMOD302 | TypeModeling | Info | C# 15 の union の照合に書き換えられる union の Value への照合(code fix が .Value を外す)
TYPMOD303 | TypeModeling | Info | C# 15 の closed に書き換えられる [Closed] abstract の宣言(code fix が [Closed] と abstract を外して closed を付ける)
TYPMOD304 | TypeModeling | Error | 撤去した partial コンストラクタの union 宣言の形(code fix が partial void Case の宣言に書き換える)
TYPMOD305 | TypeModeling | Error | 撤去した [ValueObject<T>] の record の値オブジェクトの形(code fix が [ValueObject] の sealed partial class に書き換える)
TYPMOD306 | TypeModeling | Info | C# 15 の一つの入れ子の pattern に書き換えられる、層になった union の Value への照合(code fix が層を展開する)
TYPMOD307 | TypeModeling | Info | C# 15 の union 変換に書き換えられる interface の case からの new による構築(code fix が new を外す)
TYPMOD325 | TypeModeling | Info | C# 9 の record に書き換えられる [Equatable] の class(code fix が位置引数の sealed record に書き換え、生成した With の呼び出しを with 式にする)

## Release 0.7.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
TYPMOD308 | TypeModeling | Info | 値型の case を box する C# 15 の union 宣言に書き換えられる [Union] の宣言(code fix が書き換える)
