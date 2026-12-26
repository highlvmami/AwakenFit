namespace AwakenFit.Domain.Workouts;

/// <summary>I4 — estimated one-rep max.</summary>
public static class OneRepMax
{
    /// <summary>Epley: w × (1 + r/30).</summary>
    public static double Epley(double weightKg, int reps) => Guard(weightKg, reps) ? (reps == 1 ? weightKg : weightKg * (1 + reps / 30.0)) : 0;

    /// <summary>Brzycki: w × 36 / (37 − r). Only meaningful below 37 reps.</summary>
    public static double Brzycki(double weightKg, int reps) => Guard(weightKg, reps) && reps < 37 ? (reps == 1 ? weightKg : weightKg * 36.0 / (37 - reps)) : 0;

    /// <summary>The value shown in charts: average of both formulas (Epley alone above 12 reps, where Brzycki drifts).</summary>
    public static double Estimate(double weightKg, int reps)
    {
        if (!Guard(weightKg, reps)) return 0;
        var value = reps > 12 ? Epley(weightKg, reps) : (Epley(weightKg, reps) + Brzycki(weightKg, reps)) / 2;
        return Math.Round(value, 1);
    }

    private static bool Guard(double w, int r) => w > 0 && r > 0;
}
