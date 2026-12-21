import Foundation

enum RobloxServiceError: LocalizedError {
    case badPlaceId
    case notFound
    case network(String)
    case decoding

    var errorDescription: String? {
        switch self {
        case .badPlaceId:
            return "Enter a valid PlaceId or Roblox game link."
        case .notFound:
            return "No Roblox game was found with that PlaceId."
        case .network(let message):
            return message.isEmpty ? "Could not reach Roblox. Check your connection and try again." : message
        case .decoding:
            return "Roblox sent a response SulStrap could not read."
        }
    }
}

struct RobloxGameDetails {
    var universeId: Int
    var name: String
    var creator: String
    var playing: Int?
    var visits: Int?
}

struct RobloxService {
    // MARK: Place ID parsing

    static func parsePlaceId(_ text: String) -> Int? {
        let trimmed = text.trimmingCharacters(in: .whitespacesAndNewlines)
        if let value = Int(trimmed), value > 0 {
            return value
        }
        let patterns = ["/games/(\\d+)", "[?&]placeId=(\\d+)", "[?&]placeid=(\\d+)"]
        for pattern in patterns {
            guard let regex = try? NSRegularExpression(pattern: pattern, options: [.caseInsensitive]) else { continue }
            let range = NSRange(trimmed.startIndex..<trimmed.endIndex, in: trimmed)
            guard let match = regex.firstMatch(in: trimmed, options: [], range: range), match.numberOfRanges > 1 else { continue }
            if let matchRange = Range(match.range(at: 1), in: trimmed), let value = Int(trimmed[matchRange]) {
                return value
            }
        }
        return nil
    }

    // MARK: Networking

    private static func requestJSON(_ url: URL) async throws -> Data {
        var request = URLRequest(url: url, cachePolicy: .reloadIgnoringLocalCacheData, timeoutInterval: 20)
        request.setValue("SulStrap iOS/\(AppInfo.version)", forHTTPHeaderField: "User-Agent")
        request.setValue("application/json", forHTTPHeaderField: "Accept")
        do {
            let (data, response) = try await URLSession.shared.data(for: request)
            guard let http = response as? HTTPURLResponse else {
                throw RobloxServiceError.network("")
            }
            if http.statusCode == 404 {
                throw RobloxServiceError.notFound
            }
            guard (200..<300).contains(http.statusCode) else {
                throw RobloxServiceError.network("Roblox returned HTTP \(http.statusCode).")
            }
            return data
        } catch let error as RobloxServiceError {
            throw error
        } catch {
            throw RobloxServiceError.network("")
        }
    }

    // MARK: Lookups

    static func universeId(forPlace placeId: Int) async throws -> Int {
        guard let url = URL(string: "https://apis.roblox.com/universes/v1/places/\(placeId)/universe") else {
            throw RobloxServiceError.badPlaceId
        }
        let data = try await requestJSON(url)
        struct Response: Decodable {
            let universeId: Int?
        }
        guard let decoded = try? JSONDecoder().decode(Response.self, from: data), let universeId = decoded.universeId else {
            throw RobloxServiceError.notFound
        }
        return universeId
    }

    static func details(universeId: Int) async throws -> RobloxGameDetails {
        guard let url = URL(string: "https://games.roblox.com/v1/games?universeIds=\(universeId)") else {
            throw RobloxServiceError.badPlaceId
        }
        let data = try await requestJSON(url)
        struct Response: Decodable {
            struct Item: Decodable {
                struct Creator: Decodable {
                    let name: String?
                }
                let id: Int
                let name: String?
                let creator: Creator?
                let playing: Int?
                let visits: Int?
            }
            let data: [Item]
        }
        guard let decoded = try? JSONDecoder().decode(Response.self, from: data) else {
            throw RobloxServiceError.decoding
        }
        guard let item = decoded.data.first else {
            throw RobloxServiceError.notFound
        }
        return RobloxGameDetails(
            universeId: item.id,
            name: item.name ?? "Roblox game",
            creator: item.creator?.name ?? "Roblox",
            playing: item.playing,
            visits: item.visits
        )
    }

    static func iconURL(universeId: Int) async throws -> String? {
        guard let url = URL(string: "https://thumbnails.roblox.com/v1/games/icons?universeIds=\(universeId)&returnPolicy=PlaceHolder&size=256x256&format=Png&isCircular=false") else {
            return nil
        }
        let data = try await requestJSON(url)
        struct Response: Decodable {
            struct Item: Decodable {
                let imageUrl: String?
                let state: String?
            }
            let data: [Item]
        }
        guard let decoded = try? JSONDecoder().decode(Response.self, from: data) else {
            return nil
        }
        return decoded.data.first?.imageUrl
    }

    /// Resolves a PlaceId or Roblox link into a complete Game record.
    static func lookup(placeId: Int) async throws -> Game {
        let universe = try await universeId(forPlace: placeId)
        let info = try await details(universeId: universe)
        var game = Game(
            id: placeId,
            name: info.name,
            creator: info.creator,
            iconURL: nil,
            universeId: info.universeId,
            playing: info.playing,
            visits: info.visits
        )
        if let icon = try? await iconURL(universeId: info.universeId) {
            game.iconURL = icon
        }
        return game
    }

    /// Refreshes a seed game's icon and details.
    static func refresh(_ game: Game) async -> Game? {
        guard let universe = try? await universeId(forPlace: game.id) else { return nil }
        guard let info = try? await details(universeId: universe) else { return nil }
        var updated = game
        updated.universeId = universe
        updated.name = info.name
        updated.creator = info.creator
        updated.playing = info.playing
        updated.visits = info.visits
        if let icon = try? await iconURL(universeId: universe) {
            updated.iconURL = icon
        }
        return updated
    }
}
