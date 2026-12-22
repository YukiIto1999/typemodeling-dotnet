{ pkgs, ... }:

let
  # 変異対象の project と、それを検査するテスト project の対。一行一対
  mutationPairs = ''
    src/TypeModeling/TypeModeling.csproj tests/TypeModeling.Tests/TypeModeling.Tests.csproj
    src/TypeModeling.Analyzers/TypeModeling.Analyzers.csproj tests/TypeModeling.Analyzers.Tests/TypeModeling.Analyzers.Tests.csproj
    src/TypeModeling.Testing/TypeModeling.Testing.csproj tests/TypeModeling.Testing.Tests/TypeModeling.Testing.Tests.csproj
    src/TypeModeling.Testing.Host/TypeModeling.Testing.Host.csproj tests/TypeModeling.Testing.Tests/TypeModeling.Testing.Tests.csproj
  '';
  # mutation の worker 数。既定の論理 core の半分では、作業機で並行する検証と合わせてメモリが逼迫する
  mutationConcurrency = "2";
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
  # 分析は受入と作業中の確認より低い優先度で走らせる
  lowPriority = "${pkgs.coreutils}/bin/nice -n 19";

  # build と analyzer の検査、in-process のテスト
  verifySteps = pkgs.writeShellScript "verify-steps" ''
    set -euo pipefail

    DOTNET_PROCESSOR_COUNT=1 dotnet build TypeModeling.slnx --no-restore

    for test_assembly in \
      tests/TypeModeling.Tests/bin/Debug/net10.0/TypeModeling.Tests.dll \
      tests/TypeModeling.Analyzers.Tests/bin/Debug/net10.0/TypeModeling.Analyzers.Tests.dll
    do
      dotnet "$test_assembly" --no-ansi --disable-logo --no-progress
    done
  '';

  # lock file の依存を OSV の既知脆弱性と照合する。検出があれば非零で終わる
  scanDependencies = pkgs.writeShellScript "scan-dependencies" ''
    set -euo pipefail
    # 照合する lock file は git が追跡するものを明示して渡す。
    # 受入の worktree は外側の checkout が無視する .devenv の下にあり、osv-scanner の再帰の走査は .gitignore に従ってその木を丸ごと飛ばすため
    args=()
    while IFS= read -r -d "" lockfile; do
      args+=(--lockfile "$lockfile")
    done < <(git ls-files -z -- '*packages.lock.json')
    ${pkgs.osv-scanner}/bin/osv-scanner scan source "''${args[@]}"
  '';

  verifyPushSteps = pkgs.writeShellScript "verify-push-steps" ''
    set -euo pipefail

    # 判定を送る候補(HEAD)のものにするため、開始時と終了時に作業木が HEAD と同じで、HEAD の tree が開始時から変わっていないことを確かめる
    tree=$(git rev-parse 'HEAD^{tree}')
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

    # 依存を変えた候補だけ、lock file を既知脆弱性と照合する。リリースの前は scan-dependencies を直に走らせる
    base=$(git merge-base HEAD origin/develop)
    if [ -n "$(git diff --name-only "$base" -- '*packages.lock.json')" ]; then
      ${scanDependencies}
    fi

    ${verifySteps}
    # 自リポジトリへの検査の適用(ADR 0004)と、fixture の solution を組む SolutionClosureConformance の検査
    dotnet tests/TypeModeling.Testing.Tests/bin/Debug/net10.0/TypeModeling.Testing.Tests.dll \
      --no-ansi --disable-logo --no-progress
    # props の取り込みと診断を弱める設定の拒否を、利用側を模した repository の build で確かめる
    dotnet tests/TypeModeling.Analysis.Tests/bin/Debug/net10.0/TypeModeling.Analysis.Tests.dll \
      --no-ansi --disable-logo --no-progress

    candidate 終了時
  '';

  acceptCandidate = pkgs.writeShellScript "accept-candidate" ''
    set -euo pipefail

    candidate=$(git rev-parse --verify 'HEAD^{commit}')
    accept="$DEVENV_STATE/accept"
    tree="$accept/typemodeling-dotnet"
    mkdir -p "$accept"
    exec 9>"$accept/lock"
    ${pkgs.util-linux}/bin/flock 9
    git worktree prune
    [ -e "$tree/.git" ] || git worktree add --quiet --detach "$tree" "$candidate"
    git -C "$tree" checkout --quiet --detach --force "$candidate"
    git -C "$tree" clean -ffdq
    echo "verify-push: 送る候補 $candidate を $tree で受け入れる" >&2
    cd "$tree"
    # 外側の shell の devenv の変数を外し、候補の木の devenv.nix を評価させる
    env -u DEVENV_ROOT -u DEVENV_DOTFILE -u DEVENV_STATE -u DEVENV_PROFILE -u DEVENV_RUNTIME \
      -u DEVENV_TASK_FILE -u DEVENV_TASKS -u DEVENV_CMDLINE \
      devenv shell -- bash -c 'dotnet restore TypeModeling.slnx --locked-mode && verify-push-candidate' 9>&- </dev/null
  '';
in
{
  # 作業中の確認。触れた性質が build、analyzer、in-process のテストに収まるときに使う
  scripts.verify.exec = ''
    exec ${limit 600} ${verifySteps}
  '';

  # この入口が受入を決める。送る候補(develop への統合、リリース)に対して一度走らせ、同じ内容で繰り返さない。
  # 送る候補(HEAD の commit)を $DEVENV_STATE/accept/typemodeling-dotnet に detach した worktree へ取り出し、
  # その木の devenv で候補自身の verify-push-candidate を走らせる。作業木の未コミットの変更は候補に混ざらない。
  # 長く走るコマンドには錠の fd を渡さない
  scripts.verify-push.exec = ''
    exec ${limit 1800} ${acceptCandidate}
  '';

  # 受入の本体。verify-push が候補の worktree の中で呼ぶ
  scripts.verify-push-candidate.exec = ''
    exec ${verifyPushSteps}
  '';

  # lock file の依存の既知脆弱性の照合。依存を変えた候補では verify-push も走らせる。リリースの前に走らせる
  scripts.scan-dependencies.exec = ''
    exec ${scanDependencies}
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
    ${limit 3600} ${lowPriority} mutation-dotnet run \
      --project "$(IFS=,; echo "''${projects[*]}")" \
      --test-project "$(IFS=,; echo "''${test_projects[*]}")" \
      --since "$base" --changed-lines --omit-ignored '${mutationOmittedIgnored}' \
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
    ${limit 14400} ${lowPriority} mutation-dotnet run \
      --project "$(IFS=,; echo "''${projects[*]}")" \
      --test-project "$(IFS=,; echo "''${test_projects[*]}")" \
      --omit-ignored '${mutationOmittedIgnored}' \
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
