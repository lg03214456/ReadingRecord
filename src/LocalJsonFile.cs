using System.IO;
using System.Text.Json;

namespace ReadingRecord;

internal sealed class LocalJsonFile<T>(string path) where T : class
{
    public T? Load() => File.Exists(path) ? JsonSerializer.Deserialize<T>(File.ReadAllText(path)) : null;

    public void Save(T? value)
    {
        if (value is null)
        {
            File.Delete(path);
            return;
        }
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(value));
            File.Move(temporary, path, true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }
}
