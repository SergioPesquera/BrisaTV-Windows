// SPDX-License-Identifier: GPL-3.0-or-later
using System.Runtime.InteropServices;
static class Program
{
    // Offline validation for a freshly extracted release. No vault access or network requests.
    static int CheckPackage()
    {
        if (!Player.HasMpv) return 2;
        try
        {
            using var window = new Form { ShowInTaskbar = false, ClientSize = new Size(320, 180) };
            using var player = new Player();
            player.Start(new Channel("Prueba", "Local", "av://lavfi:testsrc2=size=320x180:rate=25"),
                window.Handle, 0, 900, true);
            long start = Environment.TickCount64;
            while (Environment.TickCount64 - start < 12000)
            {
                Application.DoEvents();
                var state = player.State;
                if (state == 3 && player.Time >= 400 && player.Size == "320 × 180") return 0;
                if (state is 6 or 7) return 3;
                Thread.Sleep(25);
            }
            return 4;
        }
        catch { return 5; }
    }
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        if (args is ["--comprobar"]) { Environment.ExitCode = CheckPackage(); return; }
        using var mutex = new Mutex(true, @"Local\BrisaTV-ARM64-Primary", out bool primary);
        if (!primary)
        {
            foreach (var p in System.Diagnostics.Process.GetProcessesByName("BrisaTV"))
            {
                if (p.Id != Environment.ProcessId && p.MainWindowHandle != 0)
                {
                    if (IsIconic(p.MainWindowHandle)) ShowWindow(p.MainWindowHandle, 9);
                    SetForegroundWindow(p.MainWindowHandle); return;
                }
            }
            return;
        }
        Updates.OnOpen();
        Application.Run(new MainWindow());
    }
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hwnd, int cmd);
    public static string Error(Exception e) => e switch
    {
        HttpRequestException h when h.StatusCode != null => "El servidor respondió HTTP " + (int)h.StatusCode + ".",
        HttpRequestException => "Comprueba tu conexión y la dirección de la lista.",
        OperationCanceledException => "El servidor ha tardado demasiado en responder.",
        IOException => "Comprueba que se puede acceder al archivo.",
        _ => "Comprueba la lista e inténtalo de nuevo."
    };
}

