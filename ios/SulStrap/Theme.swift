import SwiftUI

enum Brand {
    static let gold = Color(hex: 0xE9B949)
    static let goldLight = Color(hex: 0xFFE08A)
    static let dark = Color(hex: 0x07080C)
    static let panel = Color(hex: 0x11131B)
    static let text = Color(hex: 0xF3F1EA)
    static let muted = Color(hex: 0x9AA0AD)
    static let romBlue = Color(hex: 0x1D4FB8)
    static let romYellow = Color(hex: 0xFCD116)
    static let romRed = Color(hex: 0xCE1126)
    static let green = Color(hex: 0x4CD97B)
    static let youtube = Color(hex: 0xFF4444)
    static let danger = Color(hex: 0xFF5A5F)

    static let urlWebsite = URL(string: "https://bossulthegoat-stack.github.io/SulStrap/")!
    static let urlGitHub = URL(string: "https://github.com/bossulthegoat-stack/SulStrap")!
    static let urlReleases = URL(string: "https://github.com/bossulthegoat-stack/SulStrap/releases")!
    static let urlYouTube = URL(string: "https://www.youtube.com/channel/UC-Q4kHD2B-6pv0HCYtOiAKA")!
    static let urlFeed = URL(string: "https://raw.githubusercontent.com/bossulthegoat-stack/SulStrap/main/feed.json")!
    static let urlGameBanana = URL(string: "https://gamebanana.com/games/2879")!
    static let urlKliko = URL(string: "https://github.com/klikos-modloader/marketplace")!
    static let urlSkyboxPack = URL(string: "https://github.com/KloBraticc/SkyboxPackV2")!
    static let urlRoblox = URL(string: "https://www.roblox.com/")!
}

enum AppInfo {
    static var version: String {
        (Bundle.main.infoDictionary?["CFBundleShortVersionString"] as? String) ?? "2.0.0"
    }

    static var build: String {
        (Bundle.main.infoDictionary?["CFBundleVersion"] as? String) ?? "1"
    }
}

extension Color {
    init(hex: UInt32, alpha: Double = 1) {
        let r = Double((hex >> 16) & 0xFF) / 255.0
        let g = Double((hex >> 8) & 0xFF) / 255.0
        let b = Double(hex & 0xFF) / 255.0
        self.init(.sRGB, red: r, green: g, blue: b, opacity: alpha)
    }
}

enum AppTheme: String, CaseIterable, Identifiable, Codable {
    case sulstrap
    case gold
    case blue
    case orange
    case mica

    var id: String { rawValue }

    var name: String {
        switch self {
        case .sulstrap: return "SulStrap Purple"
        case .gold: return "Bucovina Gold"
        case .blue: return "Blue"
        case .orange: return "Orange"
        case .mica: return "Mica"
        }
    }

    var blurb: String {
        switch self {
        case .sulstrap: return "The signature SulStrap theme"
        case .gold: return "Black and gold, straight from the crest"
        case .blue: return "The classic blue Roblox look"
        case .orange: return "Warm orange, like SulStrap on Windows"
        case .mica: return "Soft neutral grey with a frosted feel"
        }
    }

    var accent: Color {
        switch self {
        case .sulstrap: return Color(hex: 0x8B7BF7)
        case .gold: return Color(hex: 0xE9B949)
        case .blue: return Color(hex: 0x4A8DFF)
        case .orange: return Color(hex: 0xF08A3C)
        case .mica: return Color(hex: 0x9FB0D0)
        }
    }

    var accentSoft: Color {
        accent.opacity(0.16)
    }

    var background: Color {
        switch self {
        case .sulstrap: return Color(hex: 0x0B0714)
        case .gold: return Color(hex: 0x0B0A07)
        case .blue: return Color(hex: 0x070B14)
        case .orange: return Color(hex: 0x120B06)
        case .mica: return Color(hex: 0x0E1015)
        }
    }

    var panel: Color {
        switch self {
        case .sulstrap: return Color(hex: 0x181226)
        case .gold: return Color(hex: 0x17150F)
        case .blue: return Color(hex: 0x101726)
        case .orange: return Color(hex: 0x1D140D)
        case .mica: return Color(hex: 0x181B22)
        }
    }

    var panelAlt: Color {
        switch self {
        case .sulstrap: return Color(hex: 0x211A33)
        case .gold: return Color(hex: 0x211E16)
        case .blue: return Color(hex: 0x182033)
        case .orange: return Color(hex: 0x281C12)
        case .mica: return Color(hex: 0x20242D)
        }
    }
}
