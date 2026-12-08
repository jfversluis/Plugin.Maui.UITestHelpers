using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.XPath;
using NUnit.Framework;
using Plugin.Maui.UITestHelpers.Appium;
using Plugin.Maui.UITestHelpers.Core;

namespace Plugin.Maui.UITestHelpers.Appium.Tests;

/// <summary>
/// Tests for the relational query modifiers <see cref="HelperExtensions.Child(IQuery, string?)"/>,
/// <see cref="HelperExtensions.Child(IQuery, int)"/>, <see cref="HelperExtensions.Parent"/> and
/// <see cref="HelperExtensions.Index"/>: the generated XPath is evaluated against page sources in the shape of the
/// Appium drivers' page sources, and compared with the original query.
/// </summary>
public class RelationalQueryTests
{
    // a HorizontalStackLayout with two check boxes and a layout with two labels, like the sample's main page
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

    // on Windows, layouts aren't part of the tree: the check boxes are direct children of the ScrollViewer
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

    // two panels with a group each, for searches within one panel
    const string PanelsPage = """
        <hierarchy>
          <panel name="panel1"><group name="group1"><item name="a1"/><item name="a2"/></group></panel>
          <panel name="panel2"><group name="group2"><item name="b1"/></group></panel>
        </hierarchy>
        """;

    // id() needs attributes declared as IDs (in .NET also with element declarations)
    const string IdPage = """
        <!DOCTYPE hierarchy [ <!ELEMENT hierarchy ANY> <!ELEMENT node ANY> <!ATTLIST node id ID #IMPLIED> ]>
        <hierarchy><node id="target" name="target"><node name="c1"/><node name="c2"/></node><node id="other" name="other"><node name="c3"/></node></hierarchy>
        """;

    // a path that starts with "/" anywhere in the expression, which the Mac2 driver can't evaluate
    static readonly Regex AbsolutePath = new(@"(^|[(\[|,]\s*)/");

    [TestCase(AndroidPage)]
    [TestCase(IOSPage)]
    [TestCase(WindowsPage)]
    [TestCase(MacPage)]
    public void Child_OfParent_ReturnsBothCheckBoxes(string page)
    {
        // the parent of CB1: the element with CB1 as a direct child
        var parent = AppiumQuery.ByXPath($"//*[*[{IdCondition("CB1")}]]");

        Assert.That(Evaluate(page, parent.Child()), Is.SupersetOf(new[] { "CB1", "CB2" }));
    }

    [TestCase(AndroidPage)]
    [TestCase(IOSPage)]
    [TestCase(WindowsPage)]
    [TestCase(MacPage)]
    public void Parent_Child_ReturnsBothCheckBoxes(string page)
    {
        var checkBox = AppiumQuery.ByXPath($"//*[{IdCondition("CB1")}]");

        Assert.That(Evaluate(page, checkBox.Parent().Child()), Is.SupersetOf(new[] { "CB1", "CB2" }));
    }

    static IEnumerable<TestCaseData> NonXPathQueries()
    {
        yield return new TestCaseData(AppiumQuery.ById("CB1")).SetName("{m}(ById)");
        yield return new TestCaseData(AppiumQuery.ByAccessibilityId("CB1")).SetName("{m}(ByAccessibilityId)");
        yield return new TestCaseData(AppiumQuery.ByName("CB1")).SetName("{m}(ByName)");
        yield return new TestCaseData(AppiumQuery.ByClass("Button")).SetName("{m}(ByClass)");
        yield return new TestCaseData(((IQuery)AppiumQuery.ByXPath("//panel")).ById("CB1")).SetName("{m}(XPath combined with ById)");
    }

    [TestCaseSource(nameof(NonXPathQueries))]
    public void NonXPathQuery_IsNotSupported(IQuery query)
    {
        // their meaning depends on the driver (e.g. ById matches the RuntimeId on Windows), which XPath can't reproduce
        Assert.Throws<NotSupportedException>(() => query.Child());
        Assert.Throws<NotSupportedException>(() => query.Parent());
        Assert.Throws<NotSupportedException>(() => query.Index(0));
    }

    [Test]
    public void Child_ElementType_ReturnsOnlyThatType()
    {
        var layouts = AppiumQuery.ByXPath("//android.view.ViewGroup");

        Assert.That(Evaluate(AndroidPage, layouts.Child("android.widget.TextView")), Is.EqualTo(new[] { "Total", "42" }));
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
        IQuery scrollView = AppiumQuery.ByXPath("//android.widget.ScrollView");
        var parentInScrollView = scrollView.ByXPath($".//*[*[{IdCondition("CB1")}]]");

        Assert.That(Evaluate(AndroidPage, parentInScrollView.Child()), Is.EqualTo(new[] { "CB1", "CB2" }));
    }

    [Test]
    public void Child_CombinedQuery_FirstPartIsTheParent_NeedsDescendantOrSelf()
    {
        // ".//*" only searches below the first part's elements, "./descendant-or-self::*" includes them
        IQuery scrollViewer = AppiumQuery.ByXPath("//*[@ClassName='ScrollViewer']");

        var belowOnly = scrollViewer.ByXPath($".//*[*[{IdCondition("CB1")}]]").Child();
        var includingSelf = scrollViewer.ByXPath($"./descendant-or-self::*[*[{IdCondition("CB1")}]]").Child();

        Assert.That(Evaluate(WindowsPage, belowOnly), Is.Empty);
        Assert.That(Evaluate(WindowsPage, includingSelf), Is.SupersetOf(new[] { "CB1", "CB2" }));
    }

    [Test]
    public void Child_CombinedQueryWithAbsoluteXPathPart_IsNotSupported()
    {
        IQuery scrollView = AppiumQuery.ByXPath("//android.widget.ScrollView");

        Assert.Throws<NotSupportedException>(() => scrollView.ByXPath("//android.widget.CheckBox").Child());
    }

    [Test]
    public void Child_UnionXPath_ReturnsChildrenOfAllOperands()
    {
        var parents = AppiumQuery.ByXPath($"//*[*[{IdCondition("CB1")}]] | //*[*[@text='Total']]");

        Assert.That(Evaluate(AndroidPage, parents.Child()), Is.EqualTo(new[] { "CB1", "CB2", "Total", "42" }));
    }

    [Test]
    public void RelativeQuery_WithinAnElement_StaysWithinThatElement()
    {
        // like FindElements(element, app): the original query and the modified one, both run within the first panel
        Assert.That(Evaluate(PanelsPage, AppiumQuery.ByXPath(".//group").Child(), within: "//panel[@name='panel1']"),
            Is.EqualTo(EvaluateXPath(PanelsPage, ".//group/*", within: "//panel[@name='panel1']")).And.EqualTo(new[] { "a1", "a2" }));
        Assert.That(Evaluate(PanelsPage, AppiumQuery.ByXPath("./group").Parent(), within: "//panel[@name='panel1']"),
            Is.EqualTo(new[] { "panel1" }));
        Assert.That(Evaluate(PanelsPage, AppiumQuery.ByXPath(".//item").Index(1), within: "//panel[@name='panel2']"),
            Is.Empty);
    }

    [Test]
    public void AbsoluteQuery_WithinAnElement_KeepsSearchingTheWholeTree()
    {
        // an absolute path searches the whole tree, also when run within an element; the modified query does too
        Assert.That(Evaluate(PanelsPage, AppiumQuery.ByXPath("//group").Child(), within: "//panel[@name='panel1']"),
            Is.EqualTo(EvaluateXPath(PanelsPage, "//group/*", within: "//panel[@name='panel1']")).And.EqualTo(new[] { "a1", "a2", "b1" }));
    }

    [Test]
    public void FunctionXPath_IsKeptValid()
    {
        var children = AppiumQuery.ByXPath("id('target')").Child();
        string xpath = GetXPath(children);

        Assert.That(() => XPathExpression.Compile(xpath), Throws.Nothing, xpath);
        Assert.That(Evaluate(IdPage, children),
            Is.EqualTo(EvaluateXPath(IdPage, "id('target')/*")).And.EqualTo(new[] { "c1", "c2" }));
        Assert.That(Evaluate(IdPage, AppiumQuery.ByXPath("id('target')").Index(0)), Is.EqualTo(new[] { "target" }));
    }

    [Test]
    public void RootXPath_IsKeptValid()
    {
        var children = AppiumQuery.ByXPath("/").Child();

        Assert.That(() => XPathExpression.Compile(GetXPath(children)), Throws.Nothing, GetXPath(children));
        Assert.That(Evaluate(PanelsPage, children), Is.EqualTo(new[] { "hierarchy" }));
    }

    [Test]
    public void GeneratedXPath_HasNoAbsolutePath()
    {
        var queries = new IQuery[]
        {
            AppiumQuery.ByXPath("//*[@identifier='CB1'] | //*[@identifier='CB2']").Child(),
            AppiumQuery.ByXPath("(//XCUIElementTypeCheckBox)[1]").Child(0),
            ((IQuery)AppiumQuery.ByXPath("//XCUIElementTypeGroup")).ByXPath(".//*").Child(),
            AppiumQuery.ByXPath("//*[@identifier='CB1'] | //*[@identifier='CB2']").Parent(),
            AppiumQuery.ByXPath("//*[@identifier='CB1'] | //*[@identifier='CB2']").Index(1),
        };

        foreach (var query in queries)
        {
            Assert.That(AbsolutePath.IsMatch(GetXPath(query)), Is.False, GetXPath(query));
        }

        // the Mac2 driver evaluates against the root element: the anchored query still finds the check boxes
        Assert.That(Evaluate(MacPage, queries[0]), Is.Empty, "check boxes have no children");
        Assert.That(Evaluate(MacPage, queries[3]), Has.Length.EqualTo(1), "the check boxes share one parent");
        Assert.That(Evaluate(MacPage, queries[4]), Is.EqualTo(new[] { "CB2" }));
    }

    [Test]
    public void Parent_SharedParent_IsReturnedOnce()
    {
        var parents = Evaluate(AndroidPage, AppiumQuery.ByXPath("//android.widget.CheckBox").Parent());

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
        var textViews = AppiumQuery.ByXPath("//android.widget.TextView");

        Assert.That(Evaluate(AndroidPage, textViews.Index(0)), Is.EqualTo(new[] { "Total" }));
        Assert.That(Evaluate(AndroidPage, textViews.Index(1)), Is.EqualTo(new[] { "42" }));
        Assert.That(Evaluate(AndroidPage, textViews.Index(2)), Is.Empty);
    }

    [Test]
    public void NegativeIndex_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => AppiumQuery.ByXPath("//x").Index(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => AppiumQuery.ByXPath("//x").Child(-1));
    }

    // the AutomationId of the element, in the attribute each platform uses for it
    static string IdCondition(string id) =>
        $"@resource-id='com.mycompany.myapp:id/{id}' or @name='{id}' or @AutomationId='{id}' or @identifier='{id}'";

    static string GetXPath(IQuery query)
    {
        Assert.That(((AppiumQuery)query).TryGetXPath(out string? xpath), Is.True);
        return xpath!;
    }

    static string[] Evaluate(string page, IQuery query, string? within = null) => EvaluateXPath(page, GetXPath(query), within);

    // evaluates an XPath like the drivers do: against the document, within an element (element-scoped search), or on
    // Mac (Mac2) against the root element without a document above it
    static string[] EvaluateXPath(string page, string xpath, string? within = null)
    {
        // DTD processing for the ID attributes that id() needs; nothing is resolved externally
        var document = new XmlDocument();
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Parse, XmlResolver = null };
        using (var reader = XmlReader.Create(new StringReader(page), settings))
        {
            document.Load(reader);
        }

        XmlNode context = document;

        if (page == MacPage)
        {
            context = document.RemoveChild(document.DocumentElement!)!;
        }
        else if (within is not null)
        {
            context = document.SelectSingleNode(within)!;
        }

        return context.SelectNodes(xpath)!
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
