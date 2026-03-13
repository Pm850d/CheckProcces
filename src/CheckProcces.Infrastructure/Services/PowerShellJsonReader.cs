using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace CheckProcces.Infrastructure.Services;

internal static class PowerShellJsonReader
{
    private const int DefaultTimeoutMs = 10000;

    public static JsonElement? TryExecute(string script, int timeoutMs = DefaultTimeoutMs)
    {
        try
        {
            var encodedScript = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
            using var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand {encodedScript}",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8
                }
            };

            process.Start();
            var stdout = process.StandardOutput.ReadToEnd();
            var stderr = process.StandardError.ReadToEnd();

            if (!process.WaitForExit(timeoutMs))
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch
                {
                    // Ignore termination failures.
                }

                return null;
            }

            if (process.ExitCode != 0 || string.IsNullOrWhiteSpace(stdout) || !string.IsNullOrWhiteSpace(stderr))
            {
                return null;
            }

            using var document = JsonDocument.Parse(stdout);
            return document.RootElement.Clone();
        }
        catch
        {
            return null;
        }
    }

    public static IEnumerable<JsonElement> EnumerateSingleOrArray(JsonElement root)
    {
        if (root.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in root.EnumerateArray())
            {
                yield return item;
            }

            yield break;
        }

        if (root.ValueKind != JsonValueKind.Null && root.ValueKind != JsonValueKind.Undefined)
        {
            yield return root;
        }
    }

    public static string GetString(JsonElement element, string propertyName, string fallback = "n/a")
    {
        if (element.ValueKind == JsonValueKind.Object &&
            element.TryGetProperty(propertyName, out var property) &&
            property.ValueKind != JsonValueKind.Null &&
            property.ValueKind != JsonValueKind.Undefined)
        {
            return property.ValueKind == JsonValueKind.String
                ? property.GetString() ?? fallback
                : property.ToString();
        }

        return fallback;
    }

    public static ulong? GetUInt64(JsonElement element, string propertyName)
    {
        if (element.ValueKind != JsonValueKind.Object ||
            !element.TryGetProperty(propertyName, out var property) ||
            property.ValueKind == JsonValueKind.Null ||
            property.ValueKind == JsonValueKind.Undefined)
        {
            return null;
        }

        if (property.ValueKind == JsonValueKind.Number && property.TryGetUInt64(out var numeric))
        {
            return numeric;
        }

        return ulong.TryParse(property.ToString(), out var parsed) ? parsed : null;
    }
}
