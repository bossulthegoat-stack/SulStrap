using System;
using System.Diagnostics;
using System.Windows.Input;
using SulStrap.UI.ViewModels.ContextMenu;

namespace SulStrap.UI.Elements.Settings.Pages
{
    public class DonoPageViewModel
    {
        public ICommand OpenUrlCommand { get; }

        public DonoPageViewModel()
        {
            OpenUrlCommand = new RelayCommand(OpenUrl);
        }

        private void OpenUrl(object? parameter)
        {
            if (parameter is string url)
            {
                Utilities.OpenWebLink(url);
            }
        }
    }
}
