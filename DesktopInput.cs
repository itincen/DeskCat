using System;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PocketCat
{
    internal sealed class DesktopInput : IDisposable
    {
        private const int WmInput = 0x00FF;
        private const uint ReadInput = 0x10000003;
        private const uint InputMouse = 0;
        private const uint InputKeyboard = 1;
        private const uint RegisterBackgroundInput = 0x00000100;
        private const uint RemoveRegistration = 0x00000001;
        private const ushort KeyReleased = 0x0001;
        private const ushort ExtendedKey = 0x0006;
        private const ushort AbsoluteMousePosition = 0x0001;
        private const ushort VirtualDesktopPosition = 0x0002;
        private const ushort LeftButtonPressed = 0x0001;
        private const ushort RightButtonPressed = 0x0004;
        private static readonly uint RegistrationSize = (uint)Marshal.SizeOf(typeof(RawInputDevice));
        private static readonly uint HeaderSize = (uint)Marshal.SizeOf(typeof(RawInputHeader));
        private static readonly uint PacketSize = (uint)Marshal.SizeOf(typeof(RawInputPacket));

        private InputWindow window;
        private bool disposed;
        private bool hasAbsolutePosition;
        private IntPtr absoluteMouse;
        private Point lastAbsolutePosition;

        public event Action<bool> KeyPressed;
        public event Action<int, int> MouseMoved;
        public event Action<bool> MousePressed;

        public void Start()
        {
            if (disposed)
                throw new ObjectDisposedException("DesktopInput");
            if (window != null)
                return;

            InputWindow receiver = new InputWindow(this);
            receiver.CreateHandle(new CreateParams { Parent = new IntPtr(-3) }); // HWND_MESSAGE
            RawInputDevice[] devices = CreateRegistrations(RegisterBackgroundInput, receiver.Handle);
            if (!RegisterRawInputDevices(devices, (uint)devices.Length, RegistrationSize))
            {
                Win32Exception error = new Win32Exception(Marshal.GetLastWin32Error());
                receiver.DestroyHandle();
                throw error;
            }
            window = receiver;
        }

        public void Stop()
        {
            if (window == null)
                return;

            RawInputDevice[] devices = CreateRegistrations(RemoveRegistration, IntPtr.Zero);
            RegisterRawInputDevices(devices, (uint)devices.Length, RegistrationSize);
            window.DestroyHandle();
            window = null;
            hasAbsolutePosition = false;
        }

        public void Dispose()
        {
            Stop();
            disposed = true;
        }

        private static RawInputDevice[] CreateRegistrations(uint flags, IntPtr target)
        {
            // HID Generic Desktop Controls page, mouse and keyboard collections.
            return new[]
            {
                new RawInputDevice { UsagePage = 1, Usage = 2, Flags = flags, Target = target },
                new RawInputDevice { UsagePage = 1, Usage = 6, Flags = flags, Target = target }
            };
        }

        private void HandleInput(IntPtr input)
        {
            uint size = PacketSize;
            RawInputPacket packet;
            uint read = GetRawInputData(input, ReadInput, out packet, ref size, HeaderSize);
            if (read == uint.MaxValue || read < HeaderSize)
                return;

            if (packet.Header.Type == InputKeyboard && read >= HeaderSize + 16)
                HandleKeyboard(packet.Payload.Keyboard);
            else if (packet.Header.Type == InputMouse && read >= HeaderSize + 24)
                HandleMouse(packet.Payload.Mouse, packet.Header.Device);
        }

        private void HandleKeyboard(RawKeyboard keyboard)
        {
            if ((keyboard.Flags & KeyReleased) != 0 || keyboard.ScanCode == 0xFF || keyboard.VirtualKey >= 0xFF)
                return;

            Action<bool> handler = KeyPressed;
            if (handler == null)
                return;

            bool extended = (keyboard.Flags & ExtendedKey) != 0;
            // Ignore the fabricated left shift packet generated with Print Screen.
            if (extended && keyboard.ScanCode == 0x2A)
                return;

            // The scan code places a key on the desk without translating it to typed text.
            ushort scan = keyboard.ScanCode;
            bool right = extended
                ? scan != 0x5B // Left Windows key
                : (scan >= 0x07 && scan <= 0x0E) || // 6 through Backspace
                  (scan >= 0x15 && scan <= 0x1C) || // Y through Enter
                  (scan >= 0x23 && scan <= 0x28) || scan == 0x2B || // H through quote, and backslash
                  (scan >= 0x31 && scan <= 0x37) || // N through right Shift and numpad multiply
                  (scan >= 0x41 && scan <= 0x53) || scan == 0x57 || scan == 0x58;
            handler(right);
        }

        private void HandleMouse(RawMouse mouse, IntPtr device)
        {
            Point delta = new Point(mouse.X, mouse.Y);
            if ((mouse.Flags & AbsoluteMousePosition) != 0)
            {
                Rectangle desktop = (mouse.Flags & VirtualDesktopPosition) != 0
                    ? SystemInformation.VirtualScreen
                    : new Rectangle(Point.Empty, SystemInformation.PrimaryMonitorSize);
                Point position = new Point(
                    desktop.Left + (int)(mouse.X * (long)desktop.Width / 65535),
                    desktop.Top + (int)(mouse.Y * (long)desktop.Height / 65535));
                delta = hasAbsolutePosition && absoluteMouse == device
                    ? new Point(position.X - lastAbsolutePosition.X, position.Y - lastAbsolutePosition.Y)
                    : Point.Empty;
                hasAbsolutePosition = true;
                absoluteMouse = device;
                lastAbsolutePosition = position;
            }

            Action<int, int> motion = MouseMoved;
            if (motion != null && !delta.IsEmpty)
                motion(delta.X, delta.Y);

            Action<bool> button = MousePressed;
            if (button == null)
                return;
            if ((mouse.ButtonFlags & LeftButtonPressed) != 0)
                button(false);
            if ((mouse.ButtonFlags & RightButtonPressed) != 0)
                button(true);
        }

        private sealed class InputWindow : NativeWindow
        {
            private readonly DesktopInput receiver;

            public InputWindow(DesktopInput receiver)
            {
                this.receiver = receiver;
            }

            protected override void WndProc(ref Message message)
            {
                // The default procedure releases foreground raw-input messages.
                try
                {
                    if (message.Msg == WmInput)
                        receiver.HandleInput(message.LParam);
                }
                finally
                {
                    base.WndProc(ref message);
                }
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RawInputDevice
        {
            public ushort UsagePage;
            public ushort Usage;
            public uint Flags;
            public IntPtr Target;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RawInputHeader
        {
            public uint Type;
            public uint Size;
            public IntPtr Device;
            public IntPtr Parameter;
        }

        [StructLayout(LayoutKind.Explicit, Size = 24)]
        private struct RawMouse
        {
            [FieldOffset(0)] public ushort Flags;
            [FieldOffset(4)] public ushort ButtonFlags;
            [FieldOffset(12)] public int X;
            [FieldOffset(16)] public int Y;
        }

        [StructLayout(LayoutKind.Explicit, Size = 16)]
        private struct RawKeyboard
        {
            [FieldOffset(0)] public ushort ScanCode;
            [FieldOffset(2)] public ushort Flags;
            [FieldOffset(6)] public ushort VirtualKey;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct RawInputPayload
        {
            [FieldOffset(0)] public RawMouse Mouse;
            [FieldOffset(0)] public RawKeyboard Keyboard;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RawInputPacket
        {
            public RawInputHeader Header;
            public RawInputPayload Payload;
        }

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool RegisterRawInputDevices([In] RawInputDevice[] devices, uint count, uint size);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint GetRawInputData(IntPtr input, uint command, out RawInputPacket data,
            ref uint size, uint headerSize);
    }
}
