using System.Runtime.InteropServices;

namespace Comb.App
{
    /// <summary>
    /// 去掉文件的 Windows 下载标记：NTFS 备用数据流 Zone.Identifier（浏览器下载时写入的「来自 Internet」标记）。
    /// 没有代码签名的下载 exe 带着这个标记被开机自启拉起时，Windows 每次开机都会弹「打开文件 - 安全警告」；去掉后不再弹。
    /// 只在开机自启开着时对 Comb 自己的 exe 使用。只引用 System，回归测试直接编译这个文件。
    /// </summary>
    static class DownloadMark
    {
        public const string StreamSuffix = ":Zone.Identifier";
        const int ERROR_FILE_NOT_FOUND = 2;
        const int ERROR_INVALID_NAME = 123;   // FAT / exFAT 等不支持备用数据流的卷：本来就不可能有标记

        /// <summary>去掉 path 的下载标记。返回 0 表示已去掉或本来就没有；否则是 Win32 错误码（例如没有写权限）。</summary>
        public static int Remove(string path)
        {
            if (DeleteFile(path + StreamSuffix)) return 0;
            int error = Marshal.GetLastWin32Error();
            return error == ERROR_FILE_NOT_FOUND || error == ERROR_INVALID_NAME ? 0 : error;
        }

        [DllImport("kernel32.dll", EntryPoint = "DeleteFileW", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool DeleteFile(string path);
    }
}
