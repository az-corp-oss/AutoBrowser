using System.IO;
using AutoBrowser.Services;

namespace AutoBrowser.Tests.Services;

public class WindowsBrowserProviderTests
{
    [Fact]
    public void GetInstalledBrowsers_FindsPortableBrowserInKnownLocalAppDataFolder()
    {
        var root = Directory.CreateTempSubdirectory("browser-scan-");
        try
        {
            var folder = Directory.CreateDirectory(Path.Combine(root.FullName, "Waterfox"));
            var executable = Path.Combine(folder.FullName, "waterfox.exe");
            File.WriteAllText(executable, string.Empty);
            var provider = new WindowsBrowserProvider(root.FullName);

            var browsers = provider.GetInstalledBrowsers();

            Assert.Contains(browsers, b => b.ExecutablePath == executable && b.DisplayName == "Waterfox");
        }
        finally
        {
            root.Delete(true);
        }
    }
}
