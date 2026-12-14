using System.Diagnostics;
using System.Runtime.CompilerServices;
using OpenQA.Selenium;
using OpenQA.Selenium.Appium.Service;
using Plugin.Maui.UITestHelpers.Core;

namespace Plugin.Maui.UITestHelpers.Appium
{
	public class AppiumServerContext : IServerContext
	{
		const int Port = 4723;
		readonly int _serverStartWaitDelay = 1000;
		readonly List<AppiumUIClientContext> _contexts = new(); // Since tests don't know when they are done, we need to keep track of all the contexts we create so we can dispose them
		readonly TimeSpan _maxServerWaitTime = TimeSpan.FromSeconds(15);
		readonly TimeSpan _maxServerShutdownTime = TimeSpan.FromSeconds(15);
		readonly object _serverLock = new object();
		AppiumLocalService? _server;

		public IUIClientContext CreateUIClientContext(IConfig config)
		{
			lock (_serverLock)
			{
				if (_server == null || !_server.IsRunning)
				{
					Debug.WriteLine($">>>>> Server was not running when calling {nameof(CreateUIClientContext)}, starting it ourselves...");
					CreateAndStartServer();
				}
			}

			int retries = 0;
			int maxRetries = 10;

			if (Environment.GetEnvironmentVariable("CI")?.ToLower().Equals("true") ?? false)
			{
				// Things can take long with CI
				maxRetries = 100;
			}

			var testDevice = config.GetProperty<TestDevice>("TestDevice");
			var driverUri = new Uri($"http://localhost:{Port}/wd/hub");

			while (true)
			{
				try
				{
					// TODO: Create these IApp instances should not be hardcoded types
					IApp app = testDevice switch
					{
						TestDevice.Mac => new AppiumCatalystApp(driverUri, config),
						TestDevice.Windows => new AppiumWindowsApp(driverUri, config),
						TestDevice.Android => AppiumAndroidApp.CreateAndroidApp(driverUri, config),
						TestDevice.iOS => new AppiumIOSApp(driverUri, config),
						_ => throw new InvalidOperationException("Unknown test device"),
					};

					var newContext = new AppiumUIClientContext(app, config);
					_contexts.Add(newContext);
					return newContext;
				}
				catch (WebDriverException)
				{
					// Default command timeout is 60 seconds when executing the NewSessionCommand
					if (retries++ < maxRetries)
					{
						Debug.WriteLine($">>>>> Retrying to create the driver, attempt #{retries}");
					}
					else
					{
						throw;
					}
				}
			}
		}

		public void CreateAndStartServer(int port = Port)
		{
			lock (_serverLock)
			{
				StopServer(_server);
				_server = null;

				var arguments = new OpenQA.Selenium.Appium.Service.Options.OptionCollector();
				arguments.AddArguments(new KeyValuePair<string, string>("--base-path", "/wd/hub"));
				arguments.AddArguments(new KeyValuePair<string, string>("--log-level", "debug"));

				var logFile = Environment.GetEnvironmentVariable("APPIUM_LOG_FILE") ?? "appium.log";

				var service = new AppiumServiceBuilder()
					.WithArguments(arguments)
					.UsingPort(port)
					.WithLogFile(new FileInfo(logFile))
					.Build();

				service.OutputDataReceived += (s, e) => Debug.WriteLine($"Appium {e.Data}");
				service.Start();
				_server = service;

				DateTime start = DateTime.Now;

				while (!_server.IsRunning)
				{
					long elapsed = DateTime.Now.Subtract(start).Ticks;
					if (elapsed >= _maxServerWaitTime.Ticks)
					{
						Debug.WriteLine($">>>>> {elapsed} ticks elapsed, timeout value is {_maxServerWaitTime.Ticks}");

						throw new TimeoutException($"Timed out waiting for Appium server to start after waiting for {_maxServerWaitTime.Seconds}s");
					}

					Task.Delay(_serverStartWaitDelay).Wait();
				}
			}
		}

		public void Dispose()
		{
			foreach (var context in _contexts)
			{
				context.Dispose();
			}

			_contexts.Clear();

			lock (_serverLock)
			{
				StopServer(_server);
				_server = null;
			}
		}

		// On non-Windows platforms AppiumLocalService.Dispose() hard-kills (SIGKILL) the Appium Node.js process.
		// That skips Appium's shutdown logic, so processes started by drivers are orphaned. For example the
		// Mac2 driver keeps its WebDriverAgentMac host (xcodebuild) running between sessions and only stops it
		// when the Appium server exits gracefully, which leaves macOS in the "Automation Running" state.
		// Ask the server to shut down with SIGTERM first and only fall back to the hard kill if needed.
		// This can be removed once the Appium .NET client shuts down gracefully on non-Windows platforms itself,
		// see https://github.com/appium/dotnet-client/issues/625 (only fixed for Windows so far).
		void StopServer(AppiumLocalService? server)
		{
			if (server is null)
			{
				return;
			}

			try
			{
				if (!OperatingSystem.IsWindows() && GetServerProcess(server) is { HasExited: false } process)
				{
					using var kill = Process.Start(new ProcessStartInfo("/bin/kill")
					{
						ArgumentList = { "-TERM", process.Id.ToString() },
						UseShellExecute = false,
						CreateNoWindow = true,
					});
					kill?.WaitForExit(TimeSpan.FromSeconds(5));

					if (!process.WaitForExit(_maxServerShutdownTime))
					{
						Debug.WriteLine($">>>>> Appium server did not exit within {_maxServerShutdownTime.TotalSeconds}s after SIGTERM, killing it");
					}
				}
			}
			catch (Exception ex)
			{
				Debug.WriteLine($">>>>> Graceful Appium server shutdown failed, killing it: {ex.Message}");
			}
			finally
			{
				server.Dispose();
			}
		}

		// AppiumLocalService does not expose the Appium server process it starts
		[UnsafeAccessor(UnsafeAccessorKind.Field, Name = "Service")]
		static extern ref Process? GetServerProcess(AppiumLocalService server);
	}
}
