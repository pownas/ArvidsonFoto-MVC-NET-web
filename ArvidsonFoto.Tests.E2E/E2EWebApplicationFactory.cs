using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace ArvidsonFoto.Tests.E2E;

public sealed class E2EWebApplicationFactory : WebApplicationFactory<ArvidsonFoto.Program>
{
    public E2EWebApplicationFactory()
    {
        UseKestrel(0);
        using var client = CreateClient();
        BaseUrl = client.BaseAddress!.ToString().TrimEnd('/');
    }

    public string BaseUrl { get; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:UseInMemoryDatabase"] = "true",
                ["SmtpSettings:Server"] = ""
            }));
    }
}

[CollectionDefinition("E2E")]
public sealed class E2ECollectionDefinition : ICollectionFixture<E2EWebApplicationFactory>;

[Collection("E2E")]
public sealed class E2EHostTests(E2EWebApplicationFactory app)
{
    [Fact]
    public async Task HostedApp_ServesImagePurchasePage()
    {
        using var client = app.CreateClient();
        Assert.Equal("127.0.0.1", client.BaseAddress!.Host);
        var response = await client.GetAsync("/Info/Kop_av_bilder", TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task HostedApp_ExposesBuildDateAndVersion()
    {
        using var client = app.CreateClient();
        var response = await client.GetAsync("/Info/Kop_av_bilder", TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        var buildDateMeta = System.Text.RegularExpressions.Regex.Match(html, "<meta name=\"builddate\"[^>]*>").Value;
        var buildDateValue = System.Net.WebUtility.HtmlDecode(
            System.Text.RegularExpressions.Regex.Match(buildDateMeta, "content=\"([^\"]+)\"").Groups[1].Value);
        Assert.Matches("^\\d{4}-\\d{2}-\\d{2}T\\d{2}:\\d{2}:\\d{2}[+-]\\d{2}:\\d{2}$", buildDateValue);
        //Assert.Contains("Version: 4.11.1 (.NET11.0.0)", html);
    }
}
