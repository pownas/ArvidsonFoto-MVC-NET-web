using ArvidsonFoto.Core.Data;
using ArvidsonFoto.Core.Models;
using ArvidsonFoto.Tests.Integration.Helpers;

namespace ArvidsonFoto.Tests.Integration.Controllers;

[TestClass]
public class GuestbookRenderingTests
{
    [TestMethod]
    [DataRow("/info/gastbok?culture=sv-SE", "Svenskt namn", "Svensk text", "Anonym användare", "Skriv i gästboken", "Inlägg i gästboken")]
    [DataRow("/information/guestbook?culture=en-US", "English name", "English text", "Anonymous visitor", "Sign the guestbook", "Guestbook entries")]
    public async Task Guestbook_RendersLocalizedEntriesAndForm(
        string path, string name, string text, string anonymous, string formHeading, string entriesHeading)
    {
        using var factory = new ArvidsonFotoWebApplicationFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ArvidsonFotoCoreDbContext>();
            db.TblGbs.RemoveRange(db.TblGbs);
            db.TblGbs.AddRange(
                new TblGb
                {
                    Id = 101, GbId = 101, GbName = "Svenskt namn", GbNameEn = "English name",
                    GbText = "Svensk text<br>&lt;script&gt;alert(1)&lt;/script&gt;",
                    GbTextEn = "English text<br>&lt;script&gt;alert(1)&lt;/script&gt;",
                    GbHomepage = "example.org", GbDate = new DateTime(2024, 2, 3)
                },
                new TblGb { Id = 102, GbId = 102, GbName = "", GbText = "Fallback text", GbDate = null });
            db.SaveChanges();
        }

        var response = await client.GetAsync(path);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        var document = await HtmlHelpers.GetDocumentAsync(response);
        var form = document.QuerySelector("form[action='/info/posttogb']");
        Assert.IsNotNull(form);
        Assert.IsNotNull(form.QuerySelector("input[name='__RequestVerificationToken']"));
        Assert.IsNotNull(form.QuerySelector("textarea[name='Message'][required]"));
        Assert.IsTrue(document.Body!.TextContent.Contains(formHeading, StringComparison.Ordinal));
        Assert.IsTrue(document.Body.TextContent.Contains(entriesHeading, StringComparison.Ordinal));

        var cards = document.QuerySelectorAll("#page-content .hover-shadow-lg");
        Assert.AreEqual(2, cards.Length);
        Assert.IsTrue(cards[0].TextContent.Contains(anonymous, StringComparison.Ordinal));
        Assert.IsTrue(cards[0].TextContent.Contains("Fallback text", StringComparison.Ordinal));
        Assert.IsTrue(cards[0].TextContent.Contains("1900-01-01", StringComparison.Ordinal));
        Assert.IsNull(cards[0].QuerySelector(".badge"));
        Assert.IsTrue(cards[1].TextContent.Contains(name, StringComparison.Ordinal));
        Assert.IsTrue(cards[1].TextContent.Contains(text + "\n<script>alert(1)</script>", StringComparison.Ordinal));
        Assert.IsNull(cards[1].QuerySelector("script"));
        Assert.IsTrue(cards[1].TextContent.Contains("2024-02-03", StringComparison.Ordinal));
        Assert.IsTrue(cards[1].QuerySelector(".badge")!.TextContent.Contains("example.org", StringComparison.Ordinal));
    }

    [TestMethod]
    [DataRow("DisplayPublished=true", ".alert.theme-success", "Tack för ditt inlägg!")]
    [DataRow("DisplayErrorPublish=true", ".alert.theme-danger", "Något gick fel")]
    public async Task Guestbook_FormDisplaysFeedback(string query, string selector, string expected)
    {
        using var factory = new ArvidsonFotoWebApplicationFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var response = await client.GetAsync($"/info/gastbok?culture=sv-SE&FormSubmitDate=2024-02-03&{query}");
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        var document = await HtmlHelpers.GetDocumentAsync(response);
        var alert = document.QuerySelector($"form[action='/info/posttogb'] {selector}.alert-dismissible");
        Assert.IsNotNull(alert);
        Assert.IsTrue(alert.TextContent.Contains(expected, StringComparison.Ordinal));
    }
}
