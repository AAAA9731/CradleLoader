using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace CradleLoader.Infra
{
    /// <summary>
    /// The Windows system "Open" dialog and File Explorer. The dialog is modal and freezes the game while open (used on the title screen). <see cref="IsSupported"/> is false on other platforms.
    /// </summary>
    internal static class FileDialog
    {
        const int OFN_EXPLORER = 0x00080000;
        const int OFN_FILEMUSTEXIST = 0x00001000;
        const int OFN_PATHMUSTEXIST = 0x00000800;
        const int OFN_NOCHANGEDIR = 0x00000008;
        const int OFN_HIDEREADONLY = 0x00000004;

        /// <summary>Size of the file name buffer in characters (UTF-16).</summary>
        const int MaxChars = 4096;

        [DllImport("comdlg32.dll", EntryPoint = "GetOpenFileNameW", SetLastError = true)]
        static extern bool GetOpenFileName(ref OpenFileName ofn);

        [DllImport("comdlg32.dll")]
        static extern int CommDlgExtendedError();

        [DllImport("user32.dll")]
        static extern IntPtr GetActiveWindow();

        /// <summary>Whether this is Windows (the methods here only work on Windows).</summary>
        internal static bool IsSupported => Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor;

        /// <summary>The "Downloads" folder (Downloads under the user folder); null when it does not exist.</summary>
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
        /// Shows the "Open" dialog to pick a file. Returns the full path when picked; when the player cancels, returns null with <paramref name="error"/> null; on error, returns null with the reason (English) in <paramref name="error"/>.
        /// </summary>
        /// <param name="title">Dialog title.</param>
        /// <param name="filterName">Filter description (e.g. "Mod packages (*.zip;*.cmod)").</param>
        /// <param name="filterPattern">Filter pattern (e.g. <c>*.zip;*.cmod</c>). A "*.*" entry is always added too.</param>
        /// <param name="initialDirectory">Starting folder; when null or missing, <see cref="DownloadsFolder"/> is used, and failing that the system decides.</param>
        /// <param name="error">Error reason (English); null on success or when the player cancels.</param>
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

                // Error code 0 means the player cancelled, which is not an error.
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

        /// <summary>Opens a folder in File Explorer (creating it first if missing). Returns false on failure with the reason (English) in <paramref name="error"/>.</summary>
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

        /// <summary>Win32 OPENFILENAMEW; field order and types must not change, and strings are unmanaged memory pointers.</summary>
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
