import Foundation

// MARK: - FastFlags

enum FlagValue: Codable, Equatable, Hashable {
    case bool(Bool)
    case int(Int)
    case double(Double)
    case string(String)

    init(from decoder: Decoder) throws {
        let container = try decoder.singleValueContainer()
        if let b = try? container.decode(Bool.self) {
            self = .bool(b)
            return
        }
        if let i = try? container.decode(Int.self) {
            self = .int(i)
            return
        }
        if let d = try? container.decode(Double.self), d.isFinite {
            self = .double(d)
            return
        }
        if let s = try? container.decode(String.self) {
            self = .string(s)
            return
        }
        throw DecodingError.typeMismatch(
            FlagValue.self,
            DecodingError.Context(codingPath: decoder.codingPath, debugDescription: "Unsupported FastFlag value")
        )
    }

    func encode(to encoder: Encoder) throws {
        var container = encoder.singleValueContainer()
        switch self {
        case .bool(let b): try container.encode(b)
        case .int(let i): try container.encode(i)
        case .double(let d): try container.encode(d)
        case .string(let s): try container.encode(s)
        }
    }

    var display: String {
        switch self {
        case .bool(let b): return b ? "true" : "false"
        case .int(let i): return String(i)
        case .double(let d):
            if d == d.rounded() && abs(d) < 1_000_000_000_000_000 {
                return String(Int(d))
            }
            return String(d)
        case .string(let s): return "\"\(s)\""
        }
    }

    var typeName: String {
        switch self {
        case .bool: return "True/false"
        case .int, .double: return "Number"
        case .string: return "Text"
        }
    }
}

struct FlagProfile: Codable, Identifiable, Equatable {
    var id: UUID = UUID()
    var name: String
    var flags: [String: FlagValue] = [:]
    var updatedAt: Date = Date()
}

// MARK: - Games

struct Game: Codable, Identifiable, Equatable {
    var id: Int
    var name: String
    var creator: String = "Roblox"
    var iconURL: String?
    var universeId: Int?
    var playing: Int?
    var visits: Int?
    var pinned: Bool = false
    var lastPlayed: Date?

    var startURL: URL? {
        URL(string: "https://www.roblox.com/games/start?placeId=\(id)")
    }

    var pageURL: URL? {
        URL(string: "https://www.roblox.com/games/\(id)/")
    }

    var iconURLValue: URL? {
        guard let iconURL = iconURL else { return nil }
        return URL(string: iconURL)
    }
}

// MARK: - News feed

struct NewsLink: Codable, Hashable {
    var label: String
    var url: String
}

struct NewsPost: Codable, Identifiable, Hashable {
    var id: String
    var date: String
    var title: String
    var body: String
    var links: [NewsLink]?
}

struct NewsFeed: Codable {
    var version: Int?
    var posts: [NewsPost]
}
