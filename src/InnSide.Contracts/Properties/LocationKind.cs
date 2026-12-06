using System.Text.Json.Serialization;

namespace InnSide.Contracts.Properties;

[JsonConverter(typeof(JsonStringEnumConverter<LocationKind>))]
public enum LocationKind
{
    Room,
    Area,
}
