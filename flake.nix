{
  description = "osu-cc - custom client for osu!lazer";

  inputs.nixpkgs.url = "nixpkgs";

  outputs = {
    self,
    nixpkgs,
  }: let
    systems = ["x86_64-linux" "aarch64-linux" "aarch64-darwin" "x86_64-darwin"];
    forAllSystems = f: nixpkgs.lib.genAttrs systems (system: f (import nixpkgs {inherit system;}));
  in {
    formatter = forAllSystems (pkgs: pkgs.nixfmt);

    devShells = forAllSystems (pkgs: let
      inherit (pkgs.stdenv.hostPlatform) isLinux;
      sdk = pkgs.dotnet-sdk_10;
      tools = with pkgs; [ python314 uv bun nodejs_24 curl ] ++ pkgs.lib.optionals isLinux [ libseccomp ];
      runtimeLibs = with pkgs; [ ffmpeg ] ++ pkgs.lib.optionals isLinux [
        libGL
        vulkan-loader
        wayland
        libxkbcommon
        libx11
        libxcursor
        libxext
        libxi
        libxrandr
        libxcb
        alsa-lib
        pipewire
      ];
      linuxEnvSetup = pkgs.lib.optionalString isLinux ''
        export LD_LIBRARY_PATH="${pkgs.lib.makeLibraryPath runtimeLibs}''${LD_LIBRARY_PATH:+:$LD_LIBRARY_PATH}"
        export ALSA_PLUGIN_DIR="${pkgs.pipewire}/lib/alsa-lib"
      '';
    in {
      default = pkgs.mkShell {
        packages = [sdk] ++ tools ++ runtimeLibs ++ [
          (pkgs.writeShellScriptBin "run-osu" ''
            ${linuxEnvSetup}
            dotnet run --project osu.Desktop -c Release
          '')
        ] ++ pkgs.lib.optionals pkgs.stdenv.hostPlatform.isDarwin [
          (pkgs.writeShellScriptBin "build-osu-app" ''
            exec "$(git rev-parse --show-toplevel)/tools/build-macos-app.sh" "$@"
          '')
        ];

        env = {
          DOTNET_ROOT = "${sdk}/share/dotnet";
          DOTNET_NOLOGO = "1";
          DOTNET_CLI_TELEMETRY_OPTOUT = "1";
        };

        shellHook = ''
          export DOTNET_CLI_HOME="''${XDG_CACHE_HOME:-$HOME/.cache}/dotnet"
          export NUGET_PACKAGES="''${DOTNET_CLI_HOME}/NuGet/packages"
          ${linuxEnvSetup}
        '';
      };
    });

    checks = forAllSystems (pkgs: let
      sdk = pkgs.dotnet-sdk_8;
    in {
      default = self.packages.${pkgs.system}.default;

      format = pkgs.stdenv.mkDerivation {
        name = "osucc-format-check";
        src = self;
        nativeBuildInputs = [sdk];
        buildPhase = ''
          dotnet restore osucc.sln --use-lock-file --locked-mode
          dotnet format osucc.sln --verify-no-changes --no-restore
        '';
        installPhase = "mkdir -p $out";
      };
    });
  };
}
