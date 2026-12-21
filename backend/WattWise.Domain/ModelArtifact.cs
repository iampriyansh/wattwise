namespace WattWise.Domain;

public sealed class ForecastEvaluation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string DatasetSource { get; set; } = "";
    public string MetricsJson { get; set; } = "";
}

public sealed class ModelArtifact
{
    public string? EvaluationJson { get; set; }
    public string Name { get; set; } = string.Empty;
    public byte[] Data { get; set; } = [];
    public string Sha256 { get; set; } = string.Empty;
    public string DatasetSource { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
