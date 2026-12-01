using System.Text.Json;
using System.Text.Json.Serialization;

namespace SkyRoute.Tests.Api;

/// <summary>JSON settings matching the API's: camelCase names, enums as strings.</summary>
public static class ApiJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };
}
