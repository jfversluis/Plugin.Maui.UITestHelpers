namespace Plugin.Maui.UITestHelpers.Sample;

public partial class App : Application
{
	public App()
	{
		InitializeComponent();
	}
	protected override Window CreateWindow(IActivationState? activationState)
	{
		// The Appium WinCore driver only finds app windows that have a title
		return new Window(new AppShell()) { Title = "UITestHelpers Sample" };
	}
}
