// MIT License; see the repository LICENSE. Optional desktop-to-lock-screen IPC.
using System;
using System.Diagnostics;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Threading;

namespace MacintoshWallpaper
{
    // Version 1: 64-byte header, then tightly packed BGRA8. No file paths,
    // commands, handles, credentials or executable content cross this boundary.
    internal sealed unsafe class LockScreenFramePublisher : IDisposable
    {
        internal const int HeaderBytes = 64;
        internal const int MaxWidth = 4096;
        internal const int MaxHeight = 2160;
        internal static string MappingName
        {
            get { return "Local\\MacintoshWallpaper.LockScreen.Frame.v1." + Process.GetCurrentProcess().SessionId; }
        }

        private MemoryMappedFile _mapping;
        private MemoryMappedViewAccessor _view;
        private byte* _pointer;
        private long _frame;
        private readonly int _pid = Process.GetCurrentProcess().Id;
        internal int Width { get; private set; }
        internal int Height { get; private set; }
        internal bool HasFrame { get { return _frame != 0; } }

        [DllImport("kernel32.dll")]
        private static extern ulong GetTickCount64();

        internal LockScreenFramePublisher(int width, int height)
        {
            Resize(width, height);
            try
            {
                _mapping = MemoryMappedFile.CreateNew(MappingName,
                    HeaderBytes + (long)MaxWidth * MaxHeight * 4, MemoryMappedFileAccess.ReadWrite);
                _view = _mapping.CreateViewAccessor();
                byte* pointer = null;
                _view.SafeMemoryMappedViewHandle.AcquirePointer(ref pointer);
                _pointer = pointer;
                for (int i = 0; i < HeaderBytes; i++) pointer[i] = 0;
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        internal void Resize(int width, int height)
        {
            if (width < 320 || height < 180) throw new ArgumentOutOfRangeException("width");
            double scale = Math.Min(1.0, Math.Min((double)MaxWidth / width, (double)MaxHeight / height));
            Width = Math.Max(2, (int)(width * scale) / 2 * 2);
            Height = Math.Max(2, (int)(height * scale) / 2 * 2);
        }

        internal void Publish(IntPtr pixels, int pitch)
        {
            if (_pointer == null) return;
            if (pixels == IntPtr.Zero || pitch < Width * 4) throw new ArgumentException("Invalid BGRA frame.");
            Interlocked.Increment(ref *(int*)_pointer);
            *(uint*)(_pointer + 4) = 0x3144434d;
            *(uint*)(_pointer + 8) = 1;
            *(int*)(_pointer + 12) = Width;
            *(int*)(_pointer + 16) = Height;
            *(int*)(_pointer + 20) = _pid;
            *(int*)(_pointer + 24) = 1;
            *(ulong*)(_pointer + 32) = GetTickCount64();
            *(long*)(_pointer + 40) = ++_frame;
            for (int y = 0; y < Height; y++)
                Buffer.MemoryCopy((byte*)pixels + (long)y * pitch,
                    _pointer + HeaderBytes + (long)y * Width * 4, Width * 4, Width * 4);
            Thread.MemoryBarrier();
            Interlocked.Increment(ref *(int*)_pointer);
        }

        // Keep a paused or occluded desktop's first frame available on Win+L.
        // Frame number stays unchanged so the consumer need not re-copy pixels.
        internal void Heartbeat()
        {
            if (_pointer == null || !HasFrame) return;
            Interlocked.Increment(ref *(int*)_pointer);
            *(ulong*)(_pointer + 32) = GetTickCount64();
            Thread.MemoryBarrier();
            Interlocked.Increment(ref *(int*)_pointer);
        }

        public void Dispose()
        {
            if (_pointer != null)
            {
                Interlocked.Increment(ref *(int*)_pointer);
                *(int*)(_pointer + 24) = 0;
                Thread.MemoryBarrier();
                Interlocked.Increment(ref *(int*)_pointer);
                _view.SafeMemoryMappedViewHandle.ReleasePointer();
                _pointer = null;
            }
            if (_view != null) { _view.Dispose(); _view = null; }
            if (_mapping != null) { _mapping.Dispose(); _mapping = null; }
        }
    }
}
