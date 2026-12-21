using SulStrap.Models.Attributes;

namespace SulStrap.Enums;

public enum BootstrapperScale
{
    [EnumName(StaticName = "Compact")]
    Compact,
    [EnumName(StaticName = "Normal")]
    Normal,
    [EnumName(StaticName = "Large")]
    Large
}
