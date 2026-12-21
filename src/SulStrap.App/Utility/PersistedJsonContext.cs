using System.Collections.Generic;
using System.Text.Json.Serialization;
using SulStrap.Models.Persistable;

namespace SulStrap.Utility;

[JsonSerializable(typeof(AppSettings))]
[JsonSerializable(typeof(State))]
[JsonSerializable(typeof(RobloxState))]
[JsonSerializable(typeof(DownloadStats))]
[JsonSerializable(typeof(Dictionary<string, object>))]
[JsonSerializable(typeof(SulStrap.Models.RobloxWindowIconOverride))]
[JsonSerializable(typeof(List<SulStrap.Models.RobloxWindowIconOverride>))]
internal sealed partial class PersistedJsonContext : JsonSerializerContext
{
}
