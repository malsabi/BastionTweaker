using System.Text.Json.Serialization;
using Bastion.Catalog.Serialization;
using Bastion.Core.Enums;
using Bastion.Core.Models;

namespace Bastion.Agent.Serialization;

/// <summary>
/// Source-generated serializer metadata for what the agent prints: camelCase property
/// names and camelCase enum values, matching the catalog JSON.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    WriteIndented = true,
    Converters = [typeof(CamelCaseEnumConverter<StorageCategory>), typeof(CamelCaseEnumConverter<StorageSafety>), typeof(CamelCaseEnumConverter<StorageAction>), typeof(CamelCaseEnumConverter<CleanItemKind>), typeof(CamelCaseEnumConverter<CleanMode>), typeof(CamelCaseEnumConverter<CleanOutcome>), typeof(CamelCaseEnumConverter<CleanSkipReason>)])]
[JsonSerializable(typeof(StorageScanReport))]
[JsonSerializable(typeof(CleanPlan))]
[JsonSerializable(typeof(CleanRun))]
[JsonSerializable(typeof(List<CleanRunSummary>))]
[JsonSerializable(typeof(List<string>))]
internal sealed partial class AgentJsonContext : JsonSerializerContext
{
}
