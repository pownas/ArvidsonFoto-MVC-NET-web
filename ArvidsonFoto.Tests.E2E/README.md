# ArvidsonFoto.Tests.E2E

End-to-end tests for ArvidsonFoto using Playwright.

## Overview

This project contains automated UI tests that verify the contact form functionality on the ArvidsonFoto website. The tests use Playwright for browser automation and capture screenshots of the UI.

## Test Coverage

### Bootstrap 6 gallery layout
- **Gallery_UsesBootstrapSixBreadcrumbsAndResponsiveCardSpacing**: Verifies breadcrumbs, category buttons, centered 140px thumbnails, 3/4/6 columns at mobile/tablet/desktop widths, and the six-column layout on `/Senast/Fotograferad`.
- **Dagrovfaglar_TooltipHoverUsesPageContextAndDoesNotRedirect**: Also verifies the image count and disabled single-page pager are visible above the gallery with spacing around them.
- **LightMode_MeetsWcagAaContrastOnHomeAndGalleryPages**: Verifies WCAG AA text contrast for the light theme even when the operating system prefers dark mode, including gallery and Explore cards, four Explore cards at desktop width, mobile navigation, and the centered photographer portrait.

### Contact Form Tests
- **ContactForm_DisplaysCorrectly**: Verifies all form fields are visible on the contact page
- **GuestbookForm_UsesCompactResponsiveSpacing**: Verifies compact form-row spacing at desktop and mobile widths without horizontal overflow
- **ContactForm_ShowsValidationErrors_WhenFieldsEmpty**: Tests HTML5 validation when submitting empty form
- **ContactForm_FillsOutFormCorrectly**: Tests form filling with valid data
- **ContactForm_ShowsErrorMessage_OnEmailFailure**: Tests error message display when email sending fails
- **ContactForm_ShowsSuccessMessage_AndClearsForm**: Tests success message and form clearing after successful submission

### Image Purchase Form Tests
- **ImagePurchaseForm_DisplaysCorrectly**: Verifies the image purchase page displays correctly
- **ImagePurchaseForm_FillsOutFormCorrectly**: Tests filling out the image purchase form

## Screenshots

All tests capture screenshots that are saved to the `screenshots/` directory:

- `contact-form-page.png` - Initial contact form page
- `contact-form-validation-errors.png` - Validation errors when fields are empty
- `contact-form-filled.png` - Form filled with test data
- `contact-form-success-message.png` - Success message with cleared form after email sent successfully
- `contact-form-error-message.png` - Error message with fallback email (torbjorn@arvidsonfoto.se)
- `image-purchase-form-page.png` - Image purchase form page
- `image-purchase-form-filled.png` - Image purchase form filled with data

## Running the Tests

### Prerequisites
1. Install Playwright browsers (once after building the E2E project):
   ```bash
   dotnet build ArvidsonFoto.Tests.E2E/ArvidsonFoto.Tests.E2E.csproj
   pwsh artifacts/bin/ArvidsonFoto.Tests.E2E/debug/playwright.ps1 install chromium
   ```

No separate application or database needs to be started. The tests start the application with an in-memory database on a free localhost HTTP port and stop it after the tests. They do not call the live site; use `arvidsonfoto.se` only as a manual visual reference so test results remain deterministic. Browser installation is a one-time Playwright prerequisite.

### Run Tests
```bash
dotnet test ArvidsonFoto.Tests.E2E/ArvidsonFoto.Tests.E2E.csproj
```

### Run Tests with Verbose Output
```bash
dotnet test ArvidsonFoto.Tests.E2E/ArvidsonFoto.Tests.E2E.csproj --output normal
```

This project uses Microsoft.Testing.Platform, so VSTest's `--logger` option is not supported.

## Test Configuration

- **Base URL**: Automatically assigned loopback HTTP port by the test host
- **Browser**: Chromium (headless mode)
- **HTTP**: Local test host requires no development HTTPS certificate

## Notes

- Tests run in headless mode by default. Set `Headless = false` in the test to see browser actions.
- Screenshots are automatically captured during test execution.
- The tests verify both successful form interaction and error handling.
