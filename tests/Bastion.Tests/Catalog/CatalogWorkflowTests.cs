using System.Text.Json;
using Bastion.Catalog;
using Bastion.Core.Enums;
using Bastion.Core.Models;
using Json.Schema;

namespace Bastion.Tests.Catalog;

/// <summary>
/// The catalog workflow: definitions are written as JSON, checked against the schema,
/// and loaded into one catalog the app can use.
/// </summary>
public sealed class CatalogWorkflowTests
{
    #region Constants
    private const string GameModeTweakId = "gaming.game-mode";
    #endregion

    #region Static Fields
    private static readonly JsonSchema catalogSchema = JsonSchema.FromText(CatalogResources.ReadSchemaText());
    #endregion

    #region Public Methods
    [Fact]
    public async Task LoadingTheCatalogMergesEveryDocumentWithUniqueIdentifiersAsync()
    {
        EmbeddedCatalogSource source = new EmbeddedCatalogSource();

        TweakCatalog catalog = await source.LoadAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, catalog.SchemaVersion);
        Assert.NotEmpty(catalog.Tweaks);
        Assert.NotEmpty(catalog.Items);

        List<string> identifiers = catalog.Tweaks.Select(tweak => tweak.Id).Concat(catalog.Items.Select(item => item.Id)).ToList();
        Assert.Equal(identifiers.Count, identifiers.Distinct(StringComparer.Ordinal).Count());

        TweakDefinition gameMode = Assert.Single(catalog.Tweaks, tweak => string.Equals(tweak.Id, GameModeTweakId, StringComparison.Ordinal));
        Assert.Equal(TweakRisk.Low, gameMode.Risk);
        Assert.False(gameMode.RequiresElevation);
    }

    [Theory]
    [MemberData(nameof(GetDefinitionResourceNames))]
    public void EveryDefinitionDocumentMatchesTheSchema(string resourceName)
    {
        using JsonDocument document = JsonDocument.Parse(CatalogResources.ReadResourceText(resourceName));

        EvaluationResults results = catalogSchema.Evaluate(document.RootElement, new EvaluationOptions { OutputFormat = OutputFormat.List });

        Assert.True(results.IsValid, DescribeErrors(resourceName, results));
    }

    [Fact]
    public void TheSchemaRejectsATweakWithAnUnknownRiskAndMissingFields()
    {
        const string brokenDocument = """
            {
              "schemaVersion": 1,
              "tweaks": [ { "id": "gaming.broken", "name": "Broken", "risk": "extreme" } ]
            }
            """;
        using JsonDocument document = JsonDocument.Parse(brokenDocument);

        EvaluationResults results = catalogSchema.Evaluate(document.RootElement);

        Assert.False(results.IsValid);
    }
    #endregion

    #region Private Methods
    private static string DescribeErrors(string resourceName, EvaluationResults results)
    {
        IEnumerable<string> messages = (results.Details ?? [])
            .Where(detail => detail.Errors != null)
            .SelectMany(detail => detail.Errors!.Select(error => $"{detail.InstanceLocation}: {error.Value}"));

        return $"{resourceName} does not match the catalog schema:{Environment.NewLine}{string.Join(Environment.NewLine, messages)}";
    }
    #endregion

    #region Static Methods
    public static TheoryData<string> GetDefinitionResourceNames()
    {
        return new TheoryData<string>(CatalogResources.GetDefinitionResourceNames());
    }
    #endregion
}
