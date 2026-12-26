using System;
using System.IO;
using System.Linq;

namespace SuperD3Hud.TurboHud
{
    /// <summary>Copy trusted source files without feeding the compiler its own output.</summary>
    internal sealed class TurboPluginImport
    {
        internal int Copied, Skipped, Backups;
        private const StringComparison IgnoreCase = StringComparison.OrdinalIgnoreCase;

        internal static TurboPluginImport Copy(string source, string[] files, string target, bool bundled)
        {
            TurboPluginImport result = new TurboPluginImport();
            DirectoryInfo destination = Directory.CreateDirectory(target);
            if (files != null)
            {
                foreach (string file in files)
                    result.CopyFile(new FileInfo(file), destination);
            }
            else
            {
                DirectoryInfo root = new DirectoryInfo(source);
                if (root.FullName.TrimEnd('\\').Equals(destination.FullName.TrimEnd('\\'), IgnoreCase))
                    return result;
                if (bundled && root.Name.Equals("Default", IgnoreCase))
                    result.Skipped++;
                else
                    result.CopyFolder(root, destination, bundled);
            }
            return result;
        }

        private void CopyFolder(DirectoryInfo source, DirectoryInfo target, bool skipDefault)
        {
            foreach (FileInfo file in source.GetFiles("*.cs")) CopyFile(file, target);
            foreach (DirectoryInfo child in source.GetDirectories())
            {
                if ((child.Attributes & FileAttributes.ReparsePoint) != 0 ||
                    child.Name.StartsWith(".") || child.Name.Equals("bin", IgnoreCase) ||
                    child.Name.Equals("obj", IgnoreCase) ||
                    (skipDefault && child.Name.Equals("Default", IgnoreCase)) ||
                    target.FullName.StartsWith(child.FullName + "\\", IgnoreCase) ||
                    child.FullName.Equals(target.FullName.TrimEnd('\\'), IgnoreCase))
                {
                    Skipped++;
                    continue;
                }
                CopyFolder(child, new DirectoryInfo(Path.Combine(target.FullName, child.Name)), false);
            }
        }

        private void CopyFile(FileInfo file, DirectoryInfo target)
        {
            string path = Path.Combine(target.FullName, file.Name);
            if (!file.Extension.Equals(".cs", IgnoreCase) || (file.Attributes & FileAttributes.ReparsePoint) != 0 ||
                file.FullName.Equals(path, IgnoreCase)) { Skipped++; return; }
            if (!target.Exists) target.Create();
            bool exists = File.Exists(path);
            if (exists && file.Length == new FileInfo(path).Length &&
                File.ReadAllBytes(path).SequenceEqual(File.ReadAllBytes(file.FullName)))
            { Skipped++; return; }

            string temp = Path.Combine(target.FullName, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (Stream input = file.OpenRead())
                using (Stream output = File.Open(temp, FileMode.CreateNew, FileAccess.Write))
                    input.CopyTo(output);
                if (exists)
                {
                    string backup = path + ".bak";
                    if (File.Exists(backup)) backup = path + "." + Guid.NewGuid().ToString("N") + ".bak";
                    File.Replace(temp, path, backup);
                    Backups++;
                }
                else File.Move(temp, path);
                Copied++;
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }
}
