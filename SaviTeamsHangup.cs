using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

public static class SaviTeamsHangup {
    [StructLayout(LayoutKind.Sequential)]
    struct Registration { public ushort Page, Usage; public uint Flags; public IntPtr Window; }
    [StructLayout(LayoutKind.Sequential)]
    struct Message { public IntPtr Window; public uint Id; public UIntPtr WParam; public IntPtr LParam; public uint Time; public int X, Y; public uint Reserved; }

    [DllImport("user32", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern IntPtr CreateWindowEx(uint style, string className, string title, uint windowStyle,
        int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);
    [DllImport("user32")]
    static extern bool DestroyWindow(IntPtr window);
    [DllImport("user32", SetLastError=true)]
    static extern bool RegisterRawInputDevices(Registration[] devices, uint count, uint entrySize);
    [DllImport("user32", CharSet=CharSet.Unicode)]
    static extern bool PeekMessage(out Message message, IntPtr window, uint minimum, uint maximum, uint filter);
    [DllImport("user32", CharSet=CharSet.Unicode)]
    static extern IntPtr DispatchMessage(ref Message message);
    [DllImport("user32", SetLastError=true)]
    static extern uint GetRawInputData(IntPtr input, uint command, IntPtr buffer, ref uint size, uint headerSize);
    [DllImport("user32", CharSet=CharSet.Unicode)]
    static extern uint GetRawInputDeviceInfo(IntPtr handle, uint command, StringBuilder name, ref uint size);

    const int SendInputKeyboard = 1;
    const uint KeyUp = 2;
    const ushort Control = 0x11;
    const ushort Shift = 0x10;
    const ushort H = 0x48;
    static long lastPress;

    delegate bool WindowCallback(IntPtr window, IntPtr state);

    [StructLayout(LayoutKind.Sequential)]
    struct Input { public uint Type; public InputData Data; }
    [StructLayout(LayoutKind.Explicit)]
    struct InputData {
        [FieldOffset(0)] public KeyboardInput Keyboard;
        [FieldOffset(0)] public MouseInput Mouse;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct KeyboardInput {
        public ushort Key, ScanCode;
        public uint Flags, Time;
        public UIntPtr ExtraInfo;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct MouseInput {
        public int X, Y;
        public uint MouseData, Flags, Time;
        public UIntPtr ExtraInfo;
    }

    [DllImport("user32")]
    static extern bool EnumWindows(WindowCallback callback, IntPtr state);
    [DllImport("user32")]
    static extern bool EnumChildWindows(IntPtr window, WindowCallback callback, IntPtr state);
    [DllImport("user32")]
    static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32")]
    static extern bool IsIconic(IntPtr window);
    [DllImport("user32")]
    static extern bool ShowWindowAsync(IntPtr window, int command);
    [DllImport("user32")]
    static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32")]
    static extern IntPtr GetForegroundWindow();
    [DllImport("user32")]
    static extern uint GetWindowThreadProcessId(IntPtr window, IntPtr processId);
    [DllImport("kernel32")]
    static extern uint GetCurrentThreadId();
    [DllImport("user32", SetLastError=true)]
    static extern bool AttachThreadInput(uint attach, uint attachTo, bool attachQueues);
    [DllImport("user32")]
    static extern bool BringWindowToTop(IntPtr window);
    [DllImport("user32", CharSet=CharSet.Unicode)]
    static extern int GetClassName(IntPtr window, StringBuilder name, int capacity);
    [DllImport("user32", SetLastError=true)]
    static extern uint SendInput(uint count, Input[] inputs, int size);

    public static int Main(string[] args) {
        int seconds = 0;
        if (args.Length > 1 || (args.Length == 1 && (!int.TryParse(args[0], out seconds) || seconds <= 0))) {
            Console.Error.WriteLine("Usage: SaviTeamsHangup [seconds]");
            return 2;
        }

        bool firstInstance;
        using (var instance = new Mutex(true, @"Local\SaviTeamsHangup", out firstInstance)) {
            if (!firstInstance) {
                Console.Error.WriteLine("Savi Teams Hang-up is already running.");
                return 1;
            }
            return Run(seconds);
        }
    }

    static int Run(int seconds) {
        IntPtr window = CreateWindowEx(0, "STATIC", "Savi call button check", 0, 0, 0, 0, 0,
            IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        if (window == IntPtr.Zero) {
            Console.WriteLine("Could not create Windows input listener ({0}).", Marshal.GetLastWin32Error());
            return 1;
        }
        try {
            var registrations = new[] {
                new Registration { Page = 0xFFA0, Usage = 0x0001, Flags = 0x100, Window = window }
            };
            if (!RegisterRawInputDevices(registrations, (uint)registrations.Length, (uint)Marshal.SizeOf(typeof(Registration)))) {
                Console.WriteLine("Could not register Windows input listener ({0}).", Marshal.GetLastWin32Error());
                return 1;
            }
            Console.WriteLine("Savi Teams Hang-up is running. Press Ctrl+C here to stop it.");
            var elapsed = System.Diagnostics.Stopwatch.StartNew();
            while (seconds == 0 || elapsed.Elapsed.TotalSeconds < seconds) {
                Message message;
                while (PeekMessage(out message, window, 0, 0, 1)) {
                    if (message.Id == 0x00FF) Read(message.LParam);
                    DispatchMessage(ref message);
                }
                Thread.Sleep(20);
            }
        } finally {
            DestroyWindow(window);
        }
        return 0;
    }

    static void Read(IntPtr input) {
        const uint dataCommand = 0x10000003;
        const uint nameCommand = 0x20000007;
        uint header = (uint)(8 + 2 * IntPtr.Size);
        uint size = 0;
        if (GetRawInputData(input, dataCommand, IntPtr.Zero, ref size, header) == uint.MaxValue ||
            size < header + 8 || size > 65536) return;
        IntPtr buffer = Marshal.AllocHGlobal((int)size);
        try {
            uint read = GetRawInputData(input, dataCommand, buffer, ref size, header);
            if (read == uint.MaxValue || read < header + 8 || Marshal.ReadInt32(buffer) != 2) return;
            IntPtr device = Marshal.ReadIntPtr(buffer, 8);
            uint len = 0;
            GetRawInputDeviceInfo(device, nameCommand, null, ref len);
            if (len == 0 || len > 8192) return;
            var name = new StringBuilder((int)len);
            if (GetRawInputDeviceInfo(device, nameCommand, name, ref len) == uint.MaxValue) return;
            string path = name.ToString();
            if (path.IndexOf("VID_047F&PID_AC01", StringComparison.OrdinalIgnoreCase) < 0) return;
            if (path.IndexOf("&Col03#", StringComparison.OrdinalIgnoreCase) < 0) return;
            int offset = (int)header + 8;
            int reportSize = Marshal.ReadInt32(buffer, (int)header);
            int count = Marshal.ReadInt32(buffer, (int)header + 4);
            if (count <= 0 || reportSize <= 0 || count > (read - offset) / reportSize) return;
            if (reportSize < 2) return;
            for (int i = 0; i < count; i++) {
                int start = offset + i * reportSize;
                // The Savi 7xx sets bit 0x10 on its short Call press,
                // alongside bits for the currently selected audio line.
                if (Marshal.ReadByte(buffer, start) == 0x04 &&
                    (Marshal.ReadByte(buffer, start + 1) & 0x10) != 0) {
                    LeaveTeamsMeeting();
                }
            }
        } finally {
            Marshal.FreeHGlobal(buffer);
        }
    }

    static void LeaveTeamsMeeting() {
        long now = System.Diagnostics.Stopwatch.GetTimestamp();
        if (lastPress != 0 && now - lastPress < System.Diagnostics.Stopwatch.Frequency) return;
        lastPress = now;

        IntPtr meeting = FindTeamsMeeting();
        if (meeting == IntPtr.Zero) {
            Console.WriteLine("Call button received. No single Teams meeting window was available.");
            return;
        }

        if (!ActivateMeeting(meeting)) {
            Console.WriteLine("Call button received. Windows kept the Teams meeting in the background.");
            return;
        }

        var shortcut = new[] {
            MakeKey(Control, 0), MakeKey(Shift, 0), MakeKey(H, 0),
            MakeKey(H, KeyUp), MakeKey(Shift, KeyUp), MakeKey(Control, KeyUp)
        };
        uint sent = SendInput((uint)shortcut.Length, shortcut, Marshal.SizeOf(typeof(Input)));
        Console.WriteLine(sent == shortcut.Length
            ? "Sent Leave to the Teams meeting."
            : "Windows did not accept the Teams shortcut.");
    }

    static bool ActivateMeeting(IntPtr meeting) {
        if (IsIconic(meeting)) ShowWindowAsync(meeting, 9);
        if (GetForegroundWindow() == meeting) return true;
        SetForegroundWindow(meeting);

        IntPtr foreground = GetForegroundWindow();
        if (foreground != meeting && foreground != IntPtr.Zero) {
            uint foregroundThread = GetWindowThreadProcessId(foreground, IntPtr.Zero);
            uint currentThread = GetCurrentThreadId();
            if (foregroundThread != 0 && foregroundThread != currentThread &&
                AttachThreadInput(currentThread, foregroundThread, true)) {
                try {
                    BringWindowToTop(meeting);
                    SetForegroundWindow(meeting);
                } finally {
                    AttachThreadInput(currentThread, foregroundThread, false);
                }
            }
        }

        for (int attempt = 0; attempt < 12 && GetForegroundWindow() != meeting; attempt++) {
            Thread.Sleep(25);
        }
        return GetForegroundWindow() == meeting;
    }

    static IntPtr FindTeamsMeeting() {
        var meetings = new List<IntPtr>();
        EnumWindows(delegate(IntPtr window, IntPtr state) {
            if (!IsWindowVisible(window) || ClassName(window) != "TeamsWebView") return true;
            bool hasVideoPane = false;
            EnumChildWindows(window, delegate(IntPtr child, IntPtr childState) {
                if (ClassName(child) != "TeamsVideo") return true;
                hasVideoPane = true;
                return false;
            }, IntPtr.Zero);
            if (hasVideoPane) meetings.Add(window);
            return meetings.Count < 2;
        }, IntPtr.Zero);
        return meetings.Count == 1 ? meetings[0] : IntPtr.Zero;
    }

    static string ClassName(IntPtr window) {
        var name = new StringBuilder(64);
        GetClassName(window, name, name.Capacity);
        return name.ToString();
    }

    static Input MakeKey(ushort key, uint flags) {
        return new Input {
            Type = SendInputKeyboard,
            Data = new InputData { Keyboard = new KeyboardInput { Key = key, Flags = flags } }
        };
    }
}
