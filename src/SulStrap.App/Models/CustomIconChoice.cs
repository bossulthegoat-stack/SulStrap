using System.Windows.Media;

namespace SulStrap.Models;

public class CustomIconChoice
{
    public string Path { get; init; } = "";

    public ImageSource? Image { get; init; }

    public bool IsSelected { get; init; }
}
