using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

// An owned modal window has no taskbar button. Keep resizing and maximizing,
// but don't let Windows park a separately minimized dialog on the desktop.
sealed class StudyDialog:Window {
    const int WindowStyleIndex=-16,MinBox=0x20000;
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")]
    static extern int GetStyle(IntPtr hwnd,int index);
    [DllImport("user32.dll",EntryPoint="SetWindowLongW")]
    static extern int SetStyle(IntPtr hwnd,int index,int value);
    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,uint flags);
    internal static bool HasMinButton(IntPtr hwnd)=>(GetStyle(hwnd,WindowStyleIndex)&MinBox)!=0;
    protected override void OnSourceInitialized(EventArgs e){
        base.OnSourceInitialized(e);
        var hwnd=new WindowInteropHelper(this).Handle;
        HwndSource.FromHwnd(hwnd).AddHook(Filter);
        SetStyle(hwnd,WindowStyleIndex,GetStyle(hwnd,WindowStyleIndex)&~MinBox);
        // FRAMECHANGED | NOACTIVATE | NOZORDER | NOMOVE | NOSIZE
        SetWindowPos(hwnd,IntPtr.Zero,0,0,0,0,0x37);
    }
    static IntPtr Filter(IntPtr hwnd,int msg,IntPtr wParam,IntPtr lParam,ref bool handled){
        if(msg==0x0112&&(wParam.ToInt64()&0xfff0)==0xf020)handled=true; // SC_MINIMIZE
        return IntPtr.Zero;
    }
}
