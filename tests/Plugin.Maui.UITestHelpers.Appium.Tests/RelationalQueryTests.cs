using System.Text.RegularExpressions;
using System.Xml;
using NUnit.Framework;
using Plugin.Maui.UITestHelpers.Appium;
using Plugin.Maui.UITestHelpers.Core;

namespace Plugin.Maui.UITestHelpers.Appium.Tests;

/// <summary>
/// Tests for the relational query modifiers <see cref="HelperExtensions.Child(IQuery, string?)"/>,
/// <see cref="HelperExtensions.Child(IQuery, int)"/>, <see cref="HelperExtensions.Parent"/> and
/// <see cref="HelperExtensions.Index"/>: the generated XPath is evaluated against page sources in the shape of the
/// Appium drivers' page sources.
/// </summary>
public class RelationalQueryTests
{
    // a HorizontalStackLayout with two check boxes and a label, like the sample's main page
    const string AndroidPage = """
        <hierarchy><android.widget.ScrollView class="android.widget.ScrollView">
          <android.view.ViewGroup class="android.view.ViewGroup" resource-id="">
            <android.view.ViewGroup class="android.view.ViewGroup" resource-id="">
              <android.widget.CheckBox class="android.widget.CheckBox" resource-id="com.mycompany.myapp:id/CB1" text="" content-desc=""/>
              <android.widget.CheckBox class="android.widget.CheckBox" resource-id="com.mycompany.myapp:id/CB2" text="" content-desc=""/>
            </android.view.ViewGroup>
            <android.view.ViewGroup class="android.view.ViewGroup" resource-id="">
              <android.widget.TextView class="android.widget.TextView" resource-id="" text="Total" content-desc=""/>
              <android.widget.TextView class="android.widget.TextView" resource-id="" text="42" content-desc=""/>
            </android.view.ViewGroup>
          </android.view.ViewGroup>
        </android.widget.ScrollView></hierarchy>
        """;

    const string IOSPage = """
        <AppiumAUT><XCUIElementTypeOther type="XCUIElementTypeOther" name="">
          <XCUIElementTypeButton type="XCUIElementTypeButton" name="CB1" label="" value="1"/>
          <XCUIElementTypeButton type="XCUIElementTypeButton" name="CB2" label="" value="0"/>
        </XCUIElementTypeOther></AppiumAUT>
        """;

    const string WindowsPage = """
        <Window ClassName="Window" AutomationId="" Name="App">
          <Pane ClassName="ScrollViewer" AutomationId="" Name="">
            <CheckBox ClassName="CheckBox" AutomationId="CB1" Name=""/>
            <CheckBox ClassName="CheckBox" AutomationId="CB2" Name=""/>
            <Text ClassName="TextBlock" AutomationId="" Name="Total"/>
          </Pane>
        </Window>
        """;

    const string MacPage = """
        <XCUIElementTypeApplication identifier="" title="App"><XCUIElementTypeWindow identifier="">
          <XCUIElementTypeGroup identifier="">
            <XCUIElementTypeCheckBox identifier="CB1"/>
            <XCUIElementTypeCheckBox identifier="CB2"/>
          </XCUIElementTypeGroup>
        </XCUIElementTypeWindow></XCUIElementTypeApplication>
        """;

    // a path that starts with "/" anywhere in the expression, which the Mac2 driver can't evaluate
    static readonly Regex AbsolutePath = new(@"(^|[(\[|,]\s*)/");

    [TestCase(AndroidPage)]
    [TestCase(IOSPage)]
    [TestCase(WindowsPage)]
    [TestCase(MacPage)]
    public void Child_OfParent_ReturnsBothCheckBoxes(string page)
    {
        // the parent of CB1: the element with CB1 as a direct child, here found by the ID condition the query translates to
        var parent = AppiumQuery.ByXPath($"//*[*[{IdCondition("CB1")}]]");

        var children = Evaluate(page, parent.Child());

        Assert.That(children, Is.SupersetOf(new[] { "CB1", "CB2" }));
    }

    [TestCase(AndroidPage, "CB1")]
    [TestCase(IOSPage, "CB1")]
    [TestCase(WindowsPage, "CB1")]
    [TestCase(MacPage, "CB1")]
    public void ById_IsTranslatedForEachPlatform(string page, string id)
    {
        // the ID query on its own, as the base of Child(): it must find the element on every platform
        Assert.That(Evaluate(page, AppiumQuery.ById(id)), Is.EqualTo(new[] { id }));
    }

    [Test]
    public void Child_ElementType_ReturnsOnlyThatType()
    {
        var layouts = AppiumQuery.ByClass("android.view.ViewGroup");

        var textViews = Evaluate(AndroidPage, layouts.Child("android.widget.TextView"));

        Assert.That(textViews, Is.EqualTo(new[] { "Total", "42" }));
    }

    [Test]
    public void Child_Index_SingleParent_ReturnsChildAtIndex()
    {
        var parent = AppiumQuery.ByXPath("//*[*[@text='Total']]");

        Assert.That(Evaluate(AndroidPage, parent.Child(0)), Is.EqualTo(new[] { "Total" }));
        Assert.That(Evaluate(AndroidPage, parent.Child(1)), Is.EqualTo(new[] { "42" }));
        Assert.That(Evaluate(AndroidPage, parent.Child(2)), Is.Empty);
    }

    [Test]
    public void Child_Index_CountsTheChildrenOfAllMatchesTogether()
    {
        // both inner layouts match; their four children are counted together in document order
        var innerLayouts = AppiumQuery.ByXPath("//android.view.ViewGroup[not(android.view.ViewGroup)]");

        Assert.That(Evaluate(AndroidPage, innerLayouts.Child(2)), Is.EqualTo(new[] { "Total" }));
    }

    [Test]
    public void Child_CombinedQuery_SearchesWithinTheFirstPart()
    {
        // the parent of CB1 within the ScrollView
        IQuery scrollView = AppiumQuery.ByClass("android.widget.ScrollView");
        var parentInScrollView = scrollView.ByXPath($".//*[*[{IdCondition("CB1")}]]");

        Assert.That(Evaluate(AndroidPage, parentInScrollView.Child()), Is.EqualTo(new[] { "CB1", "CB2" }));
    }

    [Test]
    public void Child_CombinedQuery_FirstPartIsTheParent_NeedsDescendantOrSelf()
    {
        // On Windows, layouts aren't part of the tree, so the check boxes are direct children of the ScrollViewer.
        // ".//*" only searches below the first part's elements, "./descendant-or-self::*" includes them.
        IQuery scrollViewer = AppiumQuery.ByClass("ScrollViewer");

        var belowOnly = scrollViewer.ByXPath($".//*[*[{IdCondition("CB1")}]]").Child();
        var includingSelf = scrollViewer.ByXPath($"./descendant-or-self::*[*[{IdCondition("CB1")}]]").Child();

        Assert.That(Evaluate(WindowsPage, belowOnly), Is.Empty);
        Assert.That(Evaluate(WindowsPage, includingSelf), Is.SupersetOf(new[] { "CB1", "CB2" }));
        IQuery scrollView = AppiumQuery.ByClass("android.widget.ScrollView");
        var parentInScrollView = scrollView.ByXPath($"./descendant-or-self::*[*[{IdCondition("CB1")}]]");
        Assert.That(Evaluate(AndroidPage, parentInScrollView.Child()), Is.EqualTo(new[] { "CB1", "CB2" }));
    }

    [Test]
    public void Child_UnionXPath_ReturnsChildrenOfAllOperands()
    {
        var parents = AppiumQuery.ByXPath($"//*[*[{IdCondition("CB1")}]] | //*[*[@text='Total']]");

        Assert.That(Evaluate(AndroidPage, parents.Child()), Is.EqualTo(new[] { "CB1", "CB2", "Total", "42" }));
    }

    [Test]
    public void GeneratedXPath_HasNoAbsolutePath()
    {
        var queries = new IQuery[]
        {
            AppiumQuery.ByXPath("//*[@identifier='CB1'] | //*[@identifier='CB2']").Child(),
            AppiumQuery.ById("CB1").Child(0),
            ((IQuery)AppiumQuery.ByClass("XCUIElementTypeGroup")).ByXPath(".//*").Child(),
            AppiumQuery.ByXPath("//*[@identifier='CB1'] | //*[@identifier='CB2']").Parent(),
            AppiumQuery.ByXPath("//*[@identifier='CB1'] | //*[@identifier='CB2']").Index(1),
        };

        foreach (var query in queries)
        {
            Assert.That(AbsolutePath.IsMatch(GetXPath(query)), Is.False, GetXPath(query));
        }
    }

    [TestCase(AndroidPage)]
    [TestCase(IOSPage)]
    [TestCase(WindowsPage)]
    [TestCase(MacPage)]
    public void Parent_Child_ReturnsBothCheckBoxes(string page)
    {
        var children = Evaluate(page, AppiumQuery.ById("CB1").Parent().Child());

        Assert.That(children, Is.SupersetOf(new[] { "CB1", "CB2" }));
    }

    [Test]
    public void Parent_SharedParent_IsReturnedOnce()
    {
        var parents = Evaluate(AndroidPage, AppiumQuery.ByClass("android.widget.CheckBox").Parent());

        Assert.That(parents, Has.Length.EqualTo(1));
    }

    [Test]
    public void Parent_OfChildren_ReturnsTheMatchedElement()
    {
        var parent = AppiumQuery.ByXPath("//*[*[@text='Total']]");

        Assert.That(Evaluate(AndroidPage, parent.Child().Parent()), Is.EqualTo(Evaluate(AndroidPage, parent)));
    }

    [Test]
    public void Index_ReturnsElementAtIndexInDocumentOrder()
    {
        var textViews = AppiumQuery.ByClass("android.widget.TextView");

        Assert.That(Evaluate(AndroidPage, textViews.Index(0)), Is.EqualTo(new[] { "Total" }));
        Assert.That(Evaluate(AndroidPage, textViews.Index(1)), Is.EqualTo(new[] { "42" }));
        Assert.That(Evaluate(AndroidPage, textViews.Index(2)), Is.Empty);
    }

    [Test]
    public void Index_NegativeIndex_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => AppiumQuery.ById("CB1").Index(-1));
    }

    [Test]
    public void Child_CombinedQueryWithAbsoluteXPathPart_IsNotSupported()
    {
        IQuery scrollView = AppiumQuery.ByClass("android.widget.ScrollView");

        Assert.Throws<NotSupportedException>(() => scrollView.ByXPath("//android.widget.CheckBox").Child());
    }

    [Test]
    public void Child_NegativeIndex_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => AppiumQuery.ById("CB1").Child(-1));
    }

    // the condition AppiumQuery.ById() translates to, matching the AutomationId on all platforms
    static string IdCondition(string id) =>
        $"@resource-id='com.mycompany.myapp:id/{id}' or @name='{id}' or @AutomationId='{id}' or @identifier='{id}'";

    static string GetXPath(IQuery query)
    {
        Assert.That(((AppiumQuery)query).TryGetXPath(out string? xpath), Is.True);
        return xpath!;
    }

    // evaluates the query's XPath like the drivers do: against the document, or on Mac (Mac2) against the root element
    static string[] Evaluate(string page, IQuery query)
    {
        var document = new XmlDocument();
        document.LoadXml(page);
        XmlNode context = document;

        if (page == MacPage)
        {
            // Mac2 evaluates against the root element without a document above it
            context = document.RemoveChild(document.DocumentElement!)!;
        }

        return context.SelectNodes(GetXPath(query))!
            .Cast<XmlElement>()
            .Select(Describe)
            .ToArray();
    }

    static string Describe(XmlElement element)
    {
        foreach (var attribute in new[] { "resource-id", "AutomationId", "identifier", "name", "text", "Name" })
        {
            string value = element.GetAttribute(attribute);
            if (value.Length > 0)
            {
                return attribute == "resource-id" ? value.Split(":id/").Last() : value;
            }
        }

        return element.LocalName;
    }
}
