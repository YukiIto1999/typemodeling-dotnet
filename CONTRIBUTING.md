# CONTRIBUTING

この文書の読み手は、このリポジトリを変更する開発者である。

## 開発環境

devenv が .NET SDK、CSharpier、osv-scanner と検証の入口を管理する。
作業前に、リポジトリの root で `devenv shell` を実行する。
direnv を使うなら、初回に `direnv allow` を実行すると、root へ移るだけで同じ環境になる。
初回の検証前と、依存の宣言かプロジェクトを足すか変えた後は、`devenv shell -- dotnet restore TypeModeling.slnx` を実行する。
検証の入口は `--no-restore` でビルドするので、先に restore を済ませる。

## 構成

| path | 内容 |
| --- | --- |
| `src/TypeModeling/` | 利用側のコードが実行時に使う型と属性 |
| `src/TypeModeling.Analyzers/` | 診断、source generator、コンパイラの警告の抑止 |
| `src/TypeModeling.CodeFixes/` | code fix。Roslyn の Workspaces を参照するので、コンパイラが読む analyzer と別の assembly にする |
| `src/TypeModeling.Testing/` | 利用側のテストのプロジェクトが使う検査 |
| `src/TypeModeling.Testing.Host/` | `TypeModeling.Testing` のうち、環境変数を読んで `git` と `dotnet` を探す部分 |
| `specification/` | 提供する能力の仕様の正本と、参照する文書の節の一覧を取り直す `refresh-references.cs`。テストが読み、出荷しない |
| `tests/TypeModeling.Specification.Tests/` | 仕様の完全性と、README と CHANGELOG の記述の照合 |
| `tests/TypeModeling.Tests/`、`tests/TypeModeling.Tests.NetStandard20/` | 実行時の型の振る舞い。後者は同じテストを `netstandard2.0` のビルドに対して走らせる |
| `tests/TypeModeling.Analyzers.Tests/` | 診断、source generator、code fix |
| `tests/TypeModeling.Corpus.Tests/` | 同じ事例を Roslyn 4.14、5.0、5.12 で走らせる照合 |
| `tests/TypeModeling.Testing.Tests/` | `TypeModeling.Testing` の振る舞いと、このリポジトリ自身の構造の静的検査 |
| `tests/TypeModeling.Architecture.Tests/` | 層の参照の向きと公開の範囲の規則 |
| `tests/TypeModeling.Analysis.Tests/` | 利用側を模したリポジトリのビルド |
| `tests/TypeModeling.TestNames/` | テストのメソッドの名前への診断を抑止する、テストのプロジェクト用の analyzer |
| `floor-locks/`、`sdk-locks/` | `check-floor` が依存を照合する lock file |

層のプロジェクトが参照してよいリポジトリの assembly は、`tests/TypeModeling.Architecture.Tests/Layers.cs` が宣言する。
`src` か `specification` にプロジェクトを足すか参照を変えるときは、この宣言を同じ変更で直す。

## 検証

検証の入口は [`verification.nix`](./verification.nix) に定義し、リポジトリの root で `devenv shell -- <入口>` として実行する。

| 入口 | 目的 | 実行する時点 |
| --- | --- | --- |
| `verify` | 作業中の確認 | 変更した内容をビルドとプロセス内のテストで確かめるとき |
| `verify-push` | 受入 | `develop` へ統合する候補とリリースする候補に一度 |
| `scan-dependencies [commit]` | 既知の脆弱性の照合 | 依存を変えたとき（`verify-push` が走らせる）とリリースの前 |
| `check-floor [--update-locks]` | 下限のコンパイラでのビルドの確認 | 送る候補に一度（`verify-push` が走らせる）と、下限に関わる変更の作業中 |
| `check-contract-changes [--first-release] [次の版]` | 公開の契約の照合 | リリースの前 |
| `mutation-changed-lines` | 分析 | 作業の終わりに一度 |
| `coverage` | 分析 | テストを足す箇所を探すとき |
| `mutation-full <問い>` | 分析 | 全量で答える問いがあるときだけ |

各入口の中身（走らせるビルドとテスト、照合の相手、取得の上限、一走行の上限）の正本は `verification.nix` で、この表は目的と時点だけを持つ。
入口の中身を変えたときは、`verification.nix` の定義とその注釈を直し、この表に中身を写さない。
検証の入口を起動する hook は無い。

各入口は、一走行の上限を入口のコマンドに持つ。
上限は、終わらない走行と資源の占有を止めるためだけの値で、上限で取り消された走行は合格として扱わない。
上限に届いた走行は、所要が延びた原因（ビルドの固定費、同じ内容の重複、資源の競合）を道具の出力で確かめて直し、上限の延長で済ませない。

変更した C# のファイルは、`devenv shell -- csharpier format <ファイル>` で整形する。
`<ファイル>` には今回変更したファイルの path を渡し、無関係なファイルの整形を混ぜない。
CSharpier は `devenv.lock` が固定する Nixpkgs から供給し、個人のグローバルなインストールを前提にしない。
`verify` は、`csharpier check .` で全ての C# のファイルの書式を確かめる。
対象の外は `.gitignore` と `.csharpierignore` で、`.csharpierignore` には行と位置が期待値になる入力だけを理由とともに挙げる。
`--ignore-path` は `.csharpierignore` の読み込みを置き換えるので使わない。

S3776 の既存の違反を `SuppressMessage` で抑止するときは、Justification に違反の複雑度と、15 以下へ分割した時点で抑止を外すことを書く。
新しい違反には抑止を加えず、15 以下へ分割する。

analyzer のテストは、実行環境の framework assembly の metadata 参照を同じプロセスの中で再利用する。
compilation と generator driver は検査ごとに作り、変異のプロセスの隔離と 2 worker の上限は維持する。

### 受入

受入は `verify-push` が決める。
受入はコミット済みの内容に対して走らせ、未コミットの変更か未追跡のファイル（無視したファイルは数えない）があれば失敗する。
一つの検査が落ちても残りを走らせ、落ちた検査と、使う成果物が無くて走らせなかった検査を最後にまとめて出す。
同じ内容に対して繰り返さない。
コミットは、その単位が触れた性質の検査が通った内容で作り、コミットごとに `verify-push` を待たない。

`verify-push` は、送る候補（`HEAD` のコミット）の木の devenv で、候補自身の受入の定義を走らせる。
開発機では `heavy-run accept` が受入を自分の scope（メモリの上限つき）に置き、作業木の兄弟の一時のクローンに取り出して走らせ、同じ内容の合格を再利用する。
`verify-push` は自分で `heavy-run` を呼ぶので、外から `heavy-run` で包まない。
`heavy-run` の無い環境では、その作業木で走らせる。
受入の本体は、開始時と終了時に、受入の木に差分が無く、`HEAD` の tree が `verify-push` の受け入れた候補の tree と同じことを確かめ、外れたら受入を不成立にする。
依存を変えた候補では `scan-dependencies` も走らせ、版を固定しない OSV のデータベースを読むので、合格を再利用する受入の外で毎回照合する。
`TypeModeling.Testing` の振る舞いのテスト、構造の静的検査（このリポジトリ自身への検査の適用）、ArchUnitNET の層の規則は、別の区分で走らせる。

### 依存

依存の既知の脆弱性は、lock file を OSV と照合する `scan-dependencies` だけで判定し、NuGet の audit は使わない。
依存を変えたときは、`dotnet restore` が書き換えた `packages.lock.json` を同じコミットに含める。
受入は `--locked-mode` で restore し、食い違う lock file を受け入れない。
`scan-dependencies` は、OSV の NuGet のデータベースの大きさと再試行の回数に上限を持ち、上限を超えたら照合せずに失敗する。
lock file をコミットしていない版（0.5.0 より前）の木は、依存を解決し直さずに照合を失敗にする。

`check-floor` は、下限のコンパイラ（`netstandard2.0` は Roslyn 4.14、`net10.0` は Roslyn 5.0）に差し替えたビルドの依存を `floor-locks/` の lock file と照合し、食い違えば失敗する。
`TypeModeling` の TFM の組は SDK の版で変わるので、SDK 10 と SDK 9 での restore の依存も `sdk-locks/` の lock file と照合する。
依存か下限のコンパイラの版を変えたときは、`check-floor --update-locks` で `floor-locks/` と `sdk-locks/` を書き直し、同じコミットに含める。

リリースした版に後から見つかった脆弱性は、毎週の workflow（`.github/workflows/osv-scheduled.yml`）が最新のリリースタグを照合して見つけ、修正した版のリリースで直す。
公開リポジトリの定時の workflow は、60 日間リポジトリに活動が無いと GitHub が止める。
止まったかどうかは `gh workflow list --all` で確かめ、`gh workflow enable osv-scheduled.yml` で再開する。

### 公開の契約

公開 API の追加と削除は、PublicApiAnalyzers が `src/<プロジェクト>/PublicAPI.Unshipped.txt` に記録を求め、レビューで人が判断する。
`check-contract-changes` は、`origin` が公開したリリースタグを比較元にし、`origin` を読めないか公開した版が無ければ失敗する。
初回の公開だけは `--first-release` で比較元なしの照合を許し、公開した版があるときの `--first-release` は失敗する。
意図した公開 API の破壊は、`check-contract-changes --accept-breaking` が書き出す `src/<プロジェクト>/CompatibilitySuppressions.<TFM>.xml` を同じ変更に含める。
抑制は比べた版の名前を持つので、次のリリースの後は不要な抑制として照合が落ち、消すことになる。
診断を出す条件の変更は記録に現れないので、リリースの前に人が判断して版の上げ方を決める。

### 分析

分析は受入と別の走行で、受入より低い優先度で走らせる。
どの分析も、開発機では `heavy-run analysis` の scope（空いた CPU だけを使う枠）で、`heavy-run` の無い環境では `nice -n 19` で起動する。
分析の未完了と、生存、未被覆、未分類、未実行、score は、コミット、プッシュ、統合、リリースの承認の条件にしない。
既存の分析に未解決の製品の欠陥があるときは、リリースの前に直す。

変異の分析には、`devenv.yaml` でリリースタグのコミットに固定してビルドした [mutation-dotnet](https://github.com/YukiIto1999/mutation-dotnet) を使う。
変異の対象のプロジェクトと、それを検査するテストのプロジェクトの対の正本は、`verification.nix` の `mutationPairs` である。
元の報告と終了状態を保持し、未検出を、製品の欠陥、テストの不足、等価な変異、許容する差分、別の性質の責任範囲、runner の失敗に分類する。
修正した振る舞いを検証するために再実行し、未検出をゼロにするだけの再実行は行わない。

`mutation-changed-lines` の比較の基点は、upstream を持つ枝では upstream との分岐点とし、持たない枝では `origin/develop` との分岐点とする。
基点か差分を取れない実行は、失敗とする。
mutation-dotnet の `--changed-lines` で変更した行に重なる変異だけを生成し、その未検出を `changed-lines` コマンドが報告の生存と未被覆の合計で数える。
結果は完了の報告の前に読み、変更が持ち込んだ未検出をファイルあたり数件に絞って原因を確かめる。
変更した行の外に残した影響（テスト、ビルドの入力、参照するプロジェクト、削除、変えていない呼び出し元）は、mutation-dotnet が報告に未分析として記録し、入口はそれを `.mutation-output/changed-lines/unanalyzed` に書いて状態 3 で終わる。
mutation-dotnet の `run` が判定の無い変異を残して終わる（終了状態 3、`run.state` が `unjudged`）と、入口は報告を判定した後、未検出が無ければ状態 4 で終わる。
`run` が `SIGHUP`、`SIGINT`、`SIGTERM` で中断した（終了状態 129、130、143）ときは、入口は部分の報告を判定せず、その状態で終わる。

`coverage` は、coverlet.MTP で行と分岐を数え、テストの assembly ごとの Cobertura と、未実行の行と一部の側だけ実行した分岐の一覧 `uncovered` を `.coverage-output/` に書く。
一覧はテストを足す箇所の手がかりで、割合を承認の条件にしない。

全量の変異は、作業ツリーに差分の無いコミットで、答える問いを引数に渡して `devenv shell -- mutation-full '<問い>'` で起動し、作業ツリーに差分があれば走らせない。
問い、コミット、報告、mutation-dotnet の終了状態（`runner-exit`）、集計を含む入口全体の終了状態（`exit`）は `.mutation-output/full/` に残す。
前回の全量から増えた未検出は、コミットと再現の手順、項目ごとの鍵（ファイル・演算子・置換・元の行の内容）を付けて `work/backlog/mutation.md` に追記する。
後で同じ箇所を変える変更の完了の報告には、その差分に重なる未検出だけを出す。

### 判定器の変更

テストの置き場（`tests/`）の外にある判定器は、root の `.gitattributes` に `judge` 属性で宣言する。
宣言するのは、analyzer の規則と重大度の設定、禁止した API の名簿、自リポジトリの solution に届かないプロジェクトの検出を適用する `Directory.Solution.targets`、検証の入口の定義、能力の仕様、公開 API の記録（`PublicAPI.*.txt` と `CompatibilitySuppressions`）、診断の出荷の記録（`AnalyzerReleases.*.md`）である。
変えた判定器は、統合先との分岐点 `$base` の版の宣言で `git --attr-source="$base" diff --name-status "$base" -- ':(attr:judge)'` から挙げ、`tests/` と `.gitattributes` の変更と合わせて、期待値の出所を添えて報告する。
配布する検査（`TypeModeling.Analysis.props`、`TypeModeling.Solution.targets`）と、ビルドの設定と判定器の設定が同じファイルにある `Directory.Build.props` は宣言しない。
これらを変えたときは、その差分を判定器の変更として挙げ、出所を添えて報告する。

## ブランチ

統合ブランチは `develop`、リリースブランチは `main` である。
変更は `develop` から枝を切り、作業後に `develop` へ戻す。
`main` へは直接コミットしない。

ブランチ名には、コミットの型と同じ prefix を付ける。

| prefix | 用途 |
| --- | --- |
| `feat/` | 機能追加 |
| `fix/` | バグ修正 |
| `refactor/` | 挙動を変えない構造改善 |
| `docs/` | ドキュメント |
| `test/` | テスト |
| `style/` | 挙動に影響しない表記の統一 |
| `chore/` | 雑務・依存更新・リリース準備 |
| `build/` | ビルドと検証の構成 |
| `ci/` | CI 設定 |

## コミット

コミットの件名は `型: 要約` の一行で書き、型はブランチの prefix に揃え、本文は付けない。
要約の書き方は、[README](./README.ja.md#アーキテクチャの標準) が宣言する architecture-standard の `means/git.md` の「コミットの件名には、変更の対象と、そこで成り立つ結果を書く」と `principles/documentation/sentence-endings.md` に従う。
一つのコミットには一つの関心だけを含め、無関係な変更は分ける。
`Co-authored-by` のような自動生成の痕跡は残さない。

## マージ

`develop` へは `--no-ff` でマージし、マージコミットの件名も一行で `chore: <作業名>の枝の統合` と書く。
作業ブランチは、マージした後に削除する。

## 文書

公開する文書は、README（英語）、README.ja（日本語）、CHANGELOG（英語）、CONTRIBUTING、SECURITY、LICENSE である。
README は英語版を正本とし、日本語版を同じ変更で正本に合わせる。
日本語の文書は、architecture-standard の `principles/documentation/sentence-endings.md` に従い、段落と箇条書きを句点で終わる完結した文で書き、一つの文を一行に置く。
継続する読み手のための文書は `docs/` に置いて Git で追跡し、計画、調査、実験、下書き、変異の未検出の一覧（`work/backlog/mutation.md`）は Git の追跡対象から除外した `work/` に置く。
設計判断の理由は、`work/` だけに残さず、コード、テスト、コミット、実装コメントから辿れるようにする。

## リリース

1. `develop` から切った `chore/vX.Y.Z` の枝で、`CHANGELOG.md` の Unreleased の内容を、セマンティックバージョニングに従う該当バージョンの節へ移し、空の Unreleased の節を残す。
   版の上げ方は、先に `devenv shell -- check-contract-changes X.Y.Z` で、前回のリリースタグとの公開の契約の差に照らす。
   `src/<プロジェクト>/PublicAPI.Unshipped.txt` の行は `PublicAPI.Shipped.txt` へ移し、`*REMOVED*` の行は Shipped から対応する行を消す。
   `AnalyzerReleases.Unshipped.md` の表は、`AnalyzerReleases.Shipped.md` の `## Release X.Y.Z` の節へ移す。
   仕様の catalog の `Lifecycle.Unshipped` は `Lifecycle.Shipped("X.Y.Z")` にする。
2. `chore: X.Y.Z のリリース準備` でコミットし、`develop` へマージする。
3. マージしたコミットで `devenv shell -- verify-push` を実行し、通ることを確かめる。
   続けて `devenv shell -- scan-dependencies` で、lock file を変えていなくても、公開後に増えた既知の脆弱性を照合する。
4. `main` をそのコミットへ fast-forward で進め、`git tag -a vX.Y.Z -m X.Y.Z` で注釈タグを付け、`main`、`develop`、タグをプッシュする。

パッケージレジストリへは配布せず、利用側はチェックアウトしたリポジトリのリリースタグを参照する。

### 公開した版

公開したタグは消さず、別のコミットへ付け直さない。
利用側はタグの名前で中身を固定しているので、直すときは新しい版を新しいタグで出す。

公開した版の取り下げは、タグをプッシュする所有者（YukiIto1999）が判断する。
所有者でない者が中身を作った版は、修正版を待たずに直ちに取り下げる。
重大な欠陥か脆弱性のある版は、修正版が出るまで使わせ続ける害のほうが大きいときに取り下げる。
このライブラリの重大な欠陥は、生成コードの誤り、不正な値が型の検査を通る診断の漏れ、利用側のビルドの資格情報かファイルに届く欠陥である。
それ以外の欠陥は取り下げず、次の版で直して CHANGELOG に書く。

取り下げるときは、タグを残したまま、README（英日）の導入の節に、取り下げた版、理由、代わりの版を書いて `main` へ出す。
脆弱性と侵害は、GitHub のセキュリティアドバイザリでも知らせる。
