using System;
using System.Reflection;
using Mythologicum;

/// <summary>Compiled twice by RunDeveloperModeChecks.ps1, once with Editor symbols and once without them.</summary>
public static class DeveloperModeChecks
{
    private static int checks;
    private static void Check(bool value, string why)
    { checks++; if (!value) throw new Exception(why); }
    private static void Reset()
        => typeof(DeveloperMode).GetMethod("ResetSession", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);

    public static void Main()
    {
        Reset();
        Check(!DeveloperMode.Enabled, "A new play session starts with developer mode off");
        int notifications = 0; bool observed = false;
        DeveloperMode.Changed += value => { notifications++; observed = value; };
#if UNITY_EDITOR
        Check(DeveloperMode.Available, "The Editor compilation exposes developer mode");
        DeveloperMode.SetEnabled(true);
        Check(DeveloperMode.Enabled && observed && notifications == 1, "Enabling developer mode notifies tools once");
        DeveloperMode.SetEnabled(true);
        Check(notifications == 1, "Setting the current state does not repeat notifications");
        DeveloperMode.Toggle();
        Check(!DeveloperMode.Enabled && !observed && notifications == 2, "The toggle disables mode and notifies tools");
        DeveloperMode.Toggle();
        Check(DeveloperMode.Enabled && observed, "The toggle can enable mode again");
        Reset(); int before = notifications;
        Check(!DeveloperMode.Enabled, "Entering another play session clears active developer mode");
        DeveloperMode.SetEnabled(true);
        Check(DeveloperMode.Enabled && notifications == before, "A new session drops previous tools' event subscriptions");
        Reset();
        Console.WriteLine("PASS: " + checks + " Editor developer-mode state, notifications and session-reset checks.");
#else
        Check(!DeveloperMode.Available, "The player compilation does not expose developer mode");
        DeveloperMode.SetEnabled(true);
        Check(!DeveloperMode.Enabled, "Player code cannot enable developer mode directly");
        DeveloperMode.Toggle();
        Check(!DeveloperMode.Enabled, "Player code cannot enable developer mode through the toggle");
        DeveloperMode.SetEnabled(false);
        Check(!DeveloperMode.Enabled && notifications == 0 && !observed, "Unavailable player mode never emits an enabled event");
        Reset();
        Check(!DeveloperMode.Available && !DeveloperMode.Enabled, "Reset cannot make developer mode available in a player");
        Console.WriteLine("PASS: " + checks + " player developer-mode exclusion checks.");
#endif
    }
}
