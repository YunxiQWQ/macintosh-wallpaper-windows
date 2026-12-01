// MIT License. Keep each surface on its display adapter and avoid queuing GPU work.
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MacintoshWallpaper
{
    public unsafe partial class D3D11Renderer
    {
        [DllImport("dxgi.dll")] private static extern int CreateDXGIFactory1(ref Guid iid, out IntPtr factory);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct OutputDescription
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
            public int Left, Top, Right, Bottom, Attached;
            public uint Rotation;
            public IntPtr Monitor;
        }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct AdapterDescription
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Name;
            public uint Vendor, Device, Subsystem, Revision;
            public UIntPtr VideoMemory, SystemMemory, SharedMemory;
            public uint LuidLow;
            public int LuidHigh;
            public uint Flags;
        }
        [StructLayout(LayoutKind.Sequential)] private struct QueryDescription { public uint Type, Flags; }
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int EnumAdapterDelegate(IntPtr self, uint index, out IntPtr adapter);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int EnumOutputDelegate(IntPtr self, uint index, out IntPtr output);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int OutputDescriptionDelegate(IntPtr self, out OutputDescription desc);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int AdapterDescriptionDelegate(IntPtr self, out AdapterDescription desc);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int CreateQueryDelegate(IntPtr self, ref QueryDescription desc, out IntPtr query);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate void EndQueryDelegate(IntPtr self, IntPtr query);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int GetQueryDataDelegate(IntPtr self, IntPtr query, IntPtr data, uint bytes, uint flags);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate void FlushDelegate(IntPtr self);

        private IntPtr _frameQuery;
        private bool _framePending;
        internal string DisplayAdapterName { get; private set; }
        internal long SubmittedFrames { get; private set; }
        internal long SkippedBusyFrames { get; private set; }
        internal double WorstPresentMilliseconds { get; private set; }

        private IntPtr FindDisplayAdapter(IntPtr window)
        {
            DisplayAdapterName = "Default adapter";
            Guid iid = new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
            IntPtr factory = IntPtr.Zero;
            if (CreateDXGIFactory1(ref iid, out factory) < 0) return IntPtr.Zero;
            IntPtr monitor = MonitorFromWindow(window, 2);
            try
            {
                for (uint i = 0; i < 16; i++)
                {
                    IntPtr adapter;
                    if (VCall<EnumAdapterDelegate>(factory, 12)(factory, i, out adapter) < 0) break;
                    bool selected = false;
                    try
                    {
                        for (uint j = 0; j < 32; j++)
                        {
                            IntPtr output;
                            if (VCall<EnumOutputDelegate>(adapter, 7)(adapter, j, out output) < 0) break;
                            try
                            {
                                OutputDescription desc;
                                if (VCall<OutputDescriptionDelegate>(output, 7)(output, out desc) >= 0 && desc.Monitor == monitor)
                                {
                                    AdapterDescription info;
                                    if (VCall<AdapterDescriptionDelegate>(adapter, 10)(adapter, out info) >= 0) DisplayAdapterName = info.Name;
                                    selected = true;
                                    return adapter;
                                }
                            }
                            finally { SafeRelease(ref output); }
                        }
                    }
                    finally { if (!selected) SafeRelease(ref adapter); }
                }
            }
            finally { SafeRelease(ref factory); }
            return IntPtr.Zero;
        }

        private bool CanSubmitDesktopFrame()
        {
            if (_frameQuery == IntPtr.Zero)
            {
                var desc = new QueryDescription { Type = 0, Flags = 0 }; // D3D11_QUERY_EVENT
                if (VCall<CreateQueryDelegate>(_device, 24)(_device, ref desc, out _frameQuery) < 0) return false;
            }
            if (_framePending && VCall<GetQueryDataDelegate>(_context, 29)(_context, _frameQuery, IntPtr.Zero, 0, 1) != 0)
            {
                SkippedBusyFrames++;
                return false;
            }
            _framePending = false;
            return true;
        }

        private void PresentDesktopFrame()
        {
            VCall<EndQueryDelegate>(_context, 28)(_context, _frameQuery);
            _framePending = true;
            long start = Stopwatch.GetTimestamp();
            int result = _fnPresent(_swapChain, 0, 8); // DXGI_PRESENT_DO_NOT_WAIT
            double elapsed = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
            WorstPresentMilliseconds = Math.Max(WorstPresentMilliseconds, elapsed);
            if (result == unchecked((int)0x887a000a)) VCall<FlushDelegate>(_context, 111)(_context);
            else if (result >= 0) SubmittedFrames++;
        }
    }
}
