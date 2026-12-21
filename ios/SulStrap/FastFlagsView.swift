import SwiftUI

struct FlagRowModel: Identifiable {
    let key: String
    let value: FlagValue

    var id: String { key }
}

struct FastFlagsView: View {
    @EnvironmentObject private var store: AppStore
    @State private var search = ""
    @State private var editorItem: FlagEditorItem?
    @State private var showPresets = false
    @State private var showProfiles = false
    @State private var showImport = false
    @State private var showExport = false
    @State private var toast: String?

    private let columns = [
        GridItem(.flexible(), spacing: 10),
        GridItem(.flexible(), spacing: 10)
    ]

    private var flags: [FlagRowModel] {
        let trimmed = search.trimmingCharacters(in: .whitespacesAndNewlines)
        let mapped: [FlagRowModel] = store.activeProfile.flags.map { entry in
            FlagRowModel(key: entry.key, value: entry.value)
        }
        let filtered: [FlagRowModel]
        if trimmed.isEmpty {
            filtered = mapped
        } else {
            filtered = mapped.filter { row in
                row.key.localizedCaseInsensitiveContains(trimmed)
                    || row.value.display.localizedCaseInsensitiveContains(trimmed)
            }
        }
        return filtered.sorted { $0.key.localizedCaseInsensitiveCompare($1.key) == .orderedAscending }
    }

    var body: some View {
        NavigationStack {
            ScrollView {
                VStack(alignment: .leading, spacing: 16) {
                    profileCard
                    NoticeCard(
                        text: "iOS does not let apps inject FastFlags into Roblox. Build your profile here, then export ClientAppSettings.json and import it in SulStrap's FastFlag Editor on Windows or Android.",
                        systemImage: "exclamationmark.triangle.fill",
                        tint: Brand.gold
                    )
                    actionGrid
                    flagsSection
                    howToCard
                }
                .padding(.horizontal, 18)
                .padding(.top, 8)
                .padding(.bottom, 30)
            }
            .background(store.theme.background.ignoresSafeArea())
            .navigationTitle("FastFlags")
            .searchable(
                text: $search,
                placement: .navigationBarDrawer(displayMode: .always),
                prompt: "Search flags"
            )
            .overlay(alignment: .top) {
                toastView
            }
            .sheet(item: $editorItem) { item in
                FlagEditorSheet(item: item)
                    .environmentObject(store)
            }
            .sheet(isPresented: $showPresets) {
                PresetsSheet { name in
                    showToast("Applied \(name)")
                }
                .environmentObject(store)
            }
            .sheet(isPresented: $showProfiles) {
                ProfilesSheet()
                    .environmentObject(store)
            }
            .sheet(isPresented: $showImport) {
                ImportSheet { summary in
                    showToast("Imported: \(summary.message)")
                }
                .environmentObject(store)
            }
            .sheet(isPresented: $showExport) {
                ExportSheet()
                    .environmentObject(store)
            }
        }
    }

    // MARK: - Profile card

    private var profileCard: some View {
        Panel {
            HStack(spacing: 12) {
                Image(systemName: "flag.fill")
                    .font(.system(size: 17, weight: .semibold))
                    .foregroundColor(store.theme.accent)
                    .frame(width: 44, height: 44)
                    .background(
                        RoundedRectangle(cornerRadius: 12, style: .continuous)
                            .fill(store.theme.accent.opacity(0.16))
                    )
                VStack(alignment: .leading, spacing: 2) {
                    Text(store.activeProfile.name)
                        .font(.system(size: 17, weight: .bold, design: .rounded))
                        .foregroundColor(.white)
                        .lineLimit(1)
                    Text("\(store.activeProfile.flags.count) flags · \(store.profiles.count) profile\(store.profiles.count == 1 ? "" : "s")")
                        .font(.caption)
                        .foregroundColor(Brand.muted)
                }
                Spacer(minLength: 4)
                Menu {
                    ForEach(store.profiles) { profile in
                        Button {
                            store.activeProfileID = profile.id
                        } label: {
                            if profile.id == store.activeProfileID {
                                Label("\(profile.name) (\(profile.flags.count))", systemImage: "checkmark")
                            } else {
                                Text("\(profile.name) (\(profile.flags.count))")
                            }
                        }
                    }
                    Divider()
                    Button {
                        showProfiles = true
                    } label: {
                        Label("Manage profiles", systemImage: "slider.horizontal.3")
                    }
                } label: {
                    HStack(spacing: 5) {
                        Text("Switch")
                        Image(systemName: "chevron.down")
                            .font(.system(size: 9, weight: .bold))
                    }
                    .font(.caption.weight(.bold))
                    .foregroundColor(store.theme.accent)
                    .padding(.horizontal, 11)
                    .padding(.vertical, 8)
                    .background(Capsule().fill(store.theme.accent.opacity(0.14)))
                    .overlay(Capsule().stroke(store.theme.accent.opacity(0.35), lineWidth: 1))
                }
            }
        }
    }

    // MARK: - Actions

    private var actionGrid: some View {
        LazyVGrid(columns: columns, spacing: 10) {
            toolButton("Presets", "wand.and.stars") {
                showPresets = true
            }
            toolButton("Add flag", "plus.circle.fill") {
                editorItem = FlagEditorItem(key: nil, value: nil)
            }
            toolButton("Import", "square.and.arrow.down.fill") {
                showImport = true
            }
            toolButton("Export", "square.and.arrow.up.fill") {
                showExport = true
            }
        }
    }

    private func toolButton(_ title: String, _ systemImage: String, action: @escaping () -> Void) -> some View {
        Button(action: action) {
            HStack(spacing: 9) {
                Image(systemName: systemImage)
                    .font(.system(size: 14, weight: .semibold))
                    .foregroundColor(store.theme.accent)
                Text(title)
                    .font(.system(size: 14, weight: .bold, design: .rounded))
                    .foregroundColor(.white)
                Spacer(minLength: 0)
            }
            .padding(.horizontal, 12)
            .padding(.vertical, 13)
            .frame(maxWidth: .infinity)
            .background(
                RoundedRectangle(cornerRadius: 14, style: .continuous)
                    .fill(store.theme.panel)
            )
            .overlay(
                RoundedRectangle(cornerRadius: 14, style: .continuous)
                    .stroke(Color.white.opacity(0.07), lineWidth: 1)
            )
        }
        .buttonStyle(.plain)
    }

    // MARK: - Flags list

    private var flagsSection: some View {
        VStack(alignment: .leading, spacing: 10) {
            SectionTitle(
                title: "Flags (\(flags.count))",
                subtitle: search.isEmpty ? "Tap the pencil to edit a flag" : "Search results"
            )
            if flags.isEmpty {
                Panel {
                    VStack(alignment: .leading, spacing: 8) {
                        Text(store.activeProfile.flags.isEmpty ? "No flags in this profile yet." : "No flags match your search.")
                            .font(.system(size: 15, weight: .semibold))
                            .foregroundColor(.white)
                        if store.activeProfile.flags.isEmpty {
                            Text("Tap Presets to start from a recommended setup, or Add flag to write your own. You can also import a ClientAppSettings.json file.")
                                .font(.footnote)
                                .foregroundColor(Brand.muted)
                                .fixedSize(horizontal: false, vertical: true)
                        }
                    }
                }
            } else {
                ForEach(flags) { row in
                    flagRow(row)
                }
            }
        }
    }

    private func flagRow(_ row: FlagRowModel) -> some View {
        HStack(alignment: .center, spacing: 8) {
            VStack(alignment: .leading, spacing: 4) {
                Text(row.key)
                    .font(.system(size: 12.5, weight: .semibold, design: .monospaced))
                    .foregroundColor(Color(hex: 0xE8E5DD))
                    .lineLimit(2)
                    .fixedSize(horizontal: false, vertical: true)
                HStack(spacing: 6) {
                    Text(row.value.display)
                        .font(.system(size: 13, weight: .bold, design: .monospaced))
                        .foregroundColor(store.theme.accent)
                        .lineLimit(1)
                    Text(row.value.typeName)
                        .font(.caption2)
                        .foregroundColor(Brand.muted)
                }
            }
            Spacer(minLength: 4)
            Button {
                editorItem = FlagEditorItem(key: row.key, value: row.value)
            } label: {
                Image(systemName: "pencil")
                    .font(.system(size: 13, weight: .semibold))
                    .foregroundColor(Brand.muted)
                    .frame(width: 32, height: 32)
                    .background(Circle().fill(Color.white.opacity(0.05)))
            }
            .buttonStyle(.plain)
            .accessibilityLabel("Edit \(row.key)")

            Button {
                store.removeFlag(row.key)
                showToast("Removed \(row.key)")
            } label: {
                Image(systemName: "trash")
                    .font(.system(size: 13, weight: .semibold))
                    .foregroundColor(Brand.danger)
                    .frame(width: 32, height: 32)
                    .background(Circle().fill(Brand.danger.opacity(0.10)))
            }
            .buttonStyle(.plain)
            .accessibilityLabel("Delete \(row.key)")
        }
        .padding(12)
        .background(
            RoundedRectangle(cornerRadius: 14, style: .continuous)
                .fill(store.theme.panel)
        )
        .overlay(
            RoundedRectangle(cornerRadius: 14, style: .continuous)
                .stroke(Color.white.opacity(0.06), lineWidth: 1)
        )
    }

    // MARK: - How to apply

    private var howToCard: some View {
        VStack(alignment: .leading, spacing: 10) {
            SectionTitle(title: "How to apply your flags", subtitle: "Takes about a minute")
            Panel {
                VStack(alignment: .leading, spacing: 12) {
                    stepRow(1, "Tap Export and share ClientAppSettings.json to your PC or Android phone.")
                    stepRow(2, "Open SulStrap → FastFlag Editor → More options → Import from file.")
                    stepRow(3, "Pick the JSON file, choose Replace or Merge, then launch Roblox.")
                    Text("On Windows, Roblox only honours flags on its allowlist; on Android with root or the SulStrap helper, every flag in the profile is applied.")
                        .font(.caption)
                        .foregroundColor(Brand.muted)
                        .fixedSize(horizontal: false, vertical: true)
                }
            }
        }
    }

    private func stepRow(_ number: Int, _ text: String) -> some View {
        HStack(alignment: .top, spacing: 10) {
            Text("\(number)")
                .font(.caption.weight(.heavy))
                .foregroundColor(Color(hex: 0x1A1408))
                .frame(width: 22, height: 22)
                .background(Circle().fill(Brand.gold))
            Text(text)
                .font(.footnote)
                .foregroundColor(Color(hex: 0xE3E0D8))
                .fixedSize(horizontal: false, vertical: true)
            Spacer(minLength: 0)
        }
    }

    // MARK: - Toast

    @ViewBuilder
    private var toastView: some View {
        if let toast = toast {
            Text(toast)
                .font(.footnote.weight(.semibold))
                .foregroundColor(.white)
                .multilineTextAlignment(.center)
                .padding(.horizontal, 14)
                .padding(.vertical, 10)
                .background(Capsule().fill(Color(hex: 0x232637)))
                .overlay(Capsule().stroke(Color.white.opacity(0.12), lineWidth: 1))
                .shadow(color: .black.opacity(0.4), radius: 10, x: 0, y: 4)
                .padding(.top, 8)
                .transition(.move(edge: .top).combined(with: .opacity))
        }
    }

    private func showToast(_ message: String) {
        withAnimation(.easeInOut(duration: 0.2)) {
            self.toast = message
        }
        let expected = message
        DispatchQueue.main.asyncAfter(deadline: .now() + 2.6) {
            if self.toast == expected {
                withAnimation(.easeInOut(duration: 0.2)) {
                    self.toast = nil
                }
            }
        }
    }
}
