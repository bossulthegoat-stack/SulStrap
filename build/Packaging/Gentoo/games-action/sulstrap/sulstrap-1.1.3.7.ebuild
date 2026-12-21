EAPI=8

inherit desktop rust

DESCRIPTION="Roblox bootstrapper for Linux, fork of Corestrap (launches Roblox through Sober)"
HOMEPAGE="https://github.com/bossulthegoat-stack/SulStrap"

WPFUI_COMMIT="9239f684e24bb2b0970457e4d4d8bb5b9a44415d"

SRC_URI="
        https://github.com/bossulthegoat-stack/SulStrap/archive/refs/tags/v${PV}.tar.gz -> ${P}.tar.gz
        ${WPFUI_COMMIT:+https://github.com/KloBraticc/wpfui/archive/${WPFUI_COMMIT}.tar.gz -> wpfui-${WPFUI_COMMIT}.tar.gz}
"

S="${WORKDIR}/SulStrap-${PV}"

LICENSE="MIT GPL-3 OFL-1.1 CC-BY-4.0 Apache-2.0 BSD-2 BSD ZLIB Unicode-DFS-2016"
SLOT="0"
KEYWORDS="~amd64 ~arm64"

RESTRICT="network-sandbox mirror strip"

BDEPEND="
        >=dev-dotnet/dotnet-sdk-bin-10.0.300
"

RDEPEND="
        media-libs/vulkan-loader
        media-libs/mesa[vulkan]
        x11-libs/libX11
        x11-libs/libXext
        x11-libs/libXrender
        x11-libs/libXrandr
        x11-libs/libXi
        x11-libs/libXcursor
        x11-libs/libXfixes
        x11-libs/libXcomposite
        x11-libs/libXdamage
        x11-libs/libICE
        x11-libs/libSM
        media-libs/fontconfig
        media-libs/freetype
        x11-libs/libxkbcommon[X]
        dev-libs/wayland
        sys-apps/dbus
        virtual/opengl
        dev-libs/openssl:0
        sys-apps/flatpak
        app-misc/ca-certificates
        sys-libs/zlib
"

pkg_setup() {
        rust_pkg_setup
        export DOTNET_CLI_TELEMETRY_OPTOUT=1
        export DOTNET_NOLOGO=1
        export DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1
        export MSBUILDDISABLENODEREUSE=1
        export DOTNET_CLI_HOME="${T}/dotnet-home"
        export CARGO_HOME="${T}/cargo-home"
        export SULSTRAP_VOIDIMAGE_NO_ZIG=1

        mkdir -p "${DOTNET_CLI_HOME}" || die

        case "${CHOST}:${ARCH}" in
                *-linux-gnu*:amd64)
                        SULSTRAP_RID="linux-x64"
                        ;;

                *-linux-gnu*:arm64)
                        SULSTRAP_RID="linux-arm64"
                        ;;

                *-linux-musl*:amd64)
                        SULSTRAP_RID="linux-musl-x64"
                        ;;

                *-linux-musl*:arm64)
                        SULSTRAP_RID="linux-musl-arm64"
                        ;;

                *)
                        die "Unsupported platform: CHOST=${CHOST}, ARCH=${ARCH}"
                        ;;
        esac

        einfo "CHOST: ${CHOST}"
        einfo "ARCH: ${ARCH}"
        einfo "SulStrap RID: ${SULSTRAP_RID}"
}

src_prepare() {
        if [[ -n ${WPFUI_COMMIT} ]]; then
                rm -rf external/wpfui || die
                mv "${WORKDIR}/wpfui-${WPFUI_COMMIT}" external/wpfui || die
        fi
        default
}

src_compile() {
        dotnet publish \
                src/SulStrap.Cross/SulStrap.Cross.csproj \
                -c Release \
                -r "${SULSTRAP_RID}" \
                --self-contained true \
                -o "${S}/build/publish" \
                -p:DebugType=None \
                -p:DebugSymbols=false \
                || die "dotnet publish failed"
}

src_install() {
        dodir /usr/lib/sulstrap
        cp -R build/publish/. "${D}/usr/lib/sulstrap/" || die

        fperms 755 /usr/lib/sulstrap/SulStrap

        dosym /usr/lib/sulstrap/SulStrap /usr/bin/sulstrap

        domenu build/Packaging/Linux/sulstrap.desktop

        newicon -s 256 \
                src/SulStrap.App/SulStrap.png \
                io.github.KloBraticc.SulStrap.png

        insinto /usr/share/metainfo
        doins build/Packaging/Linux/io.github.KloBraticc.SulStrap.metainfo.xml

        dodoc \
                LICENSE.SULSTRAP \
                LICENSE.CORESTRAP \
                LICENSE.FISHSTRAP \
                README.md
}
