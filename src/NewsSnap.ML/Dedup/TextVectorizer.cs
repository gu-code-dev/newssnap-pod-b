using Microsoft.ML;

namespace NewsSnap.ML.Dedup;

public sealed class TextInput
{
    public string Text { get; set; } = string.Empty;
}

public sealed class TextVector
{
    public float[] Features { get; set; } = [];
}

/// <summary>Turns text into number vectors with ML.NET FeaturizeText.</summary>
public sealed class TextVectorizer(MLContext ml)
{
    private ITransformer? model;

    /// <summary>Learns the vocabulary from the training texts only.</summary>
    public void Fit(IEnumerable<string> trainingTexts)
    {
        var data = ml.Data.LoadFromEnumerable(trainingTexts.Select(t => new TextInput { Text = t }));

        var pipeline = ml.Transforms.Text.FeaturizeText(
            outputColumnName: nameof(TextVector.Features),
            inputColumnName: nameof(TextInput.Text));

        model = pipeline.Fit(data);
    }

    public IReadOnlyList<float[]> Transform(IEnumerable<string> texts)
    {
        if (model is null)
            throw new InvalidOperationException("Call Fit before Transform.");

        var data = ml.Data.LoadFromEnumerable(texts.Select(t => new TextInput { Text = t }));
        var transformed = model.Transform(data);

        return ml.Data
            .CreateEnumerable<TextVector>(transformed, reuseRowObject: false)
            .Select(row => row.Features)
            .ToList();
    }
}