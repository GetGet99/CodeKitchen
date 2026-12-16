using System.Text.Json.Serialization;

namespace CodeKitchen.Storage.Sqlite;

[JsonSerializable(typeof(string[]))]
internal partial class AgentProfileJsonContext : JsonSerializerContext
{
}
