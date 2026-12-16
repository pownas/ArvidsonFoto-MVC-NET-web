using Microsoft.Playwright;

namespace ArvidsonFoto.Tests.E2E;

[Collection("E2E")]
public sealed class GalleryLightboxNavigationTests(E2EWebApplicationFactory app) : IAsyncLifetime
{
    private const string ContrastRatioScript = """
        ({ foregroundSelector, backgroundSelector }) => {
            const toLinear = channel => {
                channel = Math.min(1, Math.max(0, channel));
                return channel <= 0.04045 ? channel / 12.92 : ((channel + 0.055) / 1.055) ** 2;
            };
            const getLinearRgb = color => {
                const oklch = color.match(/oklch\(\s*([\d.]+)\s+([\d.]+)\s+([\d.]+)/);
                if (oklch) {
                    const lightness = Number(oklch[1]);
                    const chroma = Number(oklch[2]);
                    const hue = Number(oklch[3]) * Math.PI / 180;
                    const a = chroma * Math.cos(hue);
                    const b = chroma * Math.sin(hue);
                    const l = (lightness + 0.3963377774 * a + 0.2158037573 * b) ** 3;
                    const m = (lightness - 0.1055613458 * a - 0.0638541728 * b) ** 3;
                    const s = (lightness - 0.0894841775 * a - 1.291485548 * b) ** 3;
                    return [
                        4.0767416621 * l - 3.3077115913 * m + 0.2309699292 * s,
                        -1.2684380046 * l + 2.6097574011 * m - 0.3413193965 * s,
                        -0.0041960863 * l - 0.7034186147 * m + 1.707614701 * s
                    ].map(channel => Math.min(1, Math.max(0, channel)));
                }
                return color.match(/[\d.]+/g).slice(0, 3).map(channel => toLinear(Number(channel) / 255));
            };
            const luminance = color => {
                const [red, green, blue] = getLinearRgb(color);
                return 0.2126 * red + 0.7152 * green + 0.0722 * blue;
            };
            const foreground = luminance(getComputedStyle(document.querySelector(foregroundSelector)).color);
            const background = luminance(getComputedStyle(document.querySelector(backgroundSelector)).backgroundColor);
            return (Math.max(foreground, background) + 0.05) / (Math.min(foreground, background) + 0.05);
        }
        """;
    private const string ThumbnailsFitCardsScript = "images => images.every(image => { const imageRect = image.getBoundingClientRect(); const cardRect = image.closest('.thumb-a-class').getBoundingClientRect(); return imageRect.left >= cardRect.left - 0.5 && imageRect.right <= cardRect.right + 0.5 && imageRect.top >= cardRect.top - 0.5 && imageRect.bottom <= cardRect.bottom + 0.5; })";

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

    private static Task<double> GetContrastRatioAsync(IPage page, string foregroundSelector, string backgroundSelector) =>
        page.EvaluateAsync<double>(ContrastRatioScript, new { foregroundSelector, backgroundSelector });

    [Theory]
    [InlineData("sv-SE")]
    [InlineData("en-US")]
    public async Task Navigation_UsesTwoRowsOnFoldablesAndPortraitTablets(string culture)
    {
        var page = await _browser!.NewPageAsync();
        await page.RouteAsync("https://arvidsonfoto.se/**", route => route.AbortAsync());
        await page.SetViewportSizeAsync(540, 1024);
        await page.GotoAsync($"{app.BaseUrl}/?culture={culture}");

        foreach (var width in new[] { 540, 600, 767, 768, 820, 1024, 1199 })
        {
            await page.SetViewportSizeAsync(width, 1024);
            Assert.True(await page.EvaluateAsync<bool>("""
                () => {
                    const brand = document.querySelector('.nav-brand').getBoundingClientRect();
                    const links = [...document.querySelectorAll('#main-menu > li > a')];
                    const items = links.map(link => link.getBoundingClientRect());
                    const top = items.slice(-2);
                    const categories = items.slice(0, -2);
                    return categories.length > 1
                        && top.every(rect => Math.abs(rect.top - brand.top) < 1 && rect.left >= brand.right && rect.right <= innerWidth)
                        && categories.every(rect => Math.abs(rect.top - brand.bottom) < 1 && rect.left >= 0 && rect.right <= innerWidth)
                        && document.documentElement.scrollWidth <= innerWidth;
                }
                """), $"Navigation should fit in two rows at {width}px ({culture}).");
        }

        await page.SetViewportSizeAsync(540, 1024);
        Assert.True(await page.EvaluateAsync<bool>("""
            () => {
                const admin = document.querySelector('#main-menu > li:first-child');
                const link = document.createElement('a');
                link.textContent = 'Administration';
                admin.append(link);
                const brand = document.querySelector('.nav-brand').getBoundingClientRect();
                const adminRect = link.getBoundingClientRect();
                const categories = [...document.querySelectorAll('#main-menu > li:not(:first-child):not(:nth-last-child(-n+2)) > a')];
                const fits = Math.abs(adminRect.top - brand.top) < 1
                    && adminRect.left >= brand.right
                    && categories.every(item => Math.abs(item.getBoundingClientRect().top - brand.bottom) < 1);
                link.remove();
                return fits;
            }
            """));
        var latest = page.Locator("#main-menu > li").Nth(1);
        await latest.Locator(".sub-arrow").First.ClickAsync();
        await latest.Locator("ul").First.WaitForAsync(new() { State = WaitForSelectorState.Visible });

        await page.SetViewportSizeAsync(539, 1024);
        Assert.False(await page.Locator("#main-menu").IsVisibleAsync());
        await page.Locator(".main-menu-btn").ClickAsync();
        await page.Locator("#main-menu").WaitForAsync(new() { State = WaitForSelectorState.Visible });

        await page.SetViewportSizeAsync(1200, 900);
        Assert.Equal("block", await page.Locator("#main-menu").EvaluateAsync<string>("element => getComputedStyle(element).display"));
    }

    [Theory]
    [InlineData(390)]
    [InlineData(539)]
    [InlineData(540)]
    [InlineData(767)]
    public async Task Navigation_TouchCanOpenSubmenusAcrossBreakpoint(int width)
    {
        await using var context = await _browser!.NewContextAsync(new() { HasTouch = true, ViewportSize = new() { Width = width, Height = 900 } });
        var page = await context.NewPageAsync();
        await page.RouteAsync("https://arvidsonfoto.se/**", route => route.AbortAsync());
        await page.GotoAsync($"{app.BaseUrl}/?culture=sv-SE");
        if (width < 540)
        {
            await page.Locator(".main-menu-btn").TapAsync();
            await page.Locator("#main-menu").WaitForAsync(new() { State = WaitForSelectorState.Visible });
        }

        var latest = page.Locator("#main-menu > li").Nth(1);
        await latest.Locator(".sub-arrow").First.TapAsync();
        await latest.Locator("ul").First.WaitForAsync(new() { State = WaitForSelectorState.Visible });
        await latest.Locator("ul a").First.TapAsync();
        await page.WaitForURLAsync("**/senast/fotograferad");
    }

    [Fact]
    public async Task Dagrovfaglar_TooltipHoverUsesPageContextAndDoesNotRedirect()
    {
        var page = await _browser!.NewPageAsync();
        await page.SetViewportSizeAsync(1920, 1080);
        await page.RouteAsync("https://arvidsonfoto.se/**", route => route.AbortAsync());
        await page.GotoAsync($"{app.BaseUrl}/bilder/faglar/dagrovfaglar");
        Assert.Equal("8", await page.Locator("#gallery").GetAttributeAsync("data-total-pages"));
        Assert.True(await page.Locator("#page-image-counter-top").IsVisibleAsync());
        Assert.True(await page.Locator("#page-counter-top").IsVisibleAsync());
        Assert.Equal("16px", await page.Locator("#page-image-counter-top").EvaluateAsync<string>("element => getComputedStyle(element).marginTop"));
        var request = await page.RunAndWaitForRequestAsync(
            () => page.Locator(".has-category-tooltip[data-category-id='10']").DispatchEventAsync("mouseenter"),
            request => request.Url.Contains("/api/image/getoneimagefromcategory/", StringComparison.Ordinal));
        var parent = await page.Locator("meta[name='arvidsonfoto-traceparent']").GetAttributeAsync("content");
        Assert.False(string.IsNullOrWhiteSpace(parent));
        Assert.Equal(parent, request.Headers["traceparent"]);
        Assert.Equal("tooltip.hover", request.Headers["x-arvidsonfoto-operation"]);
        var response = await request.ResponseAsync();
        Assert.NotNull(response);
        Assert.Equal(200, response.Status);
        Assert.Null(request.RedirectedFrom);
        Assert.Contains("Dagrovfåglar", await page.Locator("main").InnerTextAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task SinglePageGallery_HidesPaginationControls()
    {
        var page = await _browser!.NewPageAsync();
        await page.GotoAsync($"{app.BaseUrl}/bilder/faglar/doppingar-skarvar/smadopping");

        Assert.Equal("1", await page.Locator("#gallery").GetAttributeAsync("data-total-pages"));
        Assert.True(await page.Locator("#page-image-counter-top").IsVisibleAsync());
        Assert.False(await page.Locator("#page-counter-top").IsVisibleAsync());
        Assert.False(await page.Locator("#page-counter-bottom").IsVisibleAsync());
    }

    [Theory]
    [InlineData("sv-SE", "/bilder/faglar/hackspettar/storre-hackspett", "/bilder/faglar/hackspettar", "Gå upp till kategorin Hackspettar")]
    [InlineData("en-US", "/images/birds/woodpeckers/great-spotted-woodpecker", "/images/birds/woodpeckers", "Go up to category Woodpeckers")]
    public async Task Gallery_ShowsLocalizedParentCategoryLinkAtBottom(string culture, string galleryPath, string parentPath, string expectedLabel)
    {
        var page = await _browser!.NewPageAsync();
        await page.GotoAsync($"{app.BaseUrl}{galleryPath}?culture={culture}");

        var topParentLink = page.Locator("#parent-category-link-top");
        var bottomParentLink = page.Locator("#parent-category-link-bottom");
        Assert.Equal(2, await page.Locator(".parent-category-link").CountAsync());

        foreach (var parentLink in new[] { topParentLink, bottomParentLink })
        {
            Assert.True(await parentLink.IsVisibleAsync());
            Assert.Equal(parentPath, await parentLink.GetAttributeAsync("href"));
            Assert.Equal(expectedLabel, (await parentLink.InnerTextAsync()).Trim());
            Assert.Equal(1, await parentLink.Locator("i.bi-arrow-up-circle[aria-hidden='true']").CountAsync());
        }

        Assert.True(await bottomParentLink.EvaluateAsync<bool>("element => element.getBoundingClientRect().top + window.scrollY >= document.querySelector('#gallery').getBoundingClientRect().bottom + window.scrollY"));
    }

    [Fact]
    public async Task TopLevelCategory_DoesNotShowParentCategoryLink()
    {
        var page = await _browser!.NewPageAsync();
        await page.GotoAsync($"{app.BaseUrl}/bilder/faglar");

        Assert.Equal(0, await page.Locator(".parent-category-link").CountAsync());
    }

    [Fact]
    public async Task Gallery_UsesBootstrapSixBreadcrumbsAndResponsiveCardSpacing()
    {
        var page = await _browser!.NewPageAsync();
        await page.SetViewportSizeAsync(1400, 900);
        await page.RouteAsync("https://arvidsonfoto.se/**", route => route.AbortAsync());
        await page.GotoAsync($"{app.BaseUrl}/bilder/faglar");
        var galleryFigures = page.Locator("#gallery figure");
        const string firstRowColumnCount = "elements => { const firstRowTop = elements[0].getBoundingClientRect().top; return elements.filter(element => Math.abs(element.getBoundingClientRect().top - firstRowTop) < 1).length; }";
        Assert.Equal(6, await galleryFigures.EvaluateAllAsync<int>(firstRowColumnCount));

        var breadcrumb = page.Locator("#page-breadcrumbs .breadcrumb");
        var breadcrumbItems = breadcrumb.Locator(".breadcrumb-item");
        Assert.Equal(
            await page.Locator("#page-breadcrumbs").EvaluateAsync<double>("element => element.getBoundingClientRect().width"),
            await breadcrumb.EvaluateAsync<double>("element => element.getBoundingClientRect().width"));
        var breadcrumbItemCount = await breadcrumbItems.CountAsync();
        Assert.True(breadcrumbItemCount > 1);
        Assert.Equal(breadcrumbItemCount - 1, await breadcrumb.Locator(".breadcrumb-divider").CountAsync());
        Assert.Equal(breadcrumbItemCount, await breadcrumbItems.Locator(".breadcrumb-link").CountAsync());
        Assert.Equal(1, await breadcrumb.Locator(".breadcrumb-link.active").CountAsync());

        var categoryLinks = page.Locator(".categories > a");
        Assert.True(await categoryLinks.EvaluateAllAsync<bool>("elements => elements.length > 0 && elements.every(element => element.classList.contains('btn-solid') && element.classList.contains('theme-secondary'))"));

        var firstFigure = page.Locator("#gallery figure").First;
        Assert.Contains("lg:p-0", await firstFigure.GetAttributeAsync("class"));
        Assert.Equal("0px", await firstFigure.EvaluateAsync<string>("element => getComputedStyle(element).paddingTop"));
        var firstLink = firstFigure.Locator("a.thumb-a-class");
        Assert.Equal("12px", await firstLink.EvaluateAsync<string>("element => getComputedStyle(element).paddingLeft"));
        Assert.Equal("14px", await firstLink.EvaluateAsync<string>("element => getComputedStyle(element).paddingTop"));
        var firstImage = firstFigure.Locator("img");
        Assert.True(await firstImage.EvaluateAsync<double>("element => element.getBoundingClientRect().width") >= 140);
        Assert.Equal("flex", await firstLink.EvaluateAsync<string>("element => getComputedStyle(element).display"));
        Assert.Equal("center", await firstLink.EvaluateAsync<string>("element => getComputedStyle(element).alignItems"));
        var imageCenterOffset = await firstFigure.EvaluateAsync<double>("element => { const image = element.querySelector('img').getBoundingClientRect(); const link = element.querySelector('a').getBoundingClientRect(); return Math.round(image.left + image.width / 2 - link.left - link.width / 2); }");
        Assert.Equal(0, (int)imageCenterOffset);

        await page.SetViewportSizeAsync(800, 900);
        Assert.Equal(4, await galleryFigures.EvaluateAllAsync<int>(firstRowColumnCount));
        Assert.True(await page.Locator("#gallery .thumb-a-class img").EvaluateAllAsync<bool>(ThumbnailsFitCardsScript));
        Assert.Equal("6px", await firstFigure.EvaluateAsync<string>("element => getComputedStyle(element).paddingTop"));
        Assert.True(await firstImage.EvaluateAsync<double>("element => element.getBoundingClientRect().width") >= 100);
        var fourColumnCardGap = await page.Locator("#gallery .thumb-a-class").EvaluateAllAsync<double>("cards => cards[1].getBoundingClientRect().left - cards[0].getBoundingClientRect().right");
        Assert.True(fourColumnCardGap <= 40, $"Four-column gallery spacing should be compact; gap was {fourColumnCardGap:F1}px.");

        await page.SetViewportSizeAsync(390, 844);
        Assert.Equal(3, await galleryFigures.EvaluateAllAsync<int>(firstRowColumnCount));
        Assert.True(await page.Locator("#gallery .thumb-a-class img").EvaluateAllAsync<bool>(ThumbnailsFitCardsScript));
        Assert.Equal("5.25px", await firstFigure.EvaluateAsync<string>("element => getComputedStyle(element).paddingTop"));
        Assert.True(await firstImage.EvaluateAsync<double>("element => element.getBoundingClientRect().width") >= 80);
        Assert.Equal("7px", await firstLink.EvaluateAsync<string>("element => getComputedStyle(element).paddingLeft"));
        Assert.Equal("7px", await firstLink.EvaluateAsync<string>("element => getComputedStyle(element).paddingTop"));
        Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= window.innerWidth"));

        await page.SetViewportSizeAsync(1400, 900);
        await page.GotoAsync($"{app.BaseUrl}/Senast/Fotograferad");
        Assert.Equal(6, await page.Locator("#gallery figure").EvaluateAllAsync<int>(firstRowColumnCount));
    }

    [Fact]
    public async Task LightMode_MeetsWcagAaContrastOnHomeAndGalleryPages()
    {
        var page = await _browser!.NewPageAsync();
        await page.SetViewportSizeAsync(1400, 900);
        await page.EmulateMediaAsync(new PageEmulateMediaOptions { ColorScheme = ColorScheme.Dark });
        await page.AddInitScriptAsync("if (!sessionStorage.getItem('theme-test-initialized')) { localStorage.setItem('theme', 'light'); sessionStorage.setItem('theme-test-initialized', 'true'); }");
        var themeAtStylesheetRequest = string.Empty;
        await page.RouteAsync("**/lib/bootstrap/css/bootstrap.css*", async route =>
        {
            themeAtStylesheetRequest = await page.Locator("html").GetAttributeAsync("data-bs-theme") ?? string.Empty;
            await route.ContinueAsync();
        });
        await page.GotoAsync($"{app.BaseUrl}/bilder/faglar/dagrovfaglar");

        Assert.Equal("light", themeAtStylesheetRequest);
        Assert.Equal("light", await page.Locator("html").GetAttributeAsync("data-bs-theme"));
        Assert.Equal("rgb(201, 205, 208)", await page.Locator("body").EvaluateAsync<string>("element => getComputedStyle(element).backgroundColor"));
        Assert.Equal("rgb(33, 37, 41)", await page.Locator("body").EvaluateAsync<string>("element => getComputedStyle(element).color"));
        Assert.Equal("rgb(241, 243, 245)", await page.Locator(".thumb-a-class").First.EvaluateAsync<string>("element => getComputedStyle(element).backgroundColor"));

        var bodyContrast = await GetContrastRatioAsync(page, "body", "body");
        var selectedLanguageContrast = await GetContrastRatioAsync(page, ".page-language-switcher a[aria-current='true']", ".page-language-switcher a[aria-current='true']");
        var selectedLanguageLabelContrast = await GetContrastRatioAsync(page, ".page-language-switcher .language-current-label", ".page-language-switcher a[aria-current='true']");
        var unselectedLanguageContrast = await GetContrastRatioAsync(page, ".page-language-switcher a:not([aria-current='true']) > span", "body");
        var categoryContrast = await GetContrastRatioAsync(page, ".categories > a", ".categories > a");
        var categoryColors = await page.Locator(".categories > a").First.EvaluateAsync<string>("element => `${getComputedStyle(element).color} on ${getComputedStyle(element).backgroundColor}`");
        var captionContrast = await GetContrastRatioAsync(page, ".thumb-a-class .figure-caption", ".thumb-a-class");
        var navigationContrast = await GetContrastRatioAsync(page, "#main-menu a", ".main-nav");
        var breadcrumbLinkContrast = await GetContrastRatioAsync(page, "#page-breadcrumbs .breadcrumb-link:not(.active)", "#page-breadcrumbs .breadcrumb");
        var breadcrumbActiveContrast = await GetContrastRatioAsync(page, "#page-breadcrumbs .breadcrumb-link.active", "#page-breadcrumbs .breadcrumb");
        var activePageContrast = await GetContrastRatioAsync(page, "#page-counter-top .page-item.active .page-link", "#page-counter-top .page-item.active .page-link");
        Assert.True(bodyContrast >= 4.5, $"Body contrast is {bodyContrast:F2}:1.");
        Assert.True(selectedLanguageContrast >= 4.5, $"Selected-language contrast is {selectedLanguageContrast:F2}:1.");
        Assert.True(selectedLanguageLabelContrast >= 4.5, $"Selected-language status contrast is {selectedLanguageLabelContrast:F2}:1.");
        Assert.True(unselectedLanguageContrast >= 4.5, $"Unselected-language contrast is {unselectedLanguageContrast:F2}:1.");
        Assert.Contains("Valt", await page.Locator(".page-language-switcher a[aria-current='true']").InnerTextAsync(), StringComparison.Ordinal);
        Assert.True(categoryContrast >= 4.5, $"Category button contrast is {categoryContrast:F2}:1 ({categoryColors}).");
        Assert.True(captionContrast >= 4.5, $"Gallery caption contrast is {captionContrast:F2}:1.");
        Assert.True(navigationContrast >= 4.5, $"Navigation link contrast is {navigationContrast:F2}:1.");
        Assert.True(breadcrumbLinkContrast >= 4.5, $"Breadcrumb link contrast is {breadcrumbLinkContrast:F2}:1.");
        Assert.True(breadcrumbActiveContrast >= 4.5, $"Active breadcrumb contrast is {breadcrumbActiveContrast:F2}:1.");
        Assert.True(activePageContrast >= 4.5, $"Active page-number contrast is {activePageContrast:F2}:1.");

        await page.Locator("#dark-mode-toggle").ClickAsync();
        var darkBreadcrumbActiveContrast = await GetContrastRatioAsync(page, "#page-breadcrumbs .breadcrumb-link.active", "#page-breadcrumbs .breadcrumb");
        var darkActivePageContrast = await GetContrastRatioAsync(page, "#page-counter-top .page-item.active .page-link", "#page-counter-top .page-item.active .page-link");
        var darkSelectedLanguageContrast = await GetContrastRatioAsync(page, ".page-language-switcher a[aria-current='true']", ".page-language-switcher a[aria-current='true']");
        var darkSelectedLanguageLabelContrast = await GetContrastRatioAsync(page, ".page-language-switcher .language-current-label", ".page-language-switcher a[aria-current='true']");
        var darkUnselectedLanguageContrast = await GetContrastRatioAsync(page, ".page-language-switcher a:not([aria-current='true']) > span", "body");
        Assert.True(darkBreadcrumbActiveContrast >= 4.5, $"Dark-mode active breadcrumb contrast is {darkBreadcrumbActiveContrast:F2}:1.");
        Assert.True(darkActivePageContrast >= 4.5, $"Dark-mode active page-number contrast is {darkActivePageContrast:F2}:1.");
        Assert.True(darkSelectedLanguageContrast >= 4.5, $"Dark-mode selected-language contrast is {darkSelectedLanguageContrast:F2}:1.");
        Assert.True(darkSelectedLanguageLabelContrast >= 4.5, $"Dark-mode selected-language status contrast is {darkSelectedLanguageLabelContrast:F2}:1.");
        Assert.Equal("rgb(241, 243, 245)", await page.Locator(".page-language-switcher a:not([aria-current='true'])").EvaluateAsync<string>("element => getComputedStyle(element).color"));
        Assert.True(darkUnselectedLanguageContrast >= 4.5, $"Dark-mode unselected-language contrast is {darkUnselectedLanguageContrast:F2}:1.");
        await page.Locator("#dark-mode-toggle").ClickAsync();

        var hoveredBreadcrumbLink = page.Locator("#page-breadcrumbs .breadcrumb-link:not(.active)").Last;
        await hoveredBreadcrumbLink.HoverAsync();
        var breadcrumbHoverContrast = await GetContrastRatioAsync(page, "#page-breadcrumbs .breadcrumb-link:not(.active):hover", "#page-breadcrumbs .breadcrumb-link:not(.active):hover");
        var breadcrumbHoverColors = await hoveredBreadcrumbLink.EvaluateAsync<string>("element => `${getComputedStyle(element).color} on ${getComputedStyle(element).backgroundColor}`");
        Assert.Equal("rgb(214, 218, 221)", await hoveredBreadcrumbLink.EvaluateAsync<string>("element => getComputedStyle(element).backgroundColor"));
        Assert.Equal("rgb(33, 37, 41)", await hoveredBreadcrumbLink.EvaluateAsync<string>("element => getComputedStyle(element).color"));
        Assert.True(breadcrumbHoverContrast >= 4.5, $"Hovered breadcrumb contrast is {breadcrumbHoverContrast:F2}:1 ({breadcrumbHoverColors}).");

        var activeBreadcrumb = page.Locator("#page-breadcrumbs .breadcrumb-link.active");
        await activeBreadcrumb.HoverAsync();
        var activeBreadcrumbHoverContrast = await GetContrastRatioAsync(page, "#page-breadcrumbs .breadcrumb-link.active:hover", "#page-breadcrumbs .breadcrumb-link.active:hover");
        var activeBreadcrumbHoverColors = await activeBreadcrumb.EvaluateAsync<string>("element => `${getComputedStyle(element).color} on ${getComputedStyle(element).backgroundColor}`");
        Assert.Equal("rgb(33, 37, 41)", await activeBreadcrumb.EvaluateAsync<string>("element => getComputedStyle(element).color"));
        Assert.True(activeBreadcrumbHoverContrast >= 4.5, $"Hovered active breadcrumb contrast is {activeBreadcrumbHoverContrast:F2}:1 ({activeBreadcrumbHoverColors}).");

        var galleryCard = page.Locator(".thumb-a-class").First;
        await galleryCard.HoverAsync();
        await page.WaitForTimeoutAsync(200);
        Assert.Equal("rgb(201, 205, 208)", await galleryCard.EvaluateAsync<string>("element => getComputedStyle(element).backgroundColor"));

        var topMenuLink = page.Locator("#main-menu > li > a.has-submenu").First;
        await topMenuLink.HoverAsync();
        var submenuLink = page.Locator("#main-menu ul a").First;
        var submenuContrast = await GetContrastRatioAsync(page, "#main-menu ul a", "#main-menu ul");
        await submenuLink.EvaluateAsync("element => element.classList.add('highlighted')");
        var submenuHoverContrast = await GetContrastRatioAsync(page, "#main-menu ul a.highlighted", "#main-menu ul a.highlighted");
        var topMenuHoverContrast = await GetContrastRatioAsync(page, "#main-menu > li > a.has-submenu:hover", "#main-menu > li > a.has-submenu:hover");
        Assert.True(submenuContrast >= 4.5, $"Submenu link contrast is {submenuContrast:F2}:1.");
        Assert.True(submenuHoverContrast >= 4.5, $"Hovered submenu link contrast is {submenuHoverContrast:F2}:1.");
        Assert.Equal("rgb(52, 58, 64)", await submenuLink.EvaluateAsync<string>("element => getComputedStyle(element).backgroundColor"));
        Assert.True(topMenuHoverContrast >= 4.5, $"Hovered top-level navigation contrast is {topMenuHoverContrast:F2}:1.");

        await page.GotoAsync(app.BaseUrl);
        var homeLinkContrast = await GetContrastRatioAsync(page, "a[href^='mailto:']", "body");
        var homeCaptionContrast = await GetContrastRatioAsync(page, ".figure-caption", ".figure.alert.theme-secondary");
        var homeButtonContrast = await GetContrastRatioAsync(page, ".figure-caption a.btn-outline.theme-primary", ".figure.alert.theme-secondary");
        var photographerImageCenterOffset = await page.Locator(".figure.alert.theme-secondary img").First.EvaluateAsync<double>("element => { const image = element.getBoundingClientRect(); const figure = element.closest('figure').getBoundingClientRect(); const wrapper = element.closest('.text-center').getBoundingClientRect(); const imageFigureOffset = Math.abs(image.left + image.width / 2 - figure.left - figure.width / 2); const figureWrapperOffset = Math.abs(figure.left + figure.width / 2 - wrapper.left - wrapper.width / 2); return Math.max(imageFigureOffset, figureWrapperOffset); }");
        Assert.True(homeLinkContrast >= 4.5, $"Home link contrast is {homeLinkContrast:F2}:1.");
        Assert.True(homeCaptionContrast >= 4.5, $"Home caption contrast is {homeCaptionContrast:F2}:1.");
        Assert.True(homeButtonContrast >= 4.5, $"Home button contrast is {homeButtonContrast:F2}:1.");
        Assert.True(photographerImageCenterOffset < 1, $"Photographer image center offset is {photographerImageCenterOffset:F2}px.");

        var homeThumbnails = page.Locator("#page-gallery .thumb-a-class img");
        foreach (var viewportWidth in new[] { 390, 600, 800, 1000, 1400 })
        {
            await page.SetViewportSizeAsync(viewportWidth, 900);
            Assert.True(await homeThumbnails.EvaluateAllAsync<bool>(ThumbnailsFitCardsScript), $"A homepage thumbnail extends beyond its card at {viewportWidth}px.");

            if (viewportWidth == 800)
            {
                var homeGalleryFigures = page.Locator("#page-gallery #gallery > figure");
                Assert.Equal(3, await homeGalleryFigures.EvaluateAllAsync<int>("elements => { const firstRowTop = elements[0].getBoundingClientRect().top; return elements.filter(element => Math.abs(element.getBoundingClientRect().top - firstRowTop) < 1).length; }"));
                var thumbnailWidth = await homeThumbnails.First.EvaluateAsync<double>("element => element.getBoundingClientRect().width");
                var thumbnailGap = await page.Locator("#page-gallery #gallery .thumb-a-class").EvaluateAllAsync<double>("cards => cards[1].getBoundingClientRect().left - cards[0].getBoundingClientRect().right");
                Assert.True(thumbnailWidth >= 80, $"Homepage thumbnails should be larger at the three-column breakpoint; width was {thumbnailWidth:F1}px.");
                Assert.True(thumbnailGap <= 40, $"Homepage thumbnail spacing should be compact at the three-column breakpoint; gap was {thumbnailGap:F1}px.");
            }
        }

        await page.SetViewportSizeAsync(1200, 900);
        const string firstRowCardCount = "elements => { const firstRowTop = elements[0].getBoundingClientRect().top; return elements.filter(element => Math.abs(element.getBoundingClientRect().top - firstRowTop) < 1).length; }";
        var exploreCards = page.Locator(".puff-card");
        Assert.Equal(4, await exploreCards.EvaluateAllAsync<int>(firstRowCardCount));
        await page.SetViewportSizeAsync(1000, 900);
        Assert.Equal(4, await exploreCards.EvaluateAllAsync<int>(firstRowCardCount));
        await page.SetViewportSizeAsync(800, 900);
        Assert.Equal(2, await exploreCards.EvaluateAllAsync<int>(firstRowCardCount));
        await page.SetViewportSizeAsync(390, 844);
        Assert.Equal(1, await exploreCards.EvaluateAllAsync<int>(firstRowCardCount));
        await page.SetViewportSizeAsync(1200, 900);
        Assert.Equal("rgb(241, 243, 245)", await exploreCards.First.EvaluateAsync<string>("element => getComputedStyle(element).backgroundColor"));
        var exploreTitleContrast = await GetContrastRatioAsync(page, ".puff-card .card-title", ".puff-card");
        var exploreDescriptionContrast = await GetContrastRatioAsync(page, ".puff-card .card-text", ".puff-card");
        Assert.True(exploreTitleContrast >= 4.5, $"Explore card title contrast is {exploreTitleContrast:F2}:1.");
        Assert.True(exploreDescriptionContrast >= 4.5, $"Explore card description contrast is {exploreDescriptionContrast:F2}:1.");

        await page.GotoAsync($"{app.BaseUrl}/Info/Gastbok");
        var formButtonContrast = await GetContrastRatioAsync(page, "#SubmitButton", "#SubmitButton");
        var formHeaderContrast = await GetContrastRatioAsync(page, ".card-header.bg-primary", ".card-header.bg-primary");
        Assert.True(formButtonContrast >= 4.5, $"Form button contrast is {formButtonContrast:F2}:1.");
        Assert.True(formHeaderContrast >= 4.5, $"Form header contrast is {formHeaderContrast:F2}:1.");

        await page.Locator("#dark-mode-toggle").ClickAsync();
        Assert.Equal("dark", await page.Locator("html").GetAttributeAsync("data-bs-theme"));
        Assert.Equal("rgb(0, 0, 0)", await page.Locator("body").EvaluateAsync<string>("element => getComputedStyle(element).backgroundColor"));
        await page.Locator("#dark-mode-toggle").ClickAsync();
        Assert.Equal("light", await page.Locator("html").GetAttributeAsync("data-bs-theme"));
        Assert.Equal("rgb(201, 205, 208)", await page.Locator("body").EvaluateAsync<string>("element => getComputedStyle(element).backgroundColor"));

        await page.Locator(".page-language-switcher a[lang='en']").ClickAsync();
        await page.WaitForLoadStateAsync(LoadState.DOMContentLoaded);
        Assert.Equal("light", await page.Locator("html").GetAttributeAsync("data-bs-theme"));
        Assert.Equal("light", await page.EvaluateAsync<string>("() => localStorage.getItem('theme')"));
        Assert.Equal("en", await page.Locator(".page-language-switcher a[aria-current='true']").GetAttributeAsync("lang"));
        Assert.Contains("Selected", await page.Locator(".page-language-switcher a[aria-current='true']").InnerTextAsync(), StringComparison.Ordinal);
        await page.Locator(".page-language-switcher a[lang='sv']").ClickAsync();
        await page.WaitForLoadStateAsync(LoadState.DOMContentLoaded);
        Assert.Equal("light", await page.Locator("html").GetAttributeAsync("data-bs-theme"));
        Assert.Equal("sv", await page.Locator(".page-language-switcher a[aria-current='true']").GetAttributeAsync("lang"));

        await page.SetViewportSizeAsync(390, 844);
        var mobileNavigationContrast = await GetContrastRatioAsync(page, "#main-menu a", ".main-nav");
        Assert.True(mobileNavigationContrast >= 4.5, $"Mobile navigation link contrast is {mobileNavigationContrast:F2}:1.");

        await page.CloseAsync();
    }

    [Fact]
    public async Task SearchExampleKeywords_MeetWcagAaContrastInBothThemes()
    {
        var page = await _browser!.NewPageAsync();
        await page.SetViewportSizeAsync(1200, 900);
        await page.AddInitScriptAsync("localStorage.setItem('theme', 'light');");
        await page.GotoAsync($"{app.BaseUrl}/sok");

        var exampleKeywords = page.Locator(".search-example-keyword");
        Assert.Equal(4, await exampleKeywords.CountAsync());
        var lightContrast = await GetContrastRatioAsync(page, ".search-example-keyword", ".search-example-keyword");
        Assert.True(lightContrast >= 4.5, $"Light-mode search example contrast is {lightContrast:F2}:1.");

        await exampleKeywords.First.HoverAsync();
        var lightHoverContrast = await GetContrastRatioAsync(page, ".search-example-keyword:hover", ".search-example-keyword:hover");
        Assert.True(lightHoverContrast >= 4.5, $"Light-mode hovered search example contrast is {lightHoverContrast:F2}:1.");

        await page.Locator("#dark-mode-toggle").ClickAsync();
        var darkContrast = await GetContrastRatioAsync(page, ".search-example-keyword", ".search-example-keyword");
        Assert.True(darkContrast >= 4.5, $"Dark-mode search example contrast is {darkContrast:F2}:1.");

        await exampleKeywords.First.HoverAsync();
        var darkHoverContrast = await GetContrastRatioAsync(page, ".search-example-keyword:hover", ".search-example-keyword:hover");
        Assert.True(darkHoverContrast >= 4.5, $"Dark-mode hovered search example contrast is {darkHoverContrast:F2}:1.");

        await page.CloseAsync();
    }

    [Fact]
    public async Task FetchHelper_PreservesHeadersWithoutLeakingPageContextToOtherOrigin()
    {
        var page = await _browser!.NewPageAsync();
        await page.RouteAsync("https://arvidsonfoto.se/**", route => route.AbortAsync());
        await page.GotoAsync($"{app.BaseUrl}/bilder/faglar/dagrovfaglar");
        var parent = await page.Locator("meta[name='arvidsonfoto-traceparent']").GetAttributeAsync("content");
        Assert.False(string.IsNullOrWhiteSpace(parent));
        await page.RouteAsync("**/api/trace-test", route => route.FulfillAsync(new RouteFulfillOptions
        {
            Status = 200,
            Body = "{}",
            ContentType = "application/json",
            Headers = new Dictionary<string, string> { ["Access-Control-Allow-Origin"] = "*" }
        }));

        var local = await page.RunAndWaitForRequestAsync(
            () => page.EvaluateAsync("() => window.ArvidsonFotoTelemetry.fetch('/api/trace-test', { headers: { Accept: 'application/json', 'Cache-Control': 'max-age=3600' }, cache: 'no-store' }, 'gallery.next-page').then(r => r.json())"),
            request => request.Url == app.BaseUrl + "/api/trace-test");
        Assert.Equal(parent, local.Headers["traceparent"]);
        Assert.Equal("application/json", local.Headers["accept"]);
        Assert.Equal("max-age=3600", local.Headers["cache-control"]);
        Assert.Equal("gallery.next-page", local.Headers["x-arvidsonfoto-operation"]);

        var external = await page.RunAndWaitForRequestAsync(
            () => page.EvaluateAsync("() => window.ArvidsonFotoTelemetry.fetch('https://other.example/api/trace-test', undefined, 'tooltip.hover').then(r => r.json())"),
            request => request.Url == "https://other.example/api/trace-test");
        Assert.False(external.Headers.ContainsKey("traceparent"));
        Assert.False(external.Headers.ContainsKey("x-arvidsonfoto-operation"));
    }

    [Fact]
    public async Task ClosingLightbox_UsesPageOfCurrentImageAfterBoundary()
    {
        var page = await _browser!.NewPageAsync();
        await page.GotoAsync($"{app.BaseUrl}/Info/Kontakta?keep=1&sida=2");
        await page.SetContentAsync("""
            <div id="gallery" data-current-page="2" data-total-pages="4" data-page-size="48" data-total-images="192"></div>
            <script>
                window.lightboxCallbacks = {};
                window.lightbox = {
                    elements: new Array(60),
                    on: (event, callback) => window.lightboxCallbacks[event] = callback,
                    getActiveSlideIndex: () => window.activeSlideIndex
                };
                window.GLightbox = () => window.lightbox;
            </script>
            """);
        await page.AddScriptTagAsync(new PageAddScriptTagOptions
        {
            Url = $"{app.BaseUrl}/js/gLightBoxOptions.js"
        });
        await page.EvaluateAsync("() => initGalleryInfiniteScroll()");

        await page.EvaluateAsync("() => { window.lightboxCallbacks.slide_changed({ current: { slideIndex: 47 } }); window.lightboxCallbacks.close(); }");
        Assert.Equal($"{app.BaseUrl}/info/kontakta?keep=1&sida=2", page.Url);

        await page.EvaluateAsync("() => { window.lightboxCallbacks.slide_changed({ current: { slideIndex: 48 } }); window.lightboxCallbacks.close(); }");
        await page.WaitForURLAsync(url => new Uri(url).Query.Contains("sida=3", StringComparison.Ordinal));
        Assert.Contains("keep=1", new Uri(page.Url).Query, StringComparison.Ordinal);
    }
}
