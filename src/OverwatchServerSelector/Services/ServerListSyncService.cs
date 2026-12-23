using OverwatchServerSelector.Models;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text.Json;

namespace OverwatchServerSelector.Services
{
    public sealed class ServerListSyncService
    {
        public enum SyncSource
        {
            Remote, Cache, Bundled
        }

        public sealed record ServerListSync(
            ServerRegistry Registry,
            SyncSource Source,
            IReadOnlyList<string> Warnings);

        private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(8);

        private const string CacheFileName = "ip-blocks.cache.json";
        private const string BundledFileName = "ip-blocks.json";

        private const string QiiksListUrl =
            "https://raw.githubusercontent.com/Qiiks/ow2-server-list/main/ow2-servers.json";

        private const string ForyVerxBaseUrl =
            "https://raw.githubusercontent.com/foryVERX/Overwatch-Server-Selector/main/ip_lists/";

        private const string ForyVerxVersionUrl =
            ForyVerxBaseUrl + "IP_version.txt";

        private static readonly IReadOnlyDictionary<string, string> ForyVerxRegionUrls =
            new Dictionary<string, string>
            {
                ["EU"] = ForyVerxBaseUrl + "ip_ranges_EU.txt",
                ["ME"] = ForyVerxBaseUrl + "ip_ranges_ME.txt",
                ["NA_East"] = ForyVerxBaseUrl + "ip_ranges_NA_East.txt",
                ["NA_West"] = ForyVerxBaseUrl + "ip_ranges_NA_West.txt",
                ["NA_Central"] = ForyVerxBaseUrl + "ip_ranges_NA_central.txt",
                ["Australia"] = ForyVerxBaseUrl + "ip_ranges_Australia.txt",
                ["Brazil"] = ForyVerxBaseUrl + "ip_ranges_Brazil.txt"
            };

        private static bool TryNormalizeCidr(string value, out string normalized)
        {
            normalized = string.Empty;
            if (string.IsNullOrWhiteSpace(value) || !value.Contains("/"))
            {
                return false;
            }
            var parts = value.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);

            if (parts.Length != 2)
            {
                return false;
            }
            string ipPart = parts[0].Trim();
            string prefixPart = parts[1].Trim();

            if (string.IsNullOrEmpty(ipPart) || string.IsNullOrEmpty(prefixPart))
            {
                return false;
            }

            if (!IPAddress.TryParse(ipPart, out var ip) || !int.TryParse(prefixPart, out var prefix))
            {
                return false;
            }

            switch (ip.AddressFamily)
            {
                case AddressFamily.InterNetwork when prefix is < 0 or > 32:
                case AddressFamily.InterNetworkV6 when prefix is < 0 or > 128:
                    return false;
                case AddressFamily.InterNetwork:
                case AddressFamily.InterNetworkV6:
                    break;
                default:
                    return false;
            }

            normalized = $"{ip}/{prefix}";
            return true;
        }

        private static IReadOnlyList<string> ParseAndDedupeLines(string rawText, IList<string> warnings)
        {
            if (string.IsNullOrWhiteSpace(rawText))
            {
                return [];
            }
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var results = new List<string>();
            var lines = rawText.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

            foreach (string rawLine in lines)
            {
                string line = rawLine.Trim();
                if (string.IsNullOrEmpty(line) ||
                          line.StartsWith('#') ||
                          line.StartsWith("//") ||
                          line.StartsWith(';'))
                {
                    continue;
                }

                if (TryNormalizeCidr(line, out var normalized))
                {
                    if (seen.Add(normalized))
                    {
                        results.Add(normalized);
                    }
                }
                else if (line.Contains('-'))
                {
                    warnings.Add($"Skipped range entry: {line}");
                }
            }
            return results;
        }

        private readonly HttpClient _httpClient;

        public ServerListSyncService(HttpClient? httpClient = null)
        {
            _httpClient = httpClient ?? new HttpClient();

            if (httpClient is null)
            {
                _httpClient.Timeout = RequestTimeout;
            }
        }

        private static string GetCacheFilePath() =>
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "OverwatchServerSelector",
                CacheFileName);

        private static string GetBundledFilePath() =>
            Path.Combine(AppContext.BaseDirectory, BundledFileName);

        private static bool TrySaveCache(string cachePath, ServerRegistry registry, IList<string> warnings)
        {
            try
            {
                var dir = Path.GetDirectoryName(cachePath);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                var json = JsonSerializer.Serialize(registry, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(cachePath, json);
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                warnings.Add($"Failed to save cache to '{cachePath}': {ex.Message}");
                return false;
            }
        }

        private static bool TryLoadRegistry(string path, out ServerRegistry? registry)
        {
            registry = null;
            if (!File.Exists(path))
            {
                return false;
            }
            try
            {
                string json = File.ReadAllText(path);
                registry = JsonSerializer.Deserialize<ServerRegistry>(json);

                return registry is not null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                return false;
            }
        }

        private async Task<string?> FetchTextAsync(string url, IList<string> warnings, CancellationToken cancellationToken)
        {
            try
            {
                var body = await _httpClient.GetStringAsync(url, cancellationToken);
                return body;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
            {
                warnings.Add($"Failed to fetch '{url}': {ex.Message}");
                return null;
            }
        }

        private static void ParseQiiksRegistry(JsonElement root, HashSet<string> cidrs, IList<string> warnings)
        {
            if (root.ValueKind != JsonValueKind.Object)
            {
                warnings.Add("Qiiks registry JSON root was not an object.");
                return;
            }

            bool foundKnownShape = false;

            if (root.TryGetProperty("cidrs", out var topCidrs) && topCidrs.ValueKind == JsonValueKind.Array)
            {
                foundKnownShape = true;
                foreach (var item in topCidrs.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.String && item.GetString() is string raw)
                        cidrs.UnionWith(ParseAndDedupeLines(raw, warnings));
                }
            }

            foreach (var key in new[] { "regions", "hubs" })
            {
                if (!root.TryGetProperty(key, out var container)) continue;

                if (container.ValueKind != JsonValueKind.Object)
                {
                    warnings.Add($"Qiiks registry '{key}' property was not an object.");
                    continue;
                }

                foundKnownShape = true;
                foreach (var hub in container.EnumerateObject())
                {
                    var listElement = hub.Value.ValueKind == JsonValueKind.Object && hub.Value.TryGetProperty("cidrs", out var nested)
                        ? nested
                        : hub.Value;

                    if (listElement.ValueKind != JsonValueKind.Array)
                    {
                        warnings.Add($"Unexpected shape for Qiiks hub '{hub.Name}'.");
                        continue;
                    }

                    foreach (var item in listElement.EnumerateArray())
                    {
                        if (item.ValueKind == JsonValueKind.String && item.GetString() is string raw)
                            cidrs.UnionWith(ParseAndDedupeLines(raw, warnings));
                    }
                }
            }

            if (!foundKnownShape)
            {
                warnings.Add("Qiiks registry JSON did not contain 'cidrs', 'regions', or 'hubs'.");
            }
        }

        private async Task<ServerRegistry?> TryFetchRemoteAsync(IList<string> warnings, CancellationToken cancellationToken)
        {
            var cidrs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var kvp in ForyVerxRegionUrls)
            {
                var body = await FetchTextAsync(kvp.Value, warnings, cancellationToken);
                if (string.IsNullOrWhiteSpace(body))
                {
                    continue;
                }

                cidrs.UnionWith(ParseAndDedupeLines(body, warnings));
            }

            var qiiksJson = await FetchTextAsync(QiiksListUrl, warnings, cancellationToken);
            if (string.IsNullOrWhiteSpace(qiiksJson))
            {
                warnings.Add("Qiiks registry response was empty.");
            }
            else
            {
                try
                {
                    using var doc = JsonDocument.Parse(qiiksJson);
                    ParseQiiksRegistry(doc.RootElement, cidrs, warnings);
                }
                catch (JsonException ex)
                {
                    warnings.Add($"Failed to parse Qiiks registry JSON: {ex.Message}");
                }
            }

            if (cidrs.Count == 0)
            {
                return null;
            }

            return ServerRegistry.FromCidrs(cidrs);
        }

        public async Task<ServerListSync> SyncAsync(CancellationToken cancellationToken = default)
        {
            var cachePath = GetCacheFilePath();
            var bundledPath = GetBundledFilePath();
            var warnings = new List<string>();

            var remoteRegistry = await TryFetchRemoteAsync(warnings, cancellationToken);
            if (remoteRegistry is not null)
            {
                TrySaveCache(cachePath, remoteRegistry, warnings);
                return new ServerListSync(remoteRegistry, SyncSource.Remote, warnings);
            }

            if (TryLoadRegistry(cachePath, out var cachedRegistry))
            {
                warnings.Add("Using cached IP list.");
                return new ServerListSync(cachedRegistry, SyncSource.Cache, warnings);
            }

            if (TryLoadRegistry(bundledPath, out var bundledRegistry))
            {
                warnings.Add("Using bundled IP list.");
                return new ServerListSync(bundledRegistry, SyncSource.Bundled, warnings);
            }

            throw new InvalidOperationException("No server registry available from remote, cache, or bundled sources.");
        }
    }
}