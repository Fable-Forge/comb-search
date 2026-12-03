using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;
using Comb.App;

namespace Comb.Tools
{
    /// <summary>
    /// 在临时目录的真实 NTFS 文件上测试去掉下载标记：只删备用数据流 Zone.Identifier，主内容不变。
    /// 不碰注册表，不启动 Comb；不代替「开机自启后重启电脑不再弹安全警告」的实机验收。
    /// </summary>
    static class DownloadMarkRegressionTests
    {
        static readonly byte[] Payload = Encoding.ASCII.GetBytes("MZ comb download mark regression payload");
        static int assertions;
        static string dir;

        static int Main()
        {
            Action[] tests = {
                MarkedFileLosesMarkAndKeepsContent,
                UnmarkedFileIsLeftAlone,
                RemovingTwiceIsHarmless
            };
            dir = Path.Combine(Path.GetTempPath(), "CombDownloadMarkTests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                foreach (Action test in tests)
                {
                    test();
                    Console.WriteLine("PASS " + test.Method.Name);
                }
                Console.WriteLine("DownloadMark: " + tests.Length + " tests, " + assertions + " assertions passed.");
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("FAIL " + ex.Message);
                return 1;
            }
            finally
            {
                // 清理本测试自己建的临时目录；清理失败不影响结果
                try { Directory.Delete(dir, true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        static void MarkedFileLosesMarkAndKeepsContent()
        {
            string file = NewFile("marked.dat", true);
            Assert(HasMark(file), "测试文件没有带上下载标记，无法验证");
            Equal(0, DownloadMark.Remove(file), "去掉标记应返回 0");
            Assert(!HasMark(file), "下载标记没有被去掉");
            Assert(SameBytes(File.ReadAllBytes(file), Payload), "去掉标记时主内容被改动");
        }

        static void UnmarkedFileIsLeftAlone()
        {
            string file = NewFile("plain.dat", false);
            DateTime before = File.GetLastWriteTimeUtc(file);
            Equal(0, DownloadMark.Remove(file), "没有标记时应返回 0");
            Assert(SameBytes(File.ReadAllBytes(file), Payload), "没有标记的文件主内容被改动");
            Assert(File.GetLastWriteTimeUtc(file) == before, "没有标记的文件不应被改写");
        }

        static void RemovingTwiceIsHarmless()
        {
            string file = NewFile("twice.dat", true);
            Equal(0, DownloadMark.Remove(file), "第一次去掉标记应返回 0");
            Equal(0, DownloadMark.Remove(file), "标记已经没有时再去掉也应返回 0");
            Assert(!HasMark(file), "重复去掉后标记又出现了");
            Assert(SameBytes(File.ReadAllBytes(file), Payload), "重复去掉后主内容被改动");
        }

        static string NewFile(string name, bool marked)
        {
            string path = Path.Combine(dir, name);
            File.WriteAllBytes(path, Payload);
            if (marked) WriteStream(path + DownloadMark.StreamSuffix, "[ZoneTransfer]\r\nZoneId=3\r\n");
            return path;
        }

        static void WriteStream(string streamPath, string text)
        {
            // .NET Framework 的 FileStream 不接受带冒号的流路径：用 CreateFileW 打开，再交给 FileStream 写
            SafeFileHandle handle = CreateFile(streamPath, GENERIC_WRITE, 0, IntPtr.Zero, CREATE_ALWAYS, FILE_ATTRIBUTE_NORMAL, IntPtr.Zero);
            if (handle.IsInvalid) throw new Exception("创建备用数据流失败，错误 " + Marshal.GetLastWin32Error());
            using (var stream = new FileStream(handle, FileAccess.Write))
            {
                byte[] bytes = Encoding.ASCII.GetBytes(text);
                stream.Write(bytes, 0, bytes.Length);
            }
        }

        static bool HasMark(string path)
        {
            return GetFileAttributes(path + DownloadMark.StreamSuffix) != INVALID_FILE_ATTRIBUTES;
        }

        static bool SameBytes(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        static void Assert(bool condition, string message)
        {
            assertions++;
            if (!condition) throw new Exception(message);
        }

        static void Equal(int expected, int actual, string message)
        {
            Assert(expected == actual, message + "（期望 " + expected + "，实际 " + actual + "）");
        }

        const uint GENERIC_WRITE = 0x40000000, CREATE_ALWAYS = 2, FILE_ATTRIBUTE_NORMAL = 0x80, INVALID_FILE_ATTRIBUTES = 0xFFFFFFFF;

        [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

        [DllImport("kernel32.dll", EntryPoint = "GetFileAttributesW", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern uint GetFileAttributes(string name);
    }
}
