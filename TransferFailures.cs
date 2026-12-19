using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

public partial class App
{
    sealed class NetworkFailure : IOException
    {
        internal NetworkFailure() : base(Caption("网络中断或连接超时。", "Network interrupted or timed out.")) { }
    }

    // Only inspect newly appended SteamCMD messages. Never persist or display raw log lines.
    sealed class TransferLog
    {
        readonly Dictionary<string,long> offsets = new Dictionary<string,long>();
        internal TransferLog(string dir)
        {
            foreach (var name in new[] { "workshop_log.txt", "content_log.txt", "connection_log.txt", "console_log.txt" })
            {
                string path = Path.Combine(dir, "logs", name);
                try { offsets[path] = File.Exists(path) ? new FileInfo(path).Length : 0; }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        internal Exception Failure()
        {
            string messages = "";
            foreach (var pair in offsets)
            {
                try
                {
                    LocalStore.CheckPath(Path.GetDirectoryName(pair.Key));
                    if (!File.Exists(pair.Key) || (File.GetAttributes(pair.Key) & FileAttributes.ReparsePoint) != 0) continue;
                    using (var stream = File.Open(pair.Key, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    {
                        if (stream.Length <= pair.Value) continue;
                        stream.Position = Math.Max(pair.Value, stream.Length - 32768);
                        var buffer = new byte[32768];
                        int read = stream.Read(buffer, 0, buffer.Length);
                        messages += "\n" + System.Text.Encoding.UTF8.GetString(buffer, 0, read);
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            return Classify(messages);
        }

        internal static Exception Classify(string text)
        {
            text = text.ToLowerInvariant();
            if (new[] { "invalid password", "invalidpassword", "accountlogondenied", "invalid login", "twofactorcodemismatch", "logon denied", "not logged on" }.Any(text.Contains))
                return new IOException(Caption("登录失败，请核对 Steam 账号和 Steam Guard。", "Sign-in failed. Check your Steam account and Steam Guard."));
            if (new[] { "access denied", "accessdenied", "permission denied", "no subscription", "nosubscription", "file not found", "insufficient privilege" }.Any(text.Contains))
                return new IOException(Caption("无法访问作品或文件，请检查作品权限、许可和磁盘写入权限。", "Access denied or unavailable. Check item visibility, license and folder permissions."));
            if (new[] { "disk full", "disk write failure", "not enough space" }.Any(text.Contains))
                return new IOException(Caption("磁盘空间不足或写入失败。", "Not enough space or disk write failure."));
            if (new[] { "timed out", "timeout", "no connection", "noconnection", "connection failed", "network unreachable", "connection reset" }.Any(text.Contains))
                return new NetworkFailure();
            return new IOException(Strings.T("未完成下载，请检查登录、作品权限和 SteamCMD 日志。"));
        }
    }

    async Task<string> WithRetry(Job job, Func<Job, Task<string>> transfer, int delay = 4000)
    {
        try { return await transfer(job); }
        catch (NetworkFailure)
        {
            CheckCanceled(job);
            SetStage(job, Stage.Preparing, Caption("网络异常，4 秒后自动重试一次。", "Connection issue. Retrying once in 4 seconds."));
        }
        await Task.Delay(delay);
        CheckCanceled(job);
        return await transfer(job);
    }

    async Task CheckTransferRecovery(string root)
    {
        var dir = Directory.CreateDirectory(Path.Combine(root, "logs")).FullName;
        var file = Path.Combine(dir, "workshop_log.txt");
        File.WriteAllText(file, "invalid password");
        var log = new TransferLog(root);
        File.AppendAllText(file, "connection timed out");
        if (!(log.Failure() is NetworkFailure) || TransferLog.Classify("timeout access denied") is NetworkFailure ||
            TransferLog.Classify("invalid password timeout") is NetworkFailure) throw new Exception("Failure classification");
        int count = 0;
        var job = new Job { Item = new Wall { Id = "123", Title = "Retry" } };
        await WithRetry(job, j => { if (++count == 1) throw new NetworkFailure(); return Task.FromResult("OK"); }, 1);
        if (count != 2) throw new Exception("Missing network retry");
        count = 0;
        try { await WithRetry(job, j => { count++; throw new NetworkFailure(); }, 1); }
        catch (NetworkFailure) { }
        if (count != 2) throw new Exception("Retry limit");
    }
}
