import SwiftUI

struct ModsView: View {
    @EnvironmentObject private var store: AppStore

    private let features: [(String, String, String)] = [
        ("cursorarrow.rays", "Cursor packs", "SulStrap default, Stoofs, dot cursors and legacy 2006/2013 styles"),
        ("cloud.sun.fill", "Skybox Manager", "Swap Roblox's skybox with community sky packs"),
        ("textformat", "Font Manager", "Change Roblox's UI font and font size"),
        ("speaker.wave.2.fill", "Sounds & interface", "Custom sounds, old topbar UI, avatar editor background"),
        ("rectangle.inset.filled", "Interface tweaks", "PvP hitbox and other interface mods"),
        ("shippingbox.fill", "Mod packs", "Import zip, rar or 7z packs and toggle them on or off")
    ]

    private let steps: [(String, String)] = [
        ("1", "Get SulStrap on a Windows PC or rooted Android phone from the releases page."),
        ("2", "Open the Mods page and import a mod pack (zip, rar or 7z) or individual files."),
        ("3", "Turn mods on or off in My Mods, then launch Roblox through SulStrap."),
        ("4", "FastFlags travel the same way: build a profile in FastFlag Studio and export it.")
    ]

    var body: some View {
        NavigationStack {
            ScrollView {
                VStack(alignment: .leading, spacing: 16) {
                    header
                    NoticeCard(
                        text: "iOS apps can't modify Roblox's files, so mods can't be installed from this app. Use this page to explore what SulStrap mods can do and where to find them, then apply them with SulStrap on PC or Android.",
                        systemImage: "exclamationmark.triangle.fill",
                        tint: Brand.gold
                    )

                    VStack(alignment: .leading, spacing: 10) {
                        SectionTitle(title: "Mod catalogs", subtitle: "Browse community Roblox mods")
                        LinkRow(
                            title: "GameBanana — Roblox mods",
                            subtitle: "gamebanana.com/games/2879",
                            systemImage: "flame.fill",
                            tint: Color(hex: 0xFFC83D),
                            url: Brand.urlGameBanana
                        )
                        LinkRow(
                            title: "Kliko Mods marketplace",
                            subtitle: "Curated mod marketplace on GitHub",
                            systemImage: "bag.fill",
                            tint: store.theme.accent,
                            url: Brand.urlKliko
                        )
                        LinkRow(
                            title: "Skybox Pack V2",
                            subtitle: "Community skyboxes used by Skybox Manager",
                            systemImage: "cloud.sun.fill",
                            tint: Color(hex: 0x5AC8FA),
                            url: Brand.urlSkyboxPack
                        )
                        LinkRow(
                            title: "SulStrap releases",
                            subtitle: "SulStrap for Windows and Android",
                            systemImage: "shippingbox.fill",
                            tint: Brand.gold,
                            url: Brand.urlReleases
                        )
                    }

                    VStack(alignment: .leading, spacing: 10) {
                        SectionTitle(title: "What SulStrap mods can do", subtitle: "Available in SulStrap for Windows and Android")
                        ForEach(Array(features.indices), id: \.self) { index in
                            featureRow(features[index].0, features[index].1, features[index].2)
                        }
                    }

                    VStack(alignment: .leading, spacing: 10) {
                        SectionTitle(title: "How mods are applied", subtitle: "Needs SulStrap on PC or Android")
                        Panel {
                            VStack(alignment: .leading, spacing: 12) {
                                ForEach(Array(steps.indices), id: \.self) { index in
                                    stepRow(steps[index].0, steps[index].1)
                                }
                            }
                        }
                    }

                    Panel {
                        VStack(alignment: .leading, spacing: 8) {
                            Text("Why not on iOS?")
                                .font(.system(size: 15, weight: .bold, design: .rounded))
                                .foregroundColor(.white)
                            Text("Apple locks every app inside its own sandbox. SulStrap for iOS keeps everything that doesn't need to touch Roblox: FastFlag profiles, your game library, quick launch, news and links. Only download mods from sources you trust, and remember modding Roblox is at your own risk.")
                                .font(.footnote)
                                .foregroundColor(Brand.muted)
                                .fixedSize(horizontal: false, vertical: true)
                        }
                    }
                }
                .padding(.horizontal, 18)
                .padding(.top, 8)
                .padding(.bottom, 30)
            }
            .background(store.theme.background.ignoresSafeArea())
            .navigationTitle("Mods")
        }
    }

    private var header: some View {
        VStack(alignment: .leading, spacing: 10) {
            HStack(spacing: 12) {
                Image(systemName: "paintbrush.fill")
                    .font(.system(size: 19, weight: .semibold))
                    .foregroundColor(store.theme.accent)
                    .frame(width: 44, height: 44)
                    .background(
                        RoundedRectangle(cornerRadius: 12, style: .continuous)
                            .fill(store.theme.accent.opacity(0.16))
                    )
                VStack(alignment: .leading, spacing: 2) {
                    Text("Mods & Customization")
                        .font(.system(size: 19, weight: .bold, design: .rounded))
                        .foregroundColor(.white)
                    Text("Cursors, skyboxes, fonts, sounds and more")
                        .font(.footnote)
                        .foregroundColor(Brand.muted)
                }
                Spacer(minLength: 0)
            }
            TricolorBar(height: 3)
        }
    }

    private func featureRow(_ icon: String, _ title: String, _ subtitle: String) -> some View {
        HStack(alignment: .top, spacing: 11) {
            Image(systemName: icon)
                .font(.system(size: 14, weight: .semibold))
                .foregroundColor(store.theme.accent)
                .frame(width: 34, height: 34)
                .background(
                    RoundedRectangle(cornerRadius: 10, style: .continuous)
                        .fill(store.theme.accent.opacity(0.15))
                )
            VStack(alignment: .leading, spacing: 3) {
                Text(title)
                    .font(.system(size: 15, weight: .bold, design: .rounded))
                    .foregroundColor(.white)
                Text(subtitle)
                    .font(.caption)
                    .foregroundColor(Brand.muted)
                    .fixedSize(horizontal: false, vertical: true)
            }
            Spacer(minLength: 0)
        }
        .padding(12)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(
            RoundedRectangle(cornerRadius: 15, style: .continuous)
                .fill(store.theme.panel)
        )
        .overlay(
            RoundedRectangle(cornerRadius: 15, style: .continuous)
                .stroke(Color.white.opacity(0.06), lineWidth: 1)
        )
    }

    private func stepRow(_ number: String, _ text: String) -> some View {
        HStack(alignment: .top, spacing: 10) {
            Text(number)
                .font(.caption.weight(.heavy))
                .foregroundColor(Color(hex: 0x1A1408))
                .frame(width: 22, height: 22)
                .background(Circle().fill(Brand.gold))
            Text(text)
                .font(.footnote)
                .foregroundColor(Color(hex: 0xE3E0D8))
                .fixedSize(horizontal: false, vertical: true)
            Spacer(minLength: 0)
        }
    }
}
