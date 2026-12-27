using System.Runtime.InteropServices;
using System.Security;
using System.Security.Principal;
using Microsoft.CSharp.RuntimeBinder;

namespace NexShell.Windows;

/// <summary>
/// Starts NexShell directly after signing in. Windows starts the entries of the Run key one after the other and only
/// some time after the desktop, on a full PC half a minute later. The entry stays the switch the user sees in Windows,
/// this task only comes earlier. It needs no administrator rights and belongs to the signed-in user alone.
/// </summary>
internal static class LogonTask
{
    private static string User => WindowsIdentity.GetCurrent().User?.Value ?? throw new InvalidOperationException("The user has no identifier.");
    private static string Name => "NexShell Startup Task-" + User;

    /// <summary>The program the task starts, or null without a task.</summary>
    public static string? Program()
    {
        try
        {
            dynamic task = Folder().GetTask(Name);
            return task.Enabled ? (string)task.Definition.Actions.Item(1).Path : null;
        }
        catch (Exception ex) when (Expected(ex)) { return null; }
    }

    public static bool Create(string program, string arguments)
    {
        string xml = $"""
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <RegistrationInfo><Author>NexShell</Author><Description>Startet NexShell direkt nach der Anmeldung.</Description></RegistrationInfo>
              <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>{User}</UserId></LogonTrigger></Triggers>
              <Principals><Principal id="User"><UserId>{User}</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal></Principals>
              <Settings>
                <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <AllowHardTerminate>false</AllowHardTerminate>
                <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
                <Priority>4</Priority>
              </Settings>
              <Actions Context="User"><Exec><Command>{SecurityElement.Escape(program)}</Command><Arguments>{SecurityElement.Escape(arguments)}</Arguments></Exec></Actions>
            </Task>
            """;
        try
        {
            Folder().RegisterTask(Name, xml, 6, null, null, 3); // TASK_CREATE_OR_UPDATE, TASK_LOGON_INTERACTIVE_TOKEN
            return true;
        }
        catch (Exception ex) when (Expected(ex)) { return false; }
    }

    public static void Remove()
    {
        try { Folder().DeleteTask(Name, 0); }
        catch (Exception ex) when (Expected(ex)) { }
    }

    private static dynamic Folder()
    {
        dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", throwOnError: true)!)!;
        service.Connect();
        return service.GetFolder("\\");
    }

    // Without the task the entry of the Run key still starts NexShell, only later.
    private static bool Expected(Exception ex) => ex is COMException or UnauthorizedAccessException or System.IO.IOException or
        InvalidOperationException or RuntimeBinderException or ArgumentException or TypeLoadException;
}
