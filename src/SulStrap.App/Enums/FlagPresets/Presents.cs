using SulStrap.Models.Attributes;

namespace SulStrap.Enums.FlagPresets;

public enum Presents
{
    [EnumName(FromTranslation = "Common.Automatic")]
    Default,
    [EnumName(StaticName = "Stoofs FFlags")]
    Stoofs
}
