using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WattWise.Application;
using WattWise.Domain;
using WattWise.Infrastructure;
using System.Security.Cryptography;
using System.Text.Json;

namespace WattWise.API.Controllers;

[ApiController, Route("api/ml"), Authorize(Roles = "administrator")]
public sealed class MlController(IMlOperations ml, WattWiseDbContext db) : ControllerBase
{
    [HttpPost("train-thermal"), RequestSizeLimit(15_000_000)]
    public async Task<IActionResult> TrainThermal(IFormFile file, CancellationToken ct)
    {
        if (file.Length is <= 0 or > 15_000_000) return BadRequest(new { error = "Upload a non-empty CSV no larger than 15 MB." });
        await using var stream = file.OpenReadStream();
        using var memory = new MemoryStream();
        await stream.CopyToAsync(memory, ct);
        var result = await ml.TrainThermalAsync(memory.ToArray(), file.FileName, ct);
        var artifactBytes = Convert.FromBase64String(result.GetProperty("artifact_base64").GetString() ?? string.Empty);
        var sha256 = result.GetProperty("sha256").GetString() ?? string.Empty;
        var computedSha256 = Convert.ToHexString(SHA256.HashData(artifactBytes)).ToLowerInvariant();
        if (!CryptographicOperations.FixedTimeEquals(System.Text.Encoding.ASCII.GetBytes(sha256), System.Text.Encoding.ASCII.GetBytes(computedSha256)))
            return StatusCode(StatusCodes.Status502BadGateway, new { error = "ML service returned a model artifact with an invalid checksum." });
        var record = await db.ModelArtifacts.SingleOrDefaultAsync(x => x.Name == "thermal-twin", ct);
        var metrics = result.GetProperty("metrics");
        if (record is null)
            db.ModelArtifacts.Add(new ModelArtifact { Name = "thermal-twin", Data = artifactBytes, Sha256 = sha256, DatasetSource = "User-supplied thermal CSV", EvaluationJson = metrics.GetRawText() });
        else
        {
            record.Data = artifactBytes;
            record.Sha256 = sha256;
            record.DatasetSource = "User-supplied thermal CSV";
            record.CreatedAt = DateTimeOffset.UtcNow;
            record.EvaluationJson = metrics.GetRawText();
        }
        db.Add(new Notification { Kind = "model training", Title = "Thermal model training complete",
            Detail = "The trained thermal model and its holdout evaluation are available." });
        await db.SaveChangesAsync(ct);
        return Ok(metrics);
    }

    [HttpPost("forecast-ashrae"), RequestSizeLimit(95_000_000)]
    public async Task<IActionResult> ForecastAshrae(IFormFile trainFile, IFormFile weatherFile,
        IFormFile? metadataFile, [FromForm] int buildingId, [FromForm] int? siteId, CancellationToken ct)
    {
        if (trainFile.Length <= 0 || weatherFile.Length <= 0 || trainFile.Length > 40_000_000 || weatherFile.Length > 40_000_000 || metadataFile?.Length > 15_000_000)
            return BadRequest(new { error = "Meter and weather files must be non-empty and at most 40 MB; metadata is limited to 15 MB." });
        static async Task<byte[]> Read(IFormFile file, CancellationToken cancellationToken)
        {
            await using var stream = file.OpenReadStream();
            using var memory = new MemoryStream();
            await stream.CopyToAsync(memory, cancellationToken);
            return memory.ToArray();
        }
        var result = await ml.ForecastAshraeAsync(await Read(trainFile, ct), trainFile.FileName,
            await Read(weatherFile, ct), weatherFile.FileName,
            metadataFile is null ? null : await Read(metadataFile, ct), metadataFile?.FileName ?? "metadata.csv",
            buildingId, siteId, ct);
        db.Add(new ForecastEvaluation { DatasetSource = "User-supplied ASHRAE meter and weather CSVs", MetricsJson = result.GetRawText() });
        db.Add(new Notification { Kind = "model evaluation", Title = "ASHRAE forecast evaluation complete",
            Detail = "Meter forecast and baseline metrics are available in Model Performance." });
        await db.SaveChangesAsync(ct);
        return Ok(result);
    }
}
