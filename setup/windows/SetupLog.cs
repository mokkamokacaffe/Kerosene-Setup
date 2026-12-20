using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace KeroseneSetup
{
    // Optional support log. Never pass user input, paths, URLs or exception messages as event codes.
    // This is separate from the local backup inventory, which needs exact paths for recovery.
    internal static class SetupLog
    {
        const int Limit = 64 * 1024;
        static readonly object Gate = new object();
        static FileStream output;
        static string path;
        static bool full;

        internal static string LogPath
        {
            get { lock (Gate) return path; }
        }

        static void Disable()
        {
            var previous = output;
            output = null;
            path = null;
            full = false;
            // Losing the diagnostic log must never interrupt setup or its rollback.
            try { if (previous != null) previous.Dispose(); }
            catch (Exception) { }
        }

        internal static void Start(string directory)
        {
            lock (Gate)
            {
                Disable();
                if (String.IsNullOrWhiteSpace(directory)) return;
                try
                {
                    var dir = Files.Full(directory);
                    Files.NoLinks(dir);
                    Directory.CreateDirectory(dir);
                    var name = "setup-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) +
                               "-" + Guid.NewGuid().ToString("N").Substring(0, 12) + ".log";
                    var file = Files.Under(dir, name);
                    Files.NoLinks(file);
                    // Keep the same handle throughout the session. Never append to an existing path.
                    output = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
                    path = file;
                    Append("setup.start version=" + typeof(SetupLog).Assembly.GetName().Version);
                }
                catch (Exception) { Disable(); }
            }
        }

        static string Code(string value, int max)
        {
            if (value == null || value.Length > max || String.IsNullOrWhiteSpace(value)) return "redacted";
            foreach (char c in value)
                if (!(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' ||
                      " ._-=+,:;".IndexOf(c) >= 0))
                    return "redacted";
            return value;
        }

        // Called under Gate. Reserve room for one final line explaining why the log ends.
        static void Append(string code)
        {
            string stamp = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z' ", CultureInfo.InvariantCulture);
            if (output.Position + stamp.Length + code.Length + 2 > Limit - 48)
            {
                code = "log.limit";
                full = true;
            }
            byte[] line = Encoding.ASCII.GetBytes(stamp + code + "\r\n");
            output.Write(line, 0, line.Length);
            output.Flush();
        }

        internal static void Write(string code)
        {
            lock (Gate)
            {
                if (output == null || full) return;
                try { Append(Code(code, 240)); }
                catch (Exception) { Disable(); }
            }
        }

        internal static void Failure(string stage, Exception ex)
        {
            lock (Gate)
            {
                if (output == null || full) return;
                try
                {
                    string code = "failure stage=" + Code(stage, 40);
                    for (int i = 0; ex != null && i < 3; ++i, ex = ex.InnerException)
                        code += (i == 0 ? " type=" : " cause=") + Code(ex.GetType().Name, 36) +
                                " hr=0x" + ex.HResult.ToString("X8", CultureInfo.InvariantCulture);
                    Append(code);
                }
                catch (Exception) { Disable(); }
            }
        }
    }
}
