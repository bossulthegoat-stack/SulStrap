import SwiftUI

struct MoreView: View {
    @EnvironmentObject private var store: AppStore
    @State private var pendingAction: ConfirmAction?

    private enum ConfirmAction: Identifiable {
        case clearHistory
        case resetFlags
        case resetAll

        var id: String {
            switch self {
            case .clearHistory: return "history"
            case .resetFlags: return "flags"
            case .resetAll: return "all"
            }
        }

        var title: String {
            switch self {
            case .clearHistory: return "Clear launch history?"
            case .resetFlags: return "Reset FastFlag profiles?"
            case .resetAll: return "Reset all SulStrap data?"
            }
        }

        var message: String {
            switch self {
            case .clearHistory:
                return "This removes the list of launches started from SulStrap. Pinned games and your FastFlags stay."
            case .resetFlags:
                return "Every profile and flag is removed and replaced with an empty Default profile. Export first if you want a copy."
            case .resetAll:
                return "FastFlag profiles, games, launch history and theme go back to how they were on first launch. This cannot be undone."
            }
        }

        var buttonTitle: String {
            switch self {
            case .clearHistory: return "Clear history"
            case .resetFlags: return "Reset profiles"
            case .resetAll: return "Reset everything"
            }
        }
    }

    var body: some View {
        NavigationStack {
            List {
                aboutHeader
                    .listRowBackground(Color.clear)
                    .listRowInsets(EdgeInsets(top: 4, leading: 0, bottom: 8, trailing: 0))
                    .listRowSeparator(.hidden)

                Section("Appearance") {
                    ForEach(AppTheme.allCases) { theme in
                        themeRow(theme)
                            .listRowBackground(store.theme.panel)
                    }
                }

                Section("About SulStrap") {
                    infoRow("Version", "\(AppInfo.version) (\(AppInfo.build))")
                    infoRow("Contributors", "bossul653")
                    infoRow("Translators", "bossul653")
                    infoRow("Supporters", "none")
                    infoRow("Credit", "Based on Voidstrap by KloBraticc")
                    infoRow("License", "GPL-3.0")
                    infoRow("Platform", "iOS 16+ · iPhone & iPad")
                }

                Section("Links") {
                    linkRow("Website", subtitle: "bossulthegoat-stack.github.io/SulStrap", icon: "globe", tint: Brand.gold, url: Brand.urlWebsite)
                    linkRow("GitHub", subtitle: "bossulthegoat-stack/SulStrap", icon: "chevron.left.forwardslash.chevron.right", tint: .white, url: Brand.urlGitHub)
                    linkRow("Releases", subtitle: "Download SulStrap for Windows & Android", icon: "shippingbox.fill", tint: store.theme.accent, url: Brand.urlReleases)
                    linkRow("YouTube", subtitle: "SulStrap channel", icon: "play.rectangle.fill", tint: Brand.youtube, url: Brand.urlYouTube)
                }

                Section("Data") {
                    Button {
                        pendingAction = .clearHistory
                    } label: {
                        Label("Clear launch history", systemImage: "clock.arrow.circlepath")
                            .foregroundColor(.white)
                            .font(.system(size: 15, weight: .semibold))
                    }
                    Button {
                        pendingAction = .resetFlags
                    } label: {
                        Label("Reset FastFlag profiles", systemImage: "flag.slash.fill")
                            .foregroundColor(.white)
                            .font(.system(size: 15, weight: .semibold))
                    }
                    Button {
                        pendingAction = .resetAll
                    } label: {
                        Label("Reset all data", systemImage: "arrow.counterclockwise.circle.fill")
                            .foregroundColor(Brand.danger)
                            .font(.system(size: 15, weight: .semibold))
                    }
                    Button {
                        store.hasOnboarded = false
                    } label: {
                        Label("Show welcome screens", systemImage: "hand.wave.fill")
                            .foregroundColor(.white)
                            .font(.system(size: 15, weight: .semibold))
                    }
                }

                Section {
                    VStack(alignment: .leading, spacing: 8) {
                        Text("About SulStrap for iOS")
                            .font(.system(size: 15, weight: .bold, design: .rounded))
                            .foregroundColor(.white)
                        Text("SulStrap is a free, open-source, Romanian-flavoured Roblox bootstrapper forked from Voidstrap. On Windows and Android it manages FastFlags, mods and themes. On iPhone, Apple's sandbox doesn't allow apps to modify Roblox, so this companion focuses on FastFlag profiles you can export, your game library, quick launch, SulStrap news and official links.")
                            .font(.footnote)
                            .foregroundColor(Brand.muted)
                            .fixedSize(horizontal: false, vertical: true)
                        Text("Settings, profiles and history stay on this device. Nothing is uploaded anywhere.")
                            .font(.footnote)
                            .foregroundColor(Brand.muted)
                            .fixedSize(horizontal: false, vertical: true)
                    }
                    .padding(.vertical, 4)
                    .listRowBackground(store.theme.panel)
                }

                Section {
                    VStack(spacing: 8) {
                        TricolorBar(height: 4)
                            .frame(width: 96)
                        Text("Made with ❤ for the Roblox community")
                            .font(.caption)
                            .foregroundColor(Brand.muted)
                        Text("Based on Voidstrap by KloBraticc")
                            .font(.caption2)
                            .foregroundColor(Brand.muted.opacity(0.8))
                    }
                    .frame(maxWidth: .infinity)
                    .listRowBackground(Color.clear)
                    .listRowSeparator(.hidden)
                }
            }
            .listStyle(.insetGrouped)
            .scrollContentBackground(.hidden)
            .background(store.theme.background.ignoresSafeArea())
            .navigationTitle("More")
            .alert(item: $pendingAction) { action in
                Alert(
                    title: Text(action.title),
                    message: Text(action.message),
                    primaryButton: .destructive(Text(action.buttonTitle)) {
                        perform(action)
                    },
                    secondaryButton: .cancel()
                )
            }
        }
    }

    private var aboutHeader: some View {
        VStack(spacing: 10) {
            HStack(spacing: 14) {
                CrestBadge(size: 70)
                VStack(alignment: .leading, spacing: 3) {
                    Wordmark(size: 28)
                    Text("SulStrap for iOS")
                        .font(.footnote.weight(.semibold))
                        .foregroundColor(.white)
                    Text("Version \(AppInfo.version) (\(AppInfo.build))")
                        .font(.caption)
                        .foregroundColor(Brand.muted)
                }
                Spacer(minLength: 0)
            }
            TricolorBar(height: 3)
        }
        .padding(.horizontal, 4)
        .padding(.top, 4)
    }

    private func themeRow(_ theme: AppTheme) -> some View {
        let selected = store.theme == theme
        return Button {
            store.theme = theme
        } label: {
            HStack(spacing: 12) {
                Circle()
                    .fill(theme.accent)
                    .frame(width: 26, height: 26)
                    .overlay(
                        Circle().stroke(Color.white.opacity(0.25), lineWidth: 1)
                    )
                    .shadow(color: theme.accent.opacity(0.5), radius: 6, x: 0, y: 2)
                VStack(alignment: .leading, spacing: 2) {
                    Text(theme.name)
                        .font(.system(size: 15, weight: .semibold))
                        .foregroundColor(.white)
                    Text(theme.blurb)
                        .font(.caption)
                        .foregroundColor(Brand.muted)
                }
                Spacer(minLength: 4)
                if selected {
                    Image(systemName: "checkmark.circle.fill")
                        .font(.system(size: 18, weight: .semibold))
                        .foregroundColor(theme.accent)
                }
            }
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
    }

    private func infoRow(_ label: String, _ value: String) -> some View {
        HStack {
            Text(label)
                .font(.system(size: 15, weight: .semibold))
                .foregroundColor(.white)
            Spacer(minLength: 10)
            Text(value)
                .font(.footnote)
                .foregroundColor(Brand.muted)
                .multilineTextAlignment(.trailing)
        }
        .listRowBackground(store.theme.panel)
    }

    private func linkRow(_ title: String, subtitle: String, icon: String, tint: Color, url: URL) -> some View {
        Link(destination: url) {
            HStack(spacing: 12) {
                Image(systemName: icon)
                    .font(.system(size: 14, weight: .semibold))
                    .foregroundColor(tint)
                    .frame(width: 32, height: 32)
                    .background(
                        RoundedRectangle(cornerRadius: 9, style: .continuous)
                            .fill(tint.opacity(0.16))
                    )
                VStack(alignment: .leading, spacing: 2) {
                    Text(title)
                        .font(.system(size: 15, weight: .semibold))
                        .foregroundColor(.white)
                    Text(subtitle)
                        .font(.caption)
                        .foregroundColor(Brand.muted)
                        .lineLimit(1)
                }
                Spacer(minLength: 4)
                Image(systemName: "arrow.up.right")
                    .font(.system(size: 12, weight: .bold))
                    .foregroundColor(Brand.muted)
            }
        }
        .listRowBackground(store.theme.panel)
    }

    private func perform(_ action: ConfirmAction) {
        switch action {
        case .clearHistory:
            store.clearHistory()
        case .resetFlags:
            store.resetProfiles()
        case .resetAll:
            store.resetAll()
        }
    }
}
