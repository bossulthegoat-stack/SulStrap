import SwiftUI
import UIKit
import UniformTypeIdentifiers

// MARK: - Flag editor (add / edit)

struct FlagEditorItem: Identifiable {
    let id = UUID()
    let key: String?
    let value: FlagValue?
}

struct FlagEditorSheet: View {
    @EnvironmentObject private var store: AppStore
    @Environment(\.dismiss) private var dismiss
    let item: FlagEditorItem

    @State private var key = ""
    @State private var kind = 0
    @State private var boolValue = true
    @State private var numberText = ""
    @State private var textValue = ""
    @State private var errorMessage: String?
    @State private var loaded = false

    private var isEditing: Bool { item.key != nil }

    var body: some View {
        NavigationStack {
            ScrollView {
                VStack(alignment: .leading, spacing: 16) {
                    Panel {
                        VStack(alignment: .leading, spacing: 8) {
                            Text("Flag name")
                                .font(.caption.weight(.semibold))
                                .foregroundColor(Brand.muted)
                            TextField("DFIntTaskSchedulerTargetFps", text: $key)
                                .autocorrectionDisabled()
                                .textInputAutocapitalization(.never)
                                .font(.system(size: 14, weight: .semibold, design: .monospaced))
                                .foregroundColor(.white)
                                .padding(12)
                                .background(
                                    RoundedRectangle(cornerRadius: 12, style: .continuous)
                                        .fill(store.theme.panelAlt)
                                )
                        }
                    }

                    Panel {
                        VStack(alignment: .leading, spacing: 12) {
                            Text("Value type")
                                .font(.caption.weight(.semibold))
                                .foregroundColor(Brand.muted)
                            Picker("Value type", selection: $kind) {
                                Text("True/false").tag(0)
                                Text("Number").tag(1)
                                Text("Text").tag(2)
                            }
                            .pickerStyle(.segmented)
                            valueEditor
                        }
                    }

                    if let errorMessage = errorMessage {
                        Text(errorMessage)
                            .font(.footnote)
                            .foregroundColor(Brand.danger)
                            .fixedSize(horizontal: false, vertical: true)
                    }

                    Button {
                        save()
                    } label: {
                        Label(isEditing ? "Save changes" : "Add flag", systemImage: "checkmark.circle.fill")
                    }
                    .buttonStyle(PrimaryButtonStyle(tint: store.theme.accent, foreground: .white))
                }
                .padding(18)
            }
            .background(store.theme.background.ignoresSafeArea())
            .navigationTitle(isEditing ? "Edit flag" : "Add flag")
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .navigationBarLeading) {
                    Button("Cancel") {
                        dismiss()
                    }
                    .foregroundColor(store.theme.accent)
                }
            }
        }
        .preferredColorScheme(.dark)
        .onAppear {
            guard !loaded else { return }
            loaded = true
            if let existingKey = item.key {
                key = existingKey
            }
            if let value = item.value {
                switch value {
                case .bool(let b):
                    kind = 0
                    boolValue = b
                case .int(let i):
                    kind = 1
                    numberText = String(i)
                case .double(let d):
                    kind = 1
                    numberText = String(d)
                case .string(let s):
                    kind = 2
                    textValue = s
                }
            }
        }
    }

    @ViewBuilder
    private var valueEditor: some View {
        switch kind {
        case 0:
            Toggle(isOn: $boolValue) {
                Text(boolValue ? "true" : "false")
                    .font(.system(size: 15, weight: .bold, design: .monospaced))
                    .foregroundColor(store.theme.accent)
            }
            .tint(store.theme.accent)
        case 1:
            TextField("240", text: $numberText)
                .keyboardType(.numbersAndPunctuation)
                .autocorrectionDisabled()
                .textInputAutocapitalization(.never)
                .font(.system(size: 15, weight: .bold, design: .monospaced))
                .foregroundColor(.white)
                .padding(12)
                .background(
                    RoundedRectangle(cornerRadius: 12, style: .continuous)
                        .fill(store.theme.panelAlt)
                )
        default:
            TextField("Value", text: $textValue)
                .autocorrectionDisabled()
                .textInputAutocapitalization(.never)
                .foregroundColor(.white)
                .padding(12)
                .background(
                    RoundedRectangle(cornerRadius: 12, style: .continuous)
                        .fill(store.theme.panelAlt)
                )
        }
    }

    private func save() {
        errorMessage = nil
        let trimmedKey = key.trimmingCharacters(in: .whitespacesAndNewlines)
        guard AppStore.isValidFlagKey(trimmedKey) else {
            errorMessage = "Use only letters, numbers and underscores, up to 256 characters."
            return
        }
        if item.key == nil {
            if store.activeProfile.flags[trimmedKey] != nil {
                errorMessage = "This profile already has that flag."
                return
            }
            if store.activeProfile.flags.count >= 10000 {
                errorMessage = "A profile can hold up to 10000 flags."
                return
            }
        }
        let value: FlagValue
        switch kind {
        case 0:
            value = .bool(boolValue)
        case 1:
            let trimmed = numberText.trimmingCharacters(in: .whitespacesAndNewlines)
            if let intValue = Int(trimmed) {
                value = .int(intValue)
            } else if let doubleValue = Double(trimmed), doubleValue.isFinite {
                value = .double(doubleValue)
            } else {
                errorMessage = "Enter a whole or decimal number."
                return
            }
        default:
            if textValue.count > 4096 {
                errorMessage = "The value is too long."
                return
            }
            value = .string(textValue)
        }
        if let oldKey = item.key, oldKey != trimmedKey {
            store.removeFlag(oldKey)
        }
        store.setFlag(trimmedKey, value)
        dismiss()
    }
}

// MARK: - Presets

struct PresetsSheet: View {
    @EnvironmentObject private var store: AppStore
    @Environment(\.dismiss) private var dismiss
    let onApplied: (String) -> Void

    private var categories: [String] {
        FlagCatalog.categoryOrder.filter { !FlagCatalog.presets(in: $0).isEmpty }
    }

    var body: some View {
        NavigationStack {
            ScrollView {
                VStack(alignment: .leading, spacing: 18) {
                    NoticeCard(
                        text: "Presets replace the matching flags in \(store.activeProfile.name). Your other flags stay untouched.",
                        systemImage: "wand.and.stars",
                        tint: store.theme.accent
                    )
                    ForEach(categories, id: \.self) { category in
                        VStack(alignment: .leading, spacing: 10) {
                            SectionTitle(title: category)
                            ForEach(FlagCatalog.presets(in: category)) { preset in
                                presetRow(preset)
                            }
                        }
                    }
                }
                .padding(18)
            }
            .background(store.theme.background.ignoresSafeArea())
            .navigationTitle("Presets")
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

    private func presetRow(_ preset: FlagPreset) -> some View {
        HStack(alignment: .top, spacing: 11) {
            Image(systemName: preset.systemImage)
                .font(.system(size: 14, weight: .semibold))
                .foregroundColor(store.theme.accent)
                .frame(width: 34, height: 34)
                .background(
                    RoundedRectangle(cornerRadius: 10, style: .continuous)
                        .fill(store.theme.accent.opacity(0.15))
                )
            VStack(alignment: .leading, spacing: 3) {
                Text(preset.name)
                    .font(.system(size: 15, weight: .bold, design: .rounded))
                    .foregroundColor(.white)
                Text(preset.subtitle)
                    .font(.caption)
                    .foregroundColor(Brand.muted)
                    .fixedSize(horizontal: false, vertical: true)
                Text("\(preset.flags.count) flag\(preset.flags.count == 1 ? "" : "s")")
                    .font(.caption2.weight(.semibold))
                    .foregroundColor(store.theme.accent.opacity(0.9))
            }
            Spacer(minLength: 4)
            Button {
                store.applyPreset(preset)
                onApplied(preset.name)
                dismiss()
            } label: {
                Text("Apply")
                    .font(.caption.weight(.bold))
                    .foregroundColor(.white)
                    .padding(.horizontal, 12)
                    .padding(.vertical, 8)
                    .background(Capsule().fill(store.theme.accent.opacity(0.85)))
            }
            .buttonStyle(.plain)
        }
        .padding(12)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(
            RoundedRectangle(cornerRadius: 15, style: .continuous)
                .fill(store.theme.panel)
        )
        .overlay(
            RoundedRectangle(cornerRadius: 15, style: .continuous)
                .stroke(Color.white.opacity(0.06), lineWidth: 1)
        )
    }
}

// MARK: - Profiles

struct ProfilesSheet: View {
    @EnvironmentObject private var store: AppStore
    @Environment(\.dismiss) private var dismiss
    @State private var newName = ""
    @State private var renameText = ""
    @State private var errorMessage: String?
    @State private var loadedRename = false

    var body: some View {
        NavigationStack {
            ScrollView {
                VStack(alignment: .leading, spacing: 16) {
                    NoticeCard(
                        text: "Each profile is a separate set of FastFlags. Switching profiles never touches Roblox; export the profile you want to use.",
                        systemImage: "square.stack.3d.up.fill",
                        tint: store.theme.accent
                    )

                    VStack(alignment: .leading, spacing: 10) {
                        SectionTitle(title: "Profiles (\(store.profiles.count))", subtitle: "Tap a profile to make it active")
                        ForEach(store.profiles) { profile in
                            profileRow(profile)
                        }
                    }

                    VStack(alignment: .leading, spacing: 10) {
                        SectionTitle(title: "Active profile")
                        Panel {
                            VStack(alignment: .leading, spacing: 12) {
                                Text("Rename \(store.activeProfile.name)")
                                    .font(.caption.weight(.semibold))
                                    .foregroundColor(Brand.muted)
                                HStack(spacing: 8) {
                                    TextField("Profile name", text: $renameText)
                                        .autocorrectionDisabled()
                                        .foregroundColor(.white)
                                        .padding(10)
                                        .background(
                                            RoundedRectangle(cornerRadius: 10, style: .continuous)
                                                .fill(store.theme.panelAlt)
                                        )
                                    Button("Save") {
                                        let trimmed = renameText.trimmingCharacters(in: .whitespacesAndNewlines)
                                        if trimmed.isEmpty || trimmed.count > 64 {
                                            errorMessage = "Enter a name up to 64 characters."
                                        } else {
                                            store.renameProfile(store.activeProfileID, to: trimmed)
                                            errorMessage = nil
                                        }
                                    }
                                    .font(.footnote.weight(.bold))
                                    .foregroundColor(Brand.gold)
                                    .padding(.horizontal, 12)
                                    .padding(.vertical, 10)
                                    .background(
                                        RoundedRectangle(cornerRadius: 10, style: .continuous)
                                            .fill(Brand.gold.opacity(0.16))
                                    )
                                }
                                Button {
                                    store.duplicateProfile(store.activeProfileID)
                                } label: {
                                    Label("Duplicate active profile", systemImage: "plus.square.on.square")
                                        .font(.footnote.weight(.semibold))
                                        .foregroundColor(store.theme.accent)
                                }
                                .buttonStyle(.plain)
                            }
                        }
                    }

                    VStack(alignment: .leading, spacing: 10) {
                        SectionTitle(title: "New profile")
                        Panel {
                            VStack(alignment: .leading, spacing: 10) {
                                HStack(spacing: 8) {
                                    TextField("Profile name", text: $newName)
                                        .autocorrectionDisabled()
                                        .foregroundColor(.white)
                                        .padding(10)
                                        .background(
                                            RoundedRectangle(cornerRadius: 10, style: .continuous)
                                                .fill(store.theme.panelAlt)
                                        )
                                    Button("Create") {
                                        if store.createProfile(named: newName) != nil {
                                            newName = ""
                                            errorMessage = nil
                                        } else {
                                            errorMessage = "Enter a name up to 64 characters."
                                        }
                                    }
                                    .font(.footnote.weight(.bold))
                                    .foregroundColor(.white)
                                    .padding(.horizontal, 12)
                                    .padding(.vertical, 10)
                                    .background(
                                        RoundedRectangle(cornerRadius: 10, style: .continuous)
                                            .fill(store.theme.accent.opacity(0.85))
                                    )
                                }
                                if let errorMessage = errorMessage {
                                    Text(errorMessage)
                                        .font(.caption)
                                        .foregroundColor(Brand.danger)
                                }
                            }
                        }
                    }
                }
                .padding(18)
            }
            .background(store.theme.background.ignoresSafeArea())
            .navigationTitle("FastFlag profiles")
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .navigationBarTrailing) {
                    Button("Done") {
                        dismiss()
                    }
                    .foregroundColor(store.theme.accent)
                }
            }
            .onChange(of: store.activeProfileID) { newValue in
                if let profile = store.profiles.first(where: { $0.id == newValue }) {
                    renameText = profile.name
                }
            }
        }
        .preferredColorScheme(.dark)
        .onAppear {
            if !loadedRename {
                loadedRename = true
                renameText = store.activeProfile.name
            }
        }
    }

    private func profileRow(_ profile: FlagProfile) -> some View {
        let active = profile.id == store.activeProfileID
        return HStack(spacing: 11) {
            Image(systemName: active ? "checkmark.circle.fill" : "circle")
                .font(.system(size: 18, weight: .semibold))
                .foregroundColor(active ? store.theme.accent : Brand.muted)
            VStack(alignment: .leading, spacing: 2) {
                Text(profile.name)
                    .font(.system(size: 15, weight: .semibold))
                    .foregroundColor(.white)
                    .lineLimit(1)
                Text("\(profile.flags.count) flag\(profile.flags.count == 1 ? "" : "s")")
                    .font(.caption)
                    .foregroundColor(Brand.muted)
            }
            Spacer(minLength: 4)
            if store.profiles.count > 1 {
                Button {
                    store.deleteProfile(profile.id)
                } label: {
                    Image(systemName: "trash")
                        .font(.system(size: 13, weight: .semibold))
                        .foregroundColor(Brand.danger)
                        .frame(width: 32, height: 32)
                        .background(Circle().fill(Brand.danger.opacity(0.10)))
                }
                .buttonStyle(.plain)
                .accessibilityLabel("Delete \(profile.name)")
            }
        }
        .padding(12)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(
            RoundedRectangle(cornerRadius: 15, style: .continuous)
                .fill(store.theme.panel)
        )
        .overlay(
            RoundedRectangle(cornerRadius: 15, style: .continuous)
                .stroke(active ? store.theme.accent.opacity(0.45) : Color.white.opacity(0.06), lineWidth: 1)
        )
        .contentShape(Rectangle())
        .onTapGesture {
            store.activeProfileID = profile.id
            renameText = profile.name
            errorMessage = nil
        }
    }
}

// MARK: - Import

struct ImportSheet: View {
    @EnvironmentObject private var store: AppStore
    @Environment(\.dismiss) private var dismiss
    let onImported: (FlagImportSummary) -> Void

    @State private var jsonText = ""
    @State private var mode: FlagImportMode = .merge
    @State private var newName = ""
    @State private var errorMessage: String?
    @State private var showFileImporter = false

    private var modeExplanation: String {
        switch mode {
        case .merge:
            return "Adds new flags to \(store.activeProfile.name) and updates changed ones. Your other flags stay."
        case .replace:
            return "Replaces everything in \(store.activeProfile.name) with the imported flags."
        case .newProfile:
            return "Creates a new profile from the imported flags and makes it active."
        }
    }

    var body: some View {
        NavigationStack {
            ScrollView {
                VStack(alignment: .leading, spacing: 16) {
                    NoticeCard(
                        text: "Paste FastFlag JSON or open a ClientAppSettings.json file. Merge adds new flags and updates changed ones; Replace swaps the whole profile for the import.",
                        systemImage: "square.and.arrow.down.fill",
                        tint: store.theme.accent
                    )

                    VStack(alignment: .leading, spacing: 8) {
                        HStack {
                            Text("Flag JSON")
                                .font(.caption.weight(.semibold))
                                .foregroundColor(Brand.muted)
                            Spacer()
                            Button {
                                pasteFromClipboard()
                            } label: {
                                Label("Paste", systemImage: "doc.on.clipboard")
                                    .font(.caption.weight(.bold))
                                    .foregroundColor(store.theme.accent)
                            }
                            .buttonStyle(.plain)
                            Button {
                                showFileImporter = true
                            } label: {
                                Label("File", systemImage: "folder")
                                    .font(.caption.weight(.bold))
                                    .foregroundColor(store.theme.accent)
                            }
                            .buttonStyle(.plain)
                            .padding(.leading, 12)
                        }
                        ZStack(alignment: .topLeading) {
                            if jsonText.isEmpty {
                                Text("{ \"DFIntTaskSchedulerTargetFps\": 240 }")
                                    .font(.system(size: 13, design: .monospaced))
                                    .foregroundColor(Brand.muted.opacity(0.6))
                                    .padding(.top, 16)
                                    .padding(.leading, 16)
                            }
                            TextEditor(text: $jsonText)
                                .font(.system(size: 13, design: .monospaced))
                                .foregroundColor(.white)
                                .scrollContentBackground(.hidden)
                                .frame(minHeight: 190)
                                .padding(6)
                        }
                        .background(
                            RoundedRectangle(cornerRadius: 12, style: .continuous)
                                .fill(store.theme.panelAlt)
                        )
                    }

                    VStack(alignment: .leading, spacing: 8) {
                        Text("Import mode")
                            .font(.caption.weight(.semibold))
                            .foregroundColor(Brand.muted)
                        Picker("Import mode", selection: $mode) {
                            ForEach(FlagImportMode.allCases) { item in
                                Text(item.title).tag(item)
                            }
                        }
                        .pickerStyle(.segmented)
                        Text(modeExplanation)
                            .font(.caption)
                            .foregroundColor(Brand.muted)
                            .fixedSize(horizontal: false, vertical: true)
                        if mode == .newProfile {
                            TextField("New profile name", text: $newName)
                                .autocorrectionDisabled()
                                .foregroundColor(.white)
                                .padding(11)
                                .background(
                                    RoundedRectangle(cornerRadius: 10, style: .continuous)
                                        .fill(store.theme.panelAlt)
                                )
                        }
                    }

                    if let errorMessage = errorMessage {
                        Text(errorMessage)
                            .font(.footnote)
                            .foregroundColor(Brand.danger)
                            .fixedSize(horizontal: false, vertical: true)
                    }

                    Button {
                        runImport()
                    } label: {
                        Label("Import flags", systemImage: "checkmark.circle.fill")
                    }
                    .buttonStyle(PrimaryButtonStyle(tint: store.theme.accent, foreground: .white))
                }
                .padding(18)
            }
            .background(store.theme.background.ignoresSafeArea())
            .navigationTitle("Import flags")
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .navigationBarLeading) {
                    Button("Cancel") {
                        dismiss()
                    }
                    .foregroundColor(store.theme.accent)
                }
            }
            .fileImporter(
                isPresented: $showFileImporter,
                allowedContentTypes: [.json, .plainText, .text],
                allowsMultipleSelection: false
            ) { result in
                handleFileResult(result)
            }
        }
        .preferredColorScheme(.dark)
    }

    private func pasteFromClipboard() {
        if let pasted = UIPasteboard.general.string, !pasted.isEmpty {
            jsonText = pasted
            errorMessage = nil
        } else {
            errorMessage = "Copy flag JSON first, then paste it here."
        }
    }

    private func handleFileResult(_ result: Result<[URL], Error>) {
        switch result {
        case .success(let urls):
            guard let url = urls.first else { return }
            let scoped = url.startAccessingSecurityScopedResource()
            defer {
                if scoped {
                    url.stopAccessingSecurityScopedResource()
                }
            }
            if let data = try? Data(contentsOf: url), let text = String(data: data, encoding: .utf8) {
                jsonText = text
                errorMessage = nil
            } else {
                errorMessage = "The file could not be read."
            }
        case .failure:
            errorMessage = "The file could not be read."
        }
    }

    private func runImport() {
        do {
            let summary = try store.importFlags(jsonText, mode: mode, newName: newName)
            errorMessage = nil
            onImported(summary)
            dismiss()
        } catch {
            if let localized = error as? LocalizedError, let description = localized.errorDescription {
                errorMessage = description
            } else {
                errorMessage = "Import failed."
            }
        }
    }
}

// MARK: - Export

struct ExportSheet: View {
    @EnvironmentObject private var store: AppStore
    @Environment(\.dismiss) private var dismiss
    @State private var fileURL: URL?
    @State private var copied = false

    private var json: String {
        store.exportJSON()
    }

    var body: some View {
        NavigationStack {
            ScrollView {
                VStack(alignment: .leading, spacing: 16) {
                    NoticeCard(
                        text: "This is the \(store.activeProfile.name) profile. Share ClientAppSettings.json to your PC or Android phone and import it in SulStrap's FastFlag Editor.",
                        systemImage: "square.and.arrow.up.fill",
                        tint: store.theme.accent
                    )

                    ScrollView {
                        Text(json)
                            .font(.system(size: 12.5, design: .monospaced))
                            .foregroundColor(Color(hex: 0xE8E5DD))
                            .frame(maxWidth: .infinity, alignment: .leading)
                            .padding(12)
                    }
                    .frame(maxHeight: 260)
                    .background(
                        RoundedRectangle(cornerRadius: 12, style: .continuous)
                            .fill(store.theme.panelAlt)
                    )

                    if let fileURL = fileURL {
                        ShareLink(item: fileURL) {
                            Label("Share ClientAppSettings.json", systemImage: "square.and.arrow.up")
                        }
                        .buttonStyle(PrimaryButtonStyle(tint: store.theme.accent, foreground: .white))
                    }

                    Button {
                        UIPasteboard.general.string = json
                        copied = true
                    } label: {
                        Label(copied ? "Copied JSON" : "Copy JSON", systemImage: copied ? "checkmark.circle.fill" : "doc.on.doc")
                    }
                    .buttonStyle(SecondaryButtonStyle(tint: .white))

                    Panel {
                        VStack(alignment: .leading, spacing: 8) {
                            Text("Where to import it")
                                .font(.system(size: 15, weight: .bold, design: .rounded))
                                .foregroundColor(.white)
                            Text("Windows: SulStrap → FastFlags → FastFlag Editor → More options → Import from file.\nAndroid: SulStrap → FastFlags → Import from file / Paste flags.")
                                .font(.footnote)
                                .foregroundColor(Brand.muted)
                                .fixedSize(horizontal: false, vertical: true)
                        }
                    }
                }
                .padding(18)
            }
            .background(store.theme.background.ignoresSafeArea())
            .navigationTitle("Export flags")
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .navigationBarTrailing) {
                    Button("Done") {
                        dismiss()
                    }
                    .foregroundColor(store.theme.accent)
                }
            }
            .onAppear {
                if fileURL == nil {
                    fileURL = store.writeExportFile()
                }
            }
        }
        .preferredColorScheme(.dark)
    }
}
