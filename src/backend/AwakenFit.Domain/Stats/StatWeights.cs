namespace AwakenFit.Domain.Stats;

/// <summary>
/// How a workout's training points are split across stats (spec §4.3), e.g. push-up STR 0.7 / END 0.3.
/// Weights are 0..1 and must sum to 1 (±0.01) unless the table is empty.
/// </summary>
public static class StatWeights
{
    public const double Tolerance = 0.01;

    public static Dictionary<string, double> Normalize(IReadOnlyDictionary<string, double>? weights)
    {
        var result = new Dictionary<string, double>();
        if (weights is null || weights.Count == 0) return result;

        foreach (var (key, value) in weights)
        {
            if (!Enum.TryParse<StatType>(key, ignoreCase: true, out var stat))
                throw new DomainException($"Unknown stat '{key}'");
            if (value is < 0 or > 1 || double.IsNaN(value))
                throw new DomainException($"Weight for {stat} must be between 0 and 1");
            if (value == 0) continue;
            result[stat.ToString()] = Math.Round(value, 3);
        }

        var sum = result.Values.Sum();
        if (result.Count > 0 && Math.Abs(sum - 1) > Tolerance)
            throw new DomainException($"Stat weights must add up to 1 (got {sum:0.###})");
        return result;
    }
}
