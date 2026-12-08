using System.Text.Json;
using System.Text.Json.Serialization;
using PayrollEngine.Domain;

namespace PayrollEngine.Data;

/// <summary>
/// Stores a ruleset next to the run it produced, so a stored month can be explained a year later
/// even after the current rules have moved on.
/// </summary>
public static class PayrollRulesJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    public static string Serialize(PayrollRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return JsonSerializer.Serialize(rules, Options);
    }

    public static PayrollRules Deserialize(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new ArgumentException("Stored rules JSON is empty.", nameof(json));
        }

        return JsonSerializer.Deserialize<PayrollRules>(json, Options)
               ?? throw new InvalidOperationException("Stored rules JSON could not be read.");
    }
}
