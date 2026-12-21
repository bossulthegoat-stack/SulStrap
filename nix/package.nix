{
  lib,
  stdenv,
  buildDotnetModule,
  dotnetCorePackages,
  fetchFromGitHub,
  rustPlatform,
  autoPatchelfHook,
  jq,
  nix-update-script,
  alsa-lib,
  dbus,
  fontconfig,
  freetype,
  glib,
  gst_all_1,
  icu,
  libGL,
  libICE,
  libSM,
  libX11,
  libXcomposite,
  libXcursor,
  libXdamage,
  libXext,
  libXfixes,
  libXi,
  libXrandr,
  libXrender,
  libxkbcommon,
  libdrm,
  libpulseaudio,
  mesa,
  openssl,
  vulkan-loader,
  wayland,
  zlib,
  nugetDeps ? ./deps-release.json,
}:

let
  runtimeLibraries = [
    alsa-lib
    dbus
    fontconfig
    freetype
    glib
    gst_all_1.gstreamer
    gst_all_1.gst-plugins-base
    icu
    libGL
    libICE
    libSM
    libX11
    libXcomposite
    libXcursor
    libXdamage
    libXext
    libXfixes
    libXi
    libXrandr
    libXrender
    libxkbcommon
    libdrm
    libpulseaudio
    mesa
    openssl
    vulkan-loader
    wayland
    zlib
  ];
in
buildDotnetModule (finalAttrs: {
  pname = "sulstrap";
  version = "1.1.3.7";

  src = fetchFromGitHub {
    owner = "KloBraticc";
    repo = "SulStrap";
    tag = "v${finalAttrs.version}";
    fetchSubmodules = true;
    hash = "sha256-YQvMuL//uUuFKGaOMfuDWNHAfnHx1s0BjgzGfVLweug=";
  };

  projectFile = "src/SulStrap.Cross/SulStrap.Cross.csproj";
  inherit nugetDeps;

  dotnet-sdk = dotnetCorePackages.sdk_11_0;
  dotnet-runtime = null;
  selfContainedBuild = true;

  executables = [ "SulStrap" ];

  nativeBuildInputs = [
    autoPatchelfHook
    jq
  ];
  buildInputs = [ (lib.getLib stdenv.cc.cc) ] ++ runtimeLibraries;
  runtimeDeps = runtimeLibraries;
  autoPatchelfIgnoreMissingDeps = [ "*" ];

  postPatch = ''
    jq '.sdk.version = "${finalAttrs.dotnet-sdk.version}" | .sdk.rollForward = "latestFeature" | .sdk.allowPrerelease = true' \
      global.json > global.json.nix
    mv global.json.nix global.json
  '';

  preConfigure = ''
    dotnetFlags+=("-p:SulStrapLinuxPackagingRoot=$PWD/.nix-artifacts/")
  '';

  dotnetBuildFlags = [ "-p:VoidImageLibrary=${finalAttrs.passthru.voidimage}/lib/libvoidimage.so" ];
  dotnetInstallFlags = [
    "-p:PublishSingleFile=false"
    "-p:IncludeAllContentForSelfExtract=false"
    "-p:DebugType=None"
    "-p:DebugSymbols=false"
    "-p:VoidImageLibrary=${finalAttrs.passthru.voidimage}/lib/libvoidimage.so"
  ];

  env = {
    SULSTRAP_VOIDIMAGE_NO_ZIG = "1";
    SULSTRAP_EDITOR_COMPILER = "${stdenv.cc}/bin/cc";
  };

  postInstall = ''
    for library in uc i18n data; do
      if [ -e $out/lib/sulstrap/libicu$library.so.72.1.0.3 ]; then
        ln -s libicu$library.so.72.1.0.3 $out/lib/sulstrap/libicu$library.so.72
      fi
    done
    install -Dm644 build/Packaging/Linux/sulstrap.desktop \
      $out/share/applications/io.github.KloBraticc.SulStrap.desktop
    substituteInPlace $out/share/applications/io.github.KloBraticc.SulStrap.desktop \
      --replace-fail "Exec=sulstrap" "Exec=$out/bin/sulstrap"
    install -Dm644 src/SulStrap.App/SulStrap.png \
      $out/share/icons/hicolor/256x256/apps/io.github.KloBraticc.SulStrap.png
    install -Dm644 build/Packaging/Linux/io.github.KloBraticc.SulStrap.metainfo.xml \
      $out/share/metainfo/io.github.KloBraticc.SulStrap.metainfo.xml
  '';

  postFixup = ''
    ln -s SulStrap $out/bin/sulstrap
  '';

  passthru = {
    voidimage = rustPlatform.buildRustPackage {
      pname = "voidimage";
      inherit (finalAttrs) version src;
      cargoRoot = "native/voidimage";
      buildAndTestSubdir = "native/voidimage";
      cargoLock.lockFile = "${finalAttrs.src}/native/voidimage/Cargo.lock";
      doCheck = false;
    };
    updateScript = nix-update-script { };
  };

  meta = {
    description = "Roblox bootstrapper that launches Roblox through Sober on Linux";
    homepage = "https://github.com/KloBraticc/Voidstrap";
    changelog = "https://github.com/KloBraticc/Voidstrap/releases/tag/v${finalAttrs.version}";
    license = lib.licenses.gpl3Only;
    mainProgram = "sulstrap";
    platforms = [
      "x86_64-linux"
      "aarch64-linux"
    ];
  };
})
