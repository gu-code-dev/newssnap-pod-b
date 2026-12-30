namespace NewsSnap.ML.Dedup;

public sealed record BinaryMetrics(int TruePositives, int FalsePositives, int FalseNegatives)
{
    public double Precision =>
        TruePositives + FalsePositives == 0 ? 0 : (double)TruePositives / (TruePositives + FalsePositives);

    public double Recall =>
        TruePositives + FalseNegatives == 0 ? 0 : (double)TruePositives / (TruePositives + FalseNegatives);

    public double F1 =>
        Precision + Recall == 0 ? 0 : 2 * Precision * Recall / (Precision + Recall);

    public static BinaryMetrics From(IEnumerable<(bool Predicted, bool Actual)> results)
    {
        int tp = 0, fp = 0, fn = 0;

        foreach (var (predicted, actual) in results)
        {
            if (predicted && actual) tp++;
            else if (predicted && !actual) fp++;
            else if (!predicted && actual) fn++;
        }

        return new BinaryMetrics(tp, fp, fn);
    }
}