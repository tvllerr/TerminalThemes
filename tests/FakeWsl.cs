// Stands in for wsl.exe in the launcher tests: writes its raw command line and its current folder to the file named by FAKEWSL_OUT.
using System;
using System.IO;

static class FakeWsl
{
    static int Main()
    {
        string o = Environment.GetEnvironmentVariable("FAKEWSL_OUT");
        if (!string.IsNullOrEmpty(o)) File.WriteAllText(o, "CMD=" + Environment.CommandLine + "\nDIR=" + Environment.CurrentDirectory + "\n");
        return 0;
    }
}
