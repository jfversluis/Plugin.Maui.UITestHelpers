namespace Plugin.Maui.UITestHelpers.Sample;

public partial class MainPage : ContentPage
{
	int count = 0;

	public MainPage()
	{
		InitializeComponent();
	}

	private void OnCounterClicked(object? sender, EventArgs e)
	{
		count++;

		if (count == 1)
			CounterBtn.Text = $"Clicked {count} time";
		else
			CounterBtn.Text = $"Clicked {count} times";

		SemanticScreenReader.Announce(CounterBtn.Text);
	}

	private async void OnOpenWebViewClicked(object? sender, EventArgs e)
	{
		await Navigation.PushAsync(new WebViewPage());
	}

	private async void OnOpenScrollPageClicked(object? sender, EventArgs e)
	{
		await Navigation.PushAsync(new ScrollPage());
	}
}
