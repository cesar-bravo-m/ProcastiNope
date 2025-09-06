using System.Diagnostics;

namespace ProcastiNope.Utils;

internal class ExtractAppNames
{
    public static List<string> GetWindowTitles()
    {
        var processNames = new List<string>();
        Process[] processes = Process.GetProcesses();

        foreach (Process p in processes)
        {
            try
            {
                if (p.MainWindowTitle.Length > 0)
                {
                    processNames.Add(p.MainWindowTitle);
                }
            }
            catch
            {
            }
        }
        return processNames;
    }
}
