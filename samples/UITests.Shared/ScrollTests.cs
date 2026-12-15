using NUnit.Framework;
using Plugin.Maui.UITestHelpers.Appium;
using Plugin.Maui.UITestHelpers.Core;

namespace UITests.Shared;

public class ScrollTests : BaseTest
{
	public ScrollTests(TestDevice testDevice) : base(testDevice)
	{
	}

	[Test]
	public void ScrollDown_MovesTheContent()
	{
		// Arrange: the scroll page is opened with a toolbar button, which is visible on all platforms
		App.WaitForElement("OpenScrollPageBtn");
		App.Tap("OpenScrollPageBtn");

		try
		{
			int topBefore = App.WaitForElement("ScrollTopLabel").GetRect().Y;

			// Act
			App.ScrollDown("SampleScrollView");

			// Assert: the label at the top moved up, or out of the element tree, which some drivers
			// only report the visible elements of
			var topAfter = App.FindElements("ScrollTopLabel").FirstOrDefault();
			Assert.That(
				topAfter is null || topAfter.GetRect().Y < topBefore,
				Is.True,
				$"the scroll view must have scrolled down; the top label was at Y={topBefore}, now at {topAfter?.GetRect().Y}");
		}
		finally
		{
			// back to the main page for the following tests; Back() doesn't throw, so it doesn't hide an
			// exception of the test
			App.Back();
		}

		App.WaitForElement("MainPage");
	}
}
