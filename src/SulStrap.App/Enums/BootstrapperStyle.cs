using SulStrap.Models.Attributes;

namespace SulStrap.Enums;

public enum BootstrapperStyle
{
    VistaDialog,
    LegacyDialog2008,
    LegacyDialog2011,
    ProgressDialog,
    ClassicFluentDialog,
    ByfronDialog,
    [EnumName(StaticName = "SulStrap")]
    FluentDialog,
    FluentAeroDialog,
    CustomDialog
}
