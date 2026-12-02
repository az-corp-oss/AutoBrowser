using System.IO;
using Microsoft.Win32;
using AutoBrowser.Models;
using Serilog;

namespace AutoBrowser.Services;

public class WindowsBrowserProvider : IBrowserProvider
{
    private readonly string _localAppData;
    private IReadOnlyList<BrowserDefinition>? _cache;

    public WindowsBrowserProvider()
        : this(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData))
    {
    }

    internal WindowsBrowserProvider(string localAppData)
    {
        _localAppData = localAppData;
    }

    public IReadOnlyList<BrowserDefinition> GetInstalledBrowsers()
    {
        return _cache ??= ScanForBrowsers();
    }

    private List<BrowserDefinition> ScanForBrowsers()
    {
        var browsers = new List<BrowserDefinition>();
        var selfPath = Environment.ProcessPath ?? "";
        var selfFileName = Path.GetFileName(selfPath);
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        var localAppData = _localAppData;

        void TryAdd(string name, string displayName, string path, string args = "{url}")
        {
            if (!string.IsNullOrEmpty(path) && File.Exists(path) &&
                !Path.GetFileName(path).Equals(selfFileName, StringComparison.OrdinalIgnoreCase) &&
                browsers.All(b => !b.ExecutablePath.Equals(path, StringComparison.OrdinalIgnoreCase)))
            {
                browsers.Add(new BrowserDefinition
                {
                    Name = name,
                    DisplayName = displayName,
                    ExecutablePath = path,
                    ArgumentsTemplate = args
                });
            }
        }

        TryAdd("edge", "Microsoft Edge", Path.Combine(programFiles, "Microsoft", "Edge", "Application", "msedge.exe"));
        TryAdd("edge_x86", "Microsoft Edge", Path.Combine(programFilesX86 ?? "", "Microsoft", "Edge", "Application", "msedge.exe"));
        TryAdd("edge_user", "Microsoft Edge", Path.Combine(localAppData, "Microsoft", "Edge", "Application", "msedge.exe"));
        TryAdd("chrome", "Google Chrome", Path.Combine(programFiles, "Google", "Chrome", "Application", "chrome.exe"));
        TryAdd("chrome_x86", "Google Chrome", Path.Combine(programFilesX86 ?? "", "Google", "Chrome", "Application", "chrome.exe"));
        TryAdd("chrome_user", "Google Chrome", Path.Combine(localAppData, "Google", "Chrome", "Application", "chrome.exe"));
        TryAdd("chrome_beta", "Google Chrome Beta", Path.Combine(localAppData, "Google", "Chrome Beta", "Application", "chrome.exe"));
        TryAdd("chrome_dev", "Google Chrome Dev", Path.Combine(localAppData, "Google", "Chrome Dev", "Application", "chrome.exe"));
        TryAdd("chrome_canary", "Google Chrome Canary", Path.Combine(localAppData, "Google", "Chrome SxS", "Application", "chrome.exe"));
        TryAdd("firefox", "Mozilla Firefox", Path.Combine(programFiles, "Mozilla Firefox", "firefox.exe"));
        TryAdd("firefox_x86", "Mozilla Firefox", Path.Combine(programFilesX86 ?? "", "Mozilla Firefox", "firefox.exe"));
        TryAdd("firefox_dev", "Firefox Developer Edition", Path.Combine(localAppData, "Firefox Developer Edition", "firefox.exe"));
        TryAdd("firefox_nightly", "Firefox Nightly", Path.Combine(localAppData, "Firefox Nightly", "firefox.exe"));
        TryAdd("opera", "Opera", Path.Combine(programFiles, "Opera", "launcher.exe"));
        TryAdd("opera_x86", "Opera", Path.Combine(programFilesX86 ?? "", "Opera", "launcher.exe"));
        TryAdd("opera_gx", "Opera GX", Path.Combine(localAppData, "Programs", "Opera GX", "launcher.exe"));
        TryAdd("brave", "Brave", Path.Combine(programFiles, "BraveSoftware", "Brave-Browser", "Application", "brave.exe"));
        TryAdd("brave_x86", "Brave", Path.Combine(programFilesX86 ?? "", "BraveSoftware", "Brave-Browser", "Application", "brave.exe"));
        TryAdd("brave_user", "Brave", Path.Combine(localAppData, "BraveSoftware", "Brave-Browser", "Application", "brave.exe"));
        TryAdd("brave_beta", "Brave Beta", Path.Combine(localAppData, "BraveSoftware", "Brave-Browser-Beta", "Application", "brave.exe"));
        TryAdd("brave_nightly", "Brave Nightly", Path.Combine(localAppData, "BraveSoftware", "Brave-Browser-Nightly", "Application", "brave.exe"));
        TryAdd("vivaldi", "Vivaldi", Path.Combine(programFiles, "Vivaldi", "Application", "vivaldi.exe"));

        TryAdd("firefox_portable", "Mozilla Firefox", Path.Combine(localAppData, "Mozilla Firefox", "firefox.exe"));
        TryAdd("waterfox", "Waterfox", Path.Combine(localAppData, "Waterfox", "waterfox.exe"));
        TryAdd("librewolf", "LibreWolf", Path.Combine(localAppData, "LibreWolf", "librewolf.exe"));
        TryAdd("palemoon", "Pale Moon", Path.Combine(localAppData, "Pale Moon", "palemoon.exe"));
        TryAdd("tor", "Tor Browser", Path.Combine(localAppData, "Tor Browser", "tor.exe"));
        TryAdd("iridium", "Iridium", Path.Combine(localAppData, "Iridium", "iridium.exe"));
        TryAdd("epic", "Epic", Path.Combine(localAppData, "Epic", "epic.exe"));

        ScanAppPathsRegistry(browsers, RegistryView.Registry64);
        ScanAppPathsRegistry(browsers, RegistryView.Registry32);
        ScanAppPathsRegistryCurrentUser(browsers);
        ScanUrlAssociationsRegistry(browsers);
        ScanRegisteredApplications(browsers, RegistryHive.LocalMachine);
        ScanRegisteredApplications(browsers, RegistryHive.CurrentUser);

        return browsers;
    }

    private static void ScanAppPathsRegistry(List<BrowserDefinition> browsers, RegistryView view)
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
            using var appPaths = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths");
            if (appPaths == null) return;

            ScanAppPathsSubKey(appPaths, browsers);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to scan App Paths registry (view: {View})", view);
        }
    }

    private static void ScanAppPathsRegistryCurrentUser(List<BrowserDefinition> browsers)
    {
        try
        {
            using var appPaths = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths");
            if (appPaths == null) return;

            ScanAppPathsSubKey(appPaths, browsers);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to scan App Paths registry for current user");
        }
    }

    private static void ScanAppPathsSubKey(RegistryKey appPaths, List<BrowserDefinition> browsers)
    {
        foreach (var subKeyName in appPaths.GetSubKeyNames())
        {
            try
            {
                using var subKey = appPaths.OpenSubKey(subKeyName);
                var path = subKey?.GetValue("") as string;
                if (string.IsNullOrEmpty(path)) continue;

                var exePath = BrowserDefinition.ParseExePath(path);
                if (string.IsNullOrEmpty(exePath) || !File.Exists(exePath)) continue;
                if (browsers.Any(b => b.ExecutablePath.Equals(exePath, StringComparison.OrdinalIgnoreCase)))
                    continue;

                var name = Path.GetFileNameWithoutExtension(subKeyName);
                var known = BrowserDefinition.ResolveDisplayName(name);
                if (known == null) continue;

                browsers.Add(new BrowserDefinition
                {
                    Name = name,
                    DisplayName = known,
                    ExecutablePath = exePath,
                    ArgumentsTemplate = "{url}"
                });
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Failed to read App Paths subkey: {SubKeyName}", subKeyName);
            }
        }
    }

    private static void ScanUrlAssociationsRegistry(List<BrowserDefinition> browsers)
    {
        try
        {
            var userChoicePath = @"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\http\UserChoice";
            using var userChoice = Registry.CurrentUser.OpenSubKey(userChoicePath);
            var progId = userChoice?.GetValue("Progid") as string;
            if (string.IsNullOrEmpty(progId)) return;

            using var commandKey = Registry.ClassesRoot.OpenSubKey($@"{progId}\shell\open\command");
            var cmd = commandKey?.GetValue("") as string;
            if (string.IsNullOrEmpty(cmd)) return;

            var path = BrowserDefinition.ParseExePath(cmd);
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
            if (Path.GetFileName(path).Equals(Path.GetFileName(Environment.ProcessPath ?? ""), StringComparison.OrdinalIgnoreCase)) return;

            if (browsers.All(b => !b.ExecutablePath.Equals(path, StringComparison.OrdinalIgnoreCase)))
            {
                browsers.Insert(0, new BrowserDefinition
                {
                    Name = "default",
                    DisplayName = "System Default Browser",
                    ExecutablePath = path,
                    ArgumentsTemplate = "{url}"
                });
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to scan URL associations registry");
        }
    }

    private static void ScanRegisteredApplications(List<BrowserDefinition> browsers, RegistryHive hive)
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using var registeredApps = baseKey.OpenSubKey(@"SOFTWARE\RegisteredApplications");
            if (registeredApps == null) return;

            foreach (var appName in registeredApps.GetValueNames())
            {
                try
                {
                    var appPath = registeredApps.GetValue(appName) as string;
                    if (string.IsNullOrEmpty(appPath)) continue;

                    using var appKey = baseKey.OpenSubKey(appPath);
                    var capabilitiesUrl = appKey?.OpenSubKey("URLAssociations")?.GetValue("http") as string
                                           ?? appKey?.OpenSubKey("URLAssociations")?.GetValue("https") as string;
                    if (string.IsNullOrEmpty(capabilitiesUrl)) continue;

                    using var commandKey = Registry.ClassesRoot.OpenSubKey($@"{capabilitiesUrl}\shell\open\command");
                    var cmd = commandKey?.GetValue("") as string;
                    if (string.IsNullOrEmpty(cmd)) continue;

                    var exePath = BrowserDefinition.ParseExePath(cmd);
                    if (string.IsNullOrEmpty(exePath) || !File.Exists(exePath)) continue;
                    if (Path.GetFileName(exePath).Equals(Path.GetFileName(Environment.ProcessPath ?? ""), StringComparison.OrdinalIgnoreCase)) continue;
                    if (browsers.Any(b => b.ExecutablePath.Equals(exePath, StringComparison.OrdinalIgnoreCase)))
                        continue;

                    browsers.Add(new BrowserDefinition
                    {
                        Name = appName,
                        DisplayName = appName,
                        ExecutablePath = exePath,
                        ArgumentsTemplate = "{url}"
                    });
                }
                catch (Exception ex)
                {
                    Log.Warning(ex, "Failed to read registered application: {AppName}", appName);
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to scan registered applications (hive: {Hive})", hive);
        }
    }
}
