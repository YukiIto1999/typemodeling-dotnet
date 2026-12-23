# CONTRIBUTING

この文書の読み手は、このリポジトリを変更する開発者である。

## 開発環境

devenv が .NET SDK と検証入口を管理する。
作業前に、リポジトリの root で `devenv shell` を実行する。
初回の検証前と、依存の宣言または project を追加・変更した後は、`devenv shell -- dotnet restore TypeModeling.slnx` を実行する。
検証の入口は `--no-restore` で build するため、先に restore を完了させる。

## ブランチ

統合ブランチは `develop`、リリースブランチは `main` である。
変更は `develop` から枝を切り、作業後に `develop` へ戻す。
`main` へは直接コミットしない。

ブランチ名には、commit の型と同じ prefix を付ける。

| prefix      | 用途                         |
| ----------- | ---------------------------- |
| `feat/`     | 機能追加                     |
| `fix/`      | バグ修正                     |
| `refactor/` | 挙動を変えない構造改善       |
| `docs/`     | ドキュメント                 |
| `test/`     | テスト                       |
| `style/`    | 挙動に影響しない表記の統一   |
| `chore/`    | 雑務・依存更新・リリース準備 |
| `ci/`       | CI 設定                      |
| `build/`    | build と検証の入口の設定     |

## コミット

commit の件名は `型: 要約` の一行で書き、型はブランチの prefix に揃え、本文は付けない。
要約の書き方は、[README](./README.ja.md#アーキテクチャの標準) が宣言する architecture-standard の `means/git.md` の「コミットの件名には、変更の対象と、そこで成り立つ結果を書く」と `principles/documentation/sentence-endings.md` に従う。
一つのコミットには一つの関心だけを含め、無関係な変更は分ける。
`Co-authored-by` のような自動生成の痕跡は残さず、`commit-msg` フックがそれを拒否する。

## マージ

フックはマージコミットにも一行の `型: 要約` を求めるので、`develop` へは `--no-ff` でマージし、マージコミットを `chore: <作業名>の枝の統合` と書く。
`main` へは、リリースのときだけ `develop` を `--no-ff` でマージし、マージコミットを `chore: X.Y.Z のリリースを準備する枝の統合` と書く(手順は「リリース」)。
作業ブランチは、マージした後に削除する。

## 検証

検証は、作業中の確認、受入、分析に分ける。
どの入口もリポジトリの root で `devenv shell <入口>` として実行し、入口の定義は `verification.nix` にある。
検証の入口を起動する hook は無い。
変更した C# file は、`devenv shell -- csharpier format <files>` で整形する。
`<files>` には今回変更した file の path を渡し、無関係な file の整形を混ぜない。
formatter は `devenv.lock` が固定する Nixpkgs から供給し、個人の global install を前提にしない。
`verify` は `csharpier check .` で全ての C# file の書式を確かめる。
対象の外は `.gitignore` と `.csharpierignore` で、`.csharpierignore` には行と位置が期待値になる入力だけを理由とともに挙げる。
`--ignore-path` は `.csharpierignore` の読み込みを置き換えるので使わない。

| 入口                                                   | 目的         | 実行する時点                                             |
| ------------------------------------------------------ | ------------ | -------------------------------------------------------- |
| `verify`                                               | 作業中の確認 | 触れた性質が build と in-process のテストに収まるとき    |
| `verify-push`                                          | 受入         | 送る候補(`develop` への統合、リリース)に一度             |
| `scan-dependencies [commit \| --latest-release]`       | 受入         | 依存を変えた候補(`verify-push` が走らせる)とリリースの前 |
| `check-contract-changes [--first-release] [次の版]`    | 受入         | リリースの前                                             |
| `check-floor [--update-locks]`                         | 受入         | 送る候補に一度(`verify-push` が走らせる)                 |
| `mutation-changed-lines`                               | 分析         | 作業の終わりに一度                                       |
| `coverage`                                             | 分析         | テストを足す箇所を探すとき                               |
| `mutation-full <問い>`                                 | 分析         | 全量で答える問いがあるときだけ                           |

各入口の中身(走らせる build とテスト、照合の相手、取得の上限、一走行の上限)の正本は `verification.nix` で、この表は目的と時点だけを持つ。
入口の中身を変えたときは `verification.nix` の定義とその注釈を直し、この表に中身を写さない。
mutation の対象の project とそれを検査するテスト project の対の正本は、`verification.nix` の `mutationPairs` である。
`verify-push` は、TypeModeling.Testing の振る舞いのテストと、構造の静的検査(自リポジトリへの検査の適用)と、ArchUnitNET の layer の規則を別の区分で走らせる。
layer の project が参照してよいリポジトリの assembly は、`tests/TypeModeling.Architecture.Tests/Layers.cs` が宣言する。
`src` か `specification` に project を足すか参照を変えるときは、この宣言を同じ変更で直す。
`scan-dependencies` は OSV の NuGet のデータベースの大きさと再試行の回数に上限を持ち、上限を超えたら照合せずに失敗する。
`scan-dependencies --latest-release` は、`origin` が公開した最新のリリースの lock file を照合する。
`check-contract-changes` は、`origin` が公開したリリースタグを比較元にし、`origin` を読めないか公開した版が無ければ失敗する。
初回の公開だけは `--first-release` で比較元なしの照合を許し、公開した版があるときの `--first-release` は失敗する。
`check-floor` は床のコンパイラに差し替えた build の依存を `floor-locks/` の lock file と照合し、食い違えば失敗する。
`TypeModeling` の TFM の組は SDK の版で変わるので、`check-floor` は SDK 10 と SDK 9 での restore の依存も `sdk-locks/` の lock file と照合する。
依存か床のコンパイラの版を変えたときは `check-floor --update-locks` で `floor-locks/` と `sdk-locks/` を書き直し、同じ commit に含める。

受入は `verify-push` が決める。
受入は送る内容と同じ状態で走らせ、同じ内容で繰り返さない。
`verify-push` は、index・作業ツリー・未追跡 file(無視した file は数えない)が送る候補(HEAD の commit)と同じときだけ走り、その木の devenv で候補自身の受入の定義を走らせる。
開発機では `heavy-run accept` が受入を自分の scope(メモリの上限つき)に置き、作業木の兄弟の一時の worktree に取り出して走らせ、同じ内容の合格を再利用する。
`verify-push` は自分で `heavy-run` を呼ぶので、外から `heavy-run` で包まない。
`heavy-run` の無い環境では、その作業木で走らせる。
受入の本体は、開始時と終了時に受入の木に差分が無く、HEAD の tree が `verify-push` が受け入れた候補の tree と同じことを確かめ、外れたら受入を不成立にする。
`scan-dependencies` は版を固定しない OSV のデータベースを読むので、`verify-push` は合格を再利用する受入の外で毎回走らせる。
commit は、その単位が触れた性質の検査が通った内容で作り、commit ごとに `verify-push` を待たない。
公開 API の追加と削除は、PublicApiAnalyzers が `src/<project>/PublicAPI.Unshipped.txt` に記録を求め、レビューで人が判断する。
意図した公開 API の破壊は、`check-contract-changes --accept-breaking` が書き出す `src/<project>/CompatibilitySuppressions.<TFM>.xml` を同じ変更に含める。
抑制は比べた版の名前を持つので、次のリリースの後は不要な抑制として照合が落ち、消すことになる。
診断を出す条件の変更は記録に現れないので、リリースの前に人が判断して版の上げ方を決める。
依存の既知脆弱性は `scan-dependencies` だけで判定し、NuGet の audit は使わない。
package を足すか版を変えたときは、`dotnet restore` が書き換えた `packages.lock.json` を同じ commit に含める。
受入は `--locked-mode` で restore し、食い違う lock file を受け入れない。
配布中の版に後から公開された既知脆弱性は、GitHub Actions の定時の workflow(`.github/workflows/osv-scheduled.yml`、毎週月曜)が見つける。
workflow は devenv で `scan-dependencies --latest-release` を走らせ、受入と同じ入口で照合する。
lock file を commit していない版(0.5.0 より前)は、依存を解決し直さずに照合を失敗にする。
この照合は変更を止めず、検出は修正の版のリリースで返す。
各入口は一走行の上限を入口のコマンドに持つ。
上限は終わらない走行と資源の占有を止めるためだけの値で、上限で取り消された走行は合格として扱わない。
上限に届いた走行は、所要が延びた原因(build の固定費、同じ内容の重複、資源の競合)を道具の出力で確かめて直し、上限の延長で済ませない。

テストの置き場(`tests/`)の外にある判定器(analyzer の規則と severity の設定、禁止 API の一覧、自リポジトリの solution に届かない project の検出を適用する `Directory.Solution.targets`、検証の入口の定義、公開 API の記録 `PublicAPI.*.txt` と `CompatibilitySuppressions`、診断の出荷の記録 `AnalyzerReleases.*.md`)は、root の `.gitattributes` に `judge` 属性で宣言する。
変えた判定器は、統合先との分岐点 `$base` の版の宣言で `git --attr-source="$base" diff --name-status "$base" -- ':(attr:judge)'` から挙げ、`tests/` と `.gitattributes` の変更と合わせて、期待値の出所を添えて報告する。
配布する検査(`TypeModeling.Analysis.props`、`TypeModeling.Solution.targets`)と、build の設定と判定器の設定が同じ file にある `Directory.Build.props` は宣言しない。
これらを変えたときは、その差分を判定器の変更として挙げ、出所を添えて報告する。

分析は受入と別の走行で、受入より低い優先度で走らせる。
入口は、開発機では mutation を `heavy-run analysis` の scope(空いた CPU だけを使う枠)で起動し、`heavy-run` の無い環境では `nice -n 19` で起動する。
分析の未完了と結果で commit、push、merge、release を止めない。
比較の基点は、upstream を持つ枝では upstream との分岐点とし、持たない枝では `origin/develop` との分岐点とする。
基点や差分を取れない実行は、失敗とする。
mutation testing には、`devenv.yaml` で release タグの commit に固定して build した [mutation-dotnet](https://github.com/YukiIto1999/mutation-dotnet) を使う。
変更した行の mutation は、mutation-dotnet の `--changed-lines` で変更した行に重なる mutant だけを生成し、その未検出を `changed-lines` command が報告の生存と未被覆の合計で数える。
その結果は完了の報告の前に読み、変更が持ち込んだ未検出を file あたり数件に絞って原因を確かめる。
`--changed-lines` が変更した行の外に残した影響(テスト、build の入力、参照する project、削除、変えていない呼び出し元)は、mutation-dotnet が報告に未分析として記録し、入口はそれを `.mutation-output/changed-lines/unanalyzed` に書いて状態 3 で終わる。
mutation-dotnet の `run` が判定の無い mutant を残して終わる(終了状態 3、`run.state` が `unjudged`)と、入口は報告を判定した後、未検出が無ければ状態 4 で終わる。
`run` が `SIGHUP`、`SIGINT`、`SIGTERM` で中断した(終了状態 129、130、143)ときは、入口は部分の報告を判定せず、その状態で終わる。
カバレッジは coverlet.MTP で行と分岐を数え、`coverage` が `.coverage-output/` にテストの assembly ごとの Cobertura と、未実行の行と一部の側だけ実行した分岐の一覧 `uncovered` を書く。
一覧はテストを足す箇所の手がかりで、割合を承認の条件にしない。
全量の mutation は、作業ツリーに差分の無い commit で、答える問いを引数に渡して `devenv shell mutation-full '<問い>'` で起動し、作業ツリーに差分があれば走らせない。
問い、commit、報告、mutation-dotnet の終了状態(`runner-exit`)、集計を含む入口全体の終了状態(`exit`)は `.mutation-output/full/` に残す。
前回の全量から増えた未検出は、commit と再現の手順、項目ごとの鍵(file・演算子・置換・元の行の内容)を付けて `work/backlog/mutation.md` に追記する。
後で同じ箇所を変える変更の完了の報告には、その差分に重なる未検出だけを出す。
分析の生存・未被覆・未分類・未実行や score は、commit、push、merge、release の承認条件にしない。
元の report と終了状態を保持し、未検出を製品の欠陥、test の不足、等価変異、許容する差分、別の property の責任範囲、runner の失敗に分類する。
修正した振る舞いを検証するために再実行し、未検出をゼロにするだけの再実行は行わない。

analyzer のテストは、実行環境の framework assembly の metadata 参照を同一 process 内で再利用する。
compilation と generator driver は検査ごとに作り、mutant の process 隔離と 2 worker の上限は維持する。

S3776 の既存違反を `SuppressMessage` で抑止する場合は、Justification に違反の複雑度と、15 以下へ分割した時点で抑止を外すことを書く。
新しい違反には抑止を加えず、15 以下へ分割する。

マージの前に、統合する内容で `verify-push` を一度通す。

## 文書

公開する文書は、README(英語)、README.ja(日本語)、CHANGELOG(英語)、CONTRIBUTING、LICENSE である。
README は英語版を正本とし、日本語版を同じ変更で正本に合わせる。
日本語の文書は、architecture-standard の `principles/documentation/sentence-endings.md` に従い、段落と箇条書きを句点で終わる完結した文で書き、一つの文を一行に置く。
継続する読み手のための文書は `docs/` に置いて Git で追跡し、計画、調査、実験、下書き、mutation の backlog は Git の追跡対象から除外した `work/` に置く。
設計判断の理由は、`work/` だけに残さず、コード、テスト、commit、実装コメントから辿れるようにする。

## リリース

1. `develop` の該当コミットが `verify-push` を通したことを確かめ、そのコミットで通していなければ通す。
   既存の mutation 分析に未解決の製品の欠陥がある場合は修正し、分析の未実行や未検出数を release の承認条件にしない。
   続けて `devenv shell -- scan-dependencies` で、lock file を変えていなくても公開後に増えた既知脆弱性を照合する。
   `devenv shell -- check-contract-changes X.Y.Z` で、前回のリリースタグとの公開の契約と版の上げ方を照合する。
2. 未出荷の記録を該当バージョンの出荷へ移す。
   `CHANGELOG.md` の Unreleased の内容を、セマンティックバージョニングに従う該当バージョンの節へ移し、空の Unreleased の節を残す。
   `src/<project>/PublicAPI.Unshipped.txt` の行は `PublicAPI.Shipped.txt` へ移し、`*REMOVED*` の行は Shipped から対応する行を消す。
   `AnalyzerReleases.Unshipped.md` の表は `AnalyzerReleases.Shipped.md` の `## Release X.Y.Z` の節へ移す。
   仕様の catalog の `Lifecycle.Unshipped` は `Lifecycle.Shipped("X.Y.Z")` にする。
3. `chore/vX.Y.Z` の枝で `chore: X.Y.Z のリリース準備` をコミットし、`develop` へ `--no-ff` でマージする。
4. `main` で `git merge --no-ff develop` を実行し、マージコミットを `chore: X.Y.Z のリリースを準備する枝の統合` と書く。
   `main` の first parent をたどると、リリースのマージコミットだけが並ぶ。
5. そのマージコミットに `git tag -a vX.Y.Z -m X.Y.Z` で注釈タグを付け、`main` とタグを push する。
   `git show -s v0.5.1` は、注釈タグ `0.5.1` が `main` のマージコミット `chore: 0.5.1 のリリースを準備する枝の統合` を指すことを示す。

registry へは配布せず、利用側は checkout したリポジトリのリリースタグを参照する。

### 公開した版

公開したタグ `vX.Y.Z` は消さず、別のコミットへ付け直さず、同じ名前で中身を変えない。
利用側はタグの名前で中身を固定しているので、直すときは patch 版(1.0 未満で破壊を含むなら minor 版)を新しいタグで出す。

公開した版の取り下げは、タグを push する所有者(YukiIto1999)が判断して行う。
Security タブで受けた脆弱性の報告、定時の OSV の照合の検出、issue で知った欠陥は、受けた人が所有者へ渡し、所有者が次のどれに当たるかを決める。

- 所有者でない者が中身を作った版(タグかコミットの改ざん)は侵害であり、修正版を待たずに直ちに取り下げる。
- 重大な欠陥か脆弱性(生成コードの誤り、診断の漏れで不正な値が型の検査を通る、利用側の build の資格情報か file に届く欠陥)は、修正版が出るまでに新しく取り込む利用側へ広がる害が、取り下げで新しい取り込みが止まる害より大きいときに取り下げる。
- それ以外の欠陥は取り下げず、次の patch 版で直し、CHANGELOG の Fixed(脆弱性は Security)に影響する版と直し方を書く。

取り下げは、タグを残したまま、README(英日)の取り込みの節に取り下げた版、理由、代わりの版を書いて `main` へ出すことで行う。
脆弱性と侵害は GitHub のセキュリティアドバイザリでも知らせ、修正した patch 版を同じアドバイザリに書く。
