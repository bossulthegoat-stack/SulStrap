using SulStrap.Models.Attributes;

namespace SulStrap.Enums;

public enum WindowCornerStyle
{
    [EnumName(StaticName = "Rounded")]
    Rounded,
    [EnumName(StaticName = "Slightly rounded")]
    SlightlyRounded,
    [EnumName(StaticName = "Square")]
    Square
}
