// MIT License; see LICENSE. Resources exist only while lock-screen output is enabled.
using System;
using System.Runtime.InteropServices;

namespace MacintoshWallpaper
{
    public unsafe partial class D3D11Renderer
    {
        private IntPtr _lockTexture, _lockView;
        private readonly IntPtr[] _lockStaging = new IntPtr[3];
        private readonly bool[] _lockPending = new bool[3];
        private int _lockWrite, _lockRead;
        private int _lockWidth, _lockHeight;
        internal long CompletedLockScreenFrames { get; private set; }
        internal long ReadbackNotReady { get; private set; }

        internal void ReleaseLockScreenResources()
        {
            SafeRelease(ref _lockView);
            for (int i = 0; i < _lockStaging.Length; i++)
            {
                SafeRelease(ref _lockStaging[i]);
                _lockPending[i] = false;
            }
            SafeRelease(ref _lockTexture);
            _lockWrite = _lockRead = 0;
            _lockWidth = _lockHeight = 0;
        }

        private void EnsureLockScreenResources(LockScreenFramePublisher publisher, bool offscreen)
        {
            int width = publisher.Width, height = publisher.Height;
            if (width != _lockWidth || height != _lockHeight) ReleaseLockScreenResources();
            _lockWidth = width;
            _lockHeight = height;
            D3D11_TEXTURE2D_DESC desc = new D3D11_TEXTURE2D_DESC
            {
                Width = (uint)width, Height = (uint)height, MipLevels = 1, ArraySize = 1,
                Format = DXGI_FORMAT_B8G8R8A8_UNORM, SampleDesc = new DXGI_SAMPLE_DESC { Count = 1 },
                Usage = D3D11_USAGE_STAGING, CPUAccessFlags = D3D11_CPU_ACCESS_READ
            };
            for (int i = 0; i < _lockStaging.Length; i++)
                if (_lockStaging[i] == IntPtr.Zero)
                    Marshal.ThrowExceptionForHR(VCall<CreateTexture2DDelegate>(_device, 5)(
                        _device, ref desc, IntPtr.Zero, out _lockStaging[i]));
            if (offscreen && _lockTexture == IntPtr.Zero)
            {
                desc.Usage = D3D11_USAGE_DEFAULT;
                desc.CPUAccessFlags = 0;
                desc.BindFlags = D3D11_BIND_RENDER_TARGET;
                Marshal.ThrowExceptionForHR(VCall<CreateTexture2DDelegate>(_device, 5)(
                    _device, ref desc, IntPtr.Zero, out _lockTexture));
                Marshal.ThrowExceptionForHR(VCall<CreateRTVDelegate>(_device, 9)(
                    _device, _lockTexture, IntPtr.Zero, out _lockView));
            }
        }

        internal void PollLockScreenFrames(LockScreenFramePublisher publisher)
        {
            for (int attempt = 0; attempt < _lockStaging.Length && _lockPending[_lockRead]; attempt++)
            {
                D3D11_MAPPED_SUBRESOURCE mapped;
                int result = _fnMap(_context, _lockStaging[_lockRead], 0, D3D11_MAP_READ, 0x100000, out mapped);
                if (result == unchecked((int)0x887a000a)) { ReadbackNotReady++; return; }
                Marshal.ThrowExceptionForHR(result);
                try { publisher.Publish(mapped.pData, (int)mapped.RowPitch); CompletedLockScreenFrames++; }
                finally { _fnUnmap(_context, _lockStaging[_lockRead], 0); }
                _lockPending[_lockRead] = false;
                _lockRead = (_lockRead + 1) % _lockStaging.Length;
            }
        }

        private bool QueueLockScreenCopy(IntPtr texture)
        {
            if (_lockPending[_lockWrite]) return false;
            VCall<CopyResourceDelegate>(_context, 47)(_context, _lockStaging[_lockWrite], texture);
            _lockPending[_lockWrite] = true;
            _lockWrite = (_lockWrite + 1) % _lockStaging.Length;
            return true;
        }

        internal void PublishLockScreenFrame(LockScreenFramePublisher publisher,
            byte[] canvas, ulong hash, FrameRenderState state, ThemeColors colors)
        {
            EnsureLockScreenResources(publisher, true);
            PollLockScreenFrames(publisher);
            if (_lockPending[_lockWrite]) return;
            UploadCanvasAndDraw(_lockView, (uint)publisher.Width, (uint)publisher.Height, canvas, hash, state, colors);
            QueueLockScreenCopy(_lockTexture);
            VCall<FlushDelegate>(_context, 111)(_context); // Submit, never wait for GPU completion.
        }

        internal void RenderFrameWithLockScreen(LockScreenFramePublisher publisher, bool capture,
            byte[] canvas, ulong hash, FrameRenderState state, ThemeColors colors)
        {
            PollLockScreenFrames(publisher);
            if (_swapChain == IntPtr.Zero || !CanSubmitDesktopFrame()) return;
            UploadCanvasAndDraw(_rtv, _width, _height, canvas, hash, state, colors);
            if (capture)
            {
                bool native = publisher.Width == (int)_width && publisher.Height == (int)_height;
                EnsureLockScreenResources(publisher, !native);
                if (native)
                {
                    Guid iid = IID_ID3D11Texture2D;
                    IntPtr backBuffer;
                    Marshal.ThrowExceptionForHR(VCall<GetBufferDelegate>(_swapChain, 9)(_swapChain, 0, ref iid, out backBuffer));
                    try { QueueLockScreenCopy(backBuffer); }
                    finally { SafeRelease(ref backBuffer); }
                }
                else
                {
                    UploadCanvasAndDraw(_lockView, (uint)publisher.Width, (uint)publisher.Height, canvas, hash, state, colors);
                    QueueLockScreenCopy(_lockTexture);
                }
            }
            PresentDesktopFrame();
            PollLockScreenFrames(publisher);
        }
    }
}
