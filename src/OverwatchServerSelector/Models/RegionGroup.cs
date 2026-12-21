namespace OverwatchServerSelector.Models
{
    public class RegionGroup
    {
        public string Code { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public List<ServerHub> Hubs { get; set; } = [];
    }
}
