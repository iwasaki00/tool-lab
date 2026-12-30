using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.IO;

// IFileOpenDialog inherits IModalWindow and IFileDialog. Keep native vtable order.
sealed class StudioFolder:IDisposable {
    [ComImport,Guid("42f85136-db7e-439c-85f1-e4075d135fc8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Dialog {
        [PreserveSig] int Show(IntPtr hwnd);
        void SetFileTypes();void SetFileTypeIndex();void GetFileTypeIndex();void Advise();void Unadvise();
        void SetOptions(uint flags);void GetOptions(out uint flags);
        void SetDefaultFolder();void SetFolder(Item item);void GetFolder();void GetCurrentSelection();
        void SetFileName();void GetFileName();void SetTitle([MarshalAs(UnmanagedType.LPWStr)]string text);
        void SetOkButtonLabel();void SetFileNameLabel();void GetResult(out Item item);
    }
    [ComImport,Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Item {
        void BindToHandler();void GetParent();
        void GetDisplayName(uint type,[MarshalAs(UnmanagedType.LPWStr)]out string name);
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,PreserveSig=false)]
    static extern void SHCreateItemFromParsingName(string name,IntPtr context,ref Guid iid,out Item item);
    public string Description="フォルダを選択",SelectedPath="";
    public DialogResult ShowDialog(IWin32Window owner=null){
        var dialog=(Dialog)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")));
        Item initial=null,result=null;
        try{
            uint flags;dialog.GetOptions(out flags);dialog.SetOptions(flags|0x20|0x40|0x800);
            dialog.SetTitle(Description);
            if(Directory.Exists(SelectedPath)){
                Guid iid=typeof(Item).GUID;
                SHCreateItemFromParsingName(SelectedPath,IntPtr.Zero,ref iid,out initial);
                dialog.SetFolder(initial);
            }
            int hr=dialog.Show(owner==null?IntPtr.Zero:owner.Handle);
            if(hr==unchecked((int)0x800704C7))return DialogResult.Cancel;
            Marshal.ThrowExceptionForHR(hr);
            dialog.GetResult(out result);result.GetDisplayName(0x80058000,out SelectedPath);return DialogResult.OK;
        }catch(COMException){
            using(var fallback=new System.Windows.Forms.FolderBrowserDialog{Description=Description,SelectedPath=SelectedPath}){
                var answer=fallback.ShowDialog(owner);SelectedPath=fallback.SelectedPath;return answer;
            }
        }finally{
            if(initial!=null)Marshal.ReleaseComObject(initial);
            if(result!=null)Marshal.ReleaseComObject(result);
            Marshal.ReleaseComObject(dialog);
        }
    }
    public void Dispose(){}
}