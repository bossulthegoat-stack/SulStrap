self:
{
  config,
  lib,
  pkgs,
  ...
}:

let
  cfg = config.programs.sulstrap;
  desktopEntry = "io.github.KloBraticc.SulStrap.desktop";
  schemes = [
    "x-scheme-handler/roblox"
    "x-scheme-handler/roblox-player"
    "x-scheme-handler/roblox-studio"
    "x-scheme-handler/roblox-studio-auth"
    "x-scheme-handler/sulstrap"
  ];
in
{
  options.programs.sulstrap = {
    enable = lib.mkEnableOption "SulStrap, a Roblox bootstrapper that launches Roblox through Sober";

    package = lib.mkOption {
      type = lib.types.package;
      default = self.packages.${pkgs.stdenv.hostPlatform.system}.sulstrap;
      defaultText = lib.literalExpression "sulstrap.packages.\${pkgs.stdenv.hostPlatform.system}.sulstrap";
      description = "The SulStrap package to install.";
    };

    openRobloxLinks = lib.mkOption {
      type = lib.types.bool;
      default = false;
      description = "Open roblox:// and sulstrap:// links from the browser with SulStrap through a Home Manager managed mimeapps.list. SulStrap registers these links itself when this is off.";
    };
  };

  config = lib.mkIf cfg.enable {
    home.packages = [ cfg.package ];

    xdg.mimeApps = lib.mkIf cfg.openRobloxLinks {
      enable = lib.mkDefault true;
      defaultApplications = lib.genAttrs schemes (_: desktopEntry);
    };
  };
}
