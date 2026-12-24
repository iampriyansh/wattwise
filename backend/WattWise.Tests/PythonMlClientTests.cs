using System.Net.Http.Json;
using WattWise.Infrastructure;
using Xunit;

namespace WattWise.Tests;

public sealed class PythonMlClientTests
{
    [Fact]
    public async Task ForecastAshraeSendsBuildingAndSiteAsQueryParameters()
    {
        using var http = new HttpClient(new ForecastHandler())
        {
            BaseAddress = new Uri("http://ml-service:8100")
        };
        var client = new PythonMlClient(http);

        var result = await client.ForecastAshraeAsync(
            [1], "meter.csv", [2], "weather.csv", null, "metadata.csv", 3, 7, CancellationToken.None);

        Assert.Equal(1080, result.GetProperty("rows").GetInt32());
    }

    private sealed class ForecastHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("/v1/ashrae/forecast?building_id=3&site_id=7", request.RequestUri?.PathAndQuery);
            var multipart = Assert.IsType<MultipartFormDataContent>(request.Content);
            Assert.Equal(new[] { "train_file", "weather_file" },
                multipart.Select(part => part.Headers.ContentDisposition?.Name?.Trim('"')));
            return Task.FromResult(new HttpResponseMessage { Content = JsonContent.Create(new { rows = 1080 }) });
        }
    }
}
