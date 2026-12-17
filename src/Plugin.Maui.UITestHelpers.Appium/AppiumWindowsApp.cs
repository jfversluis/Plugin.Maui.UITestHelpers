using OpenQA.Selenium;
using OpenQA.Selenium.Appium;
using OpenQA.Selenium.Appium.Windows;
using Plugin.Maui.UITestHelpers.Core;

namespace Plugin.Maui.UITestHelpers.Appium
{
	/// <summary>
	/// A Windows app, automated with the Appium WinCore driver (appium-wincore-driver), which uses UI Automation
	/// directly instead of WinAppDriver, and offers the content of WebView2 controls as webview contexts.
	/// </summary>
	public class AppiumWindowsApp : AppiumApp, IWindowsApp
	{
		public AppiumWindowsApp(Uri remoteAddress, IConfig config)
			: base(new WincoreDriver(remoteAddress, GetOptions(config)), config)
		{
			_commandExecutor.AddCommandGroup(new AppiumWindowsContextMenuActions(this));
			_commandExecutor.AddCommandGroup(new AppiumWindowsThemeChangeAction());
		}

		public override ApplicationState AppState
		{
			get
			{
				try
				{
					_ = _driver.CurrentWindowHandle;
					return ApplicationState.Running;
				}
				catch (NoSuchWindowException)
				{
					return ApplicationState.NotRunning;
				}
			}
		}

#nullable disable
		public override IUIElement FindElement(string id)
		{
			return Query.ByAccessibilityId(id).FirstOrDefault();
		}
#nullable enable

		public override IReadOnlyCollection<IUIElement> FindElements(string id)
		{
			return Query.ByAccessibilityId(id);
		}

		/// <summary>
		/// Whether WebView2 debugging is enabled for the session, i.e. the WinCore capability <c>webviewEnabled</c>
		/// is set, which offers the pages of WebView2 controls as webview contexts.
		/// </summary>
		internal bool IsWebViewDebuggingEnabled
		{
			get
			{
				var capabilities = Driver.Capabilities;
				object? enabled = capabilities.GetCapability("webviewEnabled") ?? capabilities.GetCapability("appium:webviewEnabled");
				return enabled is true || (enabled is string text && bool.TryParse(text, out bool value) && value);
			}
		}

		/// <summary>
		/// Throws when WebView2 debugging isn't enabled, see <see cref="IsWebViewDebuggingEnabled"/>, instead of
		/// waiting in vain for webview contexts.
		/// </summary>
		/// <param name="action">What needs WebView2 debugging, for the exception message.</param>
		/// <exception cref="InvalidOperationException">Thrown when WebView2 debugging isn't enabled.</exception>
		internal void EnsureWebViewDebuggingEnabled(string action)
		{
			if (!IsWebViewDebuggingEnabled)
			{
				throw new InvalidOperationException(
					$"{action} needs WebView2 debugging, which is opt-in on Windows: set the WinCore capability webviewEnabled, " +
					"e.g. config.SetProperty(\"AdditionalCapabilities\", new Dictionary<string, object> { [\"webviewEnabled\"] = true })");
			}
		}

		private static AppiumOptions GetOptions(IConfig config)
		{
			config.SetProperty("PlatformName", "Windows");
			config.SetProperty("AutomationName", "Wincore");
			config.SetProperty("DeviceName", "WindowsPC");

			var options = new AppiumOptions();
			SetGeneralAppiumOptions(config, options);

			// WebView2 debugging (the WinCore capability webviewEnabled) is opt-in through the AdditionalCapabilities
			// config property: when it's on, WinCore replaces the WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS of the app it
			// launches, so the app would lose the browser arguments it normally starts with
			SetAdditionalAppiumOptions(config, options);
			return options;
		}
	}
}
