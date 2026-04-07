using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using WorkTreeGui.Core.Models;
using WorkTreeGui.Core.Services;

namespace WorkTreeGui.App.Infrastructure;

public sealed class JsonAppSettingsStore : IAppSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    public string SettingsPath { get; }

    public JsonAppSettingsStore(string settingsPath)
    {
        SettingsPath = settingsPath;

        if (JsonOptions.Converters.OfType<RepositoryIdJsonConverter>().Any() == false)
        {
            JsonOptions.Converters.Add(new RepositoryIdJsonConverter());
        }
    }

    public async Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(SettingsPath))
        {
            return AppSettings.Empty;
        }

        try
        {
            await using var fs = File.OpenRead(SettingsPath);
            var settings = await JsonSerializer.DeserializeAsync<AppSettings>(fs, JsonOptions, cancellationToken);
            if (settings is null) return AppSettings.Empty;
            // 兼容旧版本：字段可能为 null
            return settings with
            {
                CreatedBranches = settings.CreatedBranches ?? Array.Empty<CreatedBranchRecord>(),
                RecentStartPoints = NormalizeRecentStartPoints(settings.RecentStartPoints)
            };
        }
        catch
        {
            // 如果配置损坏/版本不兼容，先回退为默认；后续 UI 会覆盖保存
            return AppSettings.Empty;
        }
    }

    private static IReadOnlyList<string> NormalizeRecentStartPoints(IReadOnlyList<string>? items)
    {
        var list = new List<string>();

        void Add(string? s)
        {
            if (string.IsNullOrWhiteSpace(s)) return;
            s = s.Trim();
            if (list.Any(x => string.Equals(x, s, StringComparison.OrdinalIgnoreCase))) return;
            list.Add(s);
        }

        if (items is not null)
        {
            foreach (var i in items) Add(i);
        }

        Add("HEAD");
        return list.Take(10).ToList();
    }

    public async Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        var dir = Path.GetDirectoryName(SettingsPath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir!);
        }

        var tmp = SettingsPath + ".tmp";
        await using (var fs = File.Create(tmp))
        {
            await JsonSerializer.SerializeAsync(fs, settings, JsonOptions, cancellationToken);
        }

        if (File.Exists(SettingsPath))
        {
            File.Replace(tmp, SettingsPath, destinationBackupFileName: null);
        }
        else
        {
            File.Move(tmp, SettingsPath);
        }
    }
}

file sealed class RepositoryIdJsonConverter : JsonConverter<RepositoryId>
{
    public override RepositoryId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var guid = reader.GetGuid();
        return new RepositoryId(guid);
    }

    public override void Write(Utf8JsonWriter writer, RepositoryId value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(value.Value);
    }
}

