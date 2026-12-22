// Hides the small date and time popup that appears when the pointer rests on the
// taskbar clock. Clicking and right-clicking the clock work as usual, and so do
// the popups of every other taskbar icon.
//
// It waits for Windows to announce that a taskbar popup was shown, and hides it if the
// pointer is on a clock. It does not hook the mouse or change any setting.
// Build it with build.bat.

using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

static class HideClockPopup
{
    // How the clock button's name starts. Change this if Windows is not in English.
    const string ClockName = "Clock";
    const int LookupSeconds = 60, RetrySeconds = 3;

    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr Window; public uint Message; public IntPtr W, L; public uint Time; public POINT Point; }
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
    // A clock's edges, measured from the right end of its taskbar.
    class Span { public int Left, Right; }
    delegate void WinEventProc(IntPtr hook, uint type, IntPtr window, int item, int child, uint thread, uint time);

    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint first, uint last, IntPtr module, WinEventProc proc, uint process, uint thread, uint flags);
    [DllImport("user32.dll")] static extern int GetMessage(out MSG message, IntPtr window, uint first, uint last);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string title);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr window, StringBuilder name, int size);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr window, uint relation);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out RECT rect);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT point);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr window, int command);
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr context);

    const uint EVENT_OBJECT_SHOW = 0x8002;
    static WinEventProc onShow;   // Kept here so it is never garbage collected.
    // The last known positions. They are kept when a lookup finds nothing.
    static volatile Span mainClock, otherClock;

    [MTAThread]
    static void Main(string[] arguments)
    {
        SetProcessDpiAwarenessContext(new IntPtr(-4));
        if (arguments.Length > 0 && arguments[0] == "--find") { PrintClocks(); return; }
        bool first;
        using (new Mutex(true, "Local\\ClockTooltip", out first))
        {
            if (!first) return;
            var finder = new Thread(TrackClocks, 256 * 1024);
            finder.IsBackground = true;
            finder.Start();
            onShow = OnShow;
            SetWinEventHook(EVENT_OBJECT_SHOW, EVENT_OBJECT_SHOW, IntPtr.Zero, onShow, 0, 0, 2);
            MSG message;
            while (GetMessage(out message, IntPtr.Zero, 0, 0) > 0) { }
        }
    }

    static void OnShow(IntPtr hook, uint type, IntPtr window, int item, int child, uint thread, uint time)
    {
        if (item != 0 || window == IntPtr.Zero || ClassOf(window) != "Xaml_WindowedPopupClass") return;
        // Hover popups belong to the taskbar window. The right-click menu is the same kind of
        // window but has no owner, so it is left alone.
        IntPtr bar = GetWindow(window, 4);
        string owner = ClassOf(bar);
        if (owner != "Shell_TrayWnd" && owner != "Shell_SecondaryTrayWnd") return;
        Span clock = owner == "Shell_TrayWnd" ? mainClock : otherClock ?? mainClock;
        POINT pointer;
        RECT area;
        if (clock == null || !GetCursorPos(out pointer) || !GetWindowRect(bar, out area)) return;
        if (pointer.X >= area.Right - clock.Left && pointer.X < area.Right - clock.Right
            && pointer.Y >= area.Top && pointer.Y < area.Bottom) ShowWindowAsync(window, 0);
    }

    static readonly StringBuilder className = new StringBuilder(64);

    static string ClassOf(IntPtr window)
    {
        className.Length = 0;
        GetClassName(window, className, className.Capacity);
        return className.ToString();
    }

    // The clock's position shifts a little as the time gets wider or narrower.
    static void TrackClocks()
    {
        while (true)
        {
            bool found = false;
            try
            {
                foreach (string line in AskFinder().Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string[] part = line.Split(' ');
                    var span = new Span { Left = int.Parse(part[1]), Right = int.Parse(part[2]) };
                    if (part[0] == "Shell_TrayWnd") mainClock = span; else otherClock = span;
                    found = true;
                }
            }
            catch (Exception) { }   // Try again shortly.
            Thread.Sleep((found ? LookupSeconds : RetrySeconds) * 1000);
        }
    }

    // Asking where a taskbar button is happens in a separate copy of this program that exits
    // right after. Windows sometimes reports an empty taskbar to programs that stay connected
    // to it, and this also keeps the memory use down.
    static string AskFinder()
    {
        var start = new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, "--find");
        start.UseShellExecute = false;
        start.RedirectStandardOutput = true;
        using (Process finder = Process.Start(start))
        {
            var answer = finder.StandardOutput.ReadToEndAsync();
            if (finder.WaitForExit(10000)) return answer.Result;
            finder.Kill();
            return "";
        }
    }

    // Runs in the short-lived copy: prints each taskbar's name and its clock's edges.
    static void PrintClocks()
    {
        var automation = (IUIAutomation)new CUIAutomation();
        IntPtr isButton;
        automation.CreatePropertyCondition(UIA_ControlType, UIA_Button, out isButton);
        foreach (string bar in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" })
        {
            IntPtr window = IntPtr.Zero;
            while ((window = FindWindowEx(IntPtr.Zero, window, bar, null)) != IntPtr.Zero)
            {
                RECT area;
                if (!GetWindowRect(window, out area)) continue;
                IUIAutomationElement taskbar;
                IUIAutomationElementArray buttons;
                automation.ElementFromHandle(window, out taskbar);
                taskbar.FindAll(TreeScope_Descendants, isButton, out buttons);
                int count;
                buttons.GetLength(out count);
                for (int i = 0; i < count; i++)
                {
                    IUIAutomationElement button;
                    object type, name, bounds;
                    buttons.GetElement(i, out button);
                    button.GetCurrentPropertyValue(UIA_ClassName, out type);
                    if (!((string)type).StartsWith("SystemTray.", StringComparison.Ordinal)) continue;
                    button.GetCurrentPropertyValue(UIA_Name, out name);
                    if (!((string)name).StartsWith(ClockName, StringComparison.OrdinalIgnoreCase)) continue;
                    button.GetCurrentPropertyValue(UIA_BoundingRectangle, out bounds);
                    var box = (double[])bounds;   // Left, top, width, height.
                    if (box[2] > 0) Console.WriteLine("{0} {1} {2}", bar, area.Right - (int)box[0], area.Right - (int)(box[0] + box[2]));
                }
            }
        }
    }

    // Windows' own UI Automation, declared by hand because the .NET wrapper uses far more
    // memory. Methods must stay in this order; the unused ones only hold their place.
    const int UIA_BoundingRectangle = 30001, UIA_ControlType = 30003, UIA_Name = 30005, UIA_ClassName = 30012;
    const int UIA_Button = 50000;
    const int TreeScope_Descendants = 4;

    [ComImport, Guid("ff48dba4-60ef-4201-aa87-54103eef594e")] class CUIAutomation { }

    [ComImport, Guid("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IUIAutomation
    {
        void CompareElements(); void CompareRuntimeIds(); void GetRootElement();
        void ElementFromHandle(IntPtr window, out IUIAutomationElement element);
        void ElementFromPoint(); void GetFocusedElement(); void GetRootElementBuildCache();
        void ElementFromHandleBuildCache(); void ElementFromPointBuildCache(); void GetFocusedElementBuildCache();
        void CreateTreeWalker(); void GetControlViewWalker(); void GetContentViewWalker(); void GetRawViewWalker();
        void GetRawViewCondition(); void GetControlViewCondition(); void GetContentViewCondition();
        void CreateCacheRequest(); void CreateTrueCondition(); void CreateFalseCondition();
        void CreatePropertyCondition(int property, [MarshalAs(UnmanagedType.Struct)] object value, out IntPtr condition);
    }

    [ComImport, Guid("d22108aa-8ac5-49a5-837b-37bbb3d7591e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IUIAutomationElement
    {
        void SetFocus(); void GetRuntimeId(); void FindFirst();
        void FindAll(int scope, IntPtr condition, out IUIAutomationElementArray found);
        void FindFirstBuildCache(); void FindAllBuildCache(); void BuildUpdatedCache();
        void GetCurrentPropertyValue(int property, [MarshalAs(UnmanagedType.Struct)] out object value);
    }

    [ComImport, Guid("14314595-b4bc-4055-95f2-58f2e42c9855"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IUIAutomationElementArray
    {
        void GetLength(out int length);
        void GetElement(int index, out IUIAutomationElement element);
    }
}
