using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace CradleLoader.Infra
{
    /// <summary>
    /// Windows 的系统"打开"对话框和资源管理器。对话框是模态的，开着的时候游戏画面停住（在标题画面用）。别的平台上 <see cref="IsSupported"/> 为 false。
    /// </summary>
    internal static class FileDialog
    {
        const int OFN_EXPLORER = 0x00080000;
        const int OFN_FILEMUSTEXIST = 0x00001000;
        const int OFN_PATHMUSTEXIST = 0x00000800;
        const int OFN_NOCHANGEDIR = 0x00000008;
        const int OFN_HIDEREADONLY = 0x00000004;

        /// <summary>文件名缓冲区的字符数（UTF-16）。</summary>
        const int MaxChars = 4096;

        [DllImport("comdlg32.dll", EntryPoint = "GetOpenFileNameW", SetLastError = true)]
        static extern bool GetOpenFileName(ref OpenFileName ofn);

        [DllImport("comdlg32.dll")]
        static extern int CommDlgExtendedError();

        [DllImport("user32.dll")]
        static extern IntPtr GetActiveWindow();

        /// <summary>是不是 Windows（只有 Windows 能用这里的方法）。</summary>
        internal static bool IsSupported => Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor;

        /// <summary>"下载"文件夹（用户目录下的 Downloads）；不存在时为 null。</summary>
        internal static string DownloadsFolder
        {
            get
            {
                try
                {
                    string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
                    return Directory.Exists(folder) ? folder : null;
                }
                catch (Exception)
                {
                    return null;
                }
            }
        }

        /// <summary>
        /// 弹出"打开"对话框选一个文件。选好返回完整路径；玩家取消时返回 null、<paramref name="error"/> 为 null；出错时返回 null、<paramref name="error"/> 是原因（英文）。
        /// </summary>
        /// <param name="title">对话框标题。</param>
        /// <param name="filterName">过滤器的说明（如"模组包 (*.zip;*.cmod)"）。</param>
        /// <param name="filterPattern">过滤器的通配（如 <c>*.zip;*.cmod</c>）。另外总会加一项"*.*"。</param>
        /// <param name="initialDirectory">开始的目录；为 null 或不存在时用 <see cref="DownloadsFolder"/>，再不行由系统决定。</param>
        /// <param name="error">出错原因（英文）；成功或玩家取消时为 null。</param>
        internal static string OpenFile(string title, string filterName, string filterPattern, string initialDirectory, out string error)
        {
            error = null;
            if (!IsSupported)
            {
                error = "The file dialog is only available on Windows.";
                return null;
            }

            IntPtr filter = IntPtr.Zero;
            IntPtr dialogTitle = IntPtr.Zero;
            IntPtr initialDir = IntPtr.Zero;
            IntPtr buffer = IntPtr.Zero;
            try
            {
                filter = Marshal.StringToHGlobalUni(filterName + "\0" + filterPattern + "\0" + "All files (*.*)" + "\0" + "*.*" + "\0\0");
                dialogTitle = Marshal.StringToHGlobalUni(title);

                string directory = !string.IsNullOrEmpty(initialDirectory) && Directory.Exists(initialDirectory) ? initialDirectory : DownloadsFolder;
                if (directory != null)
                {
                    initialDir = Marshal.StringToHGlobalUni(directory);
                }

                buffer = Marshal.AllocHGlobal(MaxChars * 2);
                Marshal.WriteInt16(buffer, 0, 0);

                var ofn = new OpenFileName
                {
                    lStructSize = Marshal.SizeOf(typeof(OpenFileName)),
                    hwndOwner = GetActiveWindow(),
                    lpstrFilter = filter,
                    nFilterIndex = 1,
                    lpstrFile = buffer,
                    nMaxFile = MaxChars,
                    lpstrInitialDir = initialDir,
                    lpstrTitle = dialogTitle,
                    Flags = OFN_EXPLORER | OFN_FILEMUSTEXIST | OFN_PATHMUSTEXIST | OFN_NOCHANGEDIR | OFN_HIDEREADONLY,
                };

                if (GetOpenFileName(ref ofn))
                {
                    return Marshal.PtrToStringUni(buffer);
                }

                // 错误码为 0 是玩家取消，不算错误。
                int code = CommDlgExtendedError();
                if (code != 0)
                {
                    error = $"GetOpenFileNameW failed (error 0x{code:X})";
                }

                return null;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return null;
            }
            finally
            {
                Free(filter);
                Free(dialogTitle);
                Free(initialDir);
                Free(buffer);
            }
        }

        /// <summary>在资源管理器里打开文件夹（不存在时先建好）。失败时返回 false，<paramref name="error"/> 是原因（英文）。</summary>
        internal static bool OpenFolder(string path, out string error)
        {
            try
            {
                Directory.CreateDirectory(path);
                string full = Path.GetFullPath(path);
                if (IsSupported)
                {
                    Process.Start(new ProcessStartInfo { FileName = "explorer.exe", Arguments = "\"" + full + "\"", UseShellExecute = false });
                }
                else
                {
                    Application.OpenURL("file:///" + full.Replace('\\', '/'));
                }

                error = null;
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        static void Free(IntPtr pointer)
        {
            if (pointer != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(pointer);
            }
        }

        /// <summary>对应 Win32 的 OPENFILENAMEW；字段顺序和类型不能改，字符串都是非托管内存指针。</summary>
        [StructLayout(LayoutKind.Sequential)]
        struct OpenFileName
        {
            public int lStructSize;
            public IntPtr hwndOwner;
            public IntPtr hInstance;
            public IntPtr lpstrFilter;
            public IntPtr lpstrCustomFilter;
            public int nMaxCustFilter;
            public int nFilterIndex;
            public IntPtr lpstrFile;
            public int nMaxFile;
            public IntPtr lpstrFileTitle;
            public int nMaxFileTitle;
            public IntPtr lpstrInitialDir;
            public IntPtr lpstrTitle;
            public int Flags;
            public short nFileOffset;
            public short nFileExtension;
            public IntPtr lpstrDefExt;
            public IntPtr lCustData;
            public IntPtr lpfnHook;
            public IntPtr lpTemplateName;
            public IntPtr pvReserved;
            public int dwReserved;
            public int FlagsEx;
        }
    }
}
