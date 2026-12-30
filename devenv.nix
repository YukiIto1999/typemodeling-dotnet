{ pkgs, inputs, ... }:

{
  # 受入と分析の入口
  # 別の file に置く理由は入口だけの判定器としての宣言(.gitattributes の judge)
  imports = [ ./verification.nix ];

  packages = [
    # 既定は SDK 11(net11.0 を含む全ての TFM の build)
    # net10.0 のテストの実行は同梱の runtime 10
    # csharpier が PATH の dotnet で起動するときの runtime 11 も SDK 11 に同梱
    (pkgs.dotnetCorePackages.combinePackages [
      pkgs.dotnetCorePackages.sdk_11_0
      pkgs.dotnetCorePackages.sdk_10_0
    ])
    pkgs.csharpier
    pkgs.git
    pkgs.jq
    # 既知脆弱性の判定での lock file と OSV の照合(標準 means/osv-scanner.md)
    pkgs.osv-scanner
  ];

  env = {
    DOTNET_CLI_TELEMETRY_OPTOUT = "1";
    DOTNET_NOLOGO = "1";
    # dotnet test が net10.0 のテストに使う NuGet の apphost のこの shell の glibc での起動(NixOS の nix-ld)
    # 理由は nix-ld の既定の loader である system の glibc が古い host での起動の失敗
    NIX_LD = pkgs.stdenv.cc.bintools.dynamicLinker;
  };

  # release タグの commit で固定した mutation-dotnet と build が相対参照する typemodeling-dotnet の兄弟の directory への写し
  # 一度だけの build と引数をそのまま渡す実行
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
