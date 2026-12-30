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
    private DataViewSchema? inputSchema;

    /// <summary>Learns the vocabulary from the training texts only.</summary>
    public void Fit(IEnumerable<string> trainingTexts)
    {
        var data = ml.Data.LoadFromEnumerable(trainingTexts.Select(t => new TextInput { Text = t }));

        var pipeline = ml.Transforms.Text.FeaturizeText(
            outputColumnName: nameof(TextVector.Features),
            inputColumnName: nameof(TextInput.Text));

        model = pipeline.Fit(data);
        inputSchema = data.Schema;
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

    /// <summary>Saves the trained text model so the serving issue can load it later.</summary>
    public void Save(string path)
    {
        if (model is null || inputSchema is null)
            throw new InvalidOperationException("Call Fit before Save.");

        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        ml.Model.Save(model, inputSchema, path);
    }
}