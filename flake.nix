{
  description = "SulStrap, a Roblox bootstrapper that launches Roblox through Sober on Linux";

  inputs.nixpkgs.url = "github:NixOS/nixpkgs/nixos-unstable";
  inputs.self.submodules = true;

  outputs =
    { self, nixpkgs }:
    let
      systems = [
        "x86_64-linux"
        "aarch64-linux"
      ];
      forAllSystems = f: nixpkgs.lib.genAttrs systems (system: f nixpkgs.legacyPackages.${system});
      version = builtins.head (
        builtins.elemAt (builtins.split "<SulStrapVersion>([0-9.]+)</SulStrapVersion>" (builtins.readFile ./Directory.Build.props)) 1
      );
    in
    {
      packages = forAllSystems (pkgs: rec {
        sulstrap = pkgs.callPackage ./nix/package.nix { };
        sulstrap-git = (sulstrap.override { nugetDeps = ./nix/deps.json; }).overrideAttrs {
          inherit version;
          src = self;
        };
        default = sulstrap;
      });

      nixosModules.default = import ./nix/nixos-module.nix self;
      nixosModules.sulstrap = self.nixosModules.default;

      homeModules.default = import ./nix/home-module.nix self;
      homeModules.sulstrap = self.homeModules.default;
      homeManagerModules = self.homeModules;

      overlays.default = final: prev: {
        sulstrap = self.packages.${final.stdenv.hostPlatform.system}.sulstrap;
      };

      devShells = forAllSystems (pkgs: {
        default = pkgs.mkShell {
          inputsFrom = [ self.packages.${pkgs.stdenv.hostPlatform.system}.sulstrap-git ];
          packages = [
            pkgs.cargo
            pkgs.rustc
          ];
        };
      });

      formatter = forAllSystems (pkgs: pkgs.nixfmt);
    };
}
