using Microsoft.Playwright;

namespace ArvidsonFoto.Tests.E2E;

[Collection("E2E")]
public sealed class SitemapCategoryTooltipTests(E2EWebApplicationFactory app) : IAsyncLifetime
{
    private IPlaywright? _playwright;
    private IBrowser? _browser;

    async ValueTask IAsyncLifetime.InitializeAsync()
    {
        _playwright = await Playwright.CreateAsync().ConfigureAwait(true);
        _browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Headless = true
        }).ConfigureAwait(true);
    }

    async ValueTask IAsyncDisposable.DisposeAsync()
    {
        if (_browser != null)
        {
            await _browser.CloseAsync();
        }

        GC.SuppressFinalize(this);
        _playwright?.Dispose();
    }

    [Fact]
    public async Task SitemapCategories_ShowPreviewOnlyAfterHover()
    {
        var page = await _browser!.NewPageAsync();
        await page.AddInitScriptAsync("localStorage.setItem('theme', 'light');");
        await page.RouteAsync("https://arvidsonfoto.se/**", route => route.AbortAsync());
        var categoryRequests = 0;
        string? categoryId = null;
        await page.RouteAsync("**/api/image/getoneimagefromcategory/**", async route =>
        {
            if (categoryId is not null && new Uri(route.Request.Url).AbsolutePath.EndsWith("/" + categoryId, StringComparison.Ordinal))
            {
                categoryRequests++;
                await route.FulfillAsync(new RouteFulfillOptions
                {
                    ContentType = "application/json",
                    Body = """{"urlImage":"bilder/test/category-preview","categoryNameSv":"Testkategori","dateImageTaken":"2024-01-02T00:00:00"}"""
                });
                return;
            }

            await route.ContinueAsync();
        });

        await page.GotoAsync($"{app.BaseUrl}/Info/Sidkarta");
        var categoryLinks = page.Locator(".sitemap-category-tree .sitemap-category-link");
        var categoryCount = await categoryLinks.CountAsync();
        Assert.True(categoryCount > 0);
        Assert.Equal(categoryCount, await page.Locator(".sitemap-category-tree .sitemap-category-link.has-category-tooltip[data-category-id][data-category-name]").CountAsync());
        Assert.True(await page.Locator(".sitemap-category-level-1 .has-category-tooltip").CountAsync() > 0);

        var categoryLink = categoryLinks.First;
        categoryId = await categoryLink.GetAttributeAsync("data-category-id");
        Assert.False(string.IsNullOrWhiteSpace(categoryId));
        await categoryLink.EvaluateAsync("element => { element.style.position = 'fixed'; element.style.left = '1000px'; element.style.top = '400px'; }");

        await page.WaitForTimeoutAsync(2500);
        Assert.Equal(0, categoryRequests);

        await page.RunAndWaitForRequestAsync(
            () => categoryLink.HoverAsync(),
            request => request.Url.Contains($"/api/image/getoneimagefromcategory/{categoryId}?", StringComparison.Ordinal));
        await page.Locator(".category-tooltip-content").WaitForAsync();

        Assert.Equal(1, categoryRequests);
        var linkBounds = await categoryLink.BoundingBoxAsync();
        var popoverBounds = await page.Locator(".category-tooltip-popover").BoundingBoxAsync();
        Assert.NotNull(linkBounds);
        Assert.NotNull(popoverBounds);
        Assert.True(popoverBounds.X + popoverBounds.Width <= linkBounds.X, "The category preview should appear to the left of its menu link when space is available.");
        Assert.Contains(await categoryLink.GetAttributeAsync("data-category-name"), await page.Locator(".category-tooltip-content").InnerTextAsync());
        Assert.Contains("category-preview.thumb.jpg", await page.Locator(".category-tooltip-content img").GetAttributeAsync("src"));

        var tooltipTitle = page.Locator(".category-tooltip-name");
        var tooltipBody = page.Locator(".category-tooltip-popover .popover-body");
        Assert.Equal("rgb(255, 255, 255)", await tooltipTitle.EvaluateAsync<string>("element => getComputedStyle(element).color"));
        Assert.Equal("rgb(51, 51, 51)", await tooltipBody.EvaluateAsync<string>("element => getComputedStyle(element).backgroundColor"));
        var tooltipTitleContrast = await tooltipTitle.EvaluateAsync<double>("element => { const foreground = getComputedStyle(element).color.match(/[\\d.]+/g).map(Number); const background = getComputedStyle(element.closest('.category-tooltip-popover').querySelector('.popover-body')).backgroundColor.match(/[\\d.]+/g).map(Number); const luminance = channels => channels.map(channel => { channel /= 255; return channel <= 0.04045 ? channel / 12.92 : ((channel + 0.055) / 1.055) ** 2; }).reduce((sum, channel, index) => sum + channel * [0.2126, 0.7152, 0.0722][index], 0); const foregroundLuminance = luminance(foreground); const backgroundLuminance = luminance(background); return (Math.max(foregroundLuminance, backgroundLuminance) + 0.05) / (Math.min(foregroundLuminance, backgroundLuminance) + 0.05); }");
        Assert.True(tooltipTitleContrast >= 4.5, $"Category tooltip title contrast is {tooltipTitleContrast:F2}:1.");
    }
}
