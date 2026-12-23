using FlowBlox.WebServer.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace FlowBlox.WebServer.Tests;

[TestClass]
public sealed class OutputMarkdownTests
{
    [TestMethod]
    public async Task OutputStartsAsTextAndMarkdownRendersWithoutFetchingImages()
    {
        const string markdown = """
            ## Result

            | Field | Value |
            | --- | --- |
            | **Status** | Ready |

            [Guide](https://example.com/guide)
            [Local file](file:///sample.txt)
            <file:///sample.txt>
            ![Image caption](https://example.com/preview.png)

            <section>Literal HTML</section>
            """;

        await using var services = new ServiceCollection().AddLogging().AddLocalization().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var field = await renderer.RenderComponentAsync<OutputFieldContent>(ParameterView.FromDictionary(
                new Dictionary<string, object?> { ["Label"] = "Answer", ["Text"] = markdown }));
            var raw = field.ToHtmlString();
            StringAssert.Contains(raw, "<textarea");
            StringAssert.Contains(raw, "## Result");
            Assert.IsFalse(raw.Contains("<h2>", StringComparison.Ordinal));

            var preview = await renderer.RenderComponentAsync<MarkdownContent>(ParameterView.FromDictionary(
                new Dictionary<string, object?> { ["Text"] = markdown }));
            var html = preview.ToHtmlString();
            StringAssert.Contains(html, "<h2>Result</h2>");
            StringAssert.Contains(html, "<table>");
            StringAssert.Contains(html, "<strong>Status</strong>");
            StringAssert.Contains(html, "href=\"https://example.com/guide\"");
            StringAssert.Contains(html, "Image caption");
            StringAssert.Contains(html, "&lt;section&gt;");
            Assert.IsFalse(html.Contains("<img", StringComparison.Ordinal));
            Assert.IsFalse(html.Contains("href=\"file:", StringComparison.Ordinal));
        });
    }
}
