{ pkgs, ... }:

let
  # 変異対象の project と、それを検査するテスト project の対。一行一対
  mutationPairs = ''
    src/TypeModeling/TypeModeling.csproj tests/TypeModeling.Tests/TypeModeling.Tests.csproj
    src/TypeModeling.Analyzers/TypeModeling.Analyzers.csproj tests/TypeModeling.Analyzers.Tests/TypeModeling.Analyzers.Tests.csproj
    src/TypeModeling.CodeFixes/TypeModeling.CodeFixes.csproj tests/TypeModeling.Analyzers.Tests/TypeModeling.Analyzers.Tests.csproj
    src/TypeModeling.Testing/TypeModeling.Testing.csproj tests/TypeModeling.Testing.Tests/TypeModeling.Testing.Tests.csproj
    src/TypeModeling.Testing.Host/TypeModeling.Testing.Host.csproj tests/TypeModeling.Testing.Tests/TypeModeling.Testing.Tests.csproj
  '';
  # mutation の worker 数。既定の論理 core の半分では、作業機で並行する検証と合わせてメモリが逼迫する
  mutationConcurrency = "2";
  # mutation でテストを走らせる target framework。TypeModeling.Tests は net10.0 と net11.0 を build するので、LTS の net10.0 の一つに決める
  mutationFramework = "net10.0";
  # 原文の再生が写さずに省く、版管理の外の置き場(.gitignore の全て)。宣言の無い無視対象があると再生は断り、変異を判定しない。
  # 試験は版管理の外を読まない(repo を辿る閉包の検査は追跡する file だけを読む)ので、全てを宣言できる
  mutationOmittedIgnored = ".devenv,.direnv,.mutation-output,work,**/bin,**/obj,**/.vscode,**/.claude,**/.mcp.json,**/CLAUDE.md";

  # 一走行の上限(秒)。終わらない走行と資源の占有を止めるためだけに置き、超えた走行は取り消して合格にしない。
  # 2026-12-05 の 12 論理 core の WSL2 の作業機で、verify は 26 秒、verify-push は 403 秒
  # (うち TypeModeling.Analysis.Tests が 362 秒)、TypeModeling.Testing.Tests の全件は 55 秒で完走した
  # 変更した行の mutation は 2026-11-06 に二つの対で 701 秒で完走した。全量の mutation は完走の実測が無い
  # timeout は command を自分の process group で走らせ、端末の中断はその group に届かないので、受けた中断を渡す。
  # 起動の前に trap を置き、起動の途中で受けた中断も、起動の直後に渡す
  runLimited = pkgs.writeShellScript "run-limited" ''
    seconds=$1
    shift
    pid=
    interrupted=0
    trap 'interrupted=1; [ -z "$pid" ] || kill -TERM "$pid" 2>/dev/null' INT TERM HUP
    ${pkgs.coreutils}/bin/timeout --kill-after=30 "$seconds" "$@" &
    pid=$!
    if [ "$interrupted" = 1 ]; then
      kill -TERM "$pid" 2>/dev/null
    fi
    status=0
    wait "$pid" || status=$?
    if [ "$interrupted" = 1 ]; then
      wait "$pid" 2>/dev/null
      exit 130
    fi
    exit "$status"
  '';
  limit = seconds: "${runLimited} ${toString seconds}";
  # 分析は受入と作業中の確認に譲る。開発機では heavy-run analysis の scope(空いた CPU だけを使う slice)に置き、
  # heavy-run の無い環境では nice で優先度を下げる。scope の時間の上限は、limit の取り消しが先に効くよう limit より長くする
  analysisRun = pkgs.writeShellScript "analysis-run" ''
    seconds=$1
    shift
    if command -v heavy-run >/dev/null; then
      exec heavy-run analysis --runtime "$seconds" -- "$@"
    fi
    exec ${pkgs.coreutils}/bin/nice -n 19 "$@"
  '';
  analysis = seconds: "${limit seconds} ${analysisRun} ${toString (seconds + 60)}";
  # 受入の scope のメモリの上限(GB)。heavy-run accept の MemoryMax。
  # 2026-12-23 の verify-push(node の再利用と compiler server を止めた受入)の scope のメモリの山 1800 MiB に 1.5 倍の余裕を見て切り上げた。
  # 受入の中身を変えたら、verify-push が最後に書く山から同じ計算で見直す
  acceptMemory = "3";

  # TypeModeling.Testing.Tests のうち、repository の構成(project の棚卸し、閉じた階層、layer の参照の向き)を検査する構造の静的検査の class。
  # 落ちる原因が TypeModeling.Testing の振る舞いのテストと違うので、受入は二つを別の区分で走らせる
  structureTestClasses = [
    "SelfAuditTests"
    "DependencyDirectionTests"
  ];
  structureTestFilter = "/*/*/${pkgs.lib.concatMapStringsSep "|" (name: "(${name})") structureTestClasses}/*";
  functionalTestFilter = "/*/*/${pkgs.lib.concatMapStringsSep "&" (name: "(!${name})") structureTestClasses}/*";

  # 要求で名乗る名前と運用者への連絡先。照合の相手が、この検証と問い合わせ先を識別できるようにする
  userAgent = "typemodeling-dotnet-verification (+https://github.com/YukiIto1999/typemodeling-dotnet/issues)";
  # OSV の NuGet のデータベース(all.zip)の受け取りの上限。2026-12-23 の版(generation 1797969848177900)は
  # 2945748 バイト、展開後 13623620 バイト、2089 ファイルで、その 16 倍ほどを超えたら照合せずに失敗する
  osvArchiveMaxBytes = "50331648";
  osvArchiveMaxExpandedBytes = "268435456";
  osvArchiveMaxEntries = "32768";
  # OSV の NuGet のデータベースの取得の試行の上限(初回を含む)と、最初の再試行の前の待ちの基準(秒)。
  # 再試行は一時的な失敗だけに行い、待ちは試行ごとに倍にした基準にそれ未満の乱数を足し、相手が Retry-After で示した待ちより短くしない。
  # 全ての試行と待ちの期限(秒)。待ちが残りの期限に収まらなければ再試行せずに止まる。
  # 期限は osv-scheduled.yml の 30 分の上限から、環境の準備と照合の時間を除いて決める
  osvFetchAttempts = "4";
  osvFetchBackoffSeconds = "5";
  osvFetchDeadlineSeconds = "1200";

  # 公開した版のタグ(origin の vX.Y.Z)を版の新しい順に一行ずつ書く。利用者は origin のリリースタグを参照するので、origin を公開の正本にする。
  # プレリリースのタグは公開した版に数えない。手元のタグは比較元と照合の対象の木を読むためだけに使う。
  # origin を読めないか、公開したタグが手元に無いか origin と別の object を指すときは、公開した履歴を確かめられないので失敗する。
  # 引数は失敗の出力に付ける入口の名前
  publishedReleases = pkgs.writeShellScript "published-releases" ''
    set -euo pipefail
    name=$1
    if ! remote=$(git ls-remote --tags --refs origin 'refs/tags/v*'); then
      echo "$name: 不成立。origin のタグを読めず、公開した版を確かめられない" >&2
      exit 1
    fi
    tags=$(${pkgs.gawk}/bin/awk '{ sub(/^refs\/tags\//, "", $2) } $2 ~ /^v[0-9]+\.[0-9]+\.[0-9]+$/ { print $2 }' <<<"$remote" | sort -rV)
    for tag in $tags; do
      published=$(${pkgs.gawk}/bin/awk -v ref="refs/tags/$tag" '$2 == ref { print $1 }' <<<"$remote")
      if [ "$(git rev-parse -q --verify "refs/tags/$tag" || true)" != "$published" ]; then
        echo "$name: 不成立。origin が公開した $tag が手元に無いか、origin と別の object を指す。git fetch --tags origin で取り込む" >&2
        exit 1
      fi
    done
    [ -z "$tags" ] || printf '%s\n' "$tags"
  '';

  # build と analyzer の検査、in-process のテスト
  verifySteps = pkgs.writeShellScript "verify-steps" ''
    set -euo pipefail

    DOTNET_PROCESSOR_COUNT=1 dotnet build TypeModeling.slnx --no-restore

    # 実行時の法則は TypeModeling の netstandard2.0、net10.0、net11.0 の build のそれぞれで走らせる。
    # corpus は同じ case を Roslyn 4.14、5.0、5.12 の 3 つの host で走らせる
    for test_assembly in \
      tests/TypeModeling.Specification.Tests/bin/Debug/net10.0/TypeModeling.Specification.Tests.dll \
      tests/TypeModeling.Tests/bin/Debug/net10.0/TypeModeling.Tests.dll \
      tests/TypeModeling.Tests/bin/Debug/net11.0/TypeModeling.Tests.dll \
      tests/TypeModeling.Tests.NetStandard20/bin/Debug/net10.0/TypeModeling.Tests.NetStandard20.dll \
      tests/TypeModeling.Analyzers.Tests/bin/Debug/net10.0/TypeModeling.Analyzers.Tests.dll \
      tests/TypeModeling.Corpus.Tests/Roslyn414/bin/Debug/net10.0/TypeModeling.Corpus.Roslyn414.dll \
      tests/TypeModeling.Corpus.Tests/Roslyn50/bin/Debug/net10.0/TypeModeling.Corpus.Roslyn50.dll \
      tests/TypeModeling.Corpus.Tests/Roslyn512/bin/Debug/net10.0/TypeModeling.Corpus.Roslyn512.dll
    do
      dotnet "$test_assembly" --no-ansi --disable-logo --no-progress
    done
  '';

  # lock file の依存を OSV の既知脆弱性と照合する。検出があれば非零で終わる。
  # OSV の NuGet のデータベースは版を固定しない入力なので、実行の初めに一度だけ取得して一つの版(GCS の generation)へ解決し、
  # 照合はその写しだけを読む(--offline-vulnerabilities)。取得できないか、上限を超えるか、版を読めない実行は照合せずに失敗する。
  # 照合する lock file は、引数の commit(既定は HEAD、--latest-release は公開した最新の版のタグ)の木で git が追跡するものを
  # 一時の置き場へ取り出して読み、作業木を読まず、restore で解決し直さない。lock file の無い木(lock file を commit する前の版)は照合せずに失敗する。
  # 最後の行に、終了状態と照合した版(generation と sha256)を書く
  scanDependencies = pkgs.writeShellScript "scan-dependencies" ''
    set -euo pipefail
    case ''${1:-HEAD} in
    -h | --help)
      echo "使い方: scan-dependencies [commit | --latest-release]"
      echo "  commit            その commit の木の lock file を照合する(既定は HEAD)"
      echo "  --latest-release  origin が公開した最新の版(vX.Y.Z のタグ)の木の lock file を照合する"
      exit 0
      ;;
    --latest-release)
      latest=$(${publishedReleases} scan-dependencies | head -n 1)
      if [ -z "$latest" ]; then
        echo "scan-dependencies: 不成立。origin に公開した版のタグが無い" >&2
        exit 1
      fi
      echo "scan-dependencies: 公開した最新の版 $latest を照合する" >&2
      commit=$(git rev-parse --verify "$latest^{commit}")
      ;;
    -*)
      echo "使い方: scan-dependencies [commit | --latest-release]" >&2
      exit 2
      ;;
    *) commit=$(git rev-parse --verify "''${1:-HEAD}^{commit}") ;;
    esac
    work=$(mktemp -d)
    trap 'rm -rf "$work"' EXIT
    db=$work/db
    tree=$work/tree

    args=()
    while IFS= read -r -d "" lockfile; do
      mkdir -p "$tree/$(dirname "$lockfile")"
      git show "$commit:$lockfile" >"$tree/$lockfile"
      args+=(--lockfile "$lockfile")
    done < <(git ls-tree -r -z --full-tree --name-only "$commit" | grep -z 'packages\.lock\.json$')
    if [ "''${#args[@]}" -eq 0 ]; then
      echo "scan-dependencies: 不成立。$commit の木に packages.lock.json が無い。lock file を commit する前の版は、解決を固定した照合ができない" >&2
      exit 1
    fi

    # osv-scanner 2.7 は OSV_SCANNER_LOCAL_DB_CACHE_DIRECTORY の osv-scalibr/<ecosystem>/all.zip を読む。置き場が外れると照合は非零で終わる
    archive="$db/osv-scalibr/NuGet/all.zip"
    mkdir -p "''${archive%/*}"
    # Retry-After の求める待ち(秒)を出力する。値は全体を秒か HTTP 日時(RFC 9110 §5.6.7 の IMF-fixdate)として読み、
    # 過ぎた日時は 0 とし、読めない値と無いときは何も出力しない
    retry_after_seconds() {
      local value target
      value=$(${pkgs.gawk}/bin/awk 'tolower($1) == "retry-after:" { sub(/^[^:]*:[ \t]*/, ""); sub(/[ \t\r]*$/, ""); print }' "$1" 2>/dev/null | tail -n 1)
      if [[ $value =~ ^[0-9]+$ ]]; then
        echo "$value"
      elif [[ $value =~ ^(Mon|Tue|Wed|Thu|Fri|Sat|Sun),\ [0-9]{2}\ [A-Z][a-z]{2}\ [0-9]{4}\ [0-9]{2}:[0-9]{2}:[0-9]{2}\ GMT$ ]] \
        && target=$(${pkgs.coreutils}/bin/date -u -d "$value" +%s 2>/dev/null); then
        target=$((target - $(${pkgs.coreutils}/bin/date -u +%s)))
        echo $((target > 0 ? target : 0))
      fi
    }
    # 再試行はこの一か所だけが持ち、curl の再試行は使わない。一時的な失敗は、接続の失敗、時間切れ、途中で切れた転送と、
    # 408、429、500、502、503、504 の応答とし、上限を超えた本文(curl の 63)とそれ以外の応答は恒久的な失敗として再試行しない。
    # 一回ごとの時間の上限は、全ての試行と待ちの期限 osvFetchDeadlineSeconds の残りに切り詰める
    attempt=1
    backoff=${osvFetchBackoffSeconds}
    deadline=$(($(${pkgs.coreutils}/bin/date -u +%s) + ${osvFetchDeadlineSeconds}))
    while :; do
      status=0
      remaining=$((deadline - $(${pkgs.coreutils}/bin/date -u +%s)))
      code=$(${pkgs.curl}/bin/curl --silent --show-error --user-agent "${userAgent}" \
        --max-filesize ${osvArchiveMaxBytes} --connect-timeout 30 --max-time $((remaining < 300 ? remaining : 300)) \
        --dump-header "$db/headers" --output "$archive" --write-out '%{http_code}' \
        https://osv-vulnerabilities.storage.googleapis.com/NuGet/all.zip) || status=$?
      if [ "$status" -eq 0 ] && [ "$code" = 200 ]; then
        break
      fi
      case $status:$code in
      0:408 | 0:429 | 0:500 | 0:502 | 0:503 | 0:504 | 5:* | 6:* | 7:* | 18:* | 28:* | 35:* | 52:* | 55:* | 56:* | 92:*) transient=1 ;;
      *) transient=0 ;;
      esac
      reason="curl の終了状態 $status、HTTP の状態 $code"
      [ "$status" -ne 63 ] || reason="本文が上限の ${osvArchiveMaxBytes} バイトを超える"
      if [ "$transient" -eq 0 ] || [ "$attempt" -ge ${osvFetchAttempts} ]; then
        echo "scan-dependencies: 未確認。OSV の NuGet のデータベースを取得できない($reason、$attempt 回目の試行)" >&2
        exit 1
      fi
      wait=$((backoff + RANDOM % backoff))
      retry_after=$(retry_after_seconds "$db/headers")
      if [ -n "$retry_after" ] && [ "$retry_after" -gt "$wait" ]; then
        wait=$retry_after
      fi
      remaining=$((deadline - $(${pkgs.coreutils}/bin/date -u +%s)))
      if [ "$wait" -ge "$remaining" ]; then
        echo "scan-dependencies: 未確認。OSV の NuGet のデータベースを取得できない($reason、$attempt 回目の試行)。再試行の前の待ち $wait 秒が期限の残りの $remaining 秒に収まらない" >&2
        exit 1
      fi
      echo "scan-dependencies: OSV の NuGet のデータベースの取得が一時的に失敗した($reason)。$wait 秒後に再試行する" >&2
      sleep "$wait"
      attempt=$((attempt + 1))
      backoff=$((backoff * 2))
    done
    read -r entries expanded < <(${pkgs.unzip}/bin/zipinfo -t "$archive" | ${pkgs.gawk}/bin/awk '{ print $1, $3 }')
    if [ "$entries" -gt ${osvArchiveMaxEntries} ] || [ "$expanded" -gt ${osvArchiveMaxExpandedBytes} ]; then
      echo "scan-dependencies: 未確認。OSV の NuGet のデータベースが展開の上限(${osvArchiveMaxEntries} ファイル、${osvArchiveMaxExpandedBytes} バイト)を超える($entries ファイル、$expanded バイト)" >&2
      exit 1
    fi
    generation=$(${pkgs.gawk}/bin/awk 'tolower($1) == "x-goog-generation:" { sub(/\r$/, "", $2); print $2 }' "$db/headers")
    if [ -z "$generation" ]; then
      echo "scan-dependencies: 未確認。取得した OSV の NuGet のデータベースの版(x-goog-generation)を読めない" >&2
      exit 1
    fi
    sha256=$(${pkgs.coreutils}/bin/sha256sum "$archive" | ${pkgs.coreutils}/bin/cut -d " " -f 1)
    echo "scan-dependencies: OSV の NuGet のデータベースを generation $generation (sha256 $sha256) に解決した" >&2
    status=0
    (cd "$tree" && OSV_SCANNER_LOCAL_DB_CACHE_DIRECTORY="$db" \
      ${pkgs.osv-scanner}/bin/osv-scanner scan source --offline-vulnerabilities "''${args[@]}") || status=$?
    echo "scan-dependencies: $commit の lock file を照合した。終了状態 $status。照合した OSV の NuGet のデータベースは generation $generation (sha256 $sha256)" >&2
    exit "$status"
  '';

  # 利用者の床のコンパイラで、利用者が ProjectReference で参照する src を TFM ごとに build する。
  # netstandard2.0 の床は Roslyn 4.14(VS 17.14、SDK 9.0.300)。net10.0 は SDK 10 の参照 pack の generator が Roslyn 5.0 を要るので、
  # SDK 10 の最初の版の Roslyn 5.0 が床になる。SDK は 10 のまま、コンパイラを Microsoft.Net.Compilers.Toolset の版に差し替え、出力は作業場所に置く。
  # 差し替えた依存の解決は floor-locks/<コンパイラの版>/<project>/packages.lock.json に commit し、restore はそれと食い違えば失敗する(locked mode)。
  # --update-locks は locked mode を外して lock file を書き直す。依存か床の版を変えたときに走らせ、書き直した lock file を同じ commit に含める
  checkFloor = pkgs.writeShellScript "check-floor" ''
    set -euo pipefail

    locked=true
    case ''${1:-} in
    "") ;;
    --update-locks) locked=false ;;
    *)
      echo "使い方: check-floor [--update-locks]" >&2
      exit 2
      ;;
    esac
    work=$(mktemp -d)
    trap 'rm -rf "$work"' EXIT
    floor() {
      local compiler=$1 project=$2 framework=$3 output
      if ! output=$(${pkgs.dotnetCorePackages.sdk_10_0}/bin/dotnet build "src/$project/$project.csproj" --framework "$framework" \
        --artifacts-path "$work/$compiler" -p:TypeModelingFloorCompiler="$compiler" -p:RestoreLockedMode="$locked" \
        --nologo -v normal 2>&1); then
        printf '%s\n' "$output" >&2
        echo "check-floor: $project の $framework を Roslyn $compiler で build できない" >&2
        exit 1
      fi
      if ! grep -qi "microsoft.net.compilers.toolset/$compiler/.*csc" <<<"$output"; then
        echo "check-floor: $project の $framework の build が Roslyn $compiler のコンパイラを使っていない" >&2
        exit 1
      fi
    }
    floor 4.14.0 TypeModeling netstandard2.0
    floor 5.0.0 TypeModeling net10.0
    floor 5.0.0 TypeModeling.Testing net10.0
  '';

  verifyPushSteps = pkgs.writeShellScript "verify-push-steps" ''
    set -euo pipefail

    # 判定を送る候補のものにするため、開始時と終了時に、作業木が HEAD と同じで、HEAD の tree が verify-push が受け入れた候補の tree と同じことを確かめる
    tree=''${VERIFY_PUSH_TREE:?verify-push-candidate は verify-push から呼ぶ}
    candidate() {
      local dirty
      dirty=$(git status --porcelain --untracked-files=normal) \
        || { echo "verify-push: 不成立。$1に git の状態を読めない" >&2; exit 1; }
      if [ -n "$dirty" ] || [ "$(git rev-parse 'HEAD^{tree}')" != "$tree" ]; then
        echo "verify-push: 不成立。$1に作業木が送る候補(HEAD)と違う。変更を commit か stash して、送る候補の木で走らせる" >&2
        printf '%s\n' "$dirty" >&2
        exit 1
      fi
    }
    candidate 開始時

    ${verifySteps}
    # TypeModeling.Testing の振る舞い(solution の閉包の loader、fixture の solution を組む SolutionClosureConformance の検査)
    dotnet tests/TypeModeling.Testing.Tests/bin/Debug/net10.0/TypeModeling.Testing.Tests.dll \
      --treenode-filter '${functionalTestFilter}' --no-ansi --disable-logo --no-progress
    # 構造の静的検査。自リポジトリへの検査の適用(ADR 0004)と、layer の project の参照の向き
    dotnet tests/TypeModeling.Testing.Tests/bin/Debug/net10.0/TypeModeling.Testing.Tests.dll \
      --treenode-filter '${structureTestFilter}' --no-ansi --disable-logo --no-progress
    # props の取り込みと診断を弱める設定の拒否を、利用側を模した repository の build で確かめる
    dotnet tests/TypeModeling.Analysis.Tests/bin/Debug/net10.0/TypeModeling.Analysis.Tests.dll \
      --no-ansi --disable-logo --no-progress
    ${checkFloor}

    candidate 終了時
    # heavy-run の scope では、acceptMemory を見直す根拠として scope のメモリの山を書く
    if [ -n "''${HEAVY_RUN_SCOPE:-}" ]; then
      peak=$(cat "/sys/fs/cgroup$(sed -n 's/^0:://p' /proc/self/cgroup)/memory.peak")
      echo "verify-push: この受入の scope のメモリの山は $((peak / 1024 / 1024)) MiB" >&2
    fi
  '';

  # 利用者が設定で参照し、AnalyzerReleases に載らない診断 ID を一行ずつ書く。
  # 抑止は「suppression<TAB>ID<TAB>抑止する診断の ID」、build の診断は「build<TAB>ID<TAB>MSBuild の task の名前(Error か Warning)」。
  # 引数は Roslyn の assembly の置き場、analyzer の assembly、利用者が取り込む MSBuild のファイル(残りの全て)。
  # 取り出し方は tests/TypeModeling.Analyzers.Tests/ImplementedRules.cs と同じで、前回のタグの木にも同じ方法で当てる
  publicDiagnosticIds = pkgs.writeText "public-diagnostic-ids.fsx" ''
    open System
    open System.Collections
    open System.IO
    open System.Reflection
    open System.Xml.Linq

    let args = fsi.CommandLineArgs |> Array.skip 1
    let roslyn = Assembly.LoadFrom(Path.Combine(args[0], "Microsoft.CodeAnalysis.dll"))
    Assembly.LoadFrom(Path.Combine(args[0], "Microsoft.CodeAnalysis.CSharp.dll")) |> ignore
    let suppressor = roslyn.GetType("Microsoft.CodeAnalysis.Diagnostics.DiagnosticSuppressor", true)
    let attribute = roslyn.GetType("Microsoft.CodeAnalysis.Diagnostics.DiagnosticAnalyzerAttribute", true)
    let text (value: obj) (name: string) = value.GetType().GetProperty(name).GetValue(value) :?> string

    let suppressions =
        Assembly.LoadFrom(args[1]).GetTypes()
        |> Seq.filter (fun t ->
            not t.IsAbstract && not t.ContainsGenericParameters && suppressor.IsAssignableFrom t
            && t.IsDefined(attribute, false))
        |> Seq.collect (fun t ->
            t.GetProperty("SupportedSuppressions").GetValue(Activator.CreateInstance t) :?> IEnumerable
            |> Seq.cast<obj>)
        |> Seq.map (fun d -> sprintf "suppression\t%s\t%s" (text d "Id") (text d "SuppressedDiagnosticId"))

    let builds =
        args[2..]
        |> Seq.collect (fun file -> XDocument.Load(file).Descendants())
        |> Seq.filter (fun e ->
            (e.Name.LocalName = "Error" || e.Name.LocalName = "Warning") && not (isNull (e.Attribute(XName.Get "Code"))))
        |> Seq.map (fun e -> sprintf "build\t%s\t%s" (e.Attribute(XName.Get "Code")).Value e.Name.LocalName)

    Seq.append suppressions builds |> Seq.distinct |> Seq.sort |> Seq.iter (printfn "%s")
  '';

  # 前回公開した版(origin が公開した版の順で最新の vX.Y.Z のタグ)と今の木の公開の契約を比べる。引数に次の版を渡すと、破壊に見合う上げ方かも照らす。
  # 公開した版を確かめられない実行は比べずに失敗する。比べる版の無い初回の公開だけ、--first-release で非適用として通す。
  # 利用者は checkout を ProjectReference で参照し package を経ないので、公開 API は assembly の検証(ApiCompat)で、
  # 診断 ID は AnalyzerReleases の照合(architecture-standard means/csharp/publication の四つのうち機械で取れる三つ)で比べる。
  # AnalyzerReleases に載らない抑止と build の診断の ID は、タグと今の木の実装から取り出して比べる。
  # 診断を出す条件の変更は記録に現れないので、人が判断して版の上げ方を決める
  checkContractChanges = pkgs.writeShellScript "check-contract-changes" ''
    set -euo pipefail

    usage() {
      echo "使い方: check-contract-changes [--accept-breaking | --first-release] [次の版]"
      echo "  次の版             渡すと、破壊に見合う版の上げ方かも照らす(X.Y.Z の形、例 0.6.0)"
      echo "  --accept-breaking  ApiCompat が見つけた公開 API の破壊を意図したものとして、project の CompatibilitySuppressions.<TFM>.xml に抑制を書き出す"
      echo "  --first-release    origin に公開した版がまだ無い初回の公開として、比較を非適用で通す。公開した版があれば失敗する"
    }
    accept=0
    first=0
    next=
    for arg in "$@"; do
      case $arg in
      -h | --help)
        usage
        exit 0
        ;;
      --accept-breaking) accept=1 ;;
      --first-release) first=1 ;;
      *)
        if [[ $arg == -* || -n $next || ! $arg =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]]; then
          usage >&2
          exit 2
        fi
        next=$arg
        ;;
      esac
    done
    # 公開 API を持つ project。analyzer の assembly は利用者が型を参照しないので、診断 ID の記録だけを比べる
    projects=(TypeModeling TypeModeling.Testing)
    releases=src/TypeModeling.Analyzers

    published=$(${publishedReleases} check-contract-changes)
    previous=$(head -n 1 <<<"$published")
    if [ -z "$previous" ] && [ "$first" -eq 1 ]; then
      echo "check-contract-changes: origin に公開した版のタグが無い初回の公開なので、比較は非適用"
      exit 0
    elif [ -z "$previous" ]; then
      echo "check-contract-changes: 不成立。origin に公開した版のタグが無い。初回の公開なら --first-release を付ける" >&2
      exit 1
    elif [ "$first" -eq 1 ]; then
      echo "check-contract-changes: 不成立。--first-release を付けたが、origin は $previous を公開している" >&2
      exit 1
    fi
    work=$(mktemp -d)
    base=$work/base
    trap 'git worktree remove --force "$base" 2>/dev/null || true; rm -rf "$work"' EXIT
    git worktree add --quiet --detach "$base" "$previous"
    echo "check-contract-changes: $previous と比べる"

    failed=0
    breaking=()
    fail() {
      echo "check-contract-changes: $1" >&2
      failed=1
    }

    # 表の行を「節の版<TAB>表<TAB>行」で並べる。最初の版の見出しより前の行は第二引数の節に置く
    records() {
      awk -v section="$2" '
        /^## Release / { section = substr($0, 12); sub(/[ \t]+$/, "", section); next }
        /^### / { table = $2; next }
        /^[A-Za-z]+[0-9]+[ \t]*\|/ { row = $0; gsub(/[ \t]*\|[ \t]*/, "|", row); sub(/[ \t]+$/, "", row); print section "\t" table "\t" row }
      ' "$1"
    }
    records "$base/$releases/AnalyzerReleases.Shipped.md" "" >"$work/tag-shipped"
    records "$base/$releases/AnalyzerReleases.Unshipped.md" Unshipped >"$work/tag-unshipped"
    records "$releases/AnalyzerReleases.Shipped.md" "" >"$work/shipped"
    records "$releases/AnalyzerReleases.Unshipped.md" Unshipped >"$work/unshipped"

    # 一. タグの Shipped の版の節が書き換わっていない。origin が公開していない版の節は比べない
    while IFS= read -r section; do
      if ! grep -qxF "v$section" <<<"$published"; then
        echo "check-contract-changes: $previous の Shipped の $section の節は、origin がタグ v$section を公開していないので比べない"
        continue
      fi
      if ! cmp -s <(awk -F '\t' -v s="$section" '$1 == s' "$work/tag-shipped") <(awk -F '\t' -v s="$section" '$1 == s' "$work/shipped"); then
        fail "AnalyzerReleases.Shipped.md の $section の節が $previous から書き換わっている。出荷した節は追記だけにする"
      fi
    done < <(cut -f1 "$work/tag-shipped" | sed '/^$/d' | sort -u)

    # 二. タグまでに公開した診断 ID(タグの Shipped と Unshipped の New)が今の記録にある
    published=$(cat "$work/tag-shipped" "$work/tag-unshipped" | awk -F '\t' '$2 == "New" { split($3, a, "|"); print a[1] }' | sort -u)
    recorded=$(cat "$work/shipped" "$work/unshipped" | awk -F '\t' '{ split($3, a, "|"); print a[1] }' | sort -u)
    missing=$(comm -23 <(printf '%s\n' "$published") <(printf '%s\n' "$recorded") | paste -sd ' ')
    [ -z "$missing" ] || fail "$previous までに公開した診断 ID $missing が今の記録に無い。消すなら Removed Rules に記す"

    # 三. タグの後に足した記録(タグのどちらのファイルにも無い行)の Removed と Changed は破壊
    while IFS=$'\t' read -r table row; do
      case $table in
      Removed | Changed) breaking+=("AnalyzerReleases の $table Rules の ''${row%%|*}") ;;
      esac
    done < <(comm -13 <(cut -f2,3 "$work/tag-shipped" "$work/tag-unshipped" | sort -u) <(cut -f2,3 "$work/shipped" "$work/unshipped" | sort -u))

    # build の出力は失敗したときだけ見せる
    build() {
      local output
      if ! output=$(dotnet build "$1" -c Release --nologo -v quiet 2>&1); then
        printf '%s\n' "$output" >&2
        echo "check-contract-changes: $1 の build に失敗した" >&2
        exit 1
      fi
    }

    # 四. AnalyzerReleases に載らない公開の診断 ID(抑止と、利用者が取り込む MSBuild のファイルの build の診断)。
    # ID ごとに「抑止する診断の ID」か「MSBuild の task の名前」を並べ、タグにあった ID が無くなるか、並びが変わったら破壊
    roslyn=$(dotnet msbuild "$releases/TypeModeling.Analyzers.csproj" -getProperty:RoslynTargetsPath)/bincore
    diagnostic_ids() {
      local project=$1/$releases/TypeModeling.Analyzers.csproj
      build "$project"
      dotnet fsi ${publicDiagnosticIds} "$roslyn" "$(dotnet msbuild "$project" -p:Configuration=Release -getProperty:TargetPath)" \
        "$1/TypeModeling.Analysis.props" "$1/TypeModeling.Solution.targets" |
        awk -F '\t' '{ key = $1 "\t" $2; value[key] = (key in value) ? value[key] "," $3 : $3 } END { for (key in value) print key "\t" value[key] }' |
        sort
    }
    diagnostic_ids "$base" >"$work/tag-ids"
    diagnostic_ids . >"$work/ids"
    while IFS=$'\t' read -r kind id before; do
      case $kind in
      suppression) label="抑止 $id" detail="抑止する診断" ;;
      *) label="build の診断 $id" detail="MSBuild の task" ;;
      esac
      after=$(awk -F '\t' -v kind="$kind" -v id="$id" '$1 == kind && $2 == id { print $3 }' "$work/ids")
      if [ -z "$after" ]; then
        breaking+=("$label の削除")
      elif [ "$after" != "$before" ]; then
        breaking+=("$label の$detail の $before から $after への変更")
      fi
    done <"$work/tag-ids"

    # project が TFM で参照する assembly の置き場をカンマで並べる。framework の参照が無いと ApiCompat は基底型と interface を辿れない
    references() {
      dotnet msbuild "$1" -p:TargetFramework="$2" -p:Configuration=Release -t:FindReferenceAssembliesForReferences \
        -getItem:ReferencePathWithRefAssemblies | jq -r '[.Items.ReferencePathWithRefAssemblies[].FullPath | sub("/[^/]*$"; "")] | unique | join(",")'
    }

    frameworks() {
      dotnet msbuild "$1" -getProperty:TargetFrameworks -getProperty:TargetFramework |
        jq -r '.Properties | if (.TargetFrameworks // "") != "" then .TargetFrameworks | split(";")[] else .TargetFramework end | gsub("\\s"; "") | select(. != "")' |
        sort -u
    }

    # 利用者の TFM(第一引数)に、残りの TFM のうち NuGet が選ぶもの(上限以下で最も新しいもの、net は netstandard より先)を返す。無ければ空
    nearest() {
      local target=$1 candidate kind version limit key best= best_key=
      shift
      for candidate in "$@"; do
        case $candidate in
        netstandard*) kind=0 version=''${candidate#netstandard} ;;
        net[0-9]*.*) kind=1 version=''${candidate#net} ;;
        *) continue ;;
        esac
        case $target in
        netstandard*)
          [ "$kind" -eq 0 ] || continue
          limit=''${target#netstandard}
          ;;
        *) if [ "$kind" -eq 1 ]; then limit=''${target#net}; else limit=2.1; fi ;;
        esac
        [ "$(printf '%s\n%s\n' "$version" "$limit" | sort -V | tail -n 1)" = "$limit" ] || continue
        key="$kind $version"
        if [ -z "$best" ] || [ "$(printf '%s\n%s\n' "$best_key" "$key" | sort -V | tail -n 1)" = "$key" ]; then
          best=$candidate best_key=$key
        fi
      done
      printf '%s' "$best"
    }

    # 公開 API。TFM ごとに、前回その TFM の利用者が使った build(前回の TFM のうち nearest が選ぶもの)と比べる。
    # 前回に当たる TFM が無い TFM は比べず、前回にあって今は無い TFM は破壊に数える。
    # 意図した破壊は src/<project>/CompatibilitySuppressions.<TFM>.xml の抑制に置き(--accept-breaking で書き出す)、その項目を破壊に数える。
    # 抑制の Left は前回の版の名前を持つので、次の版を出した後は不要な抑制として照合が落ち、消すことになる。
    # 今の版の TFM の間でも、低い TFM の build に対して compile した assembly が高い TFM の build と動くよう、nearest が選ぶ低い TFM と比べる。
    # これは版の上げ方では許されないので、通らなければ落とす
    for project in "''${projects[@]}"; do
      build "$base/src/$project/$project.csproj"
      build "src/$project/$project.csproj"
      base_tfms=$(frameworks "$base/src/$project/$project.csproj")
      tfms=$(frameworks "src/$project/$project.csproj")
      for tfm in $(comm -23 <(printf '%s\n' "$base_tfms") <(printf '%s\n' "$tfms")); do
        breaking+=("$project の $tfm($previous にあり今は無い TFM)")
      done
      for tfm in $tfms; do
        lower=$(nearest "$tfm" $(grep -vxF "$tfm" <<<"$tfms"))
        if [ -n "$lower" ] && ! dotnet tool execute Microsoft.DotNet.ApiCompat.Tool@10.0.405 --yes -- \
          --left-assembly "src/$project/bin/Release/$lower/$project.dll" --right-assembly "src/$project/bin/Release/$tfm/$project.dll" \
          --lref "$(references "src/$project/$project.csproj" "$lower")" --rref "$(references "src/$project/$project.csproj" "$tfm")" \
          --enable-rule-cannot-change-parameter-name; then
          fail "$project の $lower の公開 API が $tfm の build に揃っていない(上の ApiCompat の出力)。$lower に対して compile した利用者が $tfm で動かない"
        fi
      done
      for tfm in $tfms; do
        base_tfm=$(nearest "$tfm" $base_tfms)
        if [ -z "$base_tfm" ]; then
          echo "check-contract-changes: $project の $tfm に当たる TFM が $previous に無いので比べない"
          continue
        fi
        [ "$base_tfm" = "$tfm" ] || echo "check-contract-changes: $project の $tfm を、$previous でその利用者が使った $base_tfm と比べる"
        suppression=src/$project/CompatibilitySuppressions.$tfm.xml
        args=(--left-assembly "$base/src/$project/bin/Release/$base_tfm/$project.dll" --right-assembly "src/$project/bin/Release/$tfm/$project.dll"
          --lref "$(references "$base/src/$project/$project.csproj" "$base_tfm")" --rref "$(references "src/$project/$project.csproj" "$tfm")"
          --left-assemblies-transformation-pattern "$base/src/;$previous/" --right-assemblies-transformation-pattern "src/;current/"
          --enable-rule-cannot-change-parameter-name)
        [ ! -f "$suppression" ] || args+=(--suppression-file "$suppression")
        [ "$accept" -eq 0 ] || args+=(--generate-suppression-file --suppression-output-file "$suppression")
        if ! dotnet tool execute Microsoft.DotNet.ApiCompat.Tool@10.0.405 --yes -- "''${args[@]}"; then
          fail "$project の $tfm の公開 API の照合が通らない(上の ApiCompat の出力)。意図した破壊なら --accept-breaking を付けて抑制を書き出し、変更に含める。不要になった抑制は消す"
        fi
        if [ -f "$suppression" ] && ! grep -q '<Suppression>' "$suppression"; then
          rm "$suppression"
        elif [ -f "$suppression" ]; then
          while IFS= read -r item; do
            breaking+=("$project の $tfm の公開 API の抑制 $item")
          done < <(grep -o '<Target>[^<]*</Target>' "$suppression" | sed 's/<[^>]*>//g')
        fi
      done
    done

    for item in "''${breaking[@]}"; do
      echo "check-contract-changes: 破壊: $item"
    done
    if [ -n "$next" ]; then
      prev=''${previous#v}
      IFS=. read -r prev_major prev_minor _ <<<"$prev"
      IFS=. read -r next_major next_minor _ <<<"$next"
      if [ "$next" = "$prev" ] || ! printf '%s\n%s\n' "$prev" "$next" | sort -V -C; then
        fail "次の版 $next が $previous より新しくない"
      elif [ "''${#breaking[@]}" -gt 0 ]; then
        # 1.0 より前は minor、以後は major を上げる(左端の 0 でない位置)
        if [ "$prev_major" -eq 0 ] && [ "$next_major" -eq 0 ] && [ "$next_minor" -le "$prev_minor" ]; then
          fail "破壊があるので、次の版は $prev_major.$((prev_minor + 1)).0 以上にする($next では上げ方が足りない)"
        elif [ "$prev_major" -gt 0 ] && [ "$next_major" -le "$prev_major" ]; then
          fail "破壊があるので、次の版は $((prev_major + 1)).0.0 以上にする($next では上げ方が足りない)"
        fi
      fi
    fi
    exit "$failed"
  '';

  acceptCandidate = pkgs.writeShellScript "accept-candidate" ''
    set -euo pipefail

    # 判定を送る候補(HEAD の commit)のものにするため、作業木が HEAD と同じことを確かめ、HEAD の tree を受入の本体へ渡す
    dirty=$(git status --porcelain --untracked-files=normal)
    if [ -n "$dirty" ]; then
      echo "verify-push: 不成立。作業木が送る候補(HEAD)と違う。変更を commit か stash して、送る候補の木で走らせる" >&2
      printf '%s\n' "$dirty" >&2
      exit 1
    fi
    candidate=$(git rev-parse --verify 'HEAD^{commit}')
    tree=$(git rev-parse 'HEAD^{tree}')

    # 依存を変えた候補だけ、候補の commit の lock file を既知脆弱性と照合する。照合は版を固定しない OSV のデータベースを読むので、
    # 合格を内容で再利用する受入の外で毎回走らせる。リリースの前は scan-dependencies を直に走らせる
    base=$(git merge-base "$candidate" origin/develop)
    if [ -n "$(git diff --name-only "$base" "$candidate" -- '*packages.lock.json')" ]; then
      ${scanDependencies} "$candidate"
    fi

    echo "verify-push: 送る候補 $candidate を受け入れる" >&2
    # 外側の shell の devenv の変数を外し、受入の木の devenv.nix を評価させる
    accept=(env -u DEVENV_ROOT -u DEVENV_DOTFILE -u DEVENV_STATE -u DEVENV_PROFILE -u DEVENV_RUNTIME
      -u DEVENV_TASK_FILE -u DEVENV_TASKS -u DEVENV_CMDLINE VERIFY_PUSH_TREE="$tree"
      devenv shell -- bash -c 'dotnet restore TypeModeling.slnx --locked-mode && verify-push-candidate')
    # 開発機では heavy-run accept が受入を自分の scope に置き、作業木の兄弟の一時の worktree に取り出して走らせ、
    # 同じ内容の合格を再利用する。heavy-run の無い環境(CI など)では、この作業木で走らせる。
    # scope の外で先に動いている MSBuild の node と compiler server に build を任せると、そのメモリが scope の上限と山に入らないので、
    # 受入の build は node を再利用せず、compiler server を使わない
    if command -v heavy-run >/dev/null; then
      exec heavy-run accept --memory ${acceptMemory} -- env MSBUILDDISABLENODEREUSE=1 UseSharedCompilation=false "''${accept[@]}" </dev/null
    fi
    exec "''${accept[@]}" </dev/null
  '';
in
{
  # 作業中の確認。触れた性質が build、analyzer、in-process のテストに収まるときに使う
  scripts.verify.exec = ''
    exec ${limit 600} ${verifySteps}
  '';

  # この入口が受入を決める。送る候補(develop への統合、リリース)に対して一度走らせ、同じ内容で繰り返さない。
  # 作業木が送る候補(HEAD の commit)と同じときだけ走り、その木の devenv で候補自身の verify-push-candidate を走らせる。
  # 開発機では heavy-run accept の一時の worktree と scope で走らせ、外から heavy-run で包まない
  scripts.verify-push.exec = ''
    exec ${limit 1800} ${acceptCandidate}
  '';

  # 受入の本体。verify-push が受入の木の中で呼ぶ
  scripts.verify-push-candidate.exec = ''
    exec ${verifyPushSteps}
  '';

  # 前回公開した版との公開の契約の照合。リリースの前に次の版を渡して走らせる(check-contract-changes 0.6.0)。
  # 公開した版は origin のタグで確かめるので、origin に届く場所で走らせる
  scripts.check-contract-changes.exec = ''
    exec ${limit 1200} ${checkContractChanges} "$@"
  '';

  # 床のコンパイラ(netstandard2.0 は Roslyn 4.14、net10.0 は Roslyn 5.0)での src の build。verify-push も走らせる。床に関わる変更の作業中に使う。
  # --update-locks を渡すと、floor-locks の lock file を書き直す
  scripts.check-floor.exec = ''
    exec ${limit 600} ${checkFloor} "$@"
  '';

  # lock file の依存の既知脆弱性の照合。依存を変えた候補では verify-push も走らせる。リリースの前に走らせる。
  # 引数に commit を渡すとその木の lock file を、渡さなければ HEAD の lock file を照合する。
  # --latest-release を渡すと、公開した最新の版の lock file を照合する(定期の .github/workflows/osv-scheduled.yml)
  scripts.scan-dependencies.exec = ''
    exec ${limit 600} ${scanDependencies} "$@"
  '';

  # 分析: 統合先との分岐点から変更した行の mutation。作業の終わりに一度走らせ、完了の報告の前に結果を読む。
  # 受入とは別の走行で、未検出数と終了状態を保存し、受入、commit、push、統合を止めない。
  # 終了状態は、未検出があれば 2、報告か差分を読めなければ 1、テストだけを変えて覆う範囲を分析していない対があれば 3、
  # 判定の無い mutant が残れば 4、mutation-dotnet の run が中断で終わればその状態(129、130、143)
  scripts.mutation-changed-lines.exec = ''
    set -euo pipefail

    # 比較の基点。upstream が無い枝は統合ブランチ origin/develop から分かれた点にする。
    # 基点や差分を取れない実行は、変更した行が無い実行と区別できないので set -e で失敗にする
    if upstream=$(git rev-parse --abbrev-ref --symbolic-full-name '@{upstream}' 2>/dev/null); then
      base=$(git merge-base HEAD "$upstream")
    else
      base=$(git merge-base HEAD origin/develop)
    fi

    # 検証入口か project に属さない build の入力の変更時の全対の mutation
    listed=$(git diff --name-only --no-renames "$base" -- && git ls-files --others --exclude-standard)
    entry_changed=0
    while IFS= read -r file; do
      case $file in
      "" | src/* | tests/* | docs/* | *.md | LICENSE | .gitignore) ;;
      *) entry_changed=1 ;;
      esac
    done <<<"$listed"

    projects=()
    test_projects=()
    unanalyzed=()
    while read -r project test_project; do
      [ -n "$project" ] || continue
      changed=$(git diff --name-only --no-renames --diff-filter=d "$base" -- "$(dirname "$project")/*.cs")
      if [ "$entry_changed" = 1 ] || [ -n "$changed" ]; then
        projects+=("$project")
        test_projects+=("$test_project")
        continue
      fi
      # --changed-lines は source の変更した行だけを変異させるので、テストだけを変えた対は覆う範囲を分析できない
      tests_changed=$(git diff --name-only --no-renames "$base" -- "$(dirname "$test_project")" &&
        git ls-files --others --exclude-standard -- "$(dirname "$test_project")")
      if [ -n "$tests_changed" ]; then
        unanalyzed+=("$project")
      fi
    done <<<'${mutationPairs}'

    output=.mutation-output/changed-lines
    mkdir -p "$output"
    printf '%s\n' "''${unanalyzed[@]}" | sed '/^$/d' >"$output/unanalyzed"
    for project in "''${unanalyzed[@]}"; do
      echo "mutation-changed-lines: $project はテストだけを変えたため、そのテストが覆う範囲を未分析として $output/unanalyzed に残した" >&2
    done

    if [ "''${#projects[@]}" -eq 0 ]; then
      echo "mutation-changed-lines: $base から、変異させる project の .cs に変更が無いため mutation を省いた"
      [ "''${#unanalyzed[@]}" -eq 0 ] || exit 3
      exit 0
    fi

    report=$output/reports/mutation-report.json
    rm -f "$report"
    # mutation-dotnet v0.7.0 の run は、判定の無い mutant を残して終わると 3(run.state が unjudged)、
    # SIGHUP、SIGINT、SIGTERM で中断すると部分の報告を書いてから 129、130、143 で終わる。
    # この入口の 3 はテストだけを変えた対の未分析なので、run の 3 は報告を判定した後に 4 へ読み替え、中断は報告を判定せずにその状態で終わる
    status=0
    ${analysis 3600} mutation-dotnet run \
      --project "$(IFS=,; echo "''${projects[*]}")" \
      --test-project "$(IFS=,; echo "''${test_projects[*]}")" \
      --since "$base" --changed-lines --omit-ignored '${mutationOmittedIgnored}' \
      --framework ${mutationFramework} \
      --output "$output" --with-baseline --concurrency ${mutationConcurrency} || status=$?
    case $status in
    0 | 3) ;;
    129 | 130 | 143)
      echo "mutation-changed-lines: mutation-dotnet run が状態 $status の中断で終わったため、部分の報告を判定しない" >&2
      exit "$status"
      ;;
    *) exit "$status" ;;
    esac

    # --changed-lines は変更した行に重なる mutant だけを生成し、その生存と未被覆は changed-lines が数える。
    # changed-lines は未検出があれば 2、報告か差分を読めないか、未検出が無く判定の無い mutant があれば 1 で終わる
    judged=0
    mutation-dotnet changed-lines --report "$report" --since "$base" || judged=$?
    if [ "$status" -eq 3 ] && [ "$judged" -ne 2 ]; then
      echo "mutation-changed-lines: 判定の無い mutant が残ったため状態 4 で終わる。同じ入口の再実行は --with-baseline で判定済みを継ぎ、残りだけを試す" >&2
      exit 4
    fi
    [ "$judged" -eq 0 ] || exit "$judged"
    [ "''${#unanalyzed[@]}" -eq 0 ] || exit 3
  '';

  # 分析: 全対の全量の mutation。答える問いを引数に取り、それが要るときだけ明示して起動する。
  # 受入とは別の走行で、受入、commit、push、統合を止めない。
  # 再現できるよう、作業ツリーに差分の無い commit に対してだけ走らせる。
  # 未検出 mutant を file・演算子・置換・元の行の内容の鍵で残し、前回の全量から増えた分を backlog へ追記する
  scripts.mutation-full.exec = ''
    set -euo pipefail

    if [ "$#" -ne 1 ] || [ -z "$1" ]; then
      echo "mutation-full: 全量の mutation で答える問いを一つの引数で渡す(例: mutation-full 'TypeModeling.Testing の検査が見逃す変異はあるか')" >&2
      exit 2
    fi
    question=$1

    if [ -n "$(git status --porcelain)" ]; then
      echo "mutation-full: 作業ツリーに commit していない差分か未追跡の file があるため、commit から再現できないので走らせない" >&2
      exit 2
    fi
    commit=$(git rev-parse HEAD)

    projects=()
    test_projects=()
    while read -r project test_project; do
      [ -n "$project" ] || continue
      projects+=("$project")
      test_projects+=("$test_project")
    done <<<'${mutationPairs}'

    output=.mutation-output/full
    report=$output/reports/mutation-report.json
    previous=$output/previous-undetected.json
    current=$output/undetected.json
    mkdir -p "$output"
    if [ -f "$current" ]; then
      mv "$current" "$previous"
    fi
    rm -f "$report" "$output/runner-exit" "$output/exit"
    printf '%s\n' "$question" >"$output/question"
    printf '%s\n' "$commit" >"$output/commit"
    # runner-exit は mutation-dotnet の終了状態、exit は集計を含むこの入口全体の終了状態
    trap 'echo "$?" >"$output/exit"' EXIT
    # 中断と取り消しで終わる走行も、その状態を exit に残す
    trap 'exit 130' INT
    trap 'exit 143' TERM
    trap 'exit 129' HUP

    # 上限で取り消した走行の報告は使わず、終了状態を残して失敗にする
    status=0
    ${analysis 14400} mutation-dotnet run \
      --project "$(IFS=,; echo "''${projects[*]}")" \
      --test-project "$(IFS=,; echo "''${test_projects[*]}")" \
      --omit-ignored '${mutationOmittedIgnored}' \
      --framework ${mutationFramework} \
      --output "$output" --with-baseline --concurrency ${mutationConcurrency} || status=$?
    echo "$status" >"$output/runner-exit"
    if [ "$status" -ne 0 ]; then
      echo "mutation-full: mutation-dotnet が状態 $status で終わったため、報告を集計しない" >&2
      exit "$status"
    fi

    # 変異の生成が 0 件の全量は対象の指定が外れている
    generated=$(jq '[.files[].mutants[]] | length' "$report")
    if [ "$generated" -eq 0 ]; then
      echo "mutation-full: 変異の生成が 0 件のため失敗とする" >&2
      exit 1
    fi

    # 行番号のずれで同じ mutant を新規と数えないよう、file・演算子・置換・元の行の内容で照合する
    jq --arg top "$(git rev-parse --show-toplevel)/" '(.projectRoot | rtrimstr("/")) as $root
      | [.files | to_entries[]
          | ($root + "/" + .key | ltrimstr($top)) as $file
          | (.value.source | split("\n")) as $lines
          | .value.mutants[]
          | select(.status == "Survived" or .status == "NoCoverage")
          | {file: $file, line: .location.start.line, mutator: .mutatorName, replacement, status,
             code: ($lines[.location.start.line - 1] // "" | gsub("^\\s+|\\s+$"; ""))}]' "$report" >"$current"

    # 同じ鍵の未検出が複数あるとき、前回より増えた個数だけを新規と数える(集合でなく多重集合で比べる)
    if [ -f "$previous" ]; then
      new=$(jq --slurpfile previous "$previous" '
        def key: {file, mutator, replacement, code} | tojson;
        (reduce ($previous[0][] | key) as $k ({}; .[$k] += 1)) as $known
        | group_by(key)
        | map(.[($known[.[0] | key] // 0):][])' "$current")
    else
      new=$(cat "$current")
    fi
    echo "mutation-full: 状態ごとの件数 $(jq -c '[.files[].mutants[].status] | group_by(.) | map({(.[0]): length}) | add' "$report")"
    echo "mutation-full: 生成 $generated 件、未検出 $(jq length "$current") 件、前回の全量から増えた未検出 $(jq length <<<"$new") 件"

    if [ "$(jq length <<<"$new")" -gt 0 ]; then
      backlog=work/backlog/mutation.md
      mkdir -p "$(dirname "$backlog")"
      {
        printf '\n## %s の mutation-full(commit %s)\n\n' "$(date -Iseconds)" "$commit"
        printf '問い: %s\n\n再現: `git checkout %s` の差分の無い作業ツリーで `devenv shell mutation-full %q`。各項目の鍵は file・演算子・置換・元の行の内容\n\n' \
          "$question" "$commit" "$question"
        jq --raw-output '.[] | "- [ ] \(.status) `\(.file):\(.line)` 演算子 \(.mutator)、置換 `\(.replacement)`、元の行 `\(.code)`"' <<<"$new"
      } >>"$backlog"
      echo "mutation-full: 増えた未検出 mutant を $backlog へ追記した"
    fi
  '';
}
