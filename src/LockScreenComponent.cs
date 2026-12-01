// MIT License. Native setup for the separately licensed optional companion.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Security.Principal;
using System.ServiceProcess;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace MacintoshWallpaper
{
    internal sealed class LockScreenSetupState
    {
        internal bool Ready, CanInstall, CanRemove;
        internal string Description;
    }

    internal interface ILockScreenSetupService
    {
        LockScreenSetupState Inspect();
        Task<string> PrepareHostAsync(IProgress<int> progress, CancellationToken cancellation);
        Task ConfigureAsync(bool remove, string installerPath);
    }

    internal sealed class LockScreenComponent : ILockScreenSetupService
    {
        internal const string ModId = "macintosh-wallpaper-lockscreen";
        private const string EngineVersion = "1.7.3";
        private const string ModKey = @"SOFTWARE\Windhawk\Engine\Mods\macintosh-wallpaper-lockscreen";
        private const string GlobalKey = @"SOFTWARE\Windhawk\Engine\Settings";
        private const string InstallerUrl = "https://github.com/ramensoftware/windhawk/releases/download/v1.7.3/windhawk_setup_offline.exe";
        private const string InstallerHash = "4d93016570f982326eebdfc9068e924ff21f6448534ea32672bb4c1d52a8193b";
        private readonly string _baseDirectory = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        private readonly string _executable = Assembly.GetExecutingAssembly().Location;
        private static readonly string[] RuntimeSources = { "libc++.dll", "libunwind.dll", "windhawk-mod-shim.dll" };
        private static readonly string[] RuntimeTargets = { "libc++.whl", "libunwind.whl", "windhawk-mod-shim.dll" };

        private sealed class Host
        {
            internal string Exe, Engine, Compiler, Data;
            internal string ModDirectory { get { return Path.Combine(Data, @"Engine\Mods\64"); } }
        }

        private static string ReadString(RegistryKey key, string name)
        {
            return key == null ? "" : Convert.ToString(key.GetValue(name, ""));
        }
        private static bool Flag(RegistryKey key, string name)
        {
            return key != null && Convert.ToInt32(key.GetValue(name, 0)) != 0;
        }
        private static string Resolve(string root, string value)
        {
            value = Environment.ExpandEnvironmentVariables(value);
            return Path.GetFullPath(Path.IsPathRooted(value) ? value : Path.Combine(root, value));
        }
        private static Host FindHost(bool requireSupportedVersion = true)
        {
            using (var service = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\Windhawk"))
            {
                string image = Environment.ExpandEnvironmentVariables(ReadString(service, "ImagePath")).Trim();
                if (image.Length == 0) return null;
                string exe;
                if (image[0] == '"')
                {
                    int end = image.IndexOf('"', 1);
                    if (end < 0) throw new InvalidDataException("Windhawk 服务路径无效。");
                    exe = image.Substring(1, end - 1);
                }
                else
                {
                    int end = image.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
                    if (end < 0) throw new InvalidDataException("Windhawk 服务路径无效。");
                    exe = image.Substring(0, end + 4);
                }
                if (!File.Exists(exe)) throw new FileNotFoundException("Windhawk 安装文件不完整。", exe);
                string root = Path.GetDirectoryName(exe), section = "";
                var storage = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (string line in File.ReadAllLines(Path.Combine(root, "windhawk.ini")))
                {
                    string text = line.Trim();
                    if (text.StartsWith("[") && text.EndsWith("]")) { section = text.Substring(1, text.Length - 2); continue; }
                    int separator = text.IndexOf('=');
                    if (section == "Storage" && separator > 0) storage[text.Substring(0, separator).Trim()] = text.Substring(separator + 1).Trim();
                }
                if (!storage.ContainsKey("Portable") || storage["Portable"] != "0" ||
                    !storage.ContainsKey("RegistryKey") || storage["RegistryKey"] != @"HKLM\SOFTWARE\Windhawk")
                    throw new InvalidOperationException("当前 Windhawk 安装模式不支持锁屏组件。需要正式安装版。");
                string engine = Resolve(root, storage["EnginePath"]);
                if (requireSupportedVersion && Path.GetFileName(engine) != EngineVersion)
                    throw new InvalidOperationException("检测到其他版本的 Windhawk；当前锁屏组件支持 1.7.3，程序不会自动降级已有安装。");
                return new Host { Exe = exe, Engine = engine, Compiler = Resolve(root, storage["CompilerPath"]), Data = Resolve(root, storage["AppDataPath"]) };
            }
        }

        private static string HashFile(string file)
        {
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(file))
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
        private Dictionary<string, string> Manifest()
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Macintosh.LockScreenManifest"))
            {
                if (stream == null) throw new InvalidOperationException("这个构建仅包含桌面功能，未附带锁屏组件。请使用完整发行包。");
                using (var reader = new StreamReader(stream))
                {
                    var values = new Dictionary<string, string>();
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        int separator = line.IndexOf('=');
                        if (separator > 0) values[line.Substring(0, separator)] = line.Substring(separator + 1);
                    }
                    return values;
                }
            }
        }
        private string PayloadDirectory()
        {
            foreach (string relative in new[] { @"components\lockscreen", @"extras\windhawk-lockscreen" })
            {
                string directory = Path.Combine(_baseDirectory, relative);
                if (File.Exists(Path.Combine(directory, ModId + ".dll"))) return directory;
            }
            throw new InvalidOperationException("锁屏组件文件缺失。请完整解压软件发行包。");
        }
        private Dictionary<string, string> VerifyPayload()
        {
            var hashes = Manifest();
            string directory = PayloadDirectory();
            foreach (string extension in new[] { ".dll", ".wh.cpp" })
            {
                string filename = ModId + extension;
                if (!hashes.ContainsKey(filename) || !File.Exists(Path.Combine(directory, filename)) ||
                    !string.Equals(HashFile(Path.Combine(directory, filename)), hashes[filename], StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("锁屏组件校验失败，请重新下载完整发行包。");
            }
            return hashes;
        }
        private static bool HostRuntimesAvailable(Host host)
        {
            for (int i = 0; i < RuntimeSources.Length; i++)
                if (!File.Exists(Path.Combine(host.ModDirectory, RuntimeTargets[i])) &&
                    !File.Exists(Path.Combine(host.Compiler, @"x86_64-w64-mingw32\bin\" + RuntimeSources[i]))) return false;
            return true;
        }
        private static bool ServiceRunning()
        {
            using (var controller = new ServiceController("Windhawk")) return controller.Status == ServiceControllerStatus.Running;
        }
        private static bool HasLogonInclude(string includes)
        {
            foreach (string item in includes.Split('|')) if (item.Trim().Equals("LogonUI.exe", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
        private static bool HasOwnRegistration()
        {
            try { using (var mod = Registry.LocalMachine.OpenSubKey(ModKey)) return ReadString(mod, "LibraryFileName").StartsWith(ModId + "_", StringComparison.Ordinal); }
            catch { return false; }
        }

        public LockScreenSetupState Inspect()
        {
            try
            {
                if (!Environment.Is64BitProcess) throw new InvalidOperationException("锁屏组件需要 x64 版本程序。");
                var hashes = VerifyPayload();
                Host host = FindHost();
                if (host == null) return new LockScreenSetupState { CanInstall = true, Description = "首次使用需要安装 Windhawk。程序会下载约 142 MB 的官方安装组件，然后自动完成配置。" };
                using (var mod = Registry.LocalMachine.OpenSubKey(ModKey))
                using (var settings = Registry.LocalMachine.OpenSubKey(GlobalKey))
                {
                    string library = ReadString(mod, "LibraryFileName");
                    bool ready = mod != null && !Flag(mod, "Disabled") &&
                        ReadString(mod, "Include") == "LogonUI.exe" && Flag(mod, "PatternsMatchCriticalSystemProcesses") &&
                        HasLogonInclude(ReadString(settings, "Include")) && HostRuntimesAvailable(host) && ServiceRunning() &&
                        Path.GetFileName(library) == library && library.StartsWith(ModId + "_", StringComparison.Ordinal) &&
                        File.Exists(Path.Combine(host.ModDirectory, library)) &&
                        HashFile(Path.Combine(host.ModDirectory, library)) == hashes[ModId + ".dll"];
                    return new LockScreenSetupState { Ready = ready, CanInstall = true, CanRemove = HasOwnRegistration(),
                        Description = ready ? "锁屏组件已就绪。启用后，正常锁屏和密码页会继续播放当前动画。" : "已检测到 Windhawk，点击下方按钮即可配置锁屏组件。首次配置或修复需要管理员授权。" };
                }
            }
            catch (Exception error) { return new LockScreenSetupState { CanInstall = false, CanRemove = HasOwnRegistration(), Description = error.Message }; }
        }

        public async Task<string> PrepareHostAsync(IProgress<int> progress, CancellationToken cancellation)
        {
            Host host = FindHost();
            if (host != null && HostRuntimesAvailable(host)) return null;
            string directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MacintoshWallpaper", "downloads");
            Directory.CreateDirectory(directory);
            string installer = Path.Combine(directory, "windhawk-1.7.3-offline.exe");
            if (File.Exists(installer) && HashFile(installer) == InstallerHash) return installer;
            string temporary = installer + ".partial";
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            try
            {
                using (var client = new WebClient())
                using (cancellation.Register(client.CancelAsync))
                {
                    client.DownloadProgressChanged += (sender, args) => progress.Report(args.ProgressPercentage);
                    await client.DownloadFileTaskAsync(new Uri(InstallerUrl), temporary);
                }
                cancellation.ThrowIfCancellationRequested();
                if (HashFile(temporary) != InstallerHash) throw new InvalidDataException("官方安装包校验失败，安装已中止。");
                if (File.Exists(installer)) File.Delete(installer);
                File.Move(temporary, installer);
                return installer;
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }

        public Task ConfigureAsync(bool remove, string installerPath)
        {
            if (!remove) VerifyPayload();
            return Task.Run(() =>
            {
                string arguments = "--lockscreen-component " + (remove ? "remove" : "install");
                if (!string.IsNullOrEmpty(installerPath)) arguments += " \"" + installerPath + "\"";
                var start = new ProcessStartInfo(_executable, arguments) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden };
                using (Process child = Process.Start(start))
                {
                    child.WaitForExit();
                    if (child.ExitCode != 0) throw new InvalidOperationException("锁屏组件配置没有完成。桌面壁纸仍然可用。");
                }
            });
        }

        internal static int RunElevated(string action, string installerPath)
        {
            try
            {
                if (action != "install" && action != "remove") return 2;
                if (!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator)) return 5;
                var component = new LockScreenComponent();
                if (action == "remove") { component.Remove(); return 0; }
                component.Install(installerPath);
                return 0;
            }
            catch (Exception error)
            {
                System.Windows.Forms.MessageBox.Show(error.Message, "锁屏组件配置失败",
                    System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Error);
                return 1;
            }
        }

        private void Install(string installerPath)
        {
            var hashes = VerifyPayload();
            Host host = FindHost();
            if (host == null || !HostRuntimesAvailable(host))
            {
                if (string.IsNullOrEmpty(installerPath) || !Path.IsPathRooted(installerPath) ||
                    installerPath.StartsWith(@"\\", StringComparison.Ordinal) || HashFile(installerPath) != InstallerHash)
                    throw new InvalidDataException("缺少校验通过的官方 Windhawk 安装包。");
                using (var installer = Process.Start(new ProcessStartInfo(installerPath, "/S") { UseShellExecute = false, CreateNoWindow = true }))
                {
                    installer.WaitForExit();
                    if (installer.ExitCode != 0) throw new InvalidOperationException("Windhawk 安装未完成。");
                }
                host = FindHost();
            }
            if (host == null || !HostRuntimesAvailable(host)) throw new InvalidOperationException("Windhawk 运行库不完整，安装未完成。");
            using (var old = Registry.LocalMachine.OpenSubKey(ModKey))
            {
                string library = ReadString(old, "LibraryFileName");
                if (old != null && (!library.StartsWith(ModId + "_", StringComparison.Ordinal) || Path.GetFileName(library) != library))
                    throw new InvalidOperationException("检测到不同来源的同名组件，未覆盖现有配置。");
            }
            string filename = ModId + "_1.0.0_" + hashes[ModId + ".dll"].Substring(0, 12).ToUpperInvariant() + ".dll";
            Directory.CreateDirectory(host.ModDirectory);
            string payload = PayloadDirectory(), target = Path.Combine(host.ModDirectory, filename);
            if (!File.Exists(target)) File.Copy(Path.Combine(payload, ModId + ".dll"), target);
            if (HashFile(target) != hashes[ModId + ".dll"]) throw new InvalidDataException("已安装锁屏组件校验失败。");
            for (int i = 0; i < RuntimeSources.Length; i++)
            {
                string runtime = Path.Combine(host.ModDirectory, RuntimeTargets[i]);
                if (!File.Exists(runtime)) File.Copy(Path.Combine(host.Compiler, @"x86_64-w64-mingw32\bin\" + RuntimeSources[i]), runtime);
            }
            string sourceDirectory = Path.Combine(host.Data, "ModsSource");
            Directory.CreateDirectory(sourceDirectory);
            File.Copy(Path.Combine(payload, ModId + ".wh.cpp"), Path.Combine(sourceDirectory, ModId + ".wh.cpp"), true);
            using (var mod = Registry.LocalMachine.CreateSubKey(ModKey))
            {
                mod.SetValue("Disabled", 1, RegistryValueKind.DWord);
                try
                {
                    foreach (var pair in new Dictionary<string, string> { { "LibraryFileName", filename }, { "Version", "1.0.0" },
                        { "Include", "LogonUI.exe" }, { "Architecture", "x86-64" }, { "Exclude", "" }, { "IncludeCustom", "" }, { "ExcludeCustom", "" } })
                        mod.SetValue(pair.Key, pair.Value, RegistryValueKind.String);
                    mod.SetValue("PatternsMatchCriticalSystemProcesses", 1, RegistryValueKind.DWord);
                    mod.SetValue("IncludeExcludeCustomOnly", 0, RegistryValueKind.DWord);
                    mod.SetValue("LoggingEnabled", 0, RegistryValueKind.DWord);
                    mod.SetValue("DebugLoggingEnabled", 0, RegistryValueKind.DWord);
                    using (var preferences = mod.CreateSubKey("Settings")) preferences.SetValue("debugLog", 0, RegistryValueKind.DWord);
                    using (var settings = Registry.LocalMachine.OpenSubKey(GlobalKey, true))
                    {
                        if (settings == null) throw new InvalidOperationException("Windhawk 系统配置缺失。");
                        string include = ReadString(settings, "Include");
                        if (!HasLogonInclude(include)) settings.SetValue("Include", include.Trim('|') + (include.Trim('|').Length == 0 ? "" : "|") + "LogonUI.exe");
                    }
                    using (var controller = new ServiceController("Windhawk"))
                    {
                        if (controller.Status == ServiceControllerStatus.Stopped) controller.Start();
                        controller.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(20));
                    }
                    mod.SetValue("Disabled", 0, RegistryValueKind.DWord);
                }
                catch { mod.SetValue("Disabled", 1, RegistryValueKind.DWord); throw; }
            }
            Notify(host);
        }

        private void Remove()
        {
            Host host = FindHost(false);
            string library;
            using (var mod = Registry.LocalMachine.OpenSubKey(ModKey, true))
            {
                if (mod == null) return;
                library = ReadString(mod, "LibraryFileName");
                if (!library.StartsWith(ModId + "_", StringComparison.Ordinal) || Path.GetFileName(library) != library)
                    throw new InvalidOperationException("同名组件来源不同，未移除现有配置。");
                mod.SetValue("Disabled", 1, RegistryValueKind.DWord);
            }
            Registry.LocalMachine.DeleteSubKeyTree(ModKey, false);
            if (host != null)
            {
                Notify(host);
                foreach (string file in new[] { Path.Combine(host.ModDirectory, library), Path.Combine(host.Data, "ModsSource", ModId + ".wh.cpp") })
                    try { if (File.Exists(file)) File.Delete(file); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
            // Host service, other mods, shared runtimes and inclusion entries remain available to their owners.
        }
        private static void Notify(Host host)
        {
            Process.Start(new ProcessStartInfo(host.Exe, "-app-settings-changed") { UseShellExecute = false, CreateNoWindow = true });
        }
    }
}
