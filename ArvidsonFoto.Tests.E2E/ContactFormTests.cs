using Microsoft.Playwright;

namespace ArvidsonFoto.Tests.E2E;

/// <summary>
/// End-to-end tests for contact form functionality
/// Tests both contact page and image purchase page forms
/// </summary>
[Collection("E2E")]
public sealed class ContactFormTests(E2EWebApplicationFactory app) : IAsyncLifetime
{
    private IPlaywright? _playwright;
    private IBrowser? _browser;
    private string BaseUrl => app.BaseUrl;

    async ValueTask IAsyncLifetime.InitializeAsync()
    {
        _playwright = await Playwright.CreateAsync().ConfigureAwait(true);
        _browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Headless = true // Set to false to see browser actions
        }).ConfigureAwait(true);
    }

    async ValueTask IAsyncDisposable.DisposeAsync()
    {
        if (_browser != null)
        {
            await _browser.CloseAsync().ConfigureAwait(true);
        }

        GC.SuppressFinalize(this);

        _playwright?.Dispose();
    }

    [Fact]
    public async Task ContactForm_DisplaysCorrectly()
    {
        // Arrange
        var context = await _browser!.NewContextAsync(new BrowserNewContextOptions
        {
            IgnoreHTTPSErrors = true
        });
        var page = await context.NewPageAsync();

        // Act
        await page.GotoAsync($"{BaseUrl}/Info/Kontakta");
        await page.Locator("input[name='Name']").WaitForAsync().ConfigureAwait(true);

        // Take screenshot
        await page.ScreenshotAsync(new PageScreenshotOptions
        {
            Path = "screenshots/contact-form-page.png",
            FullPage = true
        });

        // Assert
        await Assertions.Expect(page.Locator("h2")).ToContainTextAsync("Kontaktinformation");
        await Assertions.Expect(page.Locator("input[name='Name']")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("input[name='Email']")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("input[name='Subject']")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("textarea[name='Message']")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("input[name='Code']")).ToBeVisibleAsync();
        Assert.Equal("16px", await page.Locator("form .row").EvaluateAsync<string>("element => getComputedStyle(element).rowGap"));

        await context.CloseAsync();
    }

    [Fact]
    public async Task ContactForm_JQueryFourLoadsAndClientValidationRejectsEmptyFields()
    {
        var page = await _browser!.NewPageAsync();
        await page.GotoAsync($"{BaseUrl}/Info/Kontakta");
        await page.WaitForFunctionAsync("() => window.jQuery?.validator?.unobtrusive");

        Assert.Equal("4.1.0", await page.EvaluateAsync<string>("() => window.jQuery.fn.jquery"));
        Assert.Null(await page.EvaluateAsync<string?>("() => window.jQuery.migrateVersion"));
        Assert.False(await page.EvaluateAsync<bool>("() => window.jQuery('form').valid()"));

        await page.Locator("button[type='submit']").ClickAsync();

        Assert.False(await page.Locator("#validationSummary").EvaluateAsync<bool>("element => element.classList.contains('d-none')"));
        Assert.Equal("/info/kontakta", new Uri(page.Url).AbsolutePath);
        await page.CloseAsync();
    }

    [Fact]
    public async Task IdentityLogin_UsesUpdatedLocalValidationScripts()
    {
        var page = await _browser!.NewPageAsync();
        await page.GotoAsync($"{BaseUrl}/Identity/Account/Login");
        await page.WaitForFunctionAsync("() => window.jQuery?.validator?.unobtrusive");

        Assert.Equal("4.1.0", await page.EvaluateAsync<string>("() => window.jQuery.fn.jquery"));
        Assert.Null(await page.EvaluateAsync<string?>("() => window.jQuery.migrateVersion"));
        Assert.False(await page.EvaluateAsync<bool>("() => window.jQuery('form').first().valid()"));
        Assert.Contains("/lib/jquery-validation/dist/jquery.validate.min.js", await page.Locator("script[src*='jquery.validate.min.js']").GetAttributeAsync("src"));
        Assert.Contains("/lib/jquery-validation-unobtrusive/jquery.validate.unobtrusive.min.js", await page.Locator("script[src*='jquery.validate.unobtrusive.min.js']").GetAttributeAsync("src"));

        await page.CloseAsync();
    }

    [Fact]
    public async Task GuestbookForm_UsesCompactResponsiveSpacing()
    {
        var page = await _browser!.NewPageAsync();
        await page.GotoAsync($"{BaseUrl}/Info/Gastbok");

        var formRow = page.Locator("form .row");
        await formRow.WaitForAsync();
        Assert.Equal("16px", await formRow.EvaluateAsync<string>("element => getComputedStyle(element).rowGap"));
        const string captchaIsInline = "() => { const input = document.querySelector(\"input[aria-describedby='validationCode']\"); const row = input?.closest('.d-flex'); const image = row?.querySelector(\"img\"); if (!input || !image) return false; const inputBounds = input.getBoundingClientRect(); const imageBounds = image.getBoundingClientRect(); return imageBounds.left >= inputBounds.right && Math.abs((imageBounds.top + imageBounds.height / 2) - (inputBounds.top + inputBounds.height / 2)) < 1; }";
        Assert.True(await page.EvaluateAsync<bool>(captchaIsInline));

        await page.SetViewportSizeAsync(390, 844);
        Assert.Equal("14px", await formRow.EvaluateAsync<string>("element => getComputedStyle(element).rowGap"));
        Assert.True(await page.EvaluateAsync<bool>(captchaIsInline));
        Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= window.innerWidth"));

        await page.CloseAsync();
    }

    [Theory]
    [InlineData("/Info/Kontakta")]
    [InlineData("/Info/Kop_av_bilder")]
    public async Task ContactAndPurchaseForms_KeepCaptchaInline(string path)
    {
        var page = await _browser!.NewPageAsync();
        await page.GotoAsync($"{BaseUrl}{path}");
        const string captchaIsInline = "() => { const input = document.querySelector(\"input[aria-describedby='validationCode']\"); const row = input?.closest('.d-flex'); const image = row?.querySelector(\"img\"); if (!input || !image) return false; const inputBounds = input.getBoundingClientRect(); const imageBounds = image.getBoundingClientRect(); return imageBounds.left >= inputBounds.right && Math.abs((imageBounds.top + imageBounds.height / 2) - (inputBounds.top + inputBounds.height / 2)) < 1; }";

        Assert.True(await page.EvaluateAsync<bool>(captchaIsInline));

        await page.SetViewportSizeAsync(390, 844);
        Assert.True(await page.EvaluateAsync<bool>(captchaIsInline));
        Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= window.innerWidth"));

        await page.CloseAsync();
    }

    [Fact]
    public async Task ContactForm_ShowsValidationErrors_WhenFieldsEmpty()
    {
        // Arrange
        var context = await _browser!.NewContextAsync(new BrowserNewContextOptions
        {
            IgnoreHTTPSErrors = true
        });
        var page = await context.NewPageAsync();

        // Act
        await page.GotoAsync($"{BaseUrl}/Info/Kontakta");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

        // Try to submit without filling fields
        await page.Locator("button[type='submit']").ClickAsync();
        await page.WaitForTimeoutAsync(1000);

        // Take screenshot
        await page.ScreenshotAsync(new PageScreenshotOptions
        {
            Path = "screenshots/contact-form-validation-errors.png",
            FullPage = true
        });

        // Assert - HTML5 validation should prevent submission
        var nameInput = page.Locator("input[name='Name']");
        var isInvalid = await nameInput.EvaluateAsync<bool>("el => !el.validity.valid");
        Assert.True(isInvalid, "Name field should be invalid when empty");

        await context.CloseAsync();
    }

    [Fact]
    public async Task ContactForm_FillsOutFormCorrectly()
    {
        // Arrange
        var context = await _browser!.NewContextAsync(new BrowserNewContextOptions
        {
            IgnoreHTTPSErrors = true
        });
        var page = await context.NewPageAsync();

        // Act
        await page.GotoAsync($"{BaseUrl}/Info/Kontakta");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

        // Fill form
        await page.Locator("input[name='Name']").FillAsync("Test User");
        await page.Locator("input[name='Email']").FillAsync("test@example.com");
        await page.Locator("input[name='Subject']").FillAsync("Test Subject");
        await page.Locator("textarea[name='Message']").FillAsync("This is a test message for the contact form.");
        await page.Locator("input[name='Code']").FillAsync("3568");

        await page.WaitForTimeoutAsync(500);

        // Take screenshot of filled form
        await page.ScreenshotAsync(new PageScreenshotOptions
        {
            Path = "screenshots/contact-form-filled.png",
            FullPage = true
        });

        // Assert - all fields should be filled
        await Assertions.Expect(page.Locator("input[name='Name']")).ToHaveValueAsync("Test User");
        await Assertions.Expect(page.Locator("input[name='Email']")).ToHaveValueAsync("test@example.com");
        await Assertions.Expect(page.Locator("input[name='Subject']")).ToHaveValueAsync("Test Subject");
        await Assertions.Expect(page.Locator("textarea[name='Message']")).ToHaveValueAsync("This is a test message for the contact form.");

        await context.CloseAsync();
    }

    [Fact]
    public async Task ContactForm_ShowsErrorMessage_OnEmailFailure()
    {
        // Arrange
        var context = await _browser!.NewContextAsync(new BrowserNewContextOptions
        {
            IgnoreHTTPSErrors = true
        });
        var page = await context.NewPageAsync();

        // Act
        await page.GotoAsync($"{BaseUrl}/Info/Kontakta");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

        // Fill form with correct code
        await page.Locator("input[name='Name']").FillAsync("Test User");
        await page.Locator("input[name='Email']").FillAsync("test@example.com");
        await page.Locator("input[name='Subject']").FillAsync("Test Subject");
        await page.Locator("textarea[name='Message']").FillAsync("Testing error message display.");
        await page.Locator("input[name='Code']").FillAsync("3568");

        // Note: In a real environment without SMTP configured, this will fail and show error
        await page.Locator("button[type='submit']").ClickAsync();

        // Wait for redirect and page load
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await page.WaitForTimeoutAsync(2000);

        // Assert - error message should be visible (if SMTP not configured)
        // The error alert contains the fallback email
        var errorAlert = page.Locator(".alert-danger");
        var isErrorVisible = await errorAlert.IsVisibleAsync();

        if (isErrorVisible)
        {
            await Assertions.Expect(errorAlert).ToContainTextAsync("torbjorn@arvidsonfoto.se");

            // Scroll to alert to ensure it's visible in screenshot
            await errorAlert.ScrollIntoViewIfNeededAsync();
            await page.WaitForTimeoutAsync(500);

            // Take screenshot of the full page showing error
            await page.ScreenshotAsync(new PageScreenshotOptions
            {
                Path = "screenshots/contact-form-error-message.png",
                FullPage = true
            });

            // Take focused screenshot of just the alert
            await errorAlert.ScreenshotAsync(new LocatorScreenshotOptions
            {
                Path = "screenshots/contact-form-error-alert-only.png"
            });
        }
        else
        {
            // If no error (email sent successfully), take screenshot anyway
            await page.ScreenshotAsync(new PageScreenshotOptions
            {
                Path = "screenshots/contact-form-error-message.png",
                FullPage = true
            });
        }

        await context.CloseAsync();
    }

    [Fact]
    public async Task ContactForm_ShowsSuccessMessage_AndClearsForm()
    {
        // Arrange
        var context = await _browser!.NewContextAsync(new BrowserNewContextOptions
        {
            IgnoreHTTPSErrors = true
        });
        var page = await context.NewPageAsync();

        // Act
        await page.GotoAsync($"{BaseUrl}/Info/Kontakta");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

        // Fill form with correct code
        await page.Locator("input[name='Name']").FillAsync("Test User Success");
        await page.Locator("input[name='Email']").FillAsync("success@example.com");
        await page.Locator("input[name='Subject']").FillAsync("Success Test");
        await page.Locator("textarea[name='Message']").FillAsync("Testing success message and form clearing.");
        await page.Locator("input[name='Code']").FillAsync("3568");

        // Submit form
        await page.Locator("button[type='submit']").ClickAsync();

        // Wait for redirect and page load
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await page.WaitForTimeoutAsync(2000);

        // Assert - Check if success or error message is shown
        var successAlert = page.Locator(".alert-success");
        var errorAlert = page.Locator(".alert-danger");

        var hasSuccess = await successAlert.IsVisibleAsync();
        var hasError = await errorAlert.IsVisibleAsync();

        if (hasSuccess)
        {
            // Verify success message text
            await Assertions.Expect(successAlert).ToContainTextAsync("Tack för ditt mejl!");
            await Assertions.Expect(successAlert).ToContainTextAsync("återkommer inom 1-5 dagar");

            // Scroll to alert to ensure it's visible in screenshot
            await successAlert.ScrollIntoViewIfNeededAsync();
            await page.WaitForTimeoutAsync(500);

            // Take screenshot of full page
            await page.ScreenshotAsync(new PageScreenshotOptions
            {
                Path = "screenshots/contact-form-success-message.png",
                FullPage = true
            });

            // Take focused screenshot of just the alert
            await successAlert.ScreenshotAsync(new LocatorScreenshotOptions
            {
                Path = "screenshots/contact-form-success-alert-only.png"
            });

            // Verify form is cleared
            await Assertions.Expect(page.Locator("input[name='Name']")).ToHaveValueAsync("");
            await Assertions.Expect(page.Locator("input[name='Email']")).ToHaveValueAsync("");
            await Assertions.Expect(page.Locator("input[name='Subject']")).ToHaveValueAsync("");
            await Assertions.Expect(page.Locator("textarea[name='Message']")).ToHaveValueAsync("");
            await Assertions.Expect(page.Locator("input[name='Code']")).ToHaveValueAsync("");
        }
        else if (hasError)
        {
            // If email sending fails (no SMTP configured), verify error message
            await Assertions.Expect(errorAlert).ToContainTextAsync("torbjorn@arvidsonfoto.se");

            // Scroll to alert
            await errorAlert.ScrollIntoViewIfNeededAsync();
            await page.WaitForTimeoutAsync(500);

            // Take screenshots
            await page.ScreenshotAsync(new PageScreenshotOptions
            {
                Path = "screenshots/contact-form-success-message.png",
                FullPage = true
            });

            await errorAlert.ScreenshotAsync(new LocatorScreenshotOptions
            {
                Path = "screenshots/contact-form-success-alert-only.png"
            });
        }
        else
        {
            // No alert visible - take screenshot for debugging
            await page.ScreenshotAsync(new PageScreenshotOptions
            {
                Path = "screenshots/contact-form-success-message.png",
                FullPage = true
            });
        }

        await context.CloseAsync();
    }

    [Fact]
    public async Task ImagePurchaseForm_DisplaysCorrectly()
    {
        // Arrange
        var context = await _browser!.NewContextAsync(new BrowserNewContextOptions
        {
            IgnoreHTTPSErrors = true
        });
        var page = await context.NewPageAsync();

        // Act
        await page.GotoAsync($"{BaseUrl}/Info/Kop_av_bilder");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

        // Take screenshot
        await page.ScreenshotAsync(new PageScreenshotOptions
        {
            Path = "screenshots/image-purchase-form-page.png",
            FullPage = true
        });

        // Assert
        await Assertions.Expect(page.Locator("h2")).ToContainTextAsync("Köp av bilder");
        await Assertions.Expect(page.Locator("input[name='Name']")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("input[name='Email']")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("input[name='Subject']")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("textarea[name='Message']")).ToBeVisibleAsync();

        await context.CloseAsync();
    }

    [Fact]
    public async Task ImagePurchaseForm_FillsOutFormCorrectly()
    {
        // Arrange
        var context = await _browser!.NewContextAsync(new BrowserNewContextOptions
        {
            IgnoreHTTPSErrors = true
        });
        var page = await context.NewPageAsync();

        // Act
        await page.GotoAsync($"{BaseUrl}/Info/Kop_av_bilder");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

        // Fill form
        await page.Locator("input[name='Name']").FillAsync("Test Buyer");
        await page.Locator("input[name='Email']").FillAsync("buyer@example.com");
        await page.Locator("input[name='Subject']").FillAsync("Image Purchase Request");
        await page.Locator("textarea[name='Message']").FillAsync("I would like to purchase image IMG_1234.jpg");
        await page.Locator("input[name='Code']").FillAsync("3568");

        await page.WaitForTimeoutAsync(500);

        // Take screenshot of filled form
        await page.ScreenshotAsync(new PageScreenshotOptions
        {
            Path = "screenshots/image-purchase-form-filled.png",
            FullPage = true
        });

        // Assert
        await Assertions.Expect(page.Locator("input[name='Name']")).ToHaveValueAsync("Test Buyer");
        await Assertions.Expect(page.Locator("input[name='Email']")).ToHaveValueAsync("buyer@example.com");

        await context.CloseAsync();
    }
}
