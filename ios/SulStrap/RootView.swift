import SwiftUI

struct RootView: View {
    @EnvironmentObject private var store: AppStore
    @State private var selectedTab: Int = 0

    private var onboardingBinding: Binding<Bool> {
        Binding(
            get: { !store.hasOnboarded },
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
