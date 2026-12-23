namespace Plugin.Maui.UITestHelpers.Appium
{
	/// <summary>
	/// Clears the data of a Windows app by deleting the content of its data folders, see
	/// <see cref="HelperExtensions.ClearAppData"/>.
	/// </summary>
	/// <remarks>
	/// The data of a packaged app is in folders below <c>%LOCALAPPDATA%\Packages\&lt;PackageFamilyName&gt;</c>,
	/// which are derived from the app's AppId (its app user model ID, <c>PackageFamilyName!App</c>). An unpackaged
	/// app needs the config property <see cref="AppDataFolderConfigProperty"/>, see
	/// <see cref="GetUnpackagedAppDataFolder"/>. The files are deleted directly, so this only works when the tests run
	/// on the same machine as the app.
	/// </remarks>
	public static class WindowsAppData
	{
		/// <summary>
		/// Name of the config property with the folder whose content is deleted to clear the data of an unpackaged
		/// Windows app, see <see cref="GetUnpackagedAppDataFolder"/>. Not needed for a packaged app.
		/// </summary>
		public const string AppDataFolderConfigProperty = "WindowsAppDataFolder";

		/// <summary>
		/// Folders below <c>%LOCALAPPDATA%\Packages\&lt;PackageFamilyName&gt;</c> with the data of a packaged app,
		/// e.g. .NET MAUI Preferences (Settings) and files (LocalState).
		/// </summary>
		static readonly string[] PackagedAppDataFolders =
		{
			"LocalState",
			"LocalCache",
			"Settings",
			"TempState",
			"RoamingState",
		};

		/// <summary>
		/// Returns the data folder of an unpackaged .NET MAUI Windows app, the same way .NET MAUI determines it:
		/// <c>%LOCALAPPDATA%\&lt;PublisherName&gt;\&lt;PackageName&gt;</c>, with the subfolders Data
		/// (FileSystem.AppDataDirectory), Cache (FileSystem.CacheDirectory) and Settings (Preferences, SecureStorage).
		/// Pass it as config property <see cref="AppDataFolderConfigProperty"/>.
		/// </summary>
		/// <param name="publisherName">The app's publisher name (AppInfo.PublisherName; the .NET MAUI build takes it
		/// from PublisherDisplayName in Package.appxmanifest).</param>
		/// <param name="packageName">The app's package name (AppInfo.PackageName; the .NET MAUI build takes it from the
		/// Identity Name in Package.appxmanifest).</param>
		/// <returns>The app's data folder.</returns>
		/// <exception cref="ArgumentException">Thrown when the package name is empty, since the folder wouldn't be
		/// specific to the app then.</exception>
		public static string GetUnpackagedAppDataFolder(string publisherName, string packageName)
		{
			if (string.IsNullOrWhiteSpace(packageName))
			{
				throw new ArgumentException("The package name must not be empty", nameof(packageName));
			}

			return Path.Combine(
				Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
				CleanPath(publisherName),
				CleanPath(packageName));
		}

		/// <summary>
		/// Clears the data of a Windows app by deleting the content of its data folders; errors deleting single files,
		/// e.g. ones still locked by a closing WebView2 process, are ignored. The app should be closed. This doesn't
		/// need an Appium session, so it can also be called before a session starts the app.
		/// </summary>
		/// <param name="appId">The app user model ID (<c>PackageFamilyName!App</c>) of a packaged app, or the .exe path
		/// of an unpackaged app.</param>
		/// <param name="appDataFolder">The folder whose content is deleted, or <c>null</c> for the data folders of a
		/// packaged app. Must be given for an unpackaged app, see <see cref="GetUnpackagedAppDataFolder"/>.</param>
		/// <exception cref="InvalidOperationException">Thrown for an unpackaged app without
		/// <paramref name="appDataFolder"/>.</exception>
		public static void Clear(string appId, string? appDataFolder = null)
		{
			foreach (string folder in GetAppDataFolders(
				appId, appDataFolder, Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)))
			{
				ClearFolder(folder);
			}
		}

		/// <summary>
		/// Returns the folders whose content is deleted to clear the data of a Windows app.
		/// </summary>
		/// <param name="appId">See <see cref="Clear"/>.</param>
		/// <param name="appDataFolder">See <see cref="Clear"/>.</param>
		/// <param name="localAppData">The local application data folder (<c>%LOCALAPPDATA%</c>).</param>
		/// <returns>The data folders.</returns>
		/// <exception cref="InvalidOperationException">Thrown for an unpackaged app without
		/// <paramref name="appDataFolder"/>.</exception>
		internal static IReadOnlyList<string> GetAppDataFolders(string appId, string? appDataFolder, string localAppData)
		{
			if (!string.IsNullOrEmpty(appDataFolder))
			{
				return new[] { appDataFolder };
			}

			int separatorIndex = appId.IndexOf('!');
			if (separatorIndex <= 0)
			{
				throw new InvalidOperationException(
					$"Can't clear the data of the unpackaged Windows app {appId}: set the config property {AppDataFolderConfigProperty} " +
					$"to its data folder, see {nameof(WindowsAppData)}.{nameof(GetUnpackagedAppDataFolder)}()");
			}

			string packageFolder = Path.Combine(localAppData, "Packages", appId.Substring(0, separatorIndex));

			return PackagedAppDataFolders.Select(folder => Path.Combine(packageFolder, folder)).ToArray();
		}

		/// <summary>
		/// Replaces characters that are invalid in file names, the same way .NET MAUI does.
		/// </summary>
		internal static string CleanPath(string path) =>
			string.Join("_", path.Split(Path.GetInvalidFileNameChars()));

		/// <summary>
		/// Deletes all files and subfolders of a folder, but not the folder itself; errors are ignored.
		/// </summary>
		static void ClearFolder(string folder)
		{
			if (!Directory.Exists(folder))
			{
				return;
			}

			foreach (string entry in Directory.EnumerateFileSystemEntries(folder))
			{
				try
				{
					if (Directory.Exists(entry))
					{
						Directory.Delete(entry, recursive: true);
					}
					else
					{
						File.Delete(entry);
					}
				}
				catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
				{
					// e.g. a file still locked by a closing process
				}
			}
		}
	}
}
