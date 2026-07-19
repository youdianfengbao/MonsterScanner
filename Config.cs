using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MonsterScanner;

public sealed class Config
{
    private const int _version = 1;

    /// <summary>扫描间隔毫秒，0=每帧扫描</summary>
    public int ScanIntervalMs = 0;

    /// <summary>到达判定距离</summary>
    public float ArrivalDistance = 5.0f;

    /// <summary>同时监控的怪物名称列表</summary>
    public List<string> MonsterNames = new();

    public event Action? Modified;
    public void NotifyModified() => Modified?.Invoke();

    public void Load(FileInfo file)
    {
        if (!file.Exists)
        {
            Service.Log.Info($"Config file {file.FullName} does not exist, skipping load.");
            return;
        }
        try
        {
            using var json = JsonDocument.Parse(File.OpenRead(file.FullName), new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
            var ser = BuildSerializationOptions();
            var thisType = GetType();
            foreach (var jfield in json.RootElement.GetProperty("Payload").EnumerateObject())
            {
                var thisField = thisType.GetField(jfield.Name);
                if (thisField != null)
                {
                    var value = jfield.Value.Deserialize(thisField.FieldType, ser);
                    if (value != null)
                        thisField.SetValue(this, value);
                }
            }
        }
        catch (Exception e)
        {
            Service.Log.Error($"Failed to load config from {file.FullName}: {e}");
        }
    }

    public void Save(FileInfo file)
    {
        try
        {
            using var fstream = new FileStream(file.FullName, FileMode.Create, FileAccess.Write, FileShare.Read);
            using var jwriter = new Utf8JsonWriter(fstream, new JsonWriterOptions { Indented = true });
            jwriter.WriteStartObject();
            jwriter.WriteNumber("Version", _version);
            jwriter.WritePropertyName("Payload");
            var ser = BuildSerializationOptions();
            JsonSerializer.Serialize(jwriter, this, GetType(), ser);
            jwriter.WriteEndObject();
        }
        catch (Exception e)
        {
            Service.Log.Error($"Failed to save config to {file.FullName}: {e}");
        }
    }

    private static JsonSerializerOptions BuildSerializationOptions() => new()
    {
        IncludeFields = true,
        WriteIndented = true,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };
}
