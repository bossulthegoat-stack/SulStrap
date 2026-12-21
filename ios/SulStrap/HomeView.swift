import SwiftUI

struct HomeView: View {
    @EnvironmentObject private var store: AppStore
    @Environment(\.openURL) private var openURL
    @Binding var selectedTab: Int

    private let quickColumns = [
        GridItem(.flexible(), spacing: 12),
        GridItem(.flexible(), spacing: 12)
    ]

    private var featuredGames: [Game] {
        let list = store.games.filter { $0.universeId != nil }
        let source = list.isEmpty ? store.games : list
        return Array(source.sorted { ($0.playing ?? 0) > ($1.playing ?? 0) }.prefix(8))
    }

    var body: some View {
        NavigationStack {
            ScrollView {
                VStack(alignment: .leading, spacing: 20) {
                    header
                    notice
                    quickActions
                    if !store.recentGames.isEmpty {
                        continuePlaying
                    }
                    newsSection
                    featuredSection
                    footer
                }
                .padding(.horizontal, 18)
                .padding(.top, 8)
                .padding(.bottom, 30)
            }
            .background(store.theme.background.ignoresSafeArea())
            .toolbar(.hidden, for: .navigationBar)
            .refreshable {
                await store.refreshNews()
                await store.refreshGames()
            }
            .task {
                if store.news.isEmpty {
                    await store.refreshNews()
                }
                await store.refreshGames()
            }
        }
    }

    // MARK: - Header

    private var header: some View {
        VStack(alignment: .leading, spacing: 12) {
            HStack(spacing: 13) {
                CrestBadge(size: 62)
                VStack(alignment: .leading, spacing: 2) {
                    Wordmark(size: 31)
                    Text("Roblox launcher companion · iOS")
                        .font(.footnote)
                        .foregroundColor(Brand.muted)
                }
                Spacer(minLength: 4)
                Text("v\(AppInfo.version)")
                    .font(.caption2.weight(.bold))
                    .foregroundColor(Brand.gold)
                    .padding(.horizontal, 9)
                    .padding(.vertical, 5)
                    .background(Capsule().fill(Brand.gold.opacity(0.14)))
                    .overlay(Capsule().stroke(Brand.gold.opacity(0.35), lineWidth: 1))
            }
            TricolorBar(height: 3)
        }
    }

    private var notice: some View {
        NoticeCard(
            text: "FastFlags can't be injected into Roblox on iPhone. Use FastFlag Studio to build a profile, then export ClientAppSettings.json to SulStrap on PC or Android.",
            systemImage: "info.circle.fill",
            tint: Brand.gold
        )
    }

    // MARK: - Quick actions

    private var quickActions: some View {
        LazyVGrid(columns: quickColumns, spacing: 12) {
            ActionTile(
                title: "FastFlag Studio",
                subtitle: "Presets, editor & export",
                systemImage: "flag.fill"
            ) {
                selectedTab = 2
            }
            ActionTile(
                title: "Game Library",
                subtitle: "Quick launch & favourites",
                systemImage: "square.grid.2x2.fill"
            ) {
                selectedTab = 1
            }
            ActionTile(
                title: "Open Roblox",
                subtitle: "Jump into the Roblox app",
                systemImage: "play.fill"
            ) {
                openURL(Brand.urlRoblox)
            }
            ActionTile(
                title: "Mods & Resources",
                subtitle: "Catalogs and modding guide",
                systemImage: "paintbrush.fill"
            ) {
                selectedTab = 3
            }
        }
    }

    // MARK: - Continue playing

    private var continuePlaying: some View {
        VStack(alignment: .leading, spacing: 12) {
            SectionTitle(title: "Continue Playing", subtitle: "Games you launched from SulStrap")
            ScrollView(.horizontal, showsIndicators: false) {
                HStack(spacing: 12) {
                    ForEach(store.recentGames) { game in
                        Button {
                            launch(game)
                        } label: {
                            VStack(spacing: 8) {
                                GameIcon(url: game.iconURLValue, size: 72)
                                Text(game.name)
                                    .font(.caption.weight(.semibold))
                                    .foregroundColor(.white)
                                    .lineLimit(1)
                                    .frame(width: 86)
                                Text("Play")
                                    .font(.caption2.weight(.bold))
                                    .foregroundColor(store.theme.accent)
                            }
                            .padding(10)
                            .background(
                                RoundedRectangle(cornerRadius: 16, style: .continuous)
                                    .fill(store.theme.panel)
                            )
                        }
                        .buttonStyle(.plain)
                    }
                }
                .padding(.vertical, 2)
            }
        }
    }

    // MARK: - News

    private var newsSection: some View {
        VStack(alignment: .leading, spacing: 12) {
            HStack(alignment: .bottom) {
                SectionTitle(title: "SulStrap News", subtitle: "Straight from feed.json")
                Spacer()
                Button {
                    Task { await store.refreshNews() }
                } label: {
                    Image(systemName: "arrow.clockwise")
                        .font(.system(size: 14, weight: .bold))
                        .foregroundColor(store.theme.accent)
                        .frame(width: 34, height: 34)
                        .background(Circle().fill(store.theme.accent.opacity(0.14)))
                }
                .buttonStyle(.plain)
            }

            if store.news.isEmpty {
                Panel {
                    VStack(alignment: .leading, spacing: 8) {
                        if let error = store.newsError {
                            Text(error)
                                .font(.footnote)
                                .foregroundColor(Brand.muted)
                        } else {
                            HStack(spacing: 8) {
                                ProgressView()
                                Text("Loading news...")
                                    .font(.footnote)
                                    .foregroundColor(Brand.muted)
                            }
                        }
                    }
                }
            } else {
                ForEach(store.news) { post in
                    newsCard(post)
                }
            }
        }
    }

    private func newsCard(_ post: NewsPost) -> some View {
        Panel {
            VStack(alignment: .leading, spacing: 10) {
                Text(post.title)
                    .font(.system(size: 17, weight: .bold, design: .rounded))
                    .foregroundColor(.white)
                Text(Format.newsDate(post.date))
                    .font(.caption2.weight(.semibold))
                    .foregroundColor(Brand.gold)
                Text(post.body)
                    .font(.footnote)
                    .foregroundColor(Color(hex: 0xD5D2CA))
                    .fixedSize(horizontal: false, vertical: true)
                if let links = post.links, !links.isEmpty {
                    HStack(spacing: 8) {
                        ForEach(links, id: \.self) { link in
                            if let url = URL(string: link.url) {
                                Link(destination: url) {
                                    Text(link.label)
                                        .font(.caption.weight(.bold))
                                        .foregroundColor(store.theme.accent)
                                        .padding(.horizontal, 11)
                                        .padding(.vertical, 7)
                                        .background(Capsule().fill(store.theme.accent.opacity(0.14)))
                                        .overlay(Capsule().stroke(store.theme.accent.opacity(0.35), lineWidth: 1))
                                }
                                .buttonStyle(.plain)
                            }
                        }
                    }
                    .padding(.top, 2)
                }
            }
        }
    }

    // MARK: - Featured games

    private var featuredSection: some View {
        VStack(alignment: .leading, spacing: 12) {
            SectionTitle(title: "Popular Games", subtitle: "Tap to launch in Roblox")
            ScrollView(.horizontal, showsIndicators: false) {
                HStack(spacing: 12) {
                    ForEach(featuredGames) { game in
                        Button {
                            launch(game)
                        } label: {
                            VStack(alignment: .leading, spacing: 8) {
                                ZStack(alignment: .bottomTrailing) {
                                    GameIcon(url: game.iconURLValue, size: 118)
                                    Image(systemName: "play.circle.fill")
                                        .font(.system(size: 26))
                                        .foregroundColor(.white)
                                        .shadow(color: .black.opacity(0.55), radius: 4, x: 0, y: 2)
                                        .padding(6)
                                }
                                Text(game.name)
                                    .font(.footnote.weight(.semibold))
                                    .foregroundColor(.white)
                                    .lineLimit(1)
                                Text(Format.count(game.playing) + " playing")
                                    .font(.caption2)
                                    .foregroundColor(Brand.muted)
                            }
                            .padding(10)
                            .frame(width: 138, alignment: .leading)
                            .background(
                                RoundedRectangle(cornerRadius: 16, style: .continuous)
                                    .fill(store.theme.panel)
                            )
                            .overlay(
                                RoundedRectangle(cornerRadius: 16, style: .continuous)
                                    .stroke(Color.white.opacity(0.06), lineWidth: 1)
                            )
                        }
                        .buttonStyle(.plain)
                    }
                }
                .padding(.vertical, 2)
            }
        }
    }

    private var footer: some View {
        VStack(spacing: 6) {
            TricolorBar(height: 3)
                .frame(width: 70)
            Text("Free & open source · Based on Voidstrap by KloBraticc")
                .font(.caption2)
                .foregroundColor(Brand.muted.opacity(0.85))
                .frame(maxWidth: .infinity)
        }
        .padding(.top, 8)
    }

    private func launch(_ game: Game) {
        guard let url = game.startURL else { return }
        store.markLaunched(game.id)
        openURL(url)
    }
}
