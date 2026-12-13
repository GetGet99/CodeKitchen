using System.Text.Json;
using System.Text.Json.Serialization;

namespace CodeKitchen.Application.UseCases.Orders;

public sealed record BenchActivationRecovery(
    long OrderNumber,
    long BenchNumber,
    string Branch,
    string BaseRef,
    string BenchPath,
    bool NewBench);

[JsonSourceGenerationOptions(WriteIndented = false)]
[JsonSerializable(typeof(BenchActivationRecovery))]
internal sealed partial class KitchenJsonContext : JsonSerializerContext;
