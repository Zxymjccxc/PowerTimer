using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace PowerTimer
{
    public enum PowerAction
    {
        Shutdown = 0,
        Sleep = 1,
        Hibernate = 2
    }

    public enum PowerExecutionKind
    {
        Immediate,
        ScheduledByOs,
        AppTimer
    }

    public sealed class PowerExecutionResult
    {
        public bool Success { get; private set; }
        public string Message { get; private set; }
        public int ExitCode { get; private set; }

        private PowerExecutionResult(bool success, string message, int exitCode)
        {
            Success = success;
            Message = message ?? string.Empty;
            ExitCode = exitCode;
        }

        public static PowerExecutionResult Ok(string message)
        {
            return new PowerExecutionResult(true, message, 0);
        }

        public static PowerExecutionResult Fail(string message, int exitCode)
        {
            return new PowerExecutionResult(false, message, exitCode);
        }
    }

    /// <summary>
    /// Thin, auditable wrapper around the Windows power commands.
    /// DryRun makes no system changes and only writes the planned command to a trace file.
    /// </summary>
    public static class PowerActions
    {
        public static bool DryRun { get; set; }
        public static string TraceFile { get; set; }

        [DllImport("powrprof.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsPwrSuspendAllowed();

        [DllImport("powrprof.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsPwrHibernateAllowed();

        [DllImport("powrprof.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.U1)]
        private static extern bool SetSuspendState(
            [MarshalAs(UnmanagedType.U1)] bool hibernate,
            [MarshalAs(UnmanagedType.U1)] bool forceCritical,
            [MarshalAs(UnmanagedType.U1)] bool disableWakeEvent);

        public static string DisplayName(PowerAction action)
        {
            switch (action)
            {
                case PowerAction.Sleep: return "睡眠";
                case PowerAction.Hibernate: return "休眠";
                default: return "关机";
            }
        }

        public static string Tagline(PowerAction action)
        {
            switch (action)
            {
                case PowerAction.Sleep: return "低功耗待机";
                case PowerAction.Hibernate: return "状态存入硬盘";
                default: return "彻底关闭电脑";
            }
        }

        public static bool IsAvailable(PowerAction action)
        {
            if (DryRun) return true;
            try
            {
                switch (action)
                {
                    case PowerAction.Sleep: return IsPwrSuspendAllowed();
                    case PowerAction.Hibernate: return IsPwrHibernateAllowed();
                    default: return true;
                }
            }
            catch (DllNotFoundException) { return false; }
            catch (EntryPointNotFoundException) { return false; }
        }

        public static PowerExecutionKind KindFor(PowerAction action, bool timed)
        {
            if (!timed) return PowerExecutionKind.Immediate;
            if (action == PowerAction.Shutdown && !DryRun) return PowerExecutionKind.ScheduledByOs;
            return PowerExecutionKind.AppTimer;
        }

        /// <summary>
        /// Starts a timed operation. A real shutdown is handed to Windows so it survives closing
        /// this app; sleep, hibernation and every dry-run stay on the in-app countdown.
        /// </summary>
        public static PowerExecutionResult Arm(PowerAction action, TimeSpan delay)
        {
            if (delay <= TimeSpan.Zero)
            {
                return PowerExecutionResult.Fail("倒计时时长必须大于 0。", 0);
            }

            PowerExecutionKind kind = KindFor(action, true);
            if (kind == PowerExecutionKind.AppTimer)
            {
                if (DryRun)
                {
                    Trace("arm app timer: " + action + " after " + ((int)Math.Ceiling(delay.TotalSeconds)).ToString(CultureInfo.InvariantCulture) + "s (dry-run)");
                    return PowerExecutionResult.Ok("演练计时已开始。");
                }
                return PowerExecutionResult.Ok("应用内计时已开始。");
            }

            int seconds = TimeFormat.ToShutdownSeconds(delay);
            string arguments = TimeFormat.BuildShutdownArguments(seconds, true);
            if (DryRun)
            {
                Trace("arm shutdown via Windows: shutdown.exe " + arguments);
                return PowerExecutionResult.Ok("演练：已模拟向 Windows 登记定时关机。");
            }

            int exitCode;
            string error;
            bool ok = RunShutdownTool(arguments, out exitCode, out error);
            if (!ok)
            {
                return PowerExecutionResult.Fail(BuildShutdownFailure("Windows 未能安排定时关机", exitCode, error), exitCode);
            }
            return PowerExecutionResult.Ok("Windows 已接管关机倒计时。");
        }

        /// <summary>Executes the power operation immediately.</summary>
        public static PowerExecutionResult ExecuteNow(PowerAction action)
        {
            if (DryRun)
            {
                string detail = action == PowerAction.Shutdown
                    ? "shutdown.exe " + TimeFormat.BuildShutdownArguments(0, false)
                    : "SetSuspendState(" + (action == PowerAction.Hibernate ? "hibernate=true" : "hibernate=false") + ")";
                Trace("execute now (dry-run): " + action + " -> " + detail);
                return PowerExecutionResult.Ok("演练完成，未执行真实的电源操作。");
            }

            if (action == PowerAction.Shutdown)
            {
                int code;
                string error;
                bool ok = RunShutdownTool(TimeFormat.BuildShutdownArguments(0, false), out code, out error);
                if (!ok)
                {
                    return PowerExecutionResult.Fail(BuildShutdownFailure("Windows 未能执行关机", code, error), code);
                }
                return PowerExecutionResult.Ok("正在关机。");
            }

            bool hibernate = action == PowerAction.Hibernate;
            bool result = false;
            try
            {
                result = SetSuspendState(hibernate, false, false);
            }
            catch (DllNotFoundException)
            {
                return PowerExecutionResult.Fail("当前系统缺少电源管理组件。", 0);
            }
            catch (EntryPointNotFoundException)
            {
                return PowerExecutionResult.Fail("当前系统不支持该电源操作。", 0);
            }

            if (!result)
            {
                int code = Marshal.GetLastWin32Error();
                return PowerExecutionResult.Fail(
                    "系统未能进入" + DisplayName(action) + "（错误码 " + code.ToString(CultureInfo.InvariantCulture) + "）。" +
                    "请确认设备支持该功能，并已在 Windows 电源设置中启用。", code);
            }
            return PowerExecutionResult.Ok("已" + (hibernate ? "进入休眠。" : "进入睡眠。"));
        }

        /// <summary>Cancels a shutdown that this app handed to Windows.</summary>
        public static PowerExecutionResult CancelOsShutdown()
        {
            if (DryRun)
            {
                Trace("cancel OS shutdown (dry-run): shutdown.exe /a");
                return PowerExecutionResult.Ok("演练：已模拟取消系统关机。");
            }

            int exitCode;
            string error;
            bool ok = RunShutdownTool("/a", out exitCode, out error);
            // 1116 = no shutdown is in progress; the timer is already effectively cancelled.
            if (!ok && exitCode != 1116)
            {
                return PowerExecutionResult.Fail(
                    "Windows 未能取消关机（退出码 " + exitCode.ToString(CultureInfo.InvariantCulture) + "）。" +
                    (string.IsNullOrEmpty(error) ? string.Empty : " " + error.Trim()), exitCode);
            }
            return PowerExecutionResult.Ok("已取消系统关机计划。");
        }

        private static string BuildShutdownFailure(string prefix, int exitCode, string error)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(prefix);
            sb.Append("（退出码 ");
            sb.Append(exitCode.ToString(CultureInfo.InvariantCulture));
            sb.Append("）。");
            if (!string.IsNullOrEmpty(error))
            {
                sb.Append(" ");
                sb.Append(error.Trim());
            }
            return sb.ToString();
        }

        private static bool RunShutdownTool(string arguments, out int exitCode, out string error)
        {
            exitCode = -1;
            error = string.Empty;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "shutdown.exe";
                psi.Arguments = arguments;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardError = true;
                psi.RedirectStandardOutput = true;

                using (Process process = Process.Start(psi))
                {
                    if (process == null)
                    {
                        error = "无法启动 shutdown.exe。";
                        return false;
                    }
                    if (!process.WaitForExit(10000))
                    {
                        try { process.Kill(); } catch { }
                        error = "shutdown.exe 响应超时。";
                        return false;
                    }
                    string stderr = process.StandardError.ReadToEnd();
                    string stdout = process.StandardOutput.ReadToEnd();
                    exitCode = process.ExitCode;
                    error = string.IsNullOrEmpty(stderr) ? stdout : stderr;
                    return exitCode == 0;
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        private static void Trace(string message)
        {
            try
            {
                string path = string.IsNullOrEmpty(TraceFile)
                    ? Path.Combine(Path.GetTempPath(), "PowerTimer-dryrun.log")
                    : TraceFile;
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture) + " " + message + Environment.NewLine;
                File.AppendAllText(path, line, Encoding.UTF8);
            }
            catch
            {
                // Tracing must never interfere with the UI or a power request.
            }
        }
    }

    /// <summary>Pure countdown state, kept free of UI and system calls for testability.</summary>
    public sealed class CountdownModel
    {
        private bool _active;

        public PowerAction Action { get; private set; }
        public DateTime StartedAt { get; private set; }
        public DateTime Target { get; private set; }
        public TimeSpan Total { get; private set; }
        public bool IsActive { get { return _active; } }

        public void Start(PowerAction action, TimeSpan delay, DateTime now)
        {
            if (delay <= TimeSpan.Zero) throw new ArgumentOutOfRangeException("delay");
            if (_active) throw new InvalidOperationException("A countdown is already active.");
            Action = action;
            StartedAt = now;
            Total = delay;
            Target = now.Add(delay);
            _active = true;
        }

        public TimeSpan RemainingAt(DateTime now)
        {
            if (!_active) return TimeSpan.Zero;
            TimeSpan remaining = Target - now;
            if (remaining <= TimeSpan.Zero) return TimeSpan.Zero;
            if (remaining > Total) return Total;
            return remaining;
        }

        public double ProgressAt(DateTime now)
        {
            if (!_active || Total.TotalMilliseconds <= 0) return 0;
            double progress = 1.0 - (RemainingAt(now).TotalMilliseconds / Total.TotalMilliseconds);
            if (progress < 0) return 0;
            if (progress > 1) return 1;
            return progress;
        }

        public bool IsDue(DateTime now)
        {
            return _active && now >= Target;
        }

        public void Stop()
        {
            _active = false;
        }
    }

    public static class TimeFormat
    {
        public const int MaxHours = 23;
        public const int MaxMinutes = 59;

        public static bool IsValidDelay(int hours, int minutes)
        {
            return hours >= 0 && hours <= MaxHours && minutes >= 0 && minutes <= MaxMinutes && (hours > 0 || minutes > 0);
        }

        public static TimeSpan MakeDelay(int hours, int minutes)
        {
            if (!IsValidDelay(hours, minutes)) throw new ArgumentOutOfRangeException("hours", "Delay must be between 1 minute and 23:59.");
            return new TimeSpan(hours, minutes, 0);
        }

        public static int ToShutdownSeconds(TimeSpan delay)
        {
            if (delay <= TimeSpan.Zero) throw new ArgumentOutOfRangeException("delay");
            double seconds = Math.Ceiling(delay.TotalSeconds);
            if (seconds < 1) seconds = 1;
            if (seconds > 86399) seconds = 86399;
            return (int)seconds;
        }

        public static string BuildShutdownArguments(int seconds, bool timed)
        {
            if (seconds < 0) throw new ArgumentOutOfRangeException("seconds");
            string args = "/s /f /t " + seconds.ToString(CultureInfo.InvariantCulture);
            if (timed)
            {
                args += " /c \"PowerTimer scheduled shutdown\"";
            }
            return args;
        }

        public static string FormatCountdown(TimeSpan remaining)
        {
            double raw = remaining.TotalSeconds;
            if (raw <= 0) return "00:00:00";
            long totalSeconds = (long)Math.Ceiling(raw - 1e-7);
            if (totalSeconds < 0) totalSeconds = 0;
            long hours = totalSeconds / 3600;
            long minutes = (totalSeconds % 3600) / 60;
            long seconds = totalSeconds % 60;
            return hours.ToString("00", CultureInfo.InvariantCulture) + ":" +
                   minutes.ToString("00", CultureInfo.InvariantCulture) + ":" +
                   seconds.ToString("00", CultureInfo.InvariantCulture);
        }

        public static string FormatDelay(TimeSpan delay)
        {
            int totalMinutes = (int)Math.Round(delay.TotalMinutes);
            int hours = totalMinutes / 60;
            int minutes = totalMinutes % 60;
            if (hours > 0 && minutes > 0) return hours.ToString(CultureInfo.InvariantCulture) + " 小时 " + minutes.ToString(CultureInfo.InvariantCulture) + " 分钟";
            if (hours > 0) return hours.ToString(CultureInfo.InvariantCulture) + " 小时";
            return minutes.ToString(CultureInfo.InvariantCulture) + " 分钟";
        }

        public static string FormatTarget(DateTime now, DateTime target)
        {
            string clock = target.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            if (target.Date == now.Date) return "今天 " + clock;
            if (target.Date == now.Date.AddDays(1)) return "明天 " + clock;
            if (target.Year == now.Year) return target.ToString("M月d日 ", CultureInfo.InvariantCulture) + clock;
            return target.ToString("yyyy年M月d日 ", CultureInfo.InvariantCulture) + clock;
        }

        public static string FormatClock(DateTime value)
        {
            return value.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
        }
    }
}
