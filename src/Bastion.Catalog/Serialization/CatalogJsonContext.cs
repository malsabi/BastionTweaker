using System.Text.Json;
using System.Text.Json.Serialization;
using Bastion.Core.Enums;
using Bastion.Core.Models;

namespace Bastion.Catalog.Serialization;

/// <summary>
/// Source-generated serializer metadata for catalog documents, so loading needs
/// no reflection and stays safe for trimming.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    ReadCommentHandling = JsonCommentHandling.Disallow,
    RespectNullableAnnotations = true,
    Converters = [typeof(CamelCaseEnumConverter<TweakRisk>), typeof(CamelCaseEnumConverter<ItemKind>)])]
[JsonSerializable(typeof(TweakCatalog))]
internal sealed partial class CatalogJsonContext : JsonSerializerContext
{
}
