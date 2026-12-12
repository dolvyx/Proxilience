using System.IO;
using System.Text;

namespace Proxilience.Shared;

public static class LanguageStore
{
    public static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Proxilience",
        "ui-language.txt");

    public static string Load(string fallback = "en")
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                return fallback;
            }

            var code = File.ReadAllText(FilePath, Encoding.UTF8).Trim();
            return string.IsNullOrWhiteSpace(code) ? fallback : code;
        }
        catch
        {
            return fallback;
        }
    }

    public static void Save(string code)
    {
        var dir = Path.GetDirectoryName(FilePath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        File.WriteAllText(FilePath, code.Trim(), new UTF8Encoding(false));
    }
}
