namespace Plugin.Maui.UITestHelpers.Sample;

/// <summary>
/// A page with content that is taller than the window, for testing scrolling.
/// </summary>
public class ScrollPage : ContentPage
{
	public ScrollPage()
	{
		Title = "Scroll sample";
		Content = new ScrollView
		{
			AutomationId = "SampleScrollView",
			Content = new VerticalStackLayout
			{
				Padding = new Thickness(30, 0),
				Children =
				{
					new Label { AutomationId = "ScrollTopLabel", Text = "Top of the scroll view" },
					new BoxView { HeightRequest = 3000 },
					new Label { AutomationId = "ScrollBottomLabel", Text = "Bottom of the scroll view" },
				},
			},
		};
	}
}
