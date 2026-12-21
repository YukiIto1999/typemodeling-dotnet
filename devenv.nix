{ pkgs, inputs, ... }:

{
  # 受入と分析の入口
  imports = [ ./verification.nix ];

  packages = [
    # 既定は SDK 11(net11.0 を含む全ての TFM の build)。net10.0 のテストは同梱の runtime 10 で走る
    (pkgs.dotnetCorePackages.combinePackages [
      pkgs.dotnetCorePackages.sdk_11_0
      pkgs.dotnetCorePackages.sdk_10_0
    ])
    pkgs.csharpier
    pkgs.just
    pkgs.git
    pkgs.jq
    # 既知脆弱性の判定。lock file を OSV と照合する(標準 tools/build/osv-scanner.md)
    pkgs.osv-scanner
  ];

  env = {
    DOTNET_CLI_TELEMETRY_OPTOUT = "1";
    DOTNET_NOLOGO = "1";
  };

  # release タグの commit で固定した mutation-dotnet を、build が相対参照する typemodeling-dotnet と
  # 兄弟の directory へ写して一度だけ build し、引数をそのまま渡して実行する
  scripts.mutation-dotnet.exec = ''
    set -euo pipefail

    tool_root="$DEVENV_STATE/mutation-dotnet/${inputs.mutation-dotnet.rev}-${inputs.mutation-dotnet-upstream.rev}"
    if [ ! -f "$tool_root/built" ]; then
      rm -rf "$tool_root"
      mkdir -p "$tool_root"
      cp -R --no-preserve=mode ${inputs.mutation-dotnet} "$tool_root/mutation-dotnet"
      cp -R --no-preserve=mode ${inputs.mutation-dotnet-upstream} "$tool_root/typemodeling-dotnet"
      dotnet build "$tool_root/mutation-dotnet/src/Mutation.Cli/Mutation.Cli.csproj" --nologo --verbosity quiet >&2
      touch "$tool_root/built"
    fi
    exec dotnet "$tool_root/mutation-dotnet/src/Mutation.Cli/bin/Debug/net10.0/Mutation.Cli.dll" "$@"
  '';
}
