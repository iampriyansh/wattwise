using System.Net.Http.Json;
using System.Text.Json;
using WattWise.Application;

namespace WattWise.Infrastructure;

public sealed class PythonMlClient(HttpClient http) : ISimulationService, IMlOperations
{
    private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode) return;
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        var detail = "The ML service rejected the request.";
        try
        {
            using var document = JsonDocument.Parse(body);
            if (document.RootElement.TryGetProperty("detail", out var field) && field.ValueKind == JsonValueKind.String)
                detail = field.GetString() ?? detail;
        }
        catch (JsonException) { }
        throw new MlServiceException((int)response.StatusCode, detail);
    }

    private static async Task<JsonElement> ReadJsonAsync(HttpContent content, CancellationToken cancellationToken)
    {
        await using var stream = await content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        return document.RootElement.Clone();
    }

    public async Task<SimulationResult> RunAsync(SimulationRequest request, string userId, CancellationToken cancellationToken)
    {
        using var response = await http.PostAsJsonAsync("/v1/simulate", new
        {
            building_id = request.BuildingId.ToString(),
            scenario_name = request.Name,
            outdoor_peak_c = request.OutdoorPeakC,
            initial_indoor_c = request.InitialIndoorC,
            occupants = request.Occupants,
            target_c = request.TargetC,
            min_comfort_c = request.MinComfortC,
            max_comfort_c = request.MaxComfortC,
            open_hour = request.OpenHour,
            close_hour = request.CloseHour,
            capacity_kwh = request.HvacCapacityKwh,
            tariff_per_kwh = request.TariffPerKwh,
            carbon_kg_per_kwh = request.CarbonKgPerKwh
        }, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        var payload = await ReadJsonAsync(response.Content, cancellationToken);
        var result = payload.GetProperty("result");
        return new SimulationResult(payload.GetProperty("scenario_id").GetString() ?? string.Empty,
            result.GetProperty("baseline").GetProperty("energy").GetDouble(),
            result.GetProperty("optimized").GetProperty("energy").GetDouble(),
            result.GetProperty("optimized").GetProperty("hours")[0].GetProperty("next_indoor").GetDouble(),
            result.GetProperty("optimized").GetProperty("start").GetInt32(),
            result.GetProperty("optimized").GetProperty("end").GetInt32(),
            result.GetProperty("optimized").GetProperty("smart_lighting").GetBoolean(),
            "Python thermal digital twin", ["Simulation estimate; validate against actual campus sensor and meter data."]);
    }

    public async Task<JsonElement> TrainThermalAsync(byte[] data, string fileName, CancellationToken cancellationToken)
    {
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(data), "file", Path.GetFileName(fileName));
        using var response = await http.PostAsync("/v1/models/train", form, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await ReadJsonAsync(response.Content, cancellationToken);
    }

    public async Task<string> GetThermalVersionAsync(CancellationToken cancellationToken)
    {
        using var response = await http.GetAsync("/v1/models/current", cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        var payload = await ReadJsonAsync(response.Content, cancellationToken);
        return payload.GetProperty("sha256").GetString() ?? "synthetic-demo";
    }

    public async Task RestoreThermalAsync(byte[] artifact, string sha256, CancellationToken cancellationToken)
    {
        using var response = await http.PostAsJsonAsync("/v1/models/restore", new
        {
            artifact_base64 = Convert.ToBase64String(artifact),
            sha256
        }, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    public async Task<JsonElement> ForecastAshraeAsync(byte[] train, string trainName, byte[] weather, string weatherName,
        byte[]? metadata, string metadataName, int buildingId, int? siteId, CancellationToken cancellationToken)
    {
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(train), "train_file", Path.GetFileName(trainName));
        form.Add(new ByteArrayContent(weather), "weather_file", Path.GetFileName(weatherName));
        if (metadata is not null) form.Add(new ByteArrayContent(metadata), "metadata_file", Path.GetFileName(metadataName));
        form.Add(new StringContent(buildingId.ToString(System.Globalization.CultureInfo.InvariantCulture)), "building_id");
        if (siteId.HasValue) form.Add(new StringContent(siteId.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)), "site_id");
        using var response = await http.PostAsync("/v1/ashrae/forecast", form, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await ReadJsonAsync(response.Content, cancellationToken);
    }
}

public sealed class MlServiceException(int statusCode, string detail) : Exception(detail)
{
    public int StatusCode { get; } = statusCode;
}
