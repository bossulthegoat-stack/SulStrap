using SulStrap.Models.Attributes;

namespace SulStrap.Enums.FlagPresets;

public enum ProfileMode
{
    [EnumName(FromTranslation = "Common.Automatic")]
    Default,
    [EnumName(StaticName = "SulStraps Official")]
    SulStrap,
    [EnumName(StaticName = "Stoofs")]
    Stoof
}
