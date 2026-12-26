using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using PowerTimer;

internal static class SelfTest
{
    private static int _passed;
    private static int _failed;

    private static int Main()
    {
        Console.OutputEncoding = Encoding.UTF8;
        Console.WriteLine("PowerTimer core self-test");

        Check("delay validation", delegate
        {
            Equal(false, TimeFormat.IsValidDelay(0, 0), "0h0m");
            Equal(true, TimeFormat.IsValidDelay(0, 1), "0h1m");
            Equal(true, TimeFormat.IsValidDelay(23, 59), "23h59m");
            Equal(false, TimeFormat.IsValidDelay(24, 0), "24h0m");
            Equal(false, TimeFormat.IsValidDelay(0, 60), "0h60m");
            Equal(false, TimeFormat.IsValidDelay(-1, 20), "negative hours");
            Equal(false, TimeFormat.IsValidDelay(1, -1), "negative minutes");
            Throws<ArgumentOutOfRangeException>(delegate { TimeFormat.MakeDelay(0, 0); });
            Equal(new TimeSpan(1, 30, 0), TimeFormat.MakeDelay(1, 30), "1h30m delay");
        });

        Check("shutdown argument building", delegate
        {
            Equal(1800, TimeFormat.ToShutdownSeconds(TimeSpan.FromMinutes(30)), "30 minutes");
            Equal(86340, TimeFormat.ToShutdownSeconds(TimeSpan.FromMinutes(1439)), "23h59m");
            Equal(2, TimeFormat.ToShutdownSeconds(TimeSpan.FromMilliseconds(1200)), "fraction rounds up");
            Throws<ArgumentOutOfRangeException>(delegate { TimeFormat.ToShutdownSeconds(TimeSpan.Zero); });
            Equal("/s /f /t 1800 /c \"PowerTimer scheduled shutdown\"", TimeFormat.BuildShutdownArguments(1800, true), "timed args");
            Equal("/s /f /t 0", TimeFormat.BuildShutdownArguments(0, false), "immediate args");
            Throws<ArgumentOutOfRangeException>(delegate { TimeFormat.BuildShutdownArguments(-1, false); });
        });

        Check("countdown formatting", delegate
        {
            Equal("00:00:00", TimeFormat.FormatCountdown(TimeSpan.Zero), "zero");
            Equal("00:00:00", TimeFormat.FormatCountdown(TimeSpan.FromSeconds(-5)), "negative");
            Equal("00:01:30", TimeFormat.FormatCountdown(TimeSpan.FromSeconds(90)), "90 seconds");
            Equal("00:01:00", TimeFormat.FormatCountdown(TimeSpan.FromSeconds(59.2)), "partial second rounds up");
            Equal("01:01:01", TimeFormat.FormatCountdown(TimeSpan.FromSeconds(3661)), "one hour");
            Equal("23:59:00", TimeFormat.FormatCountdown(TimeSpan.FromMinutes(1439)), "maximum delay");
            Equal("1 小时 30 分钟", TimeFormat.FormatDelay(TimeSpan.FromMinutes(90)), "90 minutes label");
            Equal("2 小时", TimeFormat.FormatDelay(TimeSpan.FromMinutes(120)), "2 hours label");
            Equal("45 分钟", TimeFormat.FormatDelay(TimeSpan.FromMinutes(45)), "45 minutes label");
        });

        Check("target time labels", delegate
        {
            DateTime now = new DateTime(2026, 12, 26, 22, 30, 0);
            Equal("今天 23:15:30", TimeFormat.FormatTarget(now, new DateTime(2026, 12, 26, 23, 15, 30)), "today");
            Equal("明天 00:15:30", TimeFormat.FormatTarget(now, new DateTime(2026, 12, 27, 0, 15, 30)), "tomorrow");
            Equal("12月28日 08:00:00", TimeFormat.FormatTarget(now, new DateTime(2026, 12, 28, 8, 0, 0)), "later this year");
            Equal("2027年1月2日 08:00:00", TimeFormat.FormatTarget(now, new DateTime(2027, 1, 2, 8, 0, 0)), "next year");
        });

        Check("countdown model lifecycle", delegate
        {
            CountdownModel model = new CountdownModel();
            DateTime start = new DateTime(2026, 12, 26, 22, 0, 0);
            Equal(false, model.IsActive, "initial inactive");
            Equal(TimeSpan.Zero, model.RemainingAt(start), "inactive remaining");
            Throws<ArgumentOutOfRangeException>(delegate { model.Start(PowerAction.Shutdown, TimeSpan.Zero, start); });
            model.Start(PowerAction.Sleep, TimeSpan.FromMinutes(10), start);
            Equal(true, model.IsActive, "active after start");
            Equal(PowerAction.Sleep, model.Action, "action remembered");
            Equal(start.AddMinutes(10), model.Target, "target computed");
            Throws<InvalidOperationException>(delegate { model.Start(PowerAction.Shutdown, TimeSpan.FromMinutes(1), start); });
            Equal(TimeSpan.FromMinutes(10), model.RemainingAt(start), "remaining at start");
            Equal(TimeSpan.FromMinutes(5), model.RemainingAt(start.AddMinutes(5)), "remaining at half");
            Equal(0.5, Math.Round(model.ProgressAt(start.AddMinutes(5)), 6), "progress at half");
            Equal(TimeSpan.Zero, model.RemainingAt(start.AddMinutes(11)), "remaining clamps at zero");
            Equal(1.0, model.ProgressAt(start.AddMinutes(11)), "progress caps at one");
            Equal(false, model.IsDue(start.AddMinutes(9)), "not due early");
            Equal(true, model.IsDue(start.AddMinutes(10)), "due at target");
            model.Stop();
            Equal(false, model.IsActive, "inactive after stop");
            Equal(TimeSpan.Zero, model.RemainingAt(start.AddMinutes(5)), "remaining after stop");
        });

        Check("execution routing", delegate
        {
            PowerActions.DryRun = false;
            Equal(PowerExecutionKind.Immediate, PowerActions.KindFor(PowerAction.Shutdown, false), "immediate shutdown");
            Equal(PowerExecutionKind.ScheduledByOs, PowerActions.KindFor(PowerAction.Shutdown, true), "timed shutdown");
            Equal(PowerExecutionKind.AppTimer, PowerActions.KindFor(PowerAction.Sleep, true), "timed sleep");
            Equal(PowerExecutionKind.AppTimer, PowerActions.KindFor(PowerAction.Hibernate, true), "timed hibernate");
            PowerActions.DryRun = true;
            Equal(PowerExecutionKind.AppTimer, PowerActions.KindFor(PowerAction.Shutdown, true), "dry-run timed shutdown stays in app");
            PowerActions.DryRun = false;
        });

        Check("dry-run never calls the OS and writes an audit trace", delegate
        {
            string trace = Path.Combine(Path.GetTempPath(), "PowerTimer-selftest-" + Guid.NewGuid().ToString("N") + ".log");
            PowerActions.DryRun = true;
            PowerActions.TraceFile = trace;
            try
            {
                Equal(true, PowerActions.IsAvailable(PowerAction.Sleep), "dry-run reports sleep available");
                Equal(true, PowerActions.IsAvailable(PowerAction.Hibernate), "dry-run reports hibernate available");
                PowerExecutionResult r1 = PowerActions.Arm(PowerAction.Sleep, TimeSpan.FromSeconds(30));
                PowerExecutionResult r2 = PowerActions.Arm(PowerAction.Shutdown, TimeSpan.FromSeconds(90));
                PowerExecutionResult r3 = PowerActions.ExecuteNow(PowerAction.Hibernate);
                PowerExecutionResult r4 = PowerActions.ExecuteNow(PowerAction.Shutdown);
                PowerExecutionResult r5 = PowerActions.CancelOsShutdown();
                PowerExecutionResult r6 = PowerActions.Arm(PowerAction.Shutdown, TimeSpan.Zero);
                Equal(true, r1.Success, "arm sleep");
                Equal(true, r2.Success, "arm shutdown");
                Equal(true, r3.Success, "execute hibernate");
                Equal(true, r4.Success, "execute shutdown");
                Equal(true, r5.Success, "cancel os shutdown");
                Equal(false, r6.Success, "zero delay rejected");
                string text = File.ReadAllText(trace, Encoding.UTF8);
                Contains(text, "arm app timer: Sleep after 30s (dry-run)", "sleep arm trace");
                Contains(text, "arm app timer: Shutdown after 90s (dry-run)", "shutdown arm trace");
                Contains(text, "SetSuspendState(hibernate=true)", "hibernate trace");
                Contains(text, "shutdown.exe /s /f /t 0", "shutdown execute trace");
                Contains(text, "cancel OS shutdown (dry-run): shutdown.exe /a", "cancel trace");
            }
            finally
            {
                PowerActions.DryRun = false;
                PowerActions.TraceFile = null;
                try { if (File.Exists(trace)) File.Delete(trace); } catch { }
            }
        });

        Console.WriteLine();
        Console.WriteLine("Passed: " + _passed + "  Failed: " + _failed);
        return _failed == 0 ? 0 : 1;
    }

    private static void Check(string name, Action body)
    {
        try
        {
            body();
            _passed++;
            Console.WriteLine("PASS " + name);
        }
        catch (Exception ex)
        {
            _failed++;
            Console.WriteLine("FAIL " + name + ": " + ex.Message);
        }
    }

    private static void Equal<T>(T expected, T actual, string what)
    {
        if (!object.Equals(expected, actual))
        {
            throw new Exception(what + ": expected [" + expected + "] but got [" + actual + "]");
        }
    }

    private static void Contains(string text, string expected, string what)
    {
        if (text == null || text.IndexOf(expected, StringComparison.Ordinal) < 0)
        {
            throw new Exception(what + ": missing [" + expected + "] in [" + text + "]");
        }
    }

    private static void Throws<T>(Action action) where T : Exception
    {
        try
        {
            action();
        }
        catch (T)
        {
            return;
        }
        throw new Exception("expected " + typeof(T).Name + " but nothing was thrown");
    }
}
