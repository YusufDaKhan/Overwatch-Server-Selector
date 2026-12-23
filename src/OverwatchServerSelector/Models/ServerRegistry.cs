using System.Text.Json.Serialization;

namespace OverwatchServerSelector.Models
{
    public class ServerRegistry
    {
        public string Version { get; set; } = string.Empty;

        public List<RegionGroup> Regions { get; set; } = [];

        public ServerRegistry()
        {
        }

        [JsonConstructor]
        public ServerRegistry(string? version, List<RegionGroup>? regions)
        {
            Version = version ?? string.Empty;
            Regions = regions ?? [];
        }

        public static ServerRegistry FromCidrs(
            IEnumerable<string> cidrs,
            string version = "remote",
            string regionCode = "SYNC",
            string regionName = "Synced",
            string hubId = "merged",
            string hubName = "Merged")
        {
            var uniqueCidrs = new List<string>(
                new HashSet<string>(cidrs, StringComparer.OrdinalIgnoreCase));

            return new ServerRegistry
            {
                Version = version,
                Regions = uniqueCidrs.Count == 0
                    ? []
                    :
                    [
                        new RegionGroup
                        {
                            Code = regionCode,
                            Name = regionName,
                            Hubs =
                            [
                                new ServerHub
                                {
                                    Id = hubId,
                                    Name = hubName,
                                    Cidrs = uniqueCidrs
                                }
                            ]
                        }
                    ]
            };
        }
    }
}