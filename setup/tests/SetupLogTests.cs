using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace KeroseneSetup
{
    static class SetupLogTests
    {
        static string ReadDuringSetup()
        {
            using (var input = new FileStream(SetupLog.LogPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var reader = new StreamReader(input))
                return reader.ReadToEnd();
        }

        public static void Run(string root)
        {
            string dir = Files.Under(root, @"diagnostics\logs");
            SetupLog.Write("before.start");
            SetupLog.Failure("before.start", new IOException());
            Tests.Is(SetupLog.LogPath == null && !Directory.Exists(dir), "no diagnostic file before Start");
            try
            {
                SetupLog.Start(dir);
                var first = SetupLog.LogPath;
                Tests.Is(first != null && Path.GetDirectoryName(first) == dir &&
                         ReadDuringSetup().Contains("setup.start version=" + typeof(SetupLog).Assembly.GetName().Version),
                         "session header includes Setup version and is readable while running");
                SetupLog.Write("review.items count=3");
                var error = new UnauthorizedAccessException("SECRET", new IOException(@"C:\SECRET\file.asi"));
                SetupLog.Failure("plan", error);
                SetupLog.Write("event\r\nforged");
                SetupLog.Write(@"C:\SECRET\file.asi");
                SetupLog.Write(new string('q', 1000));
                Parallel.For(0, 32, i => SetupLog.Write("worker=" + i));
                var text = ReadDuringSetup();
                var lines = text.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
                Tests.Is(text.Contains("review.items count=3") &&
                         text.Contains("failure stage=plan type=UnauthorizedAccessException hr=0x" +
                                       error.HResult.ToString("X8")) && text.Contains("cause=IOException") &&
                         !text.Contains("SECRET") && !text.Contains("forged") && !text.Contains("qqqq"),
                         "diagnostics preserve error codes without paths, exception text or injected lines");
                Tests.Is(lines.Length == 38 && lines.Count(line => line.Contains(" worker=")) == 32 &&
                         lines.All(line => line.Length < 270 &&
                            Regex.IsMatch(line, @"^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d\.\d{3}Z ")),
                         "concurrent events stay on separate bounded UTC lines");
                SetupLog.Start(dir);
                Tests.Is(SetupLog.LogPath != first && File.ReadAllText(first) == text,
                         "new session keeps the previous diagnostic log intact");
                for (int i = 0; i < 350; ++i) SetupLog.Write(new string('a', 220));
                var capped = ReadDuringSetup();
                SetupLog.Write("after.limit");
                Tests.Is(capped.Length <= 65536 && capped.EndsWith("log.limit\r\n") && ReadDuringSetup() == capped,
                         "diagnostic session stops at the size cap");
                SetupLog.Start(first); // An existing file is not a usable log directory.
                SetupLog.Write("not.written");
                SetupLog.Failure("unavailable", null);
                Tests.Is(SetupLog.LogPath == null && File.ReadAllText(first) == text,
                         "unavailable log directory does not interrupt Setup");
            }
            finally { SetupLog.Start(null); }
        }
    }
}
