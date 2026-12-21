namespace OverwatchServerSelector.Models
{
    public class ServerRegistry
    {
        public string Version { get; set; } = string.Empty;

        public List<RegionGroup> Regions { get; set; } = [];

    }
}
