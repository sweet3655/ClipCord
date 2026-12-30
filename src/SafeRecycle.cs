using System;
using System.IO;
using System.Runtime.InteropServices;

namespace CordShelf
{
    // Windows 10+. Refuse ambiguous targets. A temporary hard link protects
    // against a shell provider silently substituting a permanent delete.
    public static class SafeRecycle
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool CreateHardLink(string link, string existing, IntPtr security);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        static extern void SHCreateItemFromParsingName(string path, IntPtr context, ref Guid iid, out IntPtr item);

        [ComImport, Guid("947AAB5F-0A5C-4C13-B4D6-4BF7836FC9F8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFileOperation
        {
            void Advise(); void Unadvise();
            void SetOperationFlags(uint flags);
            void SetProgressMessage(); void SetProgressDialog(); void SetProperties(); void SetOwnerWindow();
            void ApplyPropertiesToItem(); void ApplyPropertiesToItems();
            void RenameItem(); void RenameItems(); void MoveItem(); void MoveItems(); void CopyItem(); void CopyItems();
            void DeleteItem(IntPtr item, [MarshalAs(UnmanagedType.Interface)] IProgress sink);
            void DeleteItems(); void NewItem();
            void PerformOperations();
            void GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)] out bool aborted);
        }

        [ComVisible(true), Guid("04B0F1A7-9490-44BC-96E1-4296A31252E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IProgress
        {
            void StartOperations(); void FinishOperations(int result);
            void PreRenameItem(uint flags, IntPtr item, IntPtr name);
            void PostRenameItem(uint flags, IntPtr item, IntPtr name, int result, IntPtr target);
            void PreMoveItem(uint flags, IntPtr item, IntPtr folder, IntPtr name);
            void PostMoveItem(uint flags, IntPtr item, IntPtr folder, IntPtr name, int result, IntPtr target);
            void PreCopyItem(uint flags, IntPtr item, IntPtr folder, IntPtr name);
            void PostCopyItem(uint flags, IntPtr item, IntPtr folder, IntPtr name, int result, IntPtr target);
            [PreserveSig] int PreDeleteItem(uint flags, IntPtr item);
            void PostDeleteItem(uint flags, IntPtr item, int result, IntPtr recycled);
            void PreNewItem(uint flags, IntPtr folder, IntPtr name);
            void PostNewItem(uint flags, IntPtr folder, IntPtr name, IntPtr template, uint attributes, int result, IntPtr target);
            void UpdateProgress(uint total, uint done);
            void ResetTimer(); void PauseTimer(); void ResumeTimer();
        }

        [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
        public sealed class Progress : IProgress
        {
            internal bool Recycled;
            public int PreDeleteItem(uint flags, IntPtr item)
            {
                return (flags & 0x80) != 0 ? 0 : unchecked((int)0x80004004);
            }
            public void PostDeleteItem(uint flags, IntPtr item, int result, IntPtr recycled)
            {
                Recycled = result >= 0 && recycled != IntPtr.Zero;
            }
            public void StartOperations() { }
            public void FinishOperations(int result) { }
            public void PreRenameItem(uint f, IntPtr a, IntPtr b) { }
            public void PostRenameItem(uint f, IntPtr a, IntPtr b, int r, IntPtr t) { }
            public void PreMoveItem(uint f, IntPtr a, IntPtr b, IntPtr c) { }
            public void PostMoveItem(uint f, IntPtr a, IntPtr b, IntPtr c, int r, IntPtr t) { }
            public void PreCopyItem(uint f, IntPtr a, IntPtr b, IntPtr c) { }
            public void PostCopyItem(uint f, IntPtr a, IntPtr b, IntPtr c, int r, IntPtr t) { }
            public void PreNewItem(uint f, IntPtr a, IntPtr b) { }
            public void PostNewItem(uint f, IntPtr a, IntPtr b, IntPtr c, uint attr, int r, IntPtr t) { }
            public void UpdateProgress(uint total, uint done) { }
            public void ResetTimer() { }
            public void PauseTimer() { }
            public void ResumeTimer() { }
        }

        static bool ShellRecycle(string path)
        {
            Guid iid = new Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE");
            IntPtr shellItem = IntPtr.Zero;
            var type = Type.GetTypeFromCLSID(new Guid("3AD05575-8857-4850-9277-11B85BDB8E09"));
            var op = (IFileOperation)Activator.CreateInstance(type);
            try
            {
                SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out shellItem);
                // FOFX_RECYCLEONDELETE | FOFX_EARLYFAILURE | FOF_ALLOWUNDO |
                // FOF_NOERRORUI | FOF_NOCONFIRMATION | FOF_SILENT
                op.SetOperationFlags(0x80000 | 0x100000 | 0x40 | 0x400 | 0x10 | 0x4);
                var sink = new Progress();
                op.DeleteItem(shellItem, sink);
                op.PerformOperations();
                bool aborted;
                op.GetAnyOperationsAborted(out aborted);
                return !aborted && sink.Recycled;
            }
            finally
            {
                if (shellItem != IntPtr.Zero) Marshal.Release(shellItem);
                Marshal.ReleaseComObject(op);
            }
        }

        public static string Send(string path) { return Guarded(path, ShellRecycle); }

        internal static string Guarded(string path, Func<string, bool> recycle)
        {
            string full = Path.GetFullPath(path);
            var failure = new IOException(Loc.L("Safe recycling unavailable. Keep the card and use Explorer.",
                "No se pudo confirmar la papelera. Usa el Explorador.", "无法确认安全回收，已停止。请在资源管理器中操作。"));
            if (full.StartsWith(@"\\") || new DriveInfo(Path.GetPathRoot(full)).DriveType != DriveType.Fixed ||
                (File.GetAttributes(full) & (FileAttributes.Directory | FileAttributes.ReparsePoint | FileAttributes.ReadOnly)) != 0)
                throw failure;
            string link = Path.Combine(Path.GetDirectoryName(full), ".cordshelf-" + Guid.NewGuid().ToString("N") + ".tmp");
            if (!CreateHardLink(link, full, IntPtr.Zero)) throw failure;
            try
            {
                if (!recycle(full) || File.Exists(full)) throw failure;
            }
            catch
            {
                try
                {
                    if (!File.Exists(full)) File.Move(link, full);
                    else File.Delete(link);
                }
                catch (Exception ex) { throw new IOException(failure.Message + " " + link, ex); }
                throw;
            }
            // Once the Shell confirmed success, a locked backup is a distinct outcome.
            try { File.Delete(link); return null; }
            catch (IOException) { return link; }
            catch (UnauthorizedAccessException) { return link; }
        }
    }
}
