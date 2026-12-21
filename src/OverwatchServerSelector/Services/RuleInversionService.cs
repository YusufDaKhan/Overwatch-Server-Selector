using OverwatchServerSelector.Models;

namespace OverwatchServerSelector.Services
{
    public class RuleInversionService
    {
        public IReadOnlyList<string> ComputeBlockedCidrs(
            ServerRegistry? registry,
            IEnumerable<string>? selectedHubIds)
        {
            if (registry?.Regions is null or { Count: 0 })
                return [];

            var allowedHubs = new HashSet<string>(
                (selectedHubIds ?? []).Where(id => !string.IsNullOrWhiteSpace(id)),
                StringComparer.OrdinalIgnoreCase);

            // Empty selection => don't accidentally block every hub
            if (allowedHubs.Count == 0)
                return [];

            return registry.Regions
                .Where(region => region is not null)
                .SelectMany(region => region.Hubs ?? [])
                .Where(hub => hub is not null && !allowedHubs.Contains(hub.Id))
                .SelectMany(hub => hub.Cidrs ?? [])
                .Select(cidr => cidr?.Trim())
                .Where(cidr => !string.IsNullOrWhiteSpace(cidr))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Cast<string>()
                .ToList();
        }
    }
}