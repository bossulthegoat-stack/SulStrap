using SulStrap.Models.Attributes;

namespace SulStrap.Enums;

public enum Theme
{
    [EnumName(FromTranslation = "Common.SystemDefault")]
    Default,
    Dark,
    Light,
    SulStrap,
    UltraGray,
    Berry,
    Blue,
    Cyan,
    Green,
    Orange,
    Pink,
    Purple,
    Red,
    Yellow,
    Custom
}
