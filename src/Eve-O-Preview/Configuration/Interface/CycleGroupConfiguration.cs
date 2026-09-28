using System.Collections.Generic;
using Newtonsoft.Json;

namespace EveOPreview.Configuration
{
    // A single named cycle group: its switch hotkeys plus the ordered set of client titles that
    // belong to it (ClientsOrder maps a client title to its 1-based position in the cycle).
    public sealed class CycleGroupConfiguration
    {
        public CycleGroupConfiguration()
        {
            this.Name = "";
            this.ForwardHotkeys = new List<string>();
            this.BackwardHotkeys = new List<string>();
            this.ClientsOrder = new Dictionary<string, int>();
        }

        public string Name { get; set; }
        public List<string> ForwardHotkeys { get; set; }
        public List<string> BackwardHotkeys { get; set; }
        public Dictionary<string, int> ClientsOrder { get; set; }

        // The group's keys resume after the member last in front of this group when the client in front is not one of
        // its members, instead of starting again at the first member (see CycleGroupResume). Off by default.
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
        public bool KeepPlace { get; set; }
    }
}