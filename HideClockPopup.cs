// Hides the small date and time popup that appears when the pointer rests on the
// taskbar clock. Clicking and right-clicking the clock work as usual, and so do
// the popups of every other taskbar icon.
//
// It waits for Windows to announce that a taskbar popup was shown, and hides it if the
// pointer is on a clock. It does not hook the mouse or change any setting.
// Build it with build.bat.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

static class HideClockPopup
{
    // How the clock button's name starts. Change this if Windows is not in English.
    const string ClockName = "Clock";
    const int LookupSeconds = 5;

    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr Window; public uint Message; public IntPtr W, L; public uint Time; public POINT Point; }
    struct Area { public int Left, Top, Right, Bottom; }
    delegate void WinEventProc(IntPtr hook, uint type, IntPtr window, int item, int child, uint thread, uint time);

    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint first, uint last, IntPtr module, WinEventProc proc, uint process, uint thread, uint flags);
    [DllImport("user32.dll")] static extern int GetMessage(out MSG message, IntPtr window, uint first, uint last);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string title);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr window, StringBuilder name, int size);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr window, uint relation);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT point);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr window, int command);
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr context);

    const uint EVENT_OBJECT_SHOW = 0x8002;
    static WinEventProc onShow;   // Kept here so it is never garbage collected.
    static volatile Area[] clocks = new Area[0];

    [MTAThread]
    static void Main()
    {
        bool first;
        using (new Mutex(true, "Local\\ClockTooltip", out first))
        {
            if (!first) return;
            SetProcessDpiAwarenessContext(new IntPtr(-4));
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
        string owner = ClassOf(GetWindow(window, 4));
        if (owner != "Shell_TrayWnd" && owner != "Shell_SecondaryTrayWnd") return;
        POINT pointer;
        if (!GetCursorPos(out pointer)) return;
        foreach (Area clock in clocks)
        {
            if (pointer.X >= clock.Left && pointer.X < clock.Right && pointer.Y >= clock.Top && pointer.Y < clock.Bottom)
            {
                ShowWindowAsync(window, 0);
                return;
            }
        }
    }

    static readonly StringBuilder className = new StringBuilder(64);

    static string ClassOf(IntPtr window)
    {
        className.Length = 0;
        GetClassName(window, className, className.Capacity);
        return className.ToString();
    }

    // The clock's position shifts as the time gets wider or narrower, and taskbars come and go.
    static void TrackClocks()
    {
        var automation = (IUIAutomation)new CUIAutomation();
        IntPtr isButton;
        automation.CreatePropertyCondition(UIA_ControlType, UIA_Button, out isButton);
        while (true)
        {
            clocks = FindClocks(automation, isButton);
            Thread.Sleep(LookupSeconds * 1000);
        }
    }

    static Area[] FindClocks(IUIAutomation automation, IntPtr isButton)
    {
        var found = new List<Area>();
        foreach (string bar in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" })
        {
            IntPtr window = IntPtr.Zero;
            while ((window = FindWindowEx(IntPtr.Zero, window, bar, null)) != IntPtr.Zero)
            {
                IUIAutomationElement taskbar = null;
                IUIAutomationElementArray buttons = null;
                try
                {
                    automation.ElementFromHandle(window, out taskbar);
                    taskbar.FindAll(TreeScope_Descendants, isButton, out buttons);
                    int count;
                    buttons.GetLength(out count);
                    for (int i = 0; i < count; i++)
                    {
                        IUIAutomationElement button;
                        buttons.GetElement(i, out button);
                        try { AddIfClock(button, found); }
                        finally { Marshal.ReleaseComObject(button); }
                    }
                }
                catch (Exception) { }   // The taskbar is restarting. The next pass finds it again.
                finally
                {
                    if (buttons != null) Marshal.ReleaseComObject(buttons);
                    if (taskbar != null) Marshal.ReleaseComObject(taskbar);
                }
            }
        }
        return found.ToArray();
    }

    static void AddIfClock(IUIAutomationElement button, List<Area> found)
    {
        object type, name, bounds;
        button.GetCurrentPropertyValue(UIA_ClassName, out type);
        if (!((string)type).StartsWith("SystemTray.", StringComparison.Ordinal)) return;
        button.GetCurrentPropertyValue(UIA_Name, out name);
        if (!((string)name).StartsWith(ClockName, StringComparison.OrdinalIgnoreCase)) return;
        button.GetCurrentPropertyValue(UIA_BoundingRectangle, out bounds);
        var box = (double[])bounds;   // Left, top, width, height.
        if (box[2] <= 0 || box[3] <= 0) return;
        Area area;
        area.Left = (int)box[0];
        area.Top = (int)box[1];
        area.Right = (int)(box[0] + box[2]);
        area.Bottom = (int)(box[1] + box[3]);
        found.Add(area);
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
