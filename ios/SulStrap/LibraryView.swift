import SwiftUI

struct LibraryView: View {
    @EnvironmentObject private var store: AppStore
    @State private var query = ""
    @State private var activeSheet: LibrarySheet?

    private enum LibrarySheet: Identifiable {
        case add
        case detail(Int)

        var id: String {
            switch self {
            case .add: return "add"
            case .detail(let gameID): return "detail-\(gameID)"
            }
        }
    }

    private var pinnedGames: [Game] {
        store.games
            .filter { $0.pinned }
            .sorted { $0.name.localizedCaseInsensitiveCompare($1.name) == .orderedAscending }
    }

    private var filteredGames: [Game] {
        let trimmed = query.trimmingCharacters(in: .whitespacesAndNewlines)
        let matches = store.games.filter { game in
            trimmed.isEmpty
                || game.name.localizedCaseInsensitiveContains(trimmed)
                || game.creator.localizedCaseInsensitiveContains(trimmed)
        }
        return matches.sorted { $0.name.localizedCaseInsensitiveCompare($1.name) == .orderedAscending }
    }

    var body: some View {
        NavigationStack {
            ScrollView {
                VStack(alignment: .leading, spacing: 16) {
                    if store.games.isEmpty {
                        emptyLibrary
                    } else {
                        if !pinnedGames.isEmpty {
                            group(title: "Pinned", games: pinnedGames)
                        }
                        VStack(alignment: .leading, spacing: 10) {
                            SectionTitle(title: "All games (\(filteredGames.count))", subtitle: "Tap a game for details and quick launch")
                            if filteredGames.isEmpty {
                                Panel {
                                    Text("No games match your search.")
                                        .font(.footnote)
                                        .foregroundColor(Brand.muted)
                                }
                            } else {
                                ForEach(filteredGames) { game in
                                    gameRow(game)
                                }
                            }
                        }
                    }
                }
                .padding(.horizontal, 18)
                .padding(.top, 8)
                .padding(.bottom, 30)
            }
            .background(store.theme.background.ignoresSafeArea())
            .navigationTitle("Library")
            .searchable(
                text: $query,
                placement: .navigationBarDrawer(displayMode: .always),
                prompt: "Search games"
            )
            .toolbar {
                ToolbarItem(placement: .navigationBarTrailing) {
                    Button {
                        activeSheet = .add
                    } label: {
                        Image(systemName: "plus.circle.fill")
                            .font(.system(size: 20))
                            .foregroundColor(store.theme.accent)
                    }
                    .accessibilityLabel("Add game")
                }
            }
            .sheet(item: $activeSheet) { sheet in
                switch sheet {
                case .add:
                    AddGameSheet()
                        .environmentObject(store)
                case .detail(let gameID):
                    GameDetailView(gameID: gameID)
                        .environmentObject(store)
                }
            }
            .task {
                await store.refreshGames()
            }
            .refreshable {
                await store.refreshGames()
            }
        }
    }

    private var emptyLibrary: some View {
        Panel {
            VStack(alignment: .leading, spacing: 10) {
                Text("Your library is empty")
                    .font(.system(size: 17, weight: .bold, design: .rounded))
                    .foregroundColor(.white)
                Text("Add a game with the + button using its PlaceId or Roblox link, or reset your data from the More tab to bring back the starter games.")
                    .font(.footnote)
                    .foregroundColor(Brand.muted)
                    .fixedSize(horizontal: false, vertical: true)
            }
        }
    }

    private func group(title: String, games: [Game]) -> some View {
        VStack(alignment: .leading, spacing: 10) {
            SectionTitle(title: title)
            ForEach(games) { game in
                gameRow(game)
            }
        }
    }

    private func gameRow(_ game: Game) -> some View {
        HStack(spacing: 12) {
            GameIcon(url: game.iconURLValue, size: 56)
            VStack(alignment: .leading, spacing: 3) {
                Text(game.name)
                    .font(.system(size: 15, weight: .semibold))
                    .foregroundColor(.white)
                    .lineLimit(1)
                Text(game.creator)
                    .font(.caption)
                    .foregroundColor(Brand.muted)
                    .lineLimit(1)
                if let playing = game.playing {
                    Text("\(Format.count(playing)) playing")
                        .font(.caption2.weight(.semibold))
                        .foregroundColor(store.theme.accent)
                }
            }
            Spacer(minLength: 4)
            Button {
                store.togglePinned(game.id)
            } label: {
                Image(systemName: game.pinned ? "pin.fill" : "pin")
                    .font(.system(size: 14, weight: .semibold))
                    .foregroundColor(game.pinned ? Brand.gold : Brand.muted)
                    .frame(width: 34, height: 34)
                    .background(Circle().fill(Color.white.opacity(0.05)))
            }
            .buttonStyle(.plain)
            .accessibilityLabel(game.pinned ? "Unpin \(game.name)" : "Pin \(game.name)")
        }
        .padding(12)
        .background(
            RoundedRectangle(cornerRadius: 16, style: .continuous)
                .fill(store.theme.panel)
        )
        .overlay(
            RoundedRectangle(cornerRadius: 16, style: .continuous)
                .stroke(Color.white.opacity(0.06), lineWidth: 1)
        )
        .contentShape(Rectangle())
        .onTapGesture {
            activeSheet = .detail(game.id)
        }
    }
}

// MARK: - Game detail

struct GameDetailView: View {
    @EnvironmentObject private var store: AppStore
    @Environment(\.dismiss) private var dismiss
    @Environment(\.openURL) private var openURL
    let gameID: Int

    var body: some View {
        NavigationStack {
            ScrollView {
                if let game = store.game(withID: gameID) {
                    content(game)
                } else {
                    Text("This game is no longer in your library.")
                        .font(.footnote)
                        .foregroundColor(Brand.muted)
                        .padding(30)
                }
            }
            .background(store.theme.background.ignoresSafeArea())
            .navigationTitle("Game")
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .navigationBarTrailing) {
                    Button("Done") {
                        dismiss()
                    }
                    .foregroundColor(store.theme.accent)
                }
            }
        }
        .preferredColorScheme(.dark)
    }

    private func content(_ game: Game) -> some View {
        VStack(spacing: 16) {
            GameIcon(url: game.iconURLValue, size: 128)
                .padding(.top, 8)
            VStack(spacing: 4) {
                Text(game.name)
                    .font(.system(size: 24, weight: .heavy, design: .rounded))
                    .foregroundColor(.white)
                    .multilineTextAlignment(.center)
                Text("by \(game.creator)")
                    .font(.subheadline)
                    .foregroundColor(Brand.muted)
            }

            HStack(spacing: 12) {
                statCard(title: "PLAYING", value: Format.count(game.playing), tint: store.theme.accent)
                statCard(title: "VISITS", value: Format.count(game.visits), tint: Brand.gold)
            }

            VStack(spacing: 10) {
                Button {
                    if let url = game.startURL {
                        store.markLaunched(game.id)
                        openURL(url)
                    }
                } label: {
                    Label("Play in Roblox", systemImage: "play.fill")
                }
                .buttonStyle(PrimaryButtonStyle(tint: store.theme.accent, foreground: .white))

                if let pageURL = game.pageURL {
                    Button {
                        openURL(pageURL)
                    } label: {
                        Label("Open game page", systemImage: "safari.fill")
                    }
                    .buttonStyle(SecondaryButtonStyle(tint: .white))
                }

                Button {
                    store.togglePinned(game.id)
                } label: {
                    Label(game.pinned ? "Unpin from top" : "Pin to top", systemImage: game.pinned ? "pin.slash.fill" : "pin.fill")
                }
                .buttonStyle(SecondaryButtonStyle(tint: Brand.gold))

                Button {
                    store.removeGame(game.id)
                    dismiss()
                } label: {
                    Label("Remove from library", systemImage: "trash.fill")
                }
                .buttonStyle(SecondaryButtonStyle(tint: Brand.danger))
            }
            .padding(.top, 4)

            NoticeCard(
                text: "Play opens the official Roblox app (or roblox.com if Roblox isn't installed). SulStrap for iOS never modifies Roblox or your account.",
                systemImage: "shield.lefthalf.filled",
                tint: Brand.muted
            )
        }
        .padding(.horizontal, 18)
        .padding(.bottom, 28)
    }

    private func statCard(title: String, value: String, tint: Color) -> some View {
        VStack(spacing: 4) {
            Text(title)
                .font(.caption2.weight(.bold))
                .foregroundColor(Brand.muted)
                .kerning(0.8)
            Text(value)
                .font(.system(size: 20, weight: .heavy, design: .rounded))
                .foregroundColor(tint)
        }
        .frame(maxWidth: .infinity)
        .padding(.vertical, 12)
        .background(
            RoundedRectangle(cornerRadius: 14, style: .continuous)
                .fill(store.theme.panel)
        )
    }
}

// MARK: - Add game sheet

struct AddGameSheet: View {
    @EnvironmentObject private var store: AppStore
    @Environment(\.dismiss) private var dismiss
    @State private var text = ""
    @State private var loading = false
    @State private var message: String?
    @State private var addedName: String?

    var body: some View {
        NavigationStack {
            ScrollView {
                VStack(alignment: .leading, spacing: 16) {
                    SectionTitle(title: "Add a game", subtitle: "By PlaceId or Roblox link")
                    NoticeCard(
                        text: "Paste a PlaceId or a game link, for example https://www.roblox.com/games/2753915549/Blox-Fruits. SulStrap looks the game up on Roblox and adds it with its icon and live player count.",
                        systemImage: "plus.circle.fill",
                        tint: store.theme.accent
                    )
                    Panel {
                        VStack(alignment: .leading, spacing: 10) {
                            Text("PlaceId or link")
                                .font(.caption.weight(.semibold))
                                .foregroundColor(Brand.muted)
                            TextField("2753915549", text: $text)
                                .keyboardType(.URL)
                                .autocorrectionDisabled()
                                .textInputAutocapitalization(.never)
                                .foregroundColor(.white)
                                .padding(12)
                                .background(
                                    RoundedRectangle(cornerRadius: 12, style: .continuous)
                                        .fill(store.theme.panelAlt)
                                )
                            if let message = message {
                                Text(message)
                                    .font(.footnote)
                                    .foregroundColor(Brand.danger)
                                    .fixedSize(horizontal: false, vertical: true)
                            }
                            if let addedName = addedName {
                                Text("Added \(addedName) to your library.")
                                    .font(.footnote)
                                    .foregroundColor(Brand.green)
                                    .fixedSize(horizontal: false, vertical: true)
                            }
                        }
                    }
                    Button {
                        Task { await add() }
                    } label: {
                        HStack(spacing: 8) {
                            if loading {
                                ProgressView()
                                    .tint(Color(hex: 0x1A1408))
                            }
                            Text(loading ? "Looking up game..." : "Add to library")
                        }
                    }
                    .buttonStyle(PrimaryButtonStyle(tint: Brand.gold))
                    .disabled(loading)
                    .opacity(loading ? 0.8 : 1)
                }
                .padding(18)
            }
            .background(store.theme.background.ignoresSafeArea())
            .navigationTitle("Add game")
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .navigationBarLeading) {
                    Button("Close") {
                        dismiss()
                    }
                    .foregroundColor(store.theme.accent)
                }
            }
        }
        .preferredColorScheme(.dark)
    }

    private func add() async {
        message = nil
        addedName = nil
        let trimmed = text.trimmingCharacters(in: .whitespacesAndNewlines)
        guard let placeId = RobloxService.parsePlaceId(trimmed) else {
            message = RobloxServiceError.badPlaceId.errorDescription
            return
        }
        loading = true
        defer { loading = false }
        do {
            let game = try await RobloxService.lookup(placeId: placeId)
            if store.addGame(game) {
                addedName = game.name
                text = ""
            } else {
                message = "\(game.name) is already in your library."
            }
        } catch {
            if let localized = error as? LocalizedError, let description = localized.errorDescription {
                message = description
            } else {
                message = "Could not find a game with that PlaceId."
            }
        }
    }
}
