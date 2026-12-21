using SulStrap.UI.ViewModels.Settings;
using Wpf.Ui.Controls;

namespace SulStrap.UI.Elements.Settings.Pages;

public partial class AdvancedGeneralPage : UiPage
{
    public AdvancedGeneralPage(BehaviourViewModel viewModel)
    {
        DataContext = viewModel;
        InitializeComponent();
    }
}
