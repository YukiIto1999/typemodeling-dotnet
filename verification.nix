{ pkgs, ... }:

let
  # 変異対象の project とそれを検査するテスト project の対
  # 一行に一対
  mutationPairs = ''
    src/TypeModeling/TypeModeling.csproj tests/TypeModeling.Tests/TypeModeling.Tests.csproj
    src/TypeModeling.Analyzers/TypeModeling.Analyzers.csproj tests/TypeModeling.Analyzers.Tests/TypeModeling.Analyzers.Tests.csproj
    src/TypeModeling.CodeFixes/TypeModeling.CodeFixes.csproj tests/TypeModeling.Analyzers.Tests/TypeModeling.Analyzers.Tests.csproj
    src/TypeModeling.Testing/TypeModeling.Testing.csproj tests/TypeModeling.Testing.Tests/TypeModeling.Testing.Tests.csproj
    src/TypeModeling.Testing.Host/TypeModeling.Testing.Host.csproj tests/TypeModeling.Testing.Tests/TypeModeling.Testing.Tests.csproj
  '';
  # mutation の worker 数
  # 既定の論理 core の半分では作業機で並行する検証と合わせてメモリが逼迫
  mutationConcurrency = "2";
  # mutation でテストを走らせる target framework
  # TypeModeling.Tests の build は net10.0 と net11.0 なので LTS の net10.0 の一つに限定
  mutationFramework = "net10.0";
  # 原文の再生が写さずに省く版管理の外の置き場(.gitignore の全て)
  # 宣言の無い無視対象があるときの再生の拒否（変異の判定は無し）
  # 全ての宣言が可能な理由: 試験が版管理の外を読まないこと(repo を辿る閉包の検査も追跡する file だけが対象)
  mutationOmittedIgnored = ".devenv,.direnv,.mutation-output,.coverage-output,work,**/bin,**/obj,**/.vscode,**/.claude,**/.mcp.json,**/CLAUDE.md";

  # カバレッジの計測で走らせるテストの assembly
  # 一行に一つの名前とテストの assembly の組
  # 対象は mutationPairs のテスト project と仕様と corpus（corpus は最新の Roslyn の host の一つ）
  # TypeModeling.Analysis.Tests は外の process の build の検査で計測の対象の外
  coverageTests = ''
    specification tests/TypeModeling.Specification.Tests/bin/Debug/net10.0/TypeModeling.Specification.Tests.dll
    runtime tests/TypeModeling.Tests/bin/Debug/net10.0/TypeModeling.Tests.dll
    runtime-netstandard20 tests/TypeModeling.Tests.NetStandard20/bin/Debug/net10.0/TypeModeling.Tests.NetStandard20.dll
    analyzers tests/TypeModeling.Analyzers.Tests/bin/Debug/net10.0/TypeModeling.Analyzers.Tests.dll
    corpus tests/TypeModeling.Corpus.Tests/Roslyn512/bin/Debug/net10.0/TypeModeling.Corpus.Roslyn512.dll
    testing tests/TypeModeling.Testing.Tests/bin/Debug/net10.0/TypeModeling.Testing.Tests.dll
  '';
  # coverlet.MTP の設定
  # 計測の対象は src と specification の assembly
  # 設定の file での指定の理由は既定の動的な除外(controller の process が読み込み済みの assembly)の無効化
  # その除外は TypeModeling のテストで計測の対象の TypeModeling 自身の除外
  coverletConfig = pkgs.writeText "coverlet.testconfig.json" (builtins.toJSON {
    platformOptions.Coverlet = {
      include = "[TypeModeling]*,[TypeModeling.Analyzers]*,[TypeModeling.CodeFixes]*,[TypeModeling.Testing]*,[TypeModeling.Testing.Host]*,[TypeModeling.Specification]*";
      excludeByAttribute = "ExcludeFromCodeCoverage,ExcludeFromCodeCoverageAttribute,GeneratedCodeAttribute,CompilerGeneratedAttribute";
      format = "cobertura";
    };
  });
  # カバレッジの計測の build とテストの実行
  # 引数は Cobertura の置き場
  coverageSteps = pkgs.writeShellScript "coverage-steps" ''
    set -euo pipefail
    DOTNET_PROCESSOR_COUNT=1 dotnet build TypeModeling.slnx --no-restore
    while read -r name test_assembly; do
      [ -n "$name" ] || continue
      dotnet "$test_assembly" --no-ansi --disable-logo --no-progress --results-directory "$1/$name" \
        --coverlet --config-file ${coverletConfig}
    done <<<'${coverageTests}'
  '';

  # 一走行の上限(秒)
  # 置く目的は終わらない走行と資源の占有の停止だけ
  # 超えた走行は取り消しで合格にはしない扱い
  # 2026-12-05 の 12 論理 core の WSL2 の作業機での完走の実測
  # verify は 26 秒
  # 2026-12-24 の 24 論理 core の WSL2 の作業機での verify-push の完走の実測は 1595 秒
  # うち TypeModeling.Analysis.Tests が 674 秒で TypeModeling.Testing.Tests が 330 秒
  # 同じ木の別の走行は他のセッションの build との並走で 1800 秒でも途中(TypeModeling.Analysis.Tests の前まで全て合格)
  # verify-push の上限は実測の 2 倍を超える 3600 秒
  # 変更した行の mutation は 2026-11-06 に二つの対で 701 秒で完走
  # 全量の mutation は完走の実測が無し
  # timeout は command を自分の process group で走らせ端末の中断がその group に届かないので受けた中断の受け渡し
  # 起動の前の trap の設置（起動の途中で受けた中断も起動の直後に受け渡し）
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
  # 分析は受入と作業中の確認より低い優先度
  # 開発機での置き場は heavy-run analysis の scope(空いた CPU だけを使う slice)
  # heavy-run の無い環境では nice による優先度の引き下げ
  # scope の時間の上限は limit より長い値（limit の取り消しを先に効かせるため）
  analysisRun = pkgs.writeShellScript "analysis-run" ''
    seconds=$1
    shift
    if command -v heavy-run >/dev/null; then
      exec heavy-run analysis --runtime "$seconds" -- "$@"
    fi
    exec ${pkgs.coreutils}/bin/nice -n 19 "$@"
  '';
  analysis = seconds: "${limit seconds} ${analysisRun} ${toString (seconds + 60)}";
  # 受入の scope のメモリの上限(GB)
  # heavy-run accept の MemoryMax
  # 根拠は 2026-12-23 の verify-push(node の再利用と compiler server を止めた受入)の scope のメモリの山 1800 MiB の 1.5 倍の切り上げ
  # 受入の中身の変更のときは verify-push が最後に書く山からの同じ計算での見直し
  acceptMemory = "3";

  # TypeModeling.Testing.Tests のうち repository の構成(project の棚卸し・閉じた階層・文末)を検査する構造の静的検査の class
  # 受入での二つの別の区分での実行（落ちる原因が TypeModeling.Testing の振る舞いのテストと違うため）
  structureTestClasses = [
    "SelfAuditTests"
    "SentenceEndingTests"
  ];
  structureTestFilter = "/*/*/${pkgs.lib.concatMapStringsSep "|" (name: "(${name})") structureTestClasses}/*";
  functionalTestFilter = "/*/*/${pkgs.lib.concatMapStringsSep "&" (name: "(!${name})") structureTestClasses}/*";

  # 要求で名乗る名前と運用者への連絡先
  # 目的は照合の相手によるこの検証と問い合わせ先の識別
  userAgent = "typemodeling-dotnet-verification (+https://github.com/YukiIto1999/typemodeling-dotnet/issues)";
  # OSV の NuGet のデータベース(all.zip)の受け取りの上限
  # 2026-12-23 の版(generation 1797969848177900)の大きさは 2945748 バイトで展開後 13623620 バイトと 2089 ファイル
  # その 16 倍ほどを超えたときは照合せずに失敗
  osvArchiveMaxBytes = "50331648";
  osvArchiveMaxExpandedBytes = "268435456";
  osvArchiveMaxEntries = "32768";
  # OSV の NuGet のデータベースの取得の試行の上限(初回を含む)と最初の再試行の前の待ちの基準(秒)
  # 再試行の対象は一時的な失敗だけ
  # 待ちは試行ごとに倍にした基準とそれ未満の乱数の和
  # 待ちの下限は相手が Retry-After で示した待ち
  # 全ての試行と待ちの期限(秒)
  # 待ちが残りの期限に収まらないときの再試行の無い停止
  # 期限は verify-push の上限(3600 秒)と完走の実測(1595 秒)の差に収まる長さ
  # 入口 scan-dependencies の単独の実行ではその上限の 600 秒が先
  osvFetchAttempts = "4";
  osvFetchBackoffSeconds = "5";
  osvFetchDeadlineSeconds = "1200";

  # 公開した版のタグ(origin の vX.Y.Z)の版の新しい順の一行ずつの出力
  # 公開の正本は origin（利用者が参照するのは origin のリリースタグ）
  # プレリリースのタグは公開した版の対象外
  # 手元のタグの用途は比較元の木の読み込みだけ
  # 失敗の条件は origin を読めないときと公開したタグが手元に無いか origin と別の object を指すとき（公開した履歴の確認が不可能）
  publishedReleases = pkgs.writeShellScript "published-releases" ''
    set -euo pipefail
    if ! remote=$(git ls-remote --tags --refs origin 'refs/tags/v*'); then
      echo "check-contract-changes: 不成立。origin のタグを読めず、公開した版を確かめられない" >&2
      exit 1
    fi
    tags=$(${pkgs.gawk}/bin/awk '{ sub(/^refs\/tags\//, "", $2) } $2 ~ /^v[0-9]+\.[0-9]+\.[0-9]+$/ { print $2 }' <<<"$remote" | sort -rV)
    for tag in $tags; do
      published=$(${pkgs.gawk}/bin/awk -v ref="refs/tags/$tag" '$2 == ref { print $1 }' <<<"$remote")
      if [ "$(git rev-parse -q --verify "refs/tags/$tag" || true)" != "$published" ]; then
        echo "check-contract-changes: 不成立。origin が公開した $tag が手元に無いか、origin と別の object を指す。git fetch --tags origin で取り込む" >&2
        exit 1
      fi
    done
    [ -z "$tags" ] || printf '%s\n' "$tags"
  '';

  # 検査の一つずつの実行と結果の記録
  # 落ちた検査の成果物を使う検査だけを未実行として記録する続行（一回の走行での失敗の集合の返却）
  # check <名前> <使う成果物を作る検査の名前か -> <command…>
  # report <入口> は落ちた検査と走らせなかった検査の出力（一つでもあるときの非零の終了）
  collectedChecks = pkgs.writeText "collected-checks.sh" ''
    declare -A cause=()
    unmet=()
    check() {
      local name=$1 needs=$2 status=0
      shift 2
      if [ -n "''${cause[$needs]-}" ]; then
        cause[$name]=''${cause[$needs]}
        unmet+=("未実行 $name（原因 ''${cause[$needs]}）")
        return 0
      fi
      "$@" || status=$?
      if [ "$status" -ne 0 ]; then
        cause[$name]=$name
        unmet+=("不合格 $name（終了状態 $status）")
      fi
    }
    report() {
      [ "''${#unmet[@]}" -gt 0 ] || return 0
      printf "$1: %s\n" "''${unmet[@]}" >&2
      return 1
    }
  '';

  # 書式と build と analyzer の検査と in-process のテスト
  # 作業中の確認と受入に共通の検査
  verifyChecks = ''
    # CSharpier の既定の書式との一致(標準 means/csharp/csharpier.md)
    # 対象の外は .csharpierignore
    check csharpier - csharpier check .

    check build restore env DOTNET_PROCESSOR_COUNT=1 dotnet build TypeModeling.slnx --no-restore

    # dotnet test でなく assembly の直接の実行の理由は NuGet の apphost(SDK 11 が net10.0 に使用)への非依存(nix-ld の無い NixOS では起動の失敗)
    # 実行時の法則の実行は TypeModeling の netstandard2.0・net10.0・net11.0 の build のそれぞれ
    # corpus の実行は同じ case の Roslyn 4.14・5.0・5.12 の 3 つの host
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
      check "$test_assembly" build dotnet "$test_assembly" --no-ansi --disable-logo --no-progress
    done
  '';
  verifySteps = pkgs.writeShellScript "verify-steps" ''
    set -euo pipefail
    . ${collectedChecks}
    ${verifyChecks}
    report verify
  '';

  # lock file の依存と OSV の既知脆弱性の照合
  # 検出があるときは非零の終了
  # OSV の NuGet のデータベースは版を固定しない入力
  # そのため実行の初めの一度だけの取得と一つの版(GCS の generation)への解決
  # 照合の読み込みはその写しだけ(--offline-vulnerabilities)
  # 取得できない実行と上限を超える実行と版を読めない実行は照合せずに失敗
  # 照合する lock file は引数の commit(既定は HEAD)の木で git が追跡するもの
  # 読み方は一時の置き場への取り出し（作業木の読み込みと restore での解決し直しは無し）
  # lock file の無い木(lock file を commit する前の版)は照合せずに失敗
  # 最後の行は終了状態と照合した版(generation と sha256)
  scanDependencies = pkgs.writeShellScript "scan-dependencies" ''
    set -euo pipefail
    case ''${1:-HEAD} in
    -h | --help)
      echo "使い方: scan-dependencies [commit]"
      echo "  commit  その commit の木の lock file を照合する(既定は HEAD)"
      exit 0
      ;;
    -*)
      echo "使い方: scan-dependencies [commit]" >&2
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

    # osv-scanner 2.7 の読み込み先は OSV_SCANNER_LOCAL_DB_CACHE_DIRECTORY の osv-scalibr/<ecosystem>/all.zip
    # 置き場が外れたときの照合は非零の終了
    archive="$db/osv-scalibr/NuGet/all.zip"
    mkdir -p "''${archive%/*}"
    # Retry-After の求める待ち(秒)の出力
    # 値の全体の秒か HTTP 日時(RFC 9110 §5.6.7 の IMF-fixdate)としての読み取り
    # 過ぎた日時での 0 と読めない値と無いときの無出力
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
    # 再試行の持ち主はこの一か所だけ（curl の再試行は不使用）
    # 一時的な失敗は接続の失敗と時間切れと途中で切れた転送と 408・429・500・502・503・504 の応答
    # 上限を超えた本文(curl の 63)とそれ以外の応答は恒久的な失敗で再試行の対象外
    # 全ての試行と待ちの期限の osvFetchDeadlineSeconds の残りへの一回ごとの時間の上限の切り詰め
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

  # 利用者が ProjectReference で参照する src の利用者の床のコンパイラでの TFM ごとの build
  # netstandard2.0 の床は Roslyn 4.14(VS 17.14 と SDK 9.0.300)
  # net10.0 の床は SDK 10 の最初の版の Roslyn 5.0（SDK 10 の参照 pack の generator が Roslyn 5.0 を要るため）
  # SDK は 10 のままで Microsoft.Net.Compilers.Toolset の版へのコンパイラの差し替え
  # 出力の置き場は作業場所
  # 差し替えた依存の解決の commit 先は floor-locks/<コンパイラの版>/<project>/packages.lock.json
  # SDK 11 未満(TypeModeling の TFM の組が SDK 11 と違う版)の SDK 10 と SDK 9 での TypeModeling の restore
  # その解決の commit 先は sdk-locks/<SDK の主版>/TypeModeling/packages.lock.json
  # restore はそれと食い違うときに失敗(locked mode)
  # --update-locks は locked mode を外した lock file の書き直し
  # 実行の時機は依存か床の版の変更のとき（書き直した lock file は同じ commit に収録）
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
        return 1
      fi
      if ! grep -qi "microsoft.net.compilers.toolset/$compiler/.*csc" <<<"$output"; then
        echo "check-floor: $project の $framework の build が Roslyn $compiler のコンパイラを使っていない" >&2
        return 1
      fi
    }
    status=0
    floor 4.14.0 TypeModeling netstandard2.0 || status=1
    floor 5.0.0 TypeModeling net10.0 || status=1
    floor 5.0.0 TypeModeling.Testing net10.0 || status=1
    sdk() {
      local major=$1 dotnet=$2 output
      if ! output=$(DOTNET_NOLOGO=1 "$dotnet" restore src/TypeModeling/TypeModeling.csproj \
        --artifacts-path "$work/sdk$major" -p:RestoreLockedMode="$locked" --nologo -v quiet 2>&1); then
        printf '%s\n' "$output" >&2
        echo "check-floor: SDK $major での TypeModeling の restore が sdk-locks/$major/TypeModeling/packages.lock.json と食い違う" >&2
        return 1
      fi
    }
    sdk 10 ${pkgs.dotnetCorePackages.sdk_10_0}/bin/dotnet || status=1
    sdk 9 ${pkgs.dotnetCorePackages.sdk_9_0}/bin/dotnet || status=1
    exit "$status"
  '';

  verifyPushSteps = pkgs.writeShellScript "verify-push-steps" ''
    set -euo pipefail
    . ${collectedChecks}

    # 開始時と終了時の確認は作業木と HEAD の一致と HEAD の tree と verify-push が受け入れた候補の tree の一致
    # 目的は判定を送る候補のものにすること
    tree=''${VERIFY_PUSH_TREE:?verify-push-candidate は verify-push から呼ぶ}
    candidate() {
      local dirty
      dirty=$(git status --porcelain --untracked-files=normal) \
        || { echo "verify-push: 不成立。$1に git の状態を読めない" >&2; return 1; }
      if [ -n "$dirty" ] || [ "$(git rev-parse 'HEAD^{tree}')" != "$tree" ]; then
        echo "verify-push: 不成立。$1に作業木が送る候補(HEAD)と違う。変更を commit か stash して、送る候補の木で走らせる" >&2
        printf '%s\n' "$dirty" >&2
        return 1
      fi
    }
    candidate 開始時

    check restore - dotnet restore TypeModeling.slnx --locked-mode
    ${verifyChecks}
    # TypeModeling.Testing の振る舞い(solution の閉包の loader と fixture の solution を組む SolutionClosureConformance の検査)
    check "TypeModeling.Testing の振る舞い" build \
      dotnet tests/TypeModeling.Testing.Tests/bin/Debug/net10.0/TypeModeling.Testing.Tests.dll \
      --treenode-filter '${functionalTestFilter}' --no-ansi --disable-logo --no-progress
    # 構造の静的検査
    # 対象は自リポジトリへの検査の適用
    check "構造の静的検査" build \
      dotnet tests/TypeModeling.Testing.Tests/bin/Debug/net10.0/TypeModeling.Testing.Tests.dll \
      --treenode-filter '${structureTestFilter}' --no-ansi --disable-logo --no-progress
    # layer の参照の向きと公開の範囲と副作用の参照の禁止の ArchUnitNET の規則(標準 means/csharp/archunit-net.md)
    check "ArchUnitNET の規則" build \
      dotnet tests/TypeModeling.Architecture.Tests/bin/Debug/net10.0/TypeModeling.Architecture.Tests.dll \
      --no-ansi --disable-logo --no-progress
    # props の取り込みと診断を弱める設定の拒否の利用側を模した repository の build での確認
    check "利用側を模した repository の build" build \
      dotnet tests/TypeModeling.Analysis.Tests/bin/Debug/net10.0/TypeModeling.Analysis.Tests.dll \
      --no-ansi --disable-logo --no-progress
    check check-floor - ${checkFloor}

    check "終了時の候補の木の確認" - candidate 終了時
    # heavy-run の scope での scope のメモリの山の出力（acceptMemory を見直す根拠）
    if [ -n "''${HEAVY_RUN_SCOPE:-}" ]; then
      peak=$(cat "/sys/fs/cgroup$(sed -n 's/^0:://p' /proc/self/cgroup)/memory.peak")
      echo "verify-push: この受入の scope のメモリの山は $((peak / 1024 / 1024)) MiB" >&2
    fi
    report verify-push
  '';

  # 利用者が設定で参照し AnalyzerReleases に載らない診断 ID の一行ずつの出力
  # 抑止の行は「suppression<TAB>ID<TAB>抑止する診断の ID」
  # build の診断の行は「build<TAB>ID<TAB>MSBuild の task の名前(Error か Warning)」
  # 引数は Roslyn の assembly の置き場と analyzer の assembly と利用者が取り込む MSBuild のファイル(残りの全て)
  # 取り出し方は tests/TypeModeling.Analyzers.Tests/ImplementedRules.cs と同じで前回のタグの木にも同じ方法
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

  # 前回公開した版(origin が公開した版の順で最新の vX.Y.Z のタグ)と今の木の公開の契約の比較
  # 引数に次の版を渡したときは破壊に見合う上げ方かの照合も実施
  # 公開した版を確かめられない実行は比べずに失敗
  # 比べる版の無い初回の公開だけは --first-release で非適用として通過
  # 利用者は checkout を ProjectReference で参照し package を経ない前提
  # 公開 API の比較は assembly の検証(ApiCompat)
  # 診断 ID の比較は AnalyzerReleases の照合(architecture-standard means/csharp/publication の四つのうち機械で取れる三つ)
  # AnalyzerReleases に載らない抑止と build の診断の ID の比較はタグと今の木の実装からの取り出し
  # 診断を出す条件の変更は記録に現れないので版の上げ方は人の判断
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
    # 公開 API を持つ project
    # analyzer の assembly は利用者が型を参照しないので比較は診断 ID の記録だけ
    projects=(TypeModeling TypeModeling.Testing)
    releases=src/TypeModeling.Analyzers

    published=$(${publishedReleases})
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
    trap 'rm -rf "$work"' EXIT
    git clone --quiet --shared --no-checkout . "$base"
    git -C "$base" checkout --quiet --detach "$previous"
    echo "check-contract-changes: $previous と比べる"

    failed=0
    breaking=()
    fail() {
      echo "check-contract-changes: $1" >&2
      failed=1
    }

    # 表の行の「節の版<TAB>表<TAB>行」の形の列挙
    # 最初の版の見出しより前の行の置き場は第二引数の節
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

    # 一: タグの Shipped の版の節の書き換えの無さ
    # origin が公開していない版の節は比較の対象外
    while IFS= read -r section; do
      if ! grep -qxF "v$section" <<<"$published"; then
        echo "check-contract-changes: $previous の Shipped の $section の節は、origin がタグ v$section を公開していないので比べない"
        continue
      fi
      if ! cmp -s <(awk -F '\t' -v s="$section" '$1 == s' "$work/tag-shipped") <(awk -F '\t' -v s="$section" '$1 == s' "$work/shipped"); then
        fail "AnalyzerReleases.Shipped.md の $section の節が $previous から書き換わっている。出荷した節は追記だけにする"
      fi
    done < <(cut -f1 "$work/tag-shipped" | sed '/^$/d' | sort -u)

    # 二: タグまでに公開した診断 ID(タグの Shipped と Unshipped の New)の今の記録での存在
    published=$(cat "$work/tag-shipped" "$work/tag-unshipped" | awk -F '\t' '$2 == "New" { split($3, a, "|"); print a[1] }' | sort -u)
    recorded=$(cat "$work/shipped" "$work/unshipped" | awk -F '\t' '{ split($3, a, "|"); print a[1] }' | sort -u)
    missing=$(comm -23 <(printf '%s\n' "$published") <(printf '%s\n' "$recorded") | paste -sd ' ')
    [ -z "$missing" ] || fail "$previous までに公開した診断 ID $missing が今の記録に無い。消すなら Removed Rules に記す"

    # 三: タグの後に足した記録(タグのどちらのファイルにも無い行)の Removed と Changed は破壊
    while IFS=$'\t' read -r table row; do
      case $table in
      Removed | Changed) breaking+=("AnalyzerReleases の $table Rules の ''${row%%|*}") ;;
      esac
    done < <(comm -13 <(cut -f2,3 "$work/tag-shipped" "$work/tag-unshipped" | sort -u) <(cut -f2,3 "$work/shipped" "$work/unshipped" | sort -u))

    # 失敗したときだけの build の出力の表示
    build() {
      local output
      if ! output=$(dotnet build "$1" -c Release --nologo -v quiet 2>&1); then
        printf '%s\n' "$output" >&2
        echo "check-contract-changes: $1 の build に失敗した" >&2
        exit 1
      fi
    }

    # 四: AnalyzerReleases に載らない公開の診断 ID(抑止と利用者が取り込む MSBuild のファイルの build の診断)
    # ID ごとの「抑止する診断の ID」か「MSBuild の task の名前」の列挙
    # タグにあった ID の消失と並びの変化は破壊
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

    # project が TFM で参照する assembly の置き場のカンマ区切りの列挙
    # framework の参照が無いと ApiCompat は基底型と interface を辿れない状態
    references() {
      dotnet msbuild "$1" -p:TargetFramework="$2" -p:Configuration=Release -t:FindReferenceAssembliesForReferences \
        -getItem:ReferencePathWithRefAssemblies | jq -r '[.Items.ReferencePathWithRefAssemblies[].FullPath | sub("/[^/]*$"; "")] | unique | join(",")'
    }

    frameworks() {
      dotnet msbuild "$1" -getProperty:TargetFrameworks -getProperty:TargetFramework |
        jq -r '.Properties | if (.TargetFrameworks // "") != "" then .TargetFrameworks | split(";")[] else .TargetFramework end | gsub("\\s"; "") | select(. != "")' |
        sort -u
    }

    # 返す値は利用者の TFM(第一引数)に対して残りの TFM のうち NuGet が選ぶもの(上限以下で最も新しいもので net は netstandard より先)
    # 無ければ空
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

    # 公開 API
    # TFM ごとの比較の相手は前回その TFM の利用者が使った build(前回の TFM のうち nearest が選ぶもの)
    # 前回に当たる TFM が無い TFM は比較の対象外
    # 前回にあって今は無い TFM は破壊
    # 意図した破壊の置き場は src/<project>/CompatibilitySuppressions.<TFM>.xml の抑制(--accept-breaking での書き出し)
    # その抑制の項目も破壊の数に算入
    # 抑制の Left は前回の版の名前なので次の版を出した後は不要な抑制として照合が失敗し削除の対象
    # 今の版の TFM の間でも nearest が選ぶ低い TFM との比較
    # 目的は低い TFM の build に対して compile した assembly の高い TFM の build での動作
    # これは版の上げ方で許されない破壊なので不通過のときは失敗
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
        # 不要な抑制だけの ApiCompat の終了 code は 0 なので出力の文言での判定
        if ! DOTNET_CLI_UI_LANGUAGE=en dotnet tool execute Microsoft.DotNet.ApiCompat.Tool@10.0.405 --yes -- "''${args[@]}" 2>&1 | tee "$work/apicompat"; then
          fail "$project の $tfm の公開 API の照合が通らない(上の ApiCompat の出力)。意図した破壊なら --accept-breaking を付けて抑制を書き出し、変更に含める"
        elif [ "$accept" -eq 0 ] && grep -q 'Unnecessary suppressions found' "$work/apicompat"; then
          fail "$suppression に、$previous との比較では不要な抑制がある(上の ApiCompat の出力)。その抑制を消す"
        fi
        if [ -f "$suppression" ] && ! grep -q '<Suppression>' "$suppression"; then
          rm "$suppression"
        elif [ -f "$suppression" ]; then
          # 書き出した抑制の CSharpier の書式への一致(verify の csharpier check の対象)
          [ "$accept" -eq 0 ] || csharpier format "$suppression" >/dev/null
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
        # 上げる位置は 1.0 より前は minor で以後は major(左端の 0 でない位置)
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

    # 作業木と HEAD の一致の確認と HEAD の tree の受入の本体への受け渡し
    # 目的は判定を送る候補(HEAD の commit)のものにすること
    dirty=$(git status --porcelain --untracked-files=normal)
    if [ -n "$dirty" ]; then
      echo "verify-push: 不成立。作業木が送る候補(HEAD)と違う。変更を commit か stash して、送る候補の木で走らせる" >&2
      printf '%s\n' "$dirty" >&2
      exit 1
    fi
    candidate=$(git rev-parse --verify 'HEAD^{commit}')
    tree=$(git rev-parse 'HEAD^{tree}')

    # 依存を変えた候補だけでの候補の commit の lock file と既知脆弱性の照合
    # 実行は合格を内容で再利用する受入の外で毎回（照合が版を固定しない OSV のデータベースを読むため）
    # リリースの前は scan-dependencies の直接の実行
    # 照合が落ちた候補でも受入の本体を実行（一回の走行で両方の結果を返すため）
    # 中断の trap は受入の本体の後始末を待ってからの終了
    trap 'exit 130' INT TERM HUP
    scanned=0
    base=$(git merge-base "$candidate" origin/develop)
    if [ -n "$(git diff --name-only "$base" "$candidate" -- '*packages.lock.json')" ]; then
      ${scanDependencies} "$candidate" || scanned=$?
    fi

    echo "verify-push: 送る候補 $candidate を受け入れる" >&2
    # 外側の shell の devenv の変数の除去と受入の木の devenv.nix の評価
    accept=(env -u DEVENV_ROOT -u DEVENV_DOTFILE -u DEVENV_STATE -u DEVENV_PROFILE -u DEVENV_RUNTIME
      -u DEVENV_TASK_FILE -u DEVENV_TASKS -u DEVENV_CMDLINE VERIFY_PUSH_TREE="$tree"
      devenv shell -- verify-push-candidate)
    # 開発機での heavy-run accept による受入の自分の scope への配置
    # 実行の場所は作業木の兄弟の一時の clone への取り出し
    # 同じ内容の合格の再利用
    # heavy-run の無い環境(CI など)での実行の場所はこの作業木
    # 受入の build では node の再利用と compiler server を不使用
    # 理由は scope の外で先に動く MSBuild の node と compiler server のメモリが scope の上限と山に入らないこと
    if command -v heavy-run >/dev/null; then
      accept=(heavy-run accept --memory ${acceptMemory} -- env MSBUILDDISABLENODEREUSE=1 UseSharedCompilation=false "''${accept[@]}")
    fi
    accepted=0
    "''${accept[@]}" </dev/null || accepted=$?
    if [ "$scanned" -ne 0 ]; then
      echo "verify-push: 不合格 scan-dependencies（終了状態 $scanned）" >&2
    fi
    exit $((accepted != 0 ? accepted : scanned))
  '';
in
{
  # 作業中の確認
  # 使う場面は触れた性質が build と analyzer と in-process のテストに収まるとき
  scripts.verify.exec = ''
    exec ${limit 600} ${verifySteps}
  '';

  # 受入を決める入口
  # 実行は送る候補(develop への統合とリリース)に対する一度だけ（同じ内容での繰り返しは無し）
  # 実行の条件は作業木と送る候補(HEAD の commit)の一致
  # 中身はその木の devenv での候補自身の verify-push-candidate の実行
  # 開発機での実行の場所は heavy-run accept の一時の clone と scope（外からの heavy-run での包みは無し）
  scripts.verify-push.exec = ''
    exec ${limit 3600} ${acceptCandidate}
  '';

  # 受入の本体
  # 呼び出し元は受入の木の中の verify-push
  scripts.verify-push-candidate.exec = ''
    exec ${verifyPushSteps}
  '';

  # 前回公開した版との公開の契約の照合
  # 実行の時機はリリースの前で次の版を引数に指定(check-contract-changes 0.6.0)
  # 実行の場所は origin に届く場所（公開した版の確認は origin のタグ）
  scripts.check-contract-changes.exec = ''
    exec ${limit 1200} ${checkContractChanges} "$@"
  '';

  # 床のコンパイラ(netstandard2.0 は Roslyn 4.14 で net10.0 は Roslyn 5.0)での src の build
  # verify-push からの実行も有り
  # 使う場面は床に関わる変更の作業中
  # --update-locks の指定のときは floor-locks と sdk-locks の lock file の書き直し
  scripts.check-floor.exec = ''
    exec ${limit 600} ${checkFloor} "$@"
  '';

  # lock file の依存の既知脆弱性の照合
  # 依存を変えた候補では verify-push からの実行も有り
  # リリースの前の実行
  # 照合の対象は引数の commit の木の lock file で引数が無いときは HEAD の lock file
  scripts.scan-dependencies.exec = ''
    exec ${limit 600} ${scanDependencies} "$@"
  '';

  # 分析: 統合先との分岐点から変更した行の mutation
  # 実行は作業の終わりの一度で結果の読み込みは完了の報告の前
  # 受入とは別の走行で未検出数と終了状態を保存
  # 受入・commit・push・統合は止めない走行
  # 対象は mutationPairs の全対で変更の影響範囲の選別は mutation-dotnet の担当
  # 終了状態の 2 は未検出の存在
  # 終了状態の 1 は報告か差分の読み込みの失敗
  # 終了状態の 3 は mutation-dotnet が未分析として残した影響の関係の存在
  # 終了状態の 4 は判定の無い mutant の残存
  # mutation-dotnet の run の中断での終了はその状態(129 と 130 と 143)
  scripts.mutation-changed-lines.exec = ''
    set -euo pipefail

    # 比較の基点
    # upstream が無い枝の基点は統合ブランチ origin/develop から分かれた点
    # 基点や差分を取れない実行は set -e での失敗（変更した行が無い実行と区別できないため）
    if upstream=$(git rev-parse --abbrev-ref --symbolic-full-name '@{upstream}' 2>/dev/null); then
      base=$(git merge-base HEAD "$upstream")
    else
      base=$(git merge-base HEAD origin/develop)
    fi

    projects=()
    test_projects=()
    while read -r project test_project; do
      [ -n "$project" ] || continue
      projects+=("$project")
      test_projects+=("$test_project")
    done <<<'${mutationPairs}'

    output=.mutation-output/changed-lines
    report=$output/reports/mutation-report.json
    unanalyzed=$output/unanalyzed
    mkdir -p "$output"
    rm -f "$report" "$unanalyzed"
    # mutation-dotnet v0.17.0 の run の判定の無い mutant を残した終了は 3(run.state が unjudged)
    # SIGHUP・SIGINT・SIGTERM での中断は部分の報告を書いた後の 129・130・143 での終了
    # この入口の 3 は mutation-dotnet が未分析として残した影響の関係
    # そのため run の 3 は報告の判定の後に 4 へ読み替え
    # 中断は報告を判定せずにその状態での終了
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

    # --changed-lines の生成は変更した行に重なる mutant だけ
    # その生存と未被覆の集計は changed-lines の担当
    # changed-lines の終了の 2 は未検出の存在
    # changed-lines の終了の 1 は報告か差分の読み込みの失敗か未検出が無く判定の無い mutant の存在
    judged=0
    mutation-dotnet changed-lines --report "$report" --since "$base" || judged=$?
    # 未分析の関係は run.selection[].unanalysed の対象と関係と file の一行ずつ
    # --changed-lines が変更した行の外(テスト・build の入力・参照する project・削除・変えていない呼び出し元)に残した影響
    jq --raw-output '.run.selection[] | .target as $target
      | .unanalysed[] | .relation as $relation | .paths[] | "\($target)\t\($relation)\t\(.)"' "$report" >"$unanalyzed"
    if [ "$status" -eq 3 ] && [ "$judged" -ne 2 ]; then
      echo "mutation-changed-lines: 判定の無い mutant が残ったため状態 4 で終わる。同じ入口の再実行は --with-baseline で判定済みを継ぎ、残りだけを試す" >&2
      exit 4
    fi
    [ "$judged" -eq 0 ] || exit "$judged"
    if [ -s "$unanalyzed" ]; then
      echo "mutation-changed-lines: mutation-dotnet が未分析として残した影響の関係を $unanalyzed に書いた" >&2
      exit 3
    fi
  '';

  # 分析: テストが実行していない行と分岐の一覧(標準 means/csharp/coverlet-mtp.md)
  # 計測は coverlet.MTP で出力は coverageTests の名前ごとの Cobertura
  # 計測の対象は TypeModeling の assembly でテストの assembly は対象の外
  # 未実行の行と一部の側だけ実行した分岐の一覧の置き場は .coverage-output/uncovered
  # 一覧の一行の中身は file と行と種類(line か branch)と到達(到達した分岐の数と全ての分岐の数)
  # 一覧は手がかりで受入・commit・push・統合は止めない走行
  # build かテストの失敗での終了はその状態
  # 終了状態の 1 は Cobertura の欠落か行の無い Cobertura
  scripts.coverage.exec = ''
    set -euo pipefail

    output=.coverage-output
    rm -rf "$output"
    mkdir -p "$output"
    ${analysis 1800} ${coverageSteps} "$output"

    reports=()
    while read -r name test_assembly; do
      [ -n "$name" ] || continue
      report=$(find "$output/$name" -name 'coverage.cobertura.*xml' -print -quit)
      if [ -z "$report" ] || ! grep -q '<line ' "$report"; then
        echo "coverage: $name の Cobertura が無いか行を一つも持たない" >&2
        exit 1
      fi
      reports+=("$report")
    done <<<'${coverageTests}'

    # Cobertura の class の filename と line の hits と condition-coverage からの抜き出し
    # filename の基点は Cobertura ごとの source で出力の基点は repository root
    # 同じ行を複数のテストの assembly が数えるときの採用は実行の回数の和と最も多く到達した分岐の数
    ${pkgs.gawk}/bin/gawk -v root="$PWD/" '
      FNR == 1 { source = "" }
      match($0, /<source>([^<]*)<\/source>/, m) { source = m[1] }
      match($0, /<class [^>]*filename="([^"]*)"/, m) {
        file = (m[1] ~ /^\// ? m[1] : source m[1])
        if (index(file, root) == 1) file = substr(file, length(root) + 1)
      }
      match($0, /<line [^>]*number="([0-9]+)"[^>]*hits="([0-9]+)"/, m) {
        key = file "\t" m[1]
        hits[key] += m[2]
        if (match($0, /condition-coverage="([0-9.]+)% \(([0-9]+\/[0-9]+)\)"/, c) && (!(key in branch) || c[1] + 0 > best[key])) {
          best[key] = c[1] + 0
          branch[key] = c[2]
        }
      }
      END {
        for (key in hits) {
          if (hits[key] == 0) print key "\tline\t0"
          else if ((key in branch) && best[key] + 0 < 100) print key "\tbranch\t" branch[key]
        }
      }' "''${reports[@]}" | sort -t "$(printf '\t')" -k1,1 -k2,2n >"$output/uncovered"
    printf 'coverage: 未実行の行 %s 件と一部の側だけ実行した分岐 %s 件を %s に書いた\n' \
      "$(grep -c "$(printf '\t')line$(printf '\t')" "$output/uncovered" || true)" \
      "$(grep -c "$(printf '\t')branch$(printf '\t')" "$output/uncovered" || true)" \
      "$output/uncovered"
  '';

  # 分析: 全対の全量の mutation
  # 引数は答える問いで起動はそれが要るときだけの明示
  # 受入とは別の走行で受入・commit・push・統合は止めない走行
  # 実行の対象は作業ツリーに差分の無い commit だけ（再現のため）
  # 未検出 mutant の file・演算子・置換・元の行の内容の鍵での保存
  # 前回の全量から増えた分の backlog への追記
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
    # runner-exit は mutation-dotnet の終了状態
    # exit は集計を含むこの入口全体の終了状態
    trap 'echo "$?" >"$output/exit"' EXIT
    # 中断と取り消しで終わる走行もその状態を exit に保存
    trap 'exit 130' INT
    trap 'exit 143' TERM
    trap 'exit 129' HUP

    # 上限で取り消した走行の報告は不使用で終了状態を残した失敗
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

    # 変異の生成が 0 件の全量: 対象の指定の外れ
    generated=$(jq '[.files[].mutants[]] | length' "$report")
    if [ "$generated" -eq 0 ]; then
      echo "mutation-full: 変異の生成が 0 件のため失敗とする" >&2
      exit 1
    fi

    # 照合の鍵は file・演算子・置換・元の行の内容（行番号のずれで同じ mutant を新規と数えないため）
    jq --arg top "$(git rev-parse --show-toplevel)/" '(.projectRoot | rtrimstr("/")) as $root
      | [.files | to_entries[]
          | ($root + "/" + .key | ltrimstr($top)) as $file
          | (.value.source | split("\n")) as $lines
          | .value.mutants[]
          | select(.status == "Survived" or .status == "NoCoverage")
          | {file: $file, line: .location.start.line, mutator: .mutatorName, replacement, status,
             code: ($lines[.location.start.line - 1] // "" | gsub("^\\s+|\\s+$"; ""))}]' "$report" >"$current"

    # 同じ鍵の未検出が複数あるときの新規の数は前回より増えた個数だけ(集合でなく多重集合での比較)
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
