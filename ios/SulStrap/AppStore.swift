import Foundation
import SwiftUI

enum FlagImportMode: String, CaseIterable, Identifiable {
    case merge
    case replace
    case newProfile

    var id: String { rawValue }

    var title: String {
        switch self {
        case .merge: return "Merge"
        case .replace: return "Replace"
        case .newProfile: return "New"
        }
    }
}

struct FlagImportSummary {
    var found: Int
    var added: Int
    var changed: Int
    var unchanged: Int
    var profileName: String

    var message: String {
        "\(found) flags found, \(added) new, \(changed) changed, \(unchanged) unchanged in \(profileName)."
    }
}

enum FlagImportError: LocalizedError {
    case empty
    case tooLarge
    case invalidJSON
    case notObject
    case tooMany
    case invalidKey(String)
    case nameRequired
    case profileLimit

    var errorDescription: String? {
        switch self {
        case .empty:
            return "Nothing to import. Copy flag JSON first, then paste it here."
        case .tooLarge:
            return "Flags over 4 MB cannot be imported."
        case .invalidJSON:
            return "This is not valid JSON."
        case .notObject:
            return "Expected a JSON object of flag names and values."
        case .tooMany:
            return "A profile can hold up to 10000 flags."
        case .invalidKey(let key):
            return "\"\(key)\" is not a valid flag name. Use only letters, numbers and underscores, up to 256 characters."
        case .nameRequired:
            return "Enter a name up to 64 characters for the new profile."
        case .profileLimit:
            return "You can keep up to 50 FastFlag profiles."
        }
    }
}

@MainActor
final class AppStore: ObservableObject {
    @Published var profiles: [FlagProfile] { didSet { save() } }
    @Published var activeProfileID: UUID { didSet { save() } }
    @Published var games: [Game] { didSet { save() } }
    @Published var history: [Int] { didSet { save() } }
    @Published var theme: AppTheme { didSet { save() } }
    @Published var hasOnboarded: Bool { didSet { save() } }

    // Transient, not persisted
    @Published var news: [NewsPost] = []
    @Published var newsError: String?
    @Published var refreshingGames: Bool = false

    private struct Snapshot: Codable {
        var profiles: [FlagProfile]
        var activeProfileID: UUID
        var games: [Game]
        var history: [Int]
        var theme: AppTheme
        var hasOnboarded: Bool
    }

    private enum Keys {
        static let snapshot = "sulstrap.ios.snapshot.v1"
    }

    init() {
        let snap = AppStore.loadSnapshot() ?? AppStore.seed()
        self.profiles = snap.profiles
        self.activeProfileID = snap.activeProfileID
        self.games = snap.games
        self.history = snap.history
        self.theme = snap.theme
        self.hasOnboarded = snap.hasOnboarded
        // Optional demo content used only by the screenshot workflow in CI.
        if ProcessInfo.processInfo.environment["SULSTRAP_DEMO"] == "1" {
            applyDemoData()
        }
    }

    private func applyDemoData() {
        if let index = profiles.firstIndex(where: { $0.id == activeProfileID }) {
            profiles[index].name = "Boosted"
            let demoPresetIDs = [
                "fps-120", "show-fps", "quick-quality", "no-grass",
                "no-shadows", "no-blur", "fast-load", "less-lag-spikes"
            ]
            for presetID in demoPresetIDs {
                guard let preset = FlagCatalog.presets.first(where: { $0.id == presetID }) else { continue }
                for (key, value) in preset.flags {
                    profiles[index].flags[key] = value
                }
            }
            profiles[index].updatedAt = Date()
        }
        let lowEnd = FlagProfile(name: "Low-end", flags: [
            "DFIntTaskSchedulerTargetFps": .int(60),
            "DFIntDebugFRMQualityLevelOverride": .int(1),
            "FIntRobloxGuiBlurIntensity": .int(0)
        ])
        if profiles.count < 50 && !profiles.contains(where: { $0.name == "Low-end" }) {
            profiles.append(lowEnd)
        }
        var demoHistory: [Int] = []
        for gameID in [2753915549, 4924922222, 142823291] {
            guard let index = games.firstIndex(where: { $0.id == gameID }) else { continue }
            games[index].lastPlayed = Date()
            games[index].pinned = true
            demoHistory.append(gameID)
        }
        history = demoHistory
    }

    // MARK: - Seed & persistence

    private static func seed() -> Snapshot {
        let profile = FlagProfile(name: "Default")
        return Snapshot(
            profiles: [profile],
            activeProfileID: profile.id,
            games: starterGames(),
            history: [],
            theme: .sulstrap,
            hasOnboarded: false
        )
    }

    private static func starterGames() -> [Game] {
        let starters: [(Int, String)] = [
            (2753915549, "Blox Fruits"),
            (4924922222, "Brookhaven RP"),
            (920587237, "Adopt Me!"),
            (142823291, "Murder Mystery 2"),
            (1962086868, "Tower of Hell"),
            (6516141723, "DOORS"),
            (6872265039, "BedWars"),
            (15101393044, "Dress To Impress"),
            (4623386862, "Piggy")
        ]
        return starters.map { Game(id: $0.0, name: $0.1) }
    }

    private static func loadSnapshot() -> Snapshot? {
        guard let data = UserDefaults.standard.data(forKey: Keys.snapshot) else { return nil }
        let decoder = JSONDecoder()
        decoder.dateDecodingStrategy = .iso8601
        guard var snap = try? decoder.decode(Snapshot.self, from: data) else { return nil }
        if snap.profiles.isEmpty {
            let fallback = FlagProfile(name: "Default")
            snap.profiles = [fallback]
            snap.activeProfileID = fallback.id
        }
        if !snap.profiles.contains(where: { $0.id == snap.activeProfileID }) {
            snap.activeProfileID = snap.profiles[0].id
        }
        return snap
    }

    private func save() {
        let snap = Snapshot(
            profiles: profiles,
            activeProfileID: activeProfileID,
            games: games,
            history: history,
            theme: theme,
            hasOnboarded: hasOnboarded
        )
        let encoder = JSONEncoder()
        encoder.dateEncodingStrategy = .iso8601
        if let data = try? encoder.encode(snap) {
            UserDefaults.standard.set(data, forKey: Keys.snapshot)
        }
    }

    // MARK: - Profiles

    var activeProfile: FlagProfile {
        if let profile = profiles.first(where: { $0.id == activeProfileID }) {
            return profile
        }
        return profiles.first ?? FlagProfile(name: "Default")
    }

    static func isValidFlagKey(_ key: String) -> Bool {
        guard !key.isEmpty, key.count <= 256 else { return false }
        for scalar in key.unicodeScalars {
            let v = scalar.value
            let isUpper = v >= 65 && v <= 90
            let isLower = v >= 97 && v <= 122
            let isDigit = v >= 48 && v <= 57
            let isUnderscore = v == 95
            if !(isUpper || isLower || isDigit || isUnderscore) {
                return false
            }
        }
        return true
    }

    func updateActiveProfile(_ mutate: (inout FlagProfile) -> Void) {
        guard let index = profiles.firstIndex(where: { $0.id == activeProfileID }) else { return }
        mutate(&profiles[index])
        profiles[index].updatedAt = Date()
    }

    func setFlag(_ key: String, _ value: FlagValue) {
        updateActiveProfile { $0.flags[key] = value }
    }

    func removeFlag(_ key: String) {
        updateActiveProfile { $0.flags.removeValue(forKey: key) }
    }

    func applyPreset(_ preset: FlagPreset) {
        updateActiveProfile { profile in
            for (key, value) in preset.flags {
                profile.flags[key] = value
            }
        }
    }

    @discardableResult
    func createProfile(named rawName: String) -> UUID? {
        let name = rawName.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !name.isEmpty, name.count <= 64, profiles.count < 50 else { return nil }
        let profile = FlagProfile(name: name)
        profiles.append(profile)
        activeProfileID = profile.id
        return profile.id
    }

    func renameProfile(_ id: UUID, to rawName: String) {
        let name = rawName.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !name.isEmpty, name.count <= 64 else { return }
        guard let index = profiles.firstIndex(where: { $0.id == id }) else { return }
        profiles[index].name = name
        profiles[index].updatedAt = Date()
    }

    @discardableResult
    func duplicateProfile(_ id: UUID) -> UUID? {
        guard profiles.count < 50, let source = profiles.first(where: { $0.id == id }) else { return nil }
        let copy = FlagProfile(name: "\(source.name) copy", flags: source.flags)
        profiles.append(copy)
        activeProfileID = copy.id
        return copy.id
    }

    func deleteProfile(_ id: UUID) {
        guard profiles.count > 1 else { return }
        profiles.removeAll(where: { $0.id == id })
        if activeProfileID == id {
            activeProfileID = profiles[0].id
        }
    }

    func resetProfiles() {
        let fresh = FlagProfile(name: "Default")
        profiles = [fresh]
        activeProfileID = fresh.id
    }

    // MARK: - Import / export

    func exportJSON(_ profile: FlagProfile? = nil) -> String {
        let target = profile ?? activeProfile
        let encoder = JSONEncoder()
        encoder.outputFormatting = [.prettyPrinted, .sortedKeys]
        if let data = try? encoder.encode(target.flags), let text = String(data: data, encoding: .utf8) {
            return text
        }
        return "{}"
    }

    func writeExportFile(_ profile: FlagProfile? = nil) -> URL? {
        let target = profile ?? activeProfile
        let url = FileManager.default.temporaryDirectory.appendingPathComponent("ClientAppSettings.json")
        do {
            try exportJSON(target).write(to: url, atomically: true, encoding: .utf8)
            return url
        } catch {
            return nil
        }
    }

    func importFlags(_ raw: String, mode: FlagImportMode, newName: String) throws -> FlagImportSummary {
        var text = raw.trimmingCharacters(in: .whitespacesAndNewlines)
        if text.hasPrefix("\u{FEFF}") {
            text.removeFirst()
        }
        guard !text.isEmpty else { throw FlagImportError.empty }
        guard text.utf8.count <= 4 * 1024 * 1024 else { throw FlagImportError.tooLarge }
        guard let data = text.data(using: .utf8) else { throw FlagImportError.invalidJSON }
        let object: Any
        do {
            object = try JSONSerialization.jsonObject(with: data, options: [])
        } catch {
            throw FlagImportError.invalidJSON
        }
        guard object is [String: Any] else { throw FlagImportError.notObject }
        let parsed: [String: FlagValue]
        do {
            parsed = try JSONDecoder().decode([String: FlagValue].self, from: data)
        } catch {
            throw FlagImportError.invalidJSON
        }
        guard parsed.count <= 10000 else { throw FlagImportError.tooMany }
        for key in parsed.keys where !AppStore.isValidFlagKey(key) {
            throw FlagImportError.invalidKey(key)
        }

        if mode == .newProfile {
            let name = newName.trimmingCharacters(in: .whitespacesAndNewlines)
            guard !name.isEmpty, name.count <= 64 else { throw FlagImportError.nameRequired }
            guard profiles.count < 50 else { throw FlagImportError.profileLimit }
            let profile = FlagProfile(name: name, flags: parsed)
            profiles.append(profile)
            activeProfileID = profile.id
            return FlagImportSummary(found: parsed.count, added: parsed.count, changed: 0, unchanged: 0, profileName: name)
        }

        guard let index = profiles.firstIndex(where: { $0.id == activeProfileID }) else {
            throw FlagImportError.empty
        }
        let name = profiles[index].name
        let previous = profiles[index].flags
        var added = 0
        var changed = 0
        var unchanged = 0
        for (key, value) in parsed {
            if let existing = previous[key] {
                if existing == value {
                    unchanged += 1
                } else {
                    changed += 1
                }
            } else {
                added += 1
            }
        }
        if mode == .replace {
            // Replace swaps the whole profile for the imported flags.
            profiles[index].flags = parsed
        } else {
            // Merge adds new flags and updates changed ones; other flags stay.
            for (key, value) in parsed {
                profiles[index].flags[key] = value
            }
        }
        profiles[index].updatedAt = Date()
        return FlagImportSummary(found: parsed.count, added: added, changed: changed, unchanged: unchanged, profileName: name)
    }

    // MARK: - Games & history

    func addGame(_ game: Game) -> Bool {
        if games.contains(where: { $0.id == game.id }) {
            return false
        }
        games.append(game)
        return true
    }

    func removeGame(_ id: Int) {
        games.removeAll(where: { $0.id == id })
        history.removeAll(where: { $0 == id })
    }

    func togglePinned(_ id: Int) {
        guard let index = games.firstIndex(where: { $0.id == id }) else { return }
        games[index].pinned.toggle()
    }

    func markLaunched(_ id: Int) {
        guard let index = games.firstIndex(where: { $0.id == id }) else { return }
        games[index].lastPlayed = Date()
        history.removeAll(where: { $0 == id })
        history.insert(id, at: 0)
        if history.count > 8 {
            history = Array(history.prefix(8))
        }
    }

    func game(withID id: Int) -> Game? {
        games.first(where: { $0.id == id })
    }

    var recentGames: [Game] {
        history.compactMap { id in games.first(where: { $0.id == id }) }
    }

    func clearHistory() {
        history = []
        for index in games.indices {
            games[index].lastPlayed = nil
        }
    }

    func resetAll() {
        let seed = AppStore.seed()
        profiles = seed.profiles
        activeProfileID = seed.activeProfileID
        games = seed.games
        history = seed.history
        theme = seed.theme
        hasOnboarded = true
    }

    // MARK: - Network

    func refreshNews() async {
        var request = URLRequest(url: Brand.urlFeed, cachePolicy: .reloadIgnoringLocalCacheData, timeoutInterval: 15)
        request.setValue("SulStrap iOS/\(AppInfo.version)", forHTTPHeaderField: "User-Agent")
        do {
            let (data, response) = try await URLSession.shared.data(for: request)
            guard let http = response as? HTTPURLResponse, (200..<300).contains(http.statusCode) else {
                throw URLError(.badServerResponse)
            }
            let feed = try JSONDecoder().decode(NewsFeed.self, from: data)
            news = feed.posts
            newsError = nil
        } catch {
            if news.isEmpty {
                newsError = "News could not be loaded. Check your connection and try again."
            }
        }
    }

    func refreshGames() async {
        guard !refreshingGames else { return }
        refreshingGames = true
        defer { refreshingGames = false }
        for game in games {
            if game.iconURL != nil && game.universeId != nil {
                continue
            }
            guard let updated = await RobloxService.refresh(game) else { continue }
            guard let index = games.firstIndex(where: { $0.id == updated.id }) else { continue }
            var merged = games[index]
            merged.universeId = updated.universeId
            merged.name = updated.name
            merged.creator = updated.creator
            merged.playing = updated.playing
            merged.visits = updated.visits
            if let icon = updated.iconURL {
                merged.iconURL = icon
            }
            games[index] = merged
        }
    }
}
