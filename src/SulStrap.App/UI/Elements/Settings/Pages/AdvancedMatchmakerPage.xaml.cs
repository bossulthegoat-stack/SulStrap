using System.Windows;
using SulStrap.UI.ViewModels.Settings;
using Wpf.Ui.Controls;

namespace SulStrap.UI.Elements.Settings.Pages;

public partial class AdvancedMatchmakerPage : UiPage
{
    public AdvancedMatchmakerPage()
        : this(new BehaviourViewModel()) { }

    public AdvancedMatchmakerPage(BehaviourViewModel viewModel)
    {
        DataContext = viewModel;
        InitializeComponent();
    }

    private async void RetestDatacenters_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is BehaviourViewModel viewModel)
            await viewModel.RetestDatacentersAsync();
    }

    private void ResetDatacenters_Click(object sender, RoutedEventArgs e)
    {
        (DataContext as BehaviourViewModel)?.ResetDatacenters();
    }
}
