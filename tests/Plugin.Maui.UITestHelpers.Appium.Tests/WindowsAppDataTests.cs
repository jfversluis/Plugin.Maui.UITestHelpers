using NUnit.Framework;
using Plugin.Maui.UITestHelpers.Appium;

namespace Plugin.Maui.UITestHelpers.Appium.Tests;

/// <summary>
/// Tests for <see cref="WindowsAppData"/>, which clears the data of a Windows app.
/// </summary>
public class WindowsAppDataTests
{
    const string LocalAppData = "localappdata";

    [Test]
    public void PackagedApp_ClearsTheStateFoldersOfItsPackage()
    {
        var folders = WindowsAppData.GetAppDataFolders("Contoso.App_8wekyb3d8bbwe!App", null, LocalAppData);

        string packageFolder = Path.Combine(LocalAppData, "Packages", "Contoso.App_8wekyb3d8bbwe");
        Assert.That(folders, Is.EqualTo(new[]
        {
            Path.Combine(packageFolder, "LocalState"),
            Path.Combine(packageFolder, "LocalCache"),
            Path.Combine(packageFolder, "Settings"),
            Path.Combine(packageFolder, "TempState"),
            Path.Combine(packageFolder, "RoamingState"),
        }));
    }

    [Test]
    public void ConfiguredFolder_IsUsed_ForPackagedAndUnpackagedApps()
    {
        string folder = Path.Combine("data", "MyApp");

        Assert.That(WindowsAppData.GetAppDataFolders(@"C:\Apps\MyApp.exe", folder, LocalAppData), Is.EqualTo(new[] { folder }));
        Assert.That(WindowsAppData.GetAppDataFolders("Contoso.App_8wekyb3d8bbwe!App", folder, LocalAppData), Is.EqualTo(new[] { folder }));
    }

    [Test]
    public void UnpackagedApp_WithoutConfiguredFolder_Throws()
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => WindowsAppData.GetAppDataFolders(@"C:\Apps\MyApp.exe", null, LocalAppData));

        Assert.That(exception!.Message, Does.Contain(WindowsAppData.AppDataFolderConfigProperty));
    }

    [Test]
    public void GetUnpackagedAppDataFolder_CombinesPublisherAndPackageName()
    {
        string folder = WindowsAppData.GetUnpackagedAppDataFolder("Contoso", "com.contoso.myapp");

        Assert.That(folder, Is.EqualTo(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Contoso", "com.contoso.myapp")));
    }

    [Test]
    public void GetUnpackagedAppDataFolder_ReplacesInvalidCharacters()
    {
        // '/' is invalid in file names on all platforms
        Assert.That(WindowsAppData.CleanPath("Contoso/Fabrikam"), Is.EqualTo("Contoso_Fabrikam"));
    }

    [Test]
    public void GetUnpackagedAppDataFolder_WithoutPackageName_Throws()
    {
        Assert.Throws<ArgumentException>(() => WindowsAppData.GetUnpackagedAppDataFolder("Contoso", " "));
    }

    [Test]
    public void Clear_DeletesTheContentButKeepsTheFolder()
    {
        string folder = Path.Combine(Path.GetTempPath(), "WindowsAppDataTests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(folder, "Settings", "Nested"));
        File.WriteAllText(Path.Combine(folder, "Settings", "Nested", "preferences.dat"), "value");
        File.WriteAllText(Path.Combine(folder, "file.txt"), "content");

        try
        {
            WindowsAppData.Clear(@"C:\Apps\MyApp.exe", folder);

            Assert.That(Directory.Exists(folder), Is.True);
            Assert.That(Directory.EnumerateFileSystemEntries(folder), Is.Empty);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Test]
    public void Clear_MissingFolder_DoesNothing()
    {
        string folder = Path.Combine(Path.GetTempPath(), "WindowsAppDataTests-missing-" + Guid.NewGuid().ToString("N"));

        Assert.DoesNotThrow(() => WindowsAppData.Clear(@"C:\Apps\MyApp.exe", folder));
    }
}
