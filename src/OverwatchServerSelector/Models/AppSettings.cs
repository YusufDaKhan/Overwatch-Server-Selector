namespace OverwatchServerSelector.Models
{
    public class AppSettings
    {
        public string? SavedGamePath { get; set; }
        public List<string> SelectedHubIds { get; set; } = [];
        public string? CachedRegistryJson { get; set; }
        public DateTimeOffset LastSyncedUtc { get; set; }
    }
}
