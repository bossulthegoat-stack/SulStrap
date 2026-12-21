import SwiftUI

struct OnboardingView: View {
    @EnvironmentObject private var store: AppStore

    private let works: [(String, String)] = [
        ("flag.fill", "FastFlag Studio: presets, editor, profiles, import and export"),
        ("square.grid.2x2.fill", "Game library, quick launch, pinned games and launch history"),
        ("newspaper.fill", "SulStrap news, release notes, themes and official links")
    ]

    private let needsDesktop: [(String, String)] = [
        ("exclamationmark.triangle.fill", "Applying FastFlags to Roblox: iOS does not let apps change Roblox's files or launch options"),
        ("paintbrush.fill", "Installing mods, cursors, skyboxes and fonts into Roblox")
    ]

    var body: some View {
        ZStack {
            LinearGradient(
                colors: [Color(hex: 0x141026), store.theme.background, Color(hex: 0x050509)],
                startPoint: .top,
                endPoint: .bottom
            )
            .ignoresSafeArea()

            ScrollView {
                VStack(spacing: 18) {
                    CrestBadge(size: 132)
                        .padding(.top, 26)

                    VStack(spacing: 6) {
                        Wordmark(size: 36)
                        Text("Welcome to SulStrap for iOS")
                            .font(.system(size: 19, weight: .bold, design: .rounded))
                            .foregroundColor(.white)
                        Text("The Romanian-flavoured Roblox companion, built for iPhone. Set up FastFlags, find your games and keep up with SulStrap.")
                            .font(.subheadline)
                            .foregroundColor(Brand.muted)
                            .multilineTextAlignment(.center)
                            .fixedSize(horizontal: false, vertical: true)
                    }
                    .padding(.horizontal, 8)

                    TricolorBar(height: 4)
                        .frame(width: 120)

                    Panel {
                        VStack(alignment: .leading, spacing: 13) {
                            Text("Works on iPhone")
                                .font(.system(size: 16, weight: .bold, design: .rounded))
                                .foregroundColor(Brand.green)
                            ForEach(Array(works.indices), id: \.self) { index in
                                bulletRow(icon: works[index].0, text: works[index].1, tint: Brand.green)
                            }
                        }
                    }

                    Panel {
                        VStack(alignment: .leading, spacing: 13) {
                            Text("Needs SulStrap on PC or Android")
                                .font(.system(size: 16, weight: .bold, design: .rounded))
                                .foregroundColor(Brand.gold)
                            ForEach(Array(needsDesktop.indices), id: \.self) { index in
                                bulletRow(icon: needsDesktop[index].0, text: needsDesktop[index].1, tint: Brand.gold)
                            }
                            Text("Build your profile here, export ClientAppSettings.json and import it in SulStrap's FastFlag Editor on Windows or Android. Free, open source, no account needed.")
                                .font(.caption)
                                .foregroundColor(Brand.muted)
                                .fixedSize(horizontal: false, vertical: true)
                        }
                    }

                    Button {
                        store.hasOnboarded = true
                    } label: {
                        Label("Get started", systemImage: "arrow.right.circle.fill")
                    }
                    .buttonStyle(PrimaryButtonStyle(tint: Brand.gold))
                    .padding(.top, 4)

                    Text("Based on Voidstrap by KloBraticc")
                        .font(.caption2)
                        .foregroundColor(Brand.muted.opacity(0.8))
                        .padding(.bottom, 24)
                }
                .padding(.horizontal, 20)
            }
        }
    }

    private func bulletRow(icon: String, text: String, tint: Color) -> some View {
        HStack(alignment: .top, spacing: 10) {
            Image(systemName: icon)
                .font(.system(size: 13, weight: .semibold))
                .foregroundColor(tint)
                .frame(width: 20)
                .padding(.top, 2)
            Text(text)
                .font(.footnote)
                .foregroundColor(Color(hex: 0xE3E0D8))
                .fixedSize(horizontal: false, vertical: true)
            Spacer(minLength: 0)
        }
    }
}
