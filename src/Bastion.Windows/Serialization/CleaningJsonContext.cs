using System.Text.Json.Serialization;
using Bastion.Catalog.Serialization;
using Bastion.Core.Enums;
using Bastion.Core.Models;

namespace Bastion.Windows.Serialization;

/// <summary>
/// Source-generated serializer metadata for the files cleaning keeps: camelCase property
/// names and camelCase enum values, the same shape the agent prints.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    WriteIndented = true,
    Converters = [typeof(CamelCaseEnumConverter<StorageCategory>), typeof(CamelCaseEnumConverter<CleanItemKind>)])]
[JsonSerializable(typeof(CleanPlan))]
internal sealed partial class CleaningJsonContext : JsonSerializerContext
{
}
