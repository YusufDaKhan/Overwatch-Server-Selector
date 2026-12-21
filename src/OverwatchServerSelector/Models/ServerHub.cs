namespace OverwatchServerSelector.Models
{
    public class ServerHub
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;

        public List<string> Cidrs { get; set; } = [];
    }
}
