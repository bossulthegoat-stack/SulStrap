import SwiftUI

struct RootView: View {
    @EnvironmentObject private var store: AppStore
    @State private var selectedTab: Int

    init() {
        // Optional launch hook used by the screenshot workflow in CI. Normal
        // launches never set SULSTRAP_SCREEN, so this just starts on Home.
        let screen = ProcessInfo.processInfo.environment["SULSTRAP_SCREEN"] ?? ""
        let initial: Int
        switch screen {
        case "library": initial = 1
        case "fastflags": initial = 2
        case "mods": initial = 3
        case "more": initial = 4
        default: initial = 0
        }
        _selectedTab = State(initialValue: initial)
    }

    private var screenshotScreen: String {
        ProcessInfo.processInfo.environment["SULSTRAP_SCREEN"] ?? ""
    }

    private var onboardingBinding: Binding<Bool> {
        Binding(
            get: { !store.hasOnboarded && screenshotScreen.isEmpty },
            set: { newValue in
                if !newValue {
                    store.hasOnboarded = true
                }
            }
        )
    }

    var body: some View {
        TabView(selection: $selectedTab) {
            HomeView(selectedTab: $selectedTab)
                .tabItem { Label("Home", systemImage: "house.fill") }
                .tag(0)

            LibraryView()
                .tabItem { Label("Library", systemImage: "square.grid.2x2.fill") }
                .tag(1)

            FastFlagsView()
                .tabItem { Label("FastFlags", systemImage: "flag.fill") }
                .tag(2)

            ModsView()
                .tabItem { Label("Mods", systemImage: "paintbrush.fill") }
                .tag(3)

            MoreView()
                .tabItem { Label("More", systemImage: "ellipsis.circle.fill") }
                .tag(4)
        }
        .tint(store.theme.accent)
        .fullScreenCover(isPresented: onboardingBinding) {
            OnboardingView()
                .environmentObject(store)
        }
    }
}
