using System;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;

namespace AviqualizerSetup
{
    /// <summary>
    /// Installing a virtual cable usually makes Windows switch the default device to
    /// it, which would leave the speakers silent. Setup snapshots the default first
    /// and puts it back afterwards.
    /// </summary>
    internal static class DefaultDevice
    {
        private static readonly int[] Roles = { 0, 1, 2 };

        public static string CurrentId(Action<string> log)
        {
            try
            {
                using MMDeviceEnumerator enumerator = new MMDeviceEnumerator();
                using MMDevice device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                log("Current default playback: " + device.FriendlyName);
                return device.ID;
            }
            catch (Exception ex)
            {
                log("Could not read the default playback device: " + ex.Message);
                return null;
            }
        }

        public static bool Set(string deviceId)
        {
            if (string.IsNullOrWhiteSpace(deviceId)) return false;

            Client client = Client.Create();
            if (client == null) return false;

            try
            {
                bool ok = true;
                foreach (int role in Roles)
                    ok &= client.Policy.SetDefaultEndpoint(deviceId, role) == 0;
                return ok;
            }
            catch
            {
                return false;
            }
            finally
            {
                client.Dispose();
            }
        }

        private sealed class Client : IDisposable
        {
            private object _unknown;

            public IPolicyConfig Policy { get; private set; }

            public static Client Create()
            {
                Guid[] classIds =
                {
                    new Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9"),
                    new Guid("294935CE-F637-4E7C-A41B-AB255460B862")
                };

                foreach (Guid classId in classIds)
                {
                    object instance = null;
                    try
                    {
                        instance = Activator.CreateInstance(Type.GetTypeFromCLSID(classId, true));
                        if (instance is IPolicyConfig policy)
                            return new Client { Policy = policy, _unknown = instance };

                        if (instance != null) Marshal.ReleaseComObject(instance);
                    }
                    catch
                    {
                        if (instance != null)
                        {
                            try { Marshal.ReleaseComObject(instance); } catch { }
                        }
                    }
                }

                return null;
            }

            public void Dispose()
            {
                Policy = null;
                if (_unknown == null) return;

                try { Marshal.ReleaseComObject(_unknown); } catch { }
                _unknown = null;
            }
        }

        [ComImport]
        [Guid("f8679f50-850a-41cf-9c72-430f290290c8")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPolicyConfig
        {
            [PreserveSig]
            int GetMixFormat([MarshalAs(UnmanagedType.LPWStr)] string deviceId, out IntPtr format);

            [PreserveSig]
            int GetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string deviceId,
                [MarshalAs(UnmanagedType.Bool)] bool isDefault, out IntPtr format);

            [PreserveSig]
            int ResetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string deviceId);

            [PreserveSig]
            int SetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string deviceId,
                IntPtr endpointFormat, IntPtr mixFormat);

            [PreserveSig]
            int GetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string deviceId,
                [MarshalAs(UnmanagedType.Bool)] bool isDefault, IntPtr defaultPeriod, IntPtr minimumPeriod);

            [PreserveSig]
            int SetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string deviceId, IntPtr period);

            [PreserveSig]
            int GetShareMode([MarshalAs(UnmanagedType.LPWStr)] string deviceId, IntPtr mode);

            [PreserveSig]
            int SetShareMode([MarshalAs(UnmanagedType.LPWStr)] string deviceId, IntPtr mode);

            [PreserveSig]
            int GetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string deviceId,
                [MarshalAs(UnmanagedType.Bool)] bool fxStore, ref PropertyKey key, IntPtr value);

            [PreserveSig]
            int SetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string deviceId,
                [MarshalAs(UnmanagedType.Bool)] bool fxStore, ref PropertyKey key, IntPtr value);

            [PreserveSig]
            int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string deviceId, int role);

            [PreserveSig]
            int SetEndpointVisibility([MarshalAs(UnmanagedType.LPWStr)] string deviceId,
                [MarshalAs(UnmanagedType.Bool)] bool visible);
        }

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        private struct PropertyKey
        {
            public Guid Format;
            public int Id;
        }
    }
}
