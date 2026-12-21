using System.Windows;
using SulStrap.Extensions;
using SulStrap.Models.Attributes;

namespace SulStrap.UI.ViewModels.About;

public class AboutViewModel : NotifyPropertyChangedViewModel
{
    public BuildMetadataAttribute BuildMetadata => App.BuildMetadata;

    public string BuildTimestamp => BuildMetadata.Timestamp.ToFriendlyString();

    public string CommitHash => BuildMetadata.CommitHash;

    public string BuildCommitHashUrl => "https://github.com/bossulthegoat-stack/SulStrap/commit/" + BuildMetadata.CommitHash;

    public Visibility BuildCommitVisibility
    {
        get
        {
            if (!App.IsActionBuild)
            {
                return Visibility.Collapsed;
            }
            return Visibility.Visible;
        }
    }
}
