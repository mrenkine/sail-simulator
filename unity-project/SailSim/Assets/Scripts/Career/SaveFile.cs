using System;
using System.IO;

namespace SailSim.Career
{
    /// <summary>Writes a file so that switching the console off half way can't lose it: the last good copy is kept next to it.</summary>
    public static class SaveFile
    {
        private static string Backup(string path) => path + ".bak";

        public static void Write(string path, string text)
        {
            string fresh = path + ".new";
            File.WriteAllText(fresh, text);
            if (File.Exists(path))
            {
                File.Copy(path, Backup(path), true);
                File.Delete(path);
            }
            File.Move(fresh, path);
        }

        /// <summary>
        /// Reads the file, or its copy if it can't be understood. Returns null if neither can. A damaged file is put
        /// aside and not overwritten.
        /// </summary>
        public static T Read<T>(string path, Func<string, T> parse) where T : class
        {
            if (File.Exists(path))
            {
                T value = parse(File.ReadAllText(path));
                if (value != null) return value;
                File.Copy(path, path + ".damaged", true);
                File.Delete(path);
            }
            return File.Exists(Backup(path)) ? parse(File.ReadAllText(Backup(path))) : null;
        }
    }
}
