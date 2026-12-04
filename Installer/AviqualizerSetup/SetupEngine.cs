using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Principal;
using System.Threading;
using Microsoft.Win32;
using NAudio.CoreAudioApi;

namespace AviqualizerSetup
{
    internal static class SetupEngine
    {
        public const string Product = "Aviqualizer";
        public const string AppExe = "Aviqualizer.exe";
        public const string UninstallExe = "Uninstall.exe";
        public const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Aviqualizer";

        // names used while the product was written in capitals; cleared so a reinstall
        // does not leave a second shortcut, run entry, folder or Apps & features row
        private const string LegacyProduct = "AVIQUALIZER";
        private const string LegacyUninstallKey =
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\AVIQUALIZER";

        private const string AppPayload = "payload.app.zip";
        private const string CablePayload = "payload.cable.zip";

        // current VB-CABLE package, pinned so a swapped payload is refused
        private const string CableUrl = "https://download.vb-audio.com/Download_CABLE/VBCABLE_Driver_Pack46.zip";
        private const string CableSha256 = "bc44e8974191a5a2427d6c979e2dab08dbb09925f3f435dfa2f0ba3e45b6eb90";

        public static string StartMenuDir => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), "Programs", Product);

        public static string DesktopLink => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), Product + ".lnk");

        public static bool IsAdmin()
        {
            using WindowsIdentity identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }

        public static bool Install(Options options, Action<string> log)
        {
            log(Product + " setup");
            log("Install folder: " + options.InstallDir);

            if (!IsAdmin())
            {
                log("Administrator rights are required to install.");
                return false;
            }

            string payload = null;

            try
            {
                StopApp(log);
                RemoveLegacyArtifacts(options.InstallDir, log);
                payload = ExtractZip(AppPayload, log);
                if (payload == null) return false;

                CopyTree(payload, options.InstallDir, log);

                if (options.Cable) EnsureVirtualCable(payload, log);
                else log("Virtual cable step skipped.");

                CreateStartMenuShortcut(Path.Combine(options.InstallDir, AppExe), log);
                if (options.Desktop) CreateDesktopShortcut(Path.Combine(options.InstallDir, AppExe), log);
                else RemoveFile(DesktopLink);

                SetAutoStart(options.AutoStart, Path.Combine(options.InstallDir, AppExe), log);
                RegisterUninstall(options.InstallDir, log);

                log("Installation complete.");

                if (options.Launch) Launch(Path.Combine(options.InstallDir, AppExe), log);
                return true;
            }
            catch (Exception ex)
            {
                log("Install failed: " + ex.Message);
                return false;
            }
            finally
            {
                if (payload != null) TryDeleteDirectory(payload);
            }
        }

        public static int Uninstall(Options options, Action<string> log)
        {
            log(Product + " uninstall");

            if (!IsAdmin())
            {
                log("Administrator rights are required to uninstall.");
                return 1;
            }

            StopApp(log);

            string installDir = ReadInstallLocation() ?? options.InstallDir;

            RemoveVirtualCable(log);

            SetAutoStart(false, null, log);
            TryDeleteDirectory(StartMenuDir);
            RemoveFile(DesktopLink);
            Registry.LocalMachine.DeleteSubKeyTree(UninstallKey, false);
            log("Removed shortcuts, startup entry and the Apps & features entry.");

            // only relevant when the cable survived (removal failed or it was kept)
            if (CableEndpointPresent()) RestoreWideEndpoints(log);

            TryDeleteDirectory(installDir);
            RemoveLegacyArtifacts(installDir, log);
            log(Directory.Exists(installDir)
                ? "Some files in " + installDir + " were in use and were left behind."
                : "Application files removed.");
            return 0;
        }

        // ---------------- app payload ----------------

        private static string ExtractZip(string resourceName, Action<string> log)
        {
            try
            {
                using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName);
                if (stream == null) return null;

                using ZipArchive archive = new ZipArchive(stream, ZipArchiveMode.Read);
                string dir = Path.Combine(Path.GetTempPath(), "aviqualizer-payload-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(dir);
                archive.ExtractToDirectory(dir, true);

                log("Payload extracted (" + archive.Entries.Count + " files).");
                return dir;
            }
            catch (Exception ex)
            {
                log("Payload could not be read: " + ex.Message);
                return null;
            }
        }

        private static void StopApp(Action<string> log)
        {
            foreach (Process process in Process.GetProcessesByName("Aviqualizer"))
            {
                try
                {
                    process.Kill(true);
                    process.WaitForExit(5000);
                    log("Stopped the running Aviqualizer.");
                }
                catch
                {
                    // keep going - the copy below reports the real problem
                }
            }
        }

        private static void CopyTree(string from, string to, Action<string> log)
        {
            Directory.CreateDirectory(to);

            foreach (string directory in Directory.GetDirectories(from, "*", SearchOption.AllDirectories))
                Directory.CreateDirectory(Path.Combine(to, Path.GetRelativePath(from, directory)));

            int files = 0;
            foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            {
                File.Copy(file, Path.Combine(to, Path.GetRelativePath(from, file)), true);
                files++;
            }

            log("Copied " + files + " files to " + to);
        }

        // ---------------- virtual cable ----------------

        public static bool CableInstalled()
        {
            return CableEndpointPresent() || CableDeviceNodePresent() || CableServiceRegistered();
        }

        private static bool CableEndpointPresent()
        {
            try
            {
                using MMDeviceEnumerator enumerator = new MMDeviceEnumerator();

                foreach (DataFlow flow in new[] { DataFlow.Render, DataFlow.Capture })
                    foreach (MMDevice device in enumerator.EnumerateAudioEndPoints(flow, DeviceState.Active))
                        if (IsCableName(device.FriendlyName)) return true;
            }
            catch
            {
                // fall back to the registry checks
            }

            return false;
        }

        /// <summary>The driver spells its 16-channel side both "16ch" and "16 Ch".</summary>
        private static bool IsWideName(string name)
        {
            return !string.IsNullOrEmpty(name)
                && name.Replace(" ", string.Empty).IndexOf("16ch", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsCableName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            if (IsWideName(name)) return false;

            return name.IndexOf("VB-Audio", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("VB-CABLE", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("CABLE Input", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("CABLE Output", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>Looks for the ROOT\\MEDIA node whose driver service is the cable.</summary>
        private static bool CableDeviceNodePresent()
        {
            using RegistryKey root = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\ROOT\MEDIA");
            if (root == null) return false;

            foreach (string name in root.GetSubKeyNames())
            {
                using RegistryKey device = root.OpenSubKey(name);
                if (device?.GetValue("Service") is not string service || service.Length == 0) continue;

                if (service.StartsWith("VB", StringComparison.OrdinalIgnoreCase)
                    || service.IndexOf("CABLE", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }

            return false;
        }

        /// <summary>The driver is staged but its device may be missing - both names occur in the wild.</summary>
        private static bool CableServiceRegistered()
        {
            foreach (string name in new[] { "VB-Cable", "VBAudioVACWDM", "VBAudioVACMME" })
            {
                using RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + name);
                if (key?.GetValue("ImagePath") is string path && path.Length > 0) return true;
            }

            return false;
        }

        /// <summary>
        /// Installs VB-CABLE when it is missing, names its playback endpoint after the
        /// app and hides the 16-channel endpoint it always creates - the package
        /// cannot be installed without that pin.
        /// </summary>
        private static void EnsureVirtualCable(string payloadDir, Action<string> log)
        {
            try
            {
                string previousDefault = DefaultDevice.CurrentId(log);
                (float Volume, bool Mute)? previousVolume = DefaultVolume();
                bool installedNow = false;

                if (CableEndpointPresent())
                {
                    log("VB-CABLE is already installed - leaving it alone.");
                }
                else
                {
                    string setup = PrepareCableSetup(log);
                    if (setup == null)
                    {
                        log("VB-CABLE was not installed. Get it from vb-audio.com/Cable and run the app again.");
                        return;
                    }

                    if (!SignatureOk(setup, log))
                    {
                        log("VB-CABLE setup failed its signature check - not running it.");
                        return;
                    }

                    log("Installing VB-CABLE silently (-i -h). This can sit for a few seconds without responding.");
                    int exitCode = RunAndWait(setup, "-i -h", 600000, log);
                    log("VB-CABLE setup exit code: " + exitCode);
                    installedNow = true;
                }

                RenameCableEndpoint(log, installedNow);
                DisableWideEndpoints(log);

                // a fresh cable endpoint sits at 100% and the app mirrors that onto the
                // speakers, so carry the level the user had before the install over to it
                if (previousVolume is { } level) AdoptDefaultVolume(level.Volume, level.Mute, log);

                if (!CableEndpointPresent())
                {
                    log("VB-CABLE is not active yet. Windows needs a restart to finish a driver change; "
                        + "restart and run setup again if it does not appear afterwards.");
                }

                if (!string.IsNullOrEmpty(previousDefault))
                    log(DefaultDevice.Set(previousDefault)
                        ? "Restored the previous default playback device."
                        : "Could not restore the previous default playback device.");
            }
            catch (Exception ex)
            {
                log("Virtual cable step failed: " + ex.Message);
            }
        }

        /// <summary>Volume and mute of the default playback device, read before the cable takes over.</summary>
        private static (float Volume, bool Mute)? DefaultVolume()
        {
            try
            {
                using MMDeviceEnumerator enumerator = new MMDeviceEnumerator();
                using MMDevice device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                return (device.AudioEndpointVolume.MasterVolumeLevelScalar, device.AudioEndpointVolume.Mute);
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Gives the cable the volume the user had before the install, so the first run does
        /// not blast the speakers at 100%. A cable that already carries a deliberate level
        /// (a reinstall) is left alone.
        /// </summary>
        private static void AdoptDefaultVolume(float scalar, bool mute, Action<string> log)
        {
            if (scalar >= 0.999f && !mute)
            {
                log("Volume: the previous device was already at 100%, nothing to carry over.");
                return;
            }

            try
            {
                using MMDeviceEnumerator enumerator = new MMDeviceEnumerator();

                foreach (MMDevice device in enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
                {
                    if (!IsCableName(device.FriendlyName)) continue;

                    AudioEndpointVolume volume = device.AudioEndpointVolume;

                    if (volume.MasterVolumeLevelScalar < 0.999f || volume.Mute)
                    {
                        log("Volume: the cable already carries its own level, left untouched.");
                        device.Dispose();
                        return;
                    }

                    volume.MasterVolumeLevelScalar = Math.Clamp(scalar, 0f, 1f);
                    volume.Mute = mute;
                    device.Dispose();
                    log("Volume: cable set to the level from before the install ("
                        + Math.Round(scalar * 100) + "%).");
                    return;
                }

                log("Volume: no stereo cable endpoint was available to carry the level over.");
            }
            catch (Exception ex)
            {
                log("Volume: could not carry the previous level over: " + ex.Message);
            }
        }

        // endpoint description property; Core Audio shows "<description> (<adapter>)"
        private const string EndpointDescriptionValue = "{a45c254e-df1c-4efd-8020-67d146a850e0},2";
        private const string CableEndpointName = "Aviqualizer";

        /// <summary>
        /// Gives the cable's playback side the app's name, so the device list shows
        /// "Aviqualizer (VB-Audio Virtual Cable)" instead of "CABLE Input (...)".
        /// The parenthetical is the adapter name and comes from the driver.
        /// </summary>
        private static void RenameCableEndpoint(Action<string> log, bool refreshUnlessNamed)
        {
            string deviceId = null;
            string currentName = null;

            try
            {
                using MMDeviceEnumerator enumerator = new MMDeviceEnumerator();

                foreach (MMDevice device in enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
                {
                    if (!IsCableName(device.FriendlyName)) continue;
                    if (IsWideName(device.FriendlyName)) continue;

                    deviceId = device.ID;
                    currentName = device.FriendlyName;
                    break;
                }
            }
            catch (Exception ex)
            {
                log("Could not look up the cable playback endpoint: " + ex.Message);
                return;
            }

            if (deviceId == null)
            {
                log("No stereo cable playback endpoint is available to rename.");
                if (refreshUnlessNamed) RefreshAudioEndpoints(log);
                return;
            }

            if (currentName.StartsWith(CableEndpointName, StringComparison.OrdinalIgnoreCase))
            {
                log("Cable playback endpoint is already named " + currentName + ".");
                if (refreshUnlessNamed) RefreshAudioEndpoints(log);
                return;
            }

            string guid = deviceId.Substring(deviceId.LastIndexOf('{'));
            string keyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render\"
                + guid + @"\Properties";

            try
            {
                // administrators get SetValue only on this key, not full write access
                using RegistryKey key = Registry.LocalMachine.OpenSubKey(
                    keyPath, RegistryKeyPermissionCheck.ReadWriteSubTree, RegistryRights.SetValue);

                if (key == null)
                {
                    log("The cable endpoint's registry key could not be opened for writing.");
                    if (refreshUnlessNamed) RefreshAudioEndpoints(log);
                    return;
                }

                key.SetValue(EndpointDescriptionValue, CableEndpointName);
                log("Renamed \"" + currentName + "\" to " + CableEndpointName + ".");
            }
            catch (Exception ex)
            {
                log("Could not rename the cable playback endpoint: " + ex.Message);
                if (refreshUnlessNamed) RefreshAudioEndpoints(log);
                return;
            }

            RefreshAudioEndpoints(log);
            log("Playback endpoint now shows as: " + EndpointName(deviceId));
        }

        /// <summary>
        /// Uninstall removes the cable as well, so the machine is left as it was found.
        /// The uninstaller is a copy of this executable, so the vendor package is
        /// still embedded and can be extracted here.
        /// </summary>
        private static void RemoveVirtualCable(Action<string> log)
        {
            if (!CableInstalled())
            {
                log("VB-CABLE is not installed - nothing to remove.");
                return;
            }

            string setup = PrepareCableSetup(log);
            if (setup == null)
            {
                log("Could not prepare VB-CABLE's uninstaller - remove it through Apps & features if you want it gone.");
                return;
            }

            if (!SignatureOk(setup, log))
            {
                log("VB-CABLE uninstaller failed its signature check - not running it.");
                return;
            }

            string previousDefault = DefaultDevice.CurrentId(log);

            log("Removing VB-CABLE (-u -h)...");
            int exitCode = RunAndWait(setup, "-u -h", 600000, log);
            log("VB-CABLE uninstall exit code: " + exitCode);

            RefreshAudioEndpoints(log);
            log(CableEndpointPresent()
                ? "The cable's endpoints are still registered; a restart finishes removing them."
                : "VB-CABLE removed. Windows clears the driver files at the next restart - restart before reinstalling it.");

            if (!string.IsNullOrEmpty(previousDefault))
                log(DefaultDevice.Set(previousDefault)
                    ? "Restored the previous default playback device."
                    : "Windows picked a new default playback device.");
        }

        private static string EndpointName(string deviceId)
        {
            try
            {
                using MMDeviceEnumerator enumerator = new MMDeviceEnumerator();
                using MMDevice device = enumerator.GetDevice(deviceId);
                return device.FriendlyName;
            }
            catch
            {
                return "unknown until the audio service refreshes";
            }
        }

        private static string PrepareCableSetup(Action<string> log)
        {
            string dir = Path.Combine(Path.GetTempPath(), "aviqualizer-cable-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            string zipPath = Path.Combine(dir, "cable.zip");

            try
            {
                using (Stream resource = Assembly.GetExecutingAssembly().GetManifestResourceStream(CablePayload))
                {
                    if (resource != null)
                    {
                        using FileStream file = File.Create(zipPath);
                        resource.CopyTo(file);
                        log("Using the bundled VB-CABLE package.");
                    }
                    else
                    {
                        log("Downloading VB-CABLE from vb-audio.com...");
                        using HttpClient http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
                        byte[] data = http.GetByteArrayAsync(CableUrl).GetAwaiter().GetResult();

                        string hash = Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
                        if (!string.Equals(hash, CableSha256, StringComparison.OrdinalIgnoreCase))
                        {
                            log("Downloaded package hash mismatch - refusing to run it.");
                            return null;
                        }

                        File.WriteAllBytes(zipPath, data);
                    }
                }

                string pack = Path.Combine(dir, "pack");
                ZipFile.ExtractToDirectory(zipPath, pack);

                string setup = Path.Combine(pack, "VBCABLE_Setup_x64.exe");
                return File.Exists(setup) ? setup : null;
            }
            catch (Exception ex)
            {
                log("VB-CABLE package could not be prepared: " + ex.Message);
                return null;
            }
        }

        /// <summary>
        /// Asks Windows whether the vendor setup carries a valid, trusted signature
        /// before it is allowed to install a driver.
        /// </summary>
        private static bool SignatureOk(string path, Action<string> log)
        {
            IntPtr filePath = Marshal.StringToCoTaskMemUni(path);
            IntPtr fileInfo = IntPtr.Zero;
            IntPtr data = IntPtr.Zero;
            Guid action = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");

            try
            {
                var info = new WINTRUST_FILE_INFO
                {
                    cbStruct = Marshal.SizeOf<WINTRUST_FILE_INFO>(),
                    pcwszFilePath = filePath
                };

                fileInfo = Marshal.AllocHGlobal(info.cbStruct);
                Marshal.StructureToPtr(info, fileInfo, false);

                var trust = new WINTRUST_DATA
                {
                    cbStruct = Marshal.SizeOf<WINTRUST_DATA>(),
                    dwUIChoice = 2,          // WTD_UI_NONE
                    fdwRevocationChecks = 0, // WTD_REVOKE_NONE
                    dwUnionChoice = 1,       // WTD_CHOICE_FILE
                    pFile = fileInfo,
                    dwStateAction = 1        // WTD_STATEACTION_VERIFY
                };

                data = Marshal.AllocHGlobal(trust.cbStruct);
                Marshal.StructureToPtr(trust, data, false);

                int result = WinVerifyTrust(IntPtr.Zero, ref action, data);

                var close = (WINTRUST_DATA)Marshal.PtrToStructure(data, typeof(WINTRUST_DATA));
                close.dwStateAction = 2; // WTD_STATEACTION_CLOSE
                Marshal.StructureToPtr(close, data, false);
                WinVerifyTrust(IntPtr.Zero, ref action, data);

                if (result == 0)
                {
                    log("VB-CABLE setup has a valid signature.");
                    return true;
                }

                log("VB-CABLE setup signature check failed (0x" + result.ToString("X8") + ").");
                return false;
            }
            catch (Exception ex)
            {
                log("VB-CABLE signature could not be checked: " + ex.Message);
                return false;
            }
            finally
            {
                if (fileInfo != IntPtr.Zero) Marshal.FreeHGlobal(fileInfo);
                if (data != IntPtr.Zero) Marshal.FreeHGlobal(data);
                Marshal.FreeCoTaskMem(filePath);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WINTRUST_FILE_INFO
        {
            public int cbStruct;
            public IntPtr pcwszFilePath;
            public IntPtr hFile;
            public IntPtr pgKnownSubject;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WINTRUST_DATA
        {
            public int cbStruct;
            public IntPtr pPolicyCallbackData;
            public IntPtr pSIPClientData;
            public int dwUIChoice;
            public int fdwRevocationChecks;
            public int dwUnionChoice;
            public IntPtr pFile;
            public int dwStateAction;
            public IntPtr hWVTStateData;
            public IntPtr pwszURLReference;
            public int dwProvFlags;
            public int dwUIContext;
            public IntPtr pSignatureSettings;
        }

        [DllImport("wintrust.dll", PreserveSig = true)]
        private static extern int WinVerifyTrust(IntPtr hwnd, ref Guid actionId, IntPtr data);

        private static void RefreshAudioEndpoints(Action<string> log)
        {
            log("Refreshing audio endpoints...");
            RunPowerShell("Restart-Service -Name AudioEndpointBuilder -Force -ErrorAction SilentlyContinue", 60000, log);
            Thread.Sleep(6000);
        }

        /// <summary>
        /// Hides the 16-channel endpoint the package always registers, so it stops
        /// appearing in the Windows device list. Disabling the device node does not
        /// hold - the audio service re-activates it - but the endpoint's visibility
        /// flag does, and it survives an audio-service restart.
        /// </summary>
        private static void DisableWideEndpoints(Action<string> log)
        {
            List<string> ids = FindWideEndpoints();

            if (ids.Count == 0)
            {
                log("No 16-channel cable endpoint found.");
                return;
            }

            int hidden = 0;
            foreach (string id in ids)
            {
                if (SetEndpointVisibility(id, false)) hidden++;
                else log("Could not hide " + id + ".");
            }

            log(hidden == 0
                ? "The 16-channel cable endpoint could not be hidden; it stays in the device list."
                : "Hid the 16-channel cable endpoint; it is no longer listed as a device.");
        }

        /// <summary>Brings the hidden 16-channel endpoint back when we are only removing the app.</summary>
        private static void RestoreWideEndpoints(Action<string> log)
        {
            if (!CableInstalled()) return;

            int shown = 0;
            foreach (string id in FindWideEndpoints())
            {
                if (SetEndpointVisibility(id, true)) shown++;
            }

            log(shown > 0
                ? "Showed the 16-channel cable endpoint again."
                : "No hidden 16-channel cable endpoint to restore.");
        }

        /// <summary>Every cable endpoint carrying the driver's 16-channel pin, hidden or not.</summary>
        private static List<string> FindWideEndpoints()
        {
            var ids = new List<string>();

            try
            {
                using MMDeviceEnumerator enumerator = new MMDeviceEnumerator();

                foreach (DataFlow flow in new[] { DataFlow.Render, DataFlow.Capture })
                {
                    foreach (MMDevice device in enumerator.EnumerateAudioEndPoints(flow, DeviceState.All))
                    {
                        using (device)
                        {
                            if (IsWideName(device.FriendlyName)) ids.Add(device.ID);
                        }
                    }
                }
            }
            catch
            {
                // caller logs "nothing found"
            }

            return ids;
        }

        /// <summary>
        /// Core Audio's endpoint visibility flag - the switch the Sound control panel
        /// uses to hide a device. IPolicyConfig is undocumented, but it is what Windows
        /// itself calls for default devices and endpoint visibility.
        /// </summary>
        private static bool SetEndpointVisibility(string deviceId, bool visible)
        {
            object instance = null;
            try
            {
                instance = Activator.CreateInstance(
                    Type.GetTypeFromCLSID(new Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9"), true));

                return instance is IPolicyConfig policy
                    && policy.SetEndpointVisibility(deviceId, visible) == 0;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (instance != null)
                {
                    try { Marshal.ReleaseComObject(instance); } catch { }
                }
            }
        }

        [ComImport]
        [Guid("f8679f50-850a-41cf-9c72-430f290290c8")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPolicyConfig
        {
            [PreserveSig] int GetMixFormat([MarshalAs(UnmanagedType.LPWStr)] string deviceId, out IntPtr format);
            [PreserveSig] int GetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string deviceId, [MarshalAs(UnmanagedType.Bool)] bool isDefault, out IntPtr format);
            [PreserveSig] int ResetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string deviceId);
            [PreserveSig] int SetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string deviceId, IntPtr endpointFormat, IntPtr mixFormat);
            [PreserveSig] int GetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string deviceId, [MarshalAs(UnmanagedType.Bool)] bool isDefault, IntPtr defaultPeriod, IntPtr minimumPeriod);
            [PreserveSig] int SetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string deviceId, IntPtr period);
            [PreserveSig] int GetShareMode([MarshalAs(UnmanagedType.LPWStr)] string deviceId, IntPtr mode);
            [PreserveSig] int SetShareMode([MarshalAs(UnmanagedType.LPWStr)] string deviceId, IntPtr mode);
            [PreserveSig] int GetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string deviceId, [MarshalAs(UnmanagedType.Bool)] bool fxStore, IntPtr key, IntPtr value);
            [PreserveSig] int SetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string deviceId, [MarshalAs(UnmanagedType.Bool)] bool fxStore, IntPtr key, IntPtr value);
            [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string deviceId, int role);
            [PreserveSig] int SetEndpointVisibility([MarshalAs(UnmanagedType.LPWStr)] string deviceId, [MarshalAs(UnmanagedType.Bool)] bool visible);
        }

        private static int RunPowerShell(string script, int timeoutMs, Action<string> log)
        {
            string file = Path.Combine(Path.GetTempPath(), "aviqualizer-" + Guid.NewGuid().ToString("N") + ".ps1");
            File.WriteAllText(file, script);

            try
            {
                return RunAndWait("powershell.exe",
                    "-NoProfile -ExecutionPolicy Bypass -File \"" + file + "\"", timeoutMs, log);
            }
            finally
            {
                RemoveFile(file);
            }
        }

        private static int RunAndWait(string exe, string arguments, int timeoutMs, Action<string> log)
        {
            try
            {
                ProcessStartInfo info = new ProcessStartInfo(exe, arguments)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };

                using Process process = Process.Start(info);
                if (process == null) return -1;

                string output = process.StandardOutput.ReadToEnd();
                string error = process.StandardError.ReadToEnd();

                if (!process.WaitForExit(timeoutMs))
                {
                    try { process.Kill(true); } catch { }
                    log("Timed out: " + Path.GetFileName(exe));
                    return -2;
                }

                foreach (string line in (output + "\n" + error).Split('\n', StringSplitOptions.RemoveEmptyEntries))
                    log("  " + line.Trim());

                return process.ExitCode;
            }
            catch (Exception ex)
            {
                log("Could not run " + Path.GetFileName(exe) + ": " + ex.Message);
                return -3;
            }
        }

        /// <summary>Used by /dryrun to prove the embedded payload is intact.</summary>
        public static void DescribePayload(Action<string> log)
        {
            string dir = ExtractZip(AppPayload, log);
            if (dir != null)
            {
                string[] files = Directory.GetFiles(dir, "*", SearchOption.AllDirectories);
                log("payload files: " + files.Length + " (" + files.Sum(f => new FileInfo(f).Length) / 1024 + " KB)");
                log("contains " + AppExe + ": " + File.Exists(Path.Combine(dir, AppExe)));
                TryDeleteDirectory(dir);
            }

            using Stream cable = Assembly.GetExecutingAssembly().GetManifestResourceStream(CablePayload);
            log("bundled VB-CABLE package: " + (cable == null ? "no" : (cable.Length / 1024) + " KB"));
        }

        // ---------------- shortcuts, startup, registry ----------------

        private static void RemoveLegacyArtifacts(string keepDir, Action<string> log)
        {
            try
            {
                string legacyDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), LegacyProduct);

                if (!SamePath(legacyDir, keepDir) && Directory.Exists(legacyDir))
                {
                    TryDeleteDirectory(legacyDir);
                    log("Removed the old " + LegacyProduct + " folder.");
                }

                string legacyStart = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), "Programs", LegacyProduct);

                if (!SamePath(legacyStart, StartMenuDir)) TryDeleteDirectory(legacyStart);

                string legacyDesktop = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), LegacyProduct + ".lnk");

                if (!SamePath(legacyDesktop, DesktopLink)) RemoveFile(legacyDesktop);

                using (RegistryKey run = Registry.CurrentUser.OpenSubKey(
                    @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (run != null && !string.Equals(LegacyProduct, Product, StringComparison.OrdinalIgnoreCase))
                        run.DeleteValue(LegacyProduct, false);
                }

                if (!string.Equals(LegacyUninstallKey, UninstallKey, StringComparison.OrdinalIgnoreCase))
                    Registry.LocalMachine.DeleteSubKeyTree(LegacyUninstallKey, false);
            }
            catch
            {
                // leftovers of the old name are cosmetic; never fail an install over them
            }
        }

        private static bool SamePath(string a, string b)
        {
            try
            {
                return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private static void CreateStartMenuShortcut(string target, Action<string> log)
        {
            Directory.CreateDirectory(StartMenuDir);
            CreateShortcut(Path.Combine(StartMenuDir, Product + ".lnk"), target);
            log("Start menu shortcut created.");
        }

        private static void CreateDesktopShortcut(string target, Action<string> log)
        {
            CreateShortcut(DesktopLink, target);
            log("Desktop shortcut created.");
        }

        private static void CreateShortcut(string linkPath, string target)
        {
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            dynamic shell = Activator.CreateInstance(shellType);
            dynamic link = shell.CreateShortcut(linkPath);

            link.TargetPath = target;
            link.WorkingDirectory = Path.GetDirectoryName(target);
            link.IconLocation = target + ",0";
            link.Description = Product;
            link.Save();
        }

        private static void SetAutoStart(bool enabled, string target, Action<string> log)
        {
            using RegistryKey key = Registry.CurrentUser.OpenSubKey(
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", true);

            if (key == null) return;

            if (enabled && !string.IsNullOrEmpty(target))
            {
                // --tray: come up in the notification area, not with the window open
                key.SetValue(Product, "\"" + target + "\" --tray");
                log("Will start with Windows, in the notification area.");
            }
            else
            {
                key.DeleteValue(Product, false);
            }
        }

        private static void RegisterUninstall(string installDir, Action<string> log)
        {
            string appExe = Path.Combine(installDir, AppExe);
            string uninstaller = Path.Combine(installDir, UninstallExe);

            try
            {
                string self = Environment.ProcessPath;
                if (!string.IsNullOrEmpty(self)) File.Copy(self, uninstaller, true);
            }
            catch (Exception ex)
            {
                log("Could not place the uninstaller: " + ex.Message);
            }

            // the setup is built with the app's version (build-setup.ps1 passes -p:Version=),
            // so the entry in Apps & features follows its own build number, not a literal
            string version = typeof(SetupEngine).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

            using RegistryKey key = Registry.LocalMachine.CreateSubKey(UninstallKey);
            key.SetValue("DisplayName", Product);
            key.SetValue("DisplayVersion", version);
            key.SetValue("Publisher", Product);
            key.SetValue("DisplayIcon", appExe);
            key.SetValue("InstallLocation", installDir);
            key.SetValue("UninstallString", "\"" + uninstaller + "\" /uninstall");
            key.SetValue("NoModify", 1, RegistryValueKind.DWord);
            key.SetValue("NoRepair", 1, RegistryValueKind.DWord);

            long bytes = Directory.EnumerateFiles(installDir, "*", SearchOption.AllDirectories)
                .Sum(file => new FileInfo(file).Length);
            key.SetValue("EstimatedSize", (int)(bytes / 1024), RegistryValueKind.DWord);

            log("Added to Apps & features.");
        }

        private static string ReadInstallLocation()
        {
            using RegistryKey key = Registry.LocalMachine.OpenSubKey(UninstallKey);
            return key?.GetValue("InstallLocation") as string;
        }

        private static void Launch(string exe, Action<string> log)
        {
            try
            {
                Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe) });
                log("Started " + exe);
            }
            catch (Exception ex)
            {
                log("Could not start the app: " + ex.Message);
            }
        }

        public static void RemoveFile(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch
            {
                // best effort
            }
        }

        public static void TryDeleteDirectory(string path)
        {
            if (string.IsNullOrEmpty(path) || !Directory.Exists(path)) return;

            // a just-closed process can hold a file for a moment
            for (int attempt = 0; attempt < 8; attempt++)
            {
                try
                {
                    Directory.Delete(path, true);
                    return;
                }
                catch
                {
                    Thread.Sleep(600);
                }
            }
        }
    }
}
