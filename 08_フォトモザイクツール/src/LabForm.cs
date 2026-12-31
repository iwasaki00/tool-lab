using System;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;

// The assembly owns these two icons for the application lifetime.
// Windows borrows the handles, so closing a viewer must not dispose them.
internal class LabForm : Form {
    static readonly Icon Large = ReadIcon(SystemInformation.IconSize);
    static readonly Icon Small = ReadIcon(SystemInformation.SmallIconSize);

    static Icon ReadIcon(Size size) {
        using (var stream = typeof(LabForm).Assembly.GetManifestResourceStream("PhotoMosaicLab.ico"))
            return stream == null ? null : new Icon(stream, size);
    }

    [DllImport("user32.dll", CharSet=CharSet.Auto)]
    static extern IntPtr SendMessage(IntPtr window, int message, IntPtr kind, IntPtr icon);

    public LabForm() {
        if (Large != null) Icon = Large;
    }

    protected override void OnHandleCreated(EventArgs e) {
        base.OnHandleCreated(e);
        // Select the dedicated small frame instead of downscaling a large icon.
        if (Small != null && ShowIcon)
            SendMessage(Handle, 0x80 /* WM_SETICON */, IntPtr.Zero, Small.Handle);
    }
}
