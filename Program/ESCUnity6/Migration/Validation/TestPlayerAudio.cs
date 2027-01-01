using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ES2027.Validation
{
    // Windows Core Audio. Never change the endpoint, the default device, or a session shared
    // with another process. The caller starts a fresh Win64-Test player before polling.
    public static class TestPlayerAudio
    {
        public static bool Silence(Process player)
        {
            if (player.HasExited) return false;
            var devices = (IDevices)new DeviceEnumerator();
            try
            {
                IEndpoints outputs;
                devices.EnumAudioEndpoints(0, 1, out outputs); // active render endpoints
                try
                {
                    uint count;
                    outputs.GetCount(out count);
                    bool found = false;
                    for (uint i = 0; i < count; i++)
                    {
                        IEndpoint output;
                        outputs.Item(i, out output);
                        try { found |= Silence(output, player); }
                        catch (COMException e)
                        {
                            // The device was disconnected. The next poll enumerates again.
                            if (e.HResult != unchecked((int)0x88890004)) throw;
                        }
                        finally { Marshal.ReleaseComObject(output); }
                    }
                    return found;
                }
                finally { Marshal.ReleaseComObject(outputs); }
            }
            finally { Marshal.ReleaseComObject(devices); }
        }

        private static bool Silence(IEndpoint output, Process player)
        {
            var iid = typeof(ISessionManager).GUID;
            ISessionManager manager;
            output.Activate(ref iid, 23, IntPtr.Zero, out manager);
            try
            {
                ISessions sessions;
                manager.GetSessionEnumerator(out sessions);
                try
                {
                    int count;
                    sessions.GetCount(out count);
                    bool found = false;
                    for (int i = 0; i < count; i++)
                    {
                        object session;
                        sessions.GetSession(i, out session);
                        try
                        {
                            uint pid;
                            // A positive HRESULT means the session has no single owner.
                            if (((IControl)session).GetProcessId(out pid) != 0 ||
                                pid != player.Id || player.HasExited) continue;
                            var volume = (ISessionVolume)session;
                            float value;
                            volume.GetMasterVolume(out value);
                            if (value != 0f)
                            {
                                volume.SetMasterVolume(0f, IntPtr.Zero);
                                volume.GetMasterVolume(out value);
                                if (value != 0f)
                                    throw new InvalidOperationException("Could not silence the isolated test player.");
                            }
                            found = true;
                        }
                        finally { Marshal.ReleaseComObject(session); }
                    }
                    return found;
                }
                finally { Marshal.ReleaseComObject(sessions); }
            }
            finally { Marshal.ReleaseComObject(manager); }
        }

        // The declarations below preserve the native method order up to the last method we use.
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        private class DeviceEnumerator {}

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDevices
        {
            void EnumAudioEndpoints(int flow, uint mask, out IEndpoints endpoints);
        }

        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IEndpoints
        {
            void GetCount(out uint count);
            void Item(uint index, out IEndpoint device);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IEndpoint
        {
            void Activate(ref Guid id, uint context, IntPtr parameters, out ISessionManager manager);
        }

        [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface ISessionManager
        {
            void GetAudioSessionControl();
            void GetSimpleAudioVolume();
            void GetSessionEnumerator(out ISessions sessions);
        }

        [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface ISessions
        {
            void GetCount(out int count);
            void GetSession(int index, [MarshalAs(UnmanagedType.IUnknown)] out object session);
        }

        [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IControl
        {
            void GetState();
            void GetDisplayName();
            void SetDisplayName();
            void GetIconPath();
            void SetIconPath();
            void GetGroupingParam();
            void SetGroupingParam();
            void RegisterAudioSessionNotification();
            void UnregisterAudioSessionNotification();
            void GetSessionIdentifier();
            void GetSessionInstanceIdentifier();
            [PreserveSig] int GetProcessId(out uint pid);
        }

        [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface ISessionVolume
        {
            void SetMasterVolume(float value, IntPtr context);
            void GetMasterVolume(out float value);
        }
    }
}
