using System.Drawing;
using NUnit.Framework;
using Plugin.Maui.UITestHelpers.Appium;

namespace Plugin.Maui.UITestHelpers.Appium.Tests;

/// <summary>
/// Tests for the webview context selection and the coordinate conversion of the webview helper methods.
/// </summary>
public class WebViewContextHelperTests
{
    const string AppId = "com.mycompany.myapp";

    [Test]
    public void SelectWebviewContext_NoWebviewContexts_ReturnsNull()
    {
        Assert.That(WebViewContextHelper.SelectWebviewContext(new[] { "NATIVE_APP" }, AppId), Is.Null);
        Assert.That(WebViewContextHelper.SelectWebviewContext(null, AppId), Is.Null);
    }

    [Test]
    public void SelectWebviewContext_AppIdContext_IsPreferred()
    {
        var contexts = new[] { "NATIVE_APP", "WEBVIEW_chrome", $"WEBVIEW_{AppId}" };

        Assert.That(WebViewContextHelper.SelectWebviewContext(contexts, AppId), Is.EqualTo($"WEBVIEW_{AppId}"));
    }

    [TestCase(new[] { "NATIVE_APP", "WEBVIEW_23456", "WEBVIEW_12345" }, "WEBVIEW_23456")]
    [TestCase(new[] { "NATIVE_APP", "WEBVIEW_12345", "WEBVIEW_23456" }, "WEBVIEW_12345")]
    public void SelectWebviewContext_AndroidProcessIdContexts_KeepsListedOrder(string[] contexts, string expected)
    {
        // Android contexts named after the process ID aren't ordered by their number
        Assert.That(WebViewContextHelper.SelectWebviewContext(contexts, AppId), Is.EqualTo(expected));
    }

    [TestCase(new[] { "NATIVE_APP", "WEBVIEW_501.1", "WEBVIEW_501.2" }, "WEBVIEW_501.2")]
    [TestCase(new[] { "NATIVE_APP", "WEBVIEW_501.2", "WEBVIEW_501.1" }, "WEBVIEW_501.2")]
    [TestCase(new[] { "NATIVE_APP", "WEBVIEW_501.9", "WEBVIEW_501.10" }, "WEBVIEW_501.10")]
    public void SelectWebviewContext_IosPagesOfOneProcess_PrefersNewestPage(string[] contexts, string expected)
    {
        Assert.That(WebViewContextHelper.SelectWebviewContext(contexts, AppId), Is.EqualTo(expected));
    }

    [Test]
    public void SelectWebviewContext_IosPagesOfDifferentProcesses_KeepsListedOrderOfProcesses()
    {
        // page numbers of different processes aren't compared
        var contexts = new[] { "NATIVE_APP", "WEBVIEW_600.1", "WEBVIEW_501.2" };

        Assert.That(WebViewContextHelper.SelectWebviewContext(contexts, AppId), Is.EqualTo("WEBVIEW_600.1"));
    }

    [Test]
    public void OrderWebviewContexts_MixedContexts_ReturnsPreferredOrder()
    {
        var contexts = new[] { "NATIVE_APP", "WEBVIEW_600.1", "WEBVIEW_501.2", "WEBVIEW_600.3", "WEBVIEW_chrome", $"WEBVIEW_{AppId}" };

        var ordered = WebViewContextHelper.OrderWebviewContexts(contexts, AppId);

        Assert.That(ordered, Is.EqualTo(new[] { $"WEBVIEW_{AppId}", "WEBVIEW_600.3", "WEBVIEW_600.1", "WEBVIEW_501.2", "WEBVIEW_chrome" }));
    }

    [TestCase("WEBVIEW_501.2", true, "501", 2)]
    [TestCase("WEBVIEW_501.10", true, "501", 10)]
    [TestCase("WEBVIEW_12345", false, "", 0)]
    [TestCase("WEBVIEW_com.mycompany.myapp", false, "", 0)]
    [TestCase("NATIVE_APP", false, "", 0)]
    public void TryParseIosPageContext_ParsesProcessAndPage(string context, bool expectedResult, string expectedProcess, long expectedPage)
    {
        bool result = WebViewContextHelper.TryParseIosPageContext(context, out string process, out long page);

        Assert.That(result, Is.EqualTo(expectedResult));
        Assert.That(process, Is.EqualTo(expectedProcess));
        Assert.That(page, Is.EqualTo(expectedPage));
    }

    [Test]
    public void ToDeviceCoordinates_Android_ConvertsToDevicePixels()
    {
        const string json = """{"dpr":2.625,"scale":1,"offsetX":0,"offsetY":0,"items":[{"id":"plainButton","text":"Tap me","x":10,"y":110,"w":120,"h":40}]}""";

        var element = HelperExtensions.ToDeviceCoordinates(json, new Rectangle(0, 200, 1080, 1800), isIOS: false).Single();

        Assert.That(element.Id, Is.EqualTo("plainButton"));
        Assert.That(element.Text, Is.EqualTo("Tap me"));
        Assert.That(element.Rect, Is.EqualTo(new Rectangle(26, 489, 315, 105)));
    }

    [Test]
    public void ToDeviceCoordinates_IOSWithZoomAndOffset_ConvertsToPoints()
    {
        // zoomed in by 2, scrolled 5 CSS pixels to the right within the layout viewport
        const string json = """{"dpr":3,"scale":2,"offsetX":5,"offsetY":0,"items":[{"id":"","text":"x","x":15,"y":20,"w":50,"h":10}]}""";

        var element = HelperExtensions.ToDeviceCoordinates(json, new Rectangle(0, 100, 390, 700), isIOS: true).Single();

        Assert.That(element.Rect, Is.EqualTo(new Rectangle(20, 140, 100, 20)));
    }
}
