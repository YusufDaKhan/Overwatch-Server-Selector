using NetFwTypeLib;

namespace OverwatchServerSelector.Services
{
    public class FirewallService
    {
        private const string RulePrefix = "OW_Selector_";

        private static INetFwPolicy2 CreatePolicy()
        {
            Type policyType = Type.GetTypeFromProgID("HNetCfg.FwPolicy2");

            if (policyType == null)
            {
                throw new InvalidOperationException("Windows Firewall COM policy (HNetCfg.FwPolicy2) is unavailable.");
            }

            return (INetFwPolicy2)(Activator.CreateInstance(policyType)

                ?? throw new InvalidOperationException("Failed to create INetFwPolicy2 instance."));
        }

        public void ClearRules()
        {
            var policy = CreatePolicy();
            var namesToDelete = new List<string>();

            foreach (INetFwRule rule in policy.Rules)
            {
                if (!string.IsNullOrEmpty(rule.Name) && rule.Name.StartsWith(RulePrefix, StringComparison.OrdinalIgnoreCase))
                {
                    namesToDelete.Add(rule.Name);
                }
            }

            foreach (var name in namesToDelete)
            {
                policy.Rules.Remove(name);
            }

        }

        public void ApplyBlockRules(string overwatchExePath, IReadOnlyList<string> cidrs)
        {
            ClearRules();

            if (cidrs is null or { Count: 0 })
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(overwatchExePath))
            {
                throw new ArgumentException("Overwatch executable path is required.", nameof(overwatchExePath));
            }

            var policy = CreatePolicy();

            Type ruleType = Type.GetTypeFromProgID("HNetCfg.FwRule")
                ?? throw new InvalidOperationException("Windows Firewall COM rule (HNetCfg.FwRule) is unavailable.");

            const int chunkSize = 100;

            for (int i = 0, part = 1; i < cidrs.Count; i += chunkSize, part++)
            {
                var chunk = cidrs.Skip(i).Take(chunkSize);

                var rule = (INetFwRule)(Activator.CreateInstance(ruleType)
                    ?? throw new InvalidOperationException("Failed to create INetFwRule instance."));

                rule.Name = $"{RulePrefix}Block_{part}";
                rule.ApplicationName = overwatchExePath;
                rule.Direction = NET_FW_RULE_DIRECTION_.NET_FW_RULE_DIR_OUT;
                rule.Action = NET_FW_ACTION_.NET_FW_ACTION_BLOCK;
                rule.RemoteAddresses = string.Join(",", chunk);
                rule.Enabled = true;

                policy.Rules.Add(rule);
            }
        }
    }
}