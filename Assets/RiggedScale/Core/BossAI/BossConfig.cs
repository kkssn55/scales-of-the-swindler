using System;

namespace RiggedScale.Core
{
    // Public client metadata only. The canonical representation excludes keys, arbitrary headers
    // and provider settings. No fallback URL is compiled into the game.
    [Serializable]
    public sealed class BossConfig
    {
        public string endpoint = "", build = "";

        public bool Matches(string json)
        {
            if (string.IsNullOrEmpty(json) || json.Length > 1024 ||
                !ReactionConfig.ValidEndpoint(endpoint, build, "/v1/boss")) return false;
            string canonical = "{\"endpoint\":\"" + endpoint + "\",\"build\":\"" + build + "\"}";
            return json.TrimEnd('\r', '\n') == canonical;
        }
    }
}
