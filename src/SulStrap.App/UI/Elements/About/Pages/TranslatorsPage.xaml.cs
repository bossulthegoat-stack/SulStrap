using System.Windows;
using System.Windows.Controls;
using Wpf.Ui.Controls;

namespace SulStrap.UI.Elements.About.Pages;

public partial class TranslatorsPage : UiPage
{
    public sealed record TranslatorGroup(string Language, IReadOnlyList<string> Names)
    {
        public int Count => Names.Count;
    }

    private static readonly TranslatorGroup[] Groups =
    [
        new("Čeština", ["bossul653"]),
        new("Deutsch", ["bossul653"]),
        new("Español", ["bossul653"]),
        new("Français", ["bossul653"]),
        new("Bahasa Indonesia", ["bossul653"]),
        new("Hrvatski", ["bossul653"]),
        new("Italiano", ["bossul653"]),
        new("Lietuvių", ["bossul653"]),
        new("Magyar", ["bossul653"]),
        new("Polski", ["bossul653"]),
        new("Português (Brasil)", ["bossul653"]),
        new("Română", ["bossul653"]),
        new("Suomi", ["bossul653"]),
        new("Filipino", ["bossul653"]),
        new("Svenska", ["bossul653"]),
        new("Tiếng Việt", ["bossul653"]),
        new("Türkçe", ["bossul653"]),
        new("Українська", ["bossul653"]),
        new("Български", ["bossul653"]),
        new("Русский", ["bossul653"]),
        new("العربية", ["bossul653"]),
        new("ภาษาไทย", ["bossul653"]),
        new("한국어", ["bossul653"]),
        new("中文 (简体)", ["bossul653"]),
        new("中文 (繁體)", ["bossul653"]),
        new("日本語", ["bossul653"]),
        new("فارسی", ["bossul653"]),
        new("Nederlands", ["bossul653"]),
        new("Bahasa Melayu", ["bossul653"]),
    ];

    public TranslatorsPage()
    {
        InitializeComponent();
        ApplyFilter(string.Empty);
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs e)
    {
        ApplyFilter(SearchBox.Text);
    }

    private void ApplyFilter(string? query)
    {
        string text = query?.Trim() ?? string.Empty;
        List<TranslatorGroup> visible = text.Length == 0 ? [.. Groups] : [.. Groups.Select(group => Match(group, text)).OfType<TranslatorGroup>()];
        ItemsControl[] columns = [Column0, Column1, Column2, Column3];
        List<TranslatorGroup>[] buckets = [[], [], [], []];
        double total = visible.Sum(Weight);
        double target = total / columns.Length;
        double filled = 0;
        int index = 0;
        foreach (TranslatorGroup group in visible)
        {
            if (index < columns.Length - 1 && buckets[index].Count > 0 && filled + Weight(group) / 2 > target * (index + 1))
                index++;
            buckets[index].Add(group);
            filled += Weight(group);
        }
        for (int i = 0; i < columns.Length; i++)
            columns[i].ItemsSource = buckets[i];
        EmptyText.Visibility = visible.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private static double Weight(TranslatorGroup group) => group.Count + 2.5;

    private static TranslatorGroup? Match(TranslatorGroup group, string text)
    {
        if (group.Language.Contains(text, StringComparison.CurrentCultureIgnoreCase))
            return group;
        string[] names = [.. group.Names.Where(name => name.Contains(text, StringComparison.CurrentCultureIgnoreCase))];
        return names.Length > 0 ? group with { Names = names } : null;
    }
}
