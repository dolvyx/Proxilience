using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32;
using Proxilience.Shared;

namespace Proxilience.Services;

/// <summary>
/// Elevated autostart via Task Scheduler (logon + Highest).
/// HKCU Run + requireAdministrator hangs the session on UAC at login — do not use Run.
/// </summary>
public static class AutostartService
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Proxilience";
    private const string TaskName = "Proxilience";
    private const string LogonDelay = "PT45S";

    // Task Scheduler 2.0 constants
    private const int TaskTriggerLogon = 9;
    private const int TaskActionExec = 0;
    private const int TaskCreateOrUpdate = 6;
    private const int TaskLogonInteractiveToken = 3;
    private const int TaskRunlevelHighest = 1;

    public static bool IsEnabled()
    {
        try
        {
            if (TaskExists())
            {
                return true;
            }

            using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: false);
            return key?.GetValue(ValueName) is string;
        }
        catch
        {
            return false;
        }
    }

    public static void SetEnabled(bool enabled)
    {
        try
        {
            // Always strip the legacy Run entry so login never blocks on UAC.
            ClearLegacyRunKey();

            if (!enabled)
            {
                DeleteTask();
                return;
            }

            var exe = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exe))
            {
                return;
            }

            RegisterTask(exe);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(string.Format(Loc.T("svc.autostart.fail"), ex.Message), ex);
        }
    }

    private static void ClearLegacyRunKey()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
            key?.DeleteValue(ValueName, throwOnMissingValue: false);
        }
        catch
        {
            // ignore
        }
    }

    private static bool TaskExists()
    {
        object? service = null;
        object? folder = null;
        object? task = null;
        try
        {
            service = ConnectScheduler();
            folder = Invoke(service, "GetFolder", @"\");
            task = Invoke(folder, "GetTask", TaskName);
            return task is not null;
        }
        catch
        {
            return false;
        }
        finally
        {
            Release(task);
            Release(folder);
            Release(service);
        }
    }

    private static void DeleteTask()
    {
        object? service = null;
        object? folder = null;
        try
        {
            service = ConnectScheduler();
            folder = Invoke(service, "GetFolder", @"\");
            Invoke(folder, "DeleteTask", TaskName, 0);
        }
        catch (COMException)
        {
            // Task missing — fine
        }
        finally
        {
            Release(folder);
            Release(service);
        }
    }

    private static void RegisterTask(string exePath)
    {
        object? service = null;
        object? folder = null;
        object? definition = null;
        object? triggers = null;
        object? trigger = null;
        object? actions = null;
        object? action = null;
        object? principal = null;
        object? settings = null;
        object? regInfo = null;

        try
        {
            service = ConnectScheduler();
            folder = Invoke(service, "GetFolder", @"\");

            try
            {
                Invoke(folder, "DeleteTask", TaskName, 0);
            }
            catch (COMException)
            {
                // first install
            }

            definition = Invoke(service, "NewTask", 0);

            regInfo = Get(definition, "RegistrationInfo");
            Set(regInfo, "Description", "Start Proxilience elevated shortly after sign-in");

            principal = Get(definition, "Principal");
            Set(principal, "RunLevel", TaskRunlevelHighest);
            Set(principal, "LogonType", TaskLogonInteractiveToken);
            var user = WindowsIdentity.GetCurrent().Name;
            if (!string.IsNullOrWhiteSpace(user))
            {
                Set(principal, "UserId", user);
            }

            settings = Get(definition, "Settings");
            Set(settings, "Enabled", true);
            Set(settings, "AllowDemandStart", true);
            Set(settings, "StartWhenAvailable", true);
            Set(settings, "StopIfGoingOnBatteries", false);
            Set(settings, "DisallowStartIfOnBatteries", false);
            Set(settings, "ExecutionTimeLimit", "PT0S");
            Set(settings, "MultipleInstances", 0); // ignore new

            triggers = Get(definition, "Triggers");
            trigger = Invoke(triggers, "Create", TaskTriggerLogon);
            if (!string.IsNullOrWhiteSpace(user))
            {
                Set(trigger, "UserId", user);
            }

            Set(trigger, "Delay", LogonDelay);
            Set(trigger, "Enabled", true);

            actions = Get(definition, "Actions");
            action = Invoke(actions, "Create", TaskActionExec);
            Set(action, "Path", exePath);
            Set(action, "Arguments", "--autostart --quiet");
            var dir = Path.GetDirectoryName(exePath);
            if (!string.IsNullOrWhiteSpace(dir))
            {
                Set(action, "WorkingDirectory", dir);
            }

            Invoke(
                folder,
                "RegisterTaskDefinition",
                TaskName,
                definition,
                TaskCreateOrUpdate,
                null,
                null,
                TaskLogonInteractiveToken,
                null);
        }
        finally
        {
            Release(action);
            Release(actions);
            Release(trigger);
            Release(triggers);
            Release(settings);
            Release(principal);
            Release(regInfo);
            Release(definition);
            Release(folder);
            Release(service);
        }
    }

    private static object ConnectScheduler()
    {
        var type = Type.GetTypeFromProgID("Schedule.Service")
                   ?? throw new InvalidOperationException("Task Scheduler is unavailable.");
        var service = Activator.CreateInstance(type)
                      ?? throw new InvalidOperationException("Task Scheduler could not start.");
        Invoke(service, "Connect");
        return service;
    }

    private static object? Invoke(object? target, string method, params object?[] args)
    {
        if (target is null)
        {
            throw new InvalidOperationException($"Task Scheduler call '{method}' on null.");
        }

        try
        {
            return target.GetType().InvokeMember(
                method,
                System.Reflection.BindingFlags.InvokeMethod,
                null,
                target,
                args);
        }
        catch (System.Reflection.TargetInvocationException ex) when (ex.InnerException is not null)
        {
            throw ex.InnerException;
        }
    }

    private static object Get(object? target, string property)
    {
        if (target is null)
        {
            throw new InvalidOperationException($"Task Scheduler get '{property}' on null.");
        }

        var value = target.GetType().InvokeMember(
            property,
            System.Reflection.BindingFlags.GetProperty,
            null,
            target,
            null);
        return value ?? throw new InvalidOperationException($"Task Scheduler property '{property}' is null.");
    }

    private static void Set(object? target, string property, object? value)
    {
        if (target is null)
        {
            throw new InvalidOperationException($"Task Scheduler set '{property}' on null.");
        }

        target.GetType().InvokeMember(
            property,
            System.Reflection.BindingFlags.SetProperty,
            null,
            target,
            [value]);
    }

    private static void Release(object? com)
    {
        if (com is not null && Marshal.IsComObject(com))
        {
            Marshal.FinalReleaseComObject(com);
        }
    }
}
