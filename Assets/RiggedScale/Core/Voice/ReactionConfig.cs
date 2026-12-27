using System;

namespace RiggedScale.Core
{
    /// <summary>The only five fields allowed in the generated client file. No free-form headers.</summary>
    [Serializable]
    public sealed class ReactionConfig
    {
        public string endpoint = "", build = "", revision = "", cast = "", templates = "";

        // JsonUtility ignores unknown keys. Check the exact generated representation as well,
        // so copying a private worker profile or a credential into Resources fails the build.
        public bool Matches(string json, string expectedCast)
        {
            if (string.IsNullOrEmpty(json) || json.Length > 2048 ||
                !ReactionCache.Hex(revision, 64) || !ReactionCache.Hex(cast, 64) ||
                templates != Reaction.TemplateHash || cast != expectedCast ||
                !ValidEndpoint(endpoint, build, "/v1/voice")) return false;
            string canonical = "{\"endpoint\":\"" + endpoint + "\",\"build\":\"" + build +
                "\",\"revision\":\"" + revision + "\",\"cast\":\"" + cast +
                "\",\"templates\":\"" + templates + "\"}";
            return json.TrimEnd('\r', '\n') == canonical;
        }

        internal static bool ValidEndpoint(string endpoint, string build, string path)
        {
            if (string.IsNullOrEmpty(build) || build.Length > 48) return false;
            foreach (char c in build)
                if (!(c >= 'A' && c <= 'Z' || c >= 'a' && c <= 'z' || c >= '0' && c <= '9' ||
                      c == '.' || c == '-' || c == '_')) return false;
            if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) ||
                uri.Scheme != Uri.UriSchemeHttps || uri.HostNameType != UriHostNameType.Dns || uri.IsLoopback ||
                !uri.Host.Contains(".") || endpoint != "https://" + uri.Host + path) return false;
            foreach (string part in uri.Host.Split('.'))
            {
                if (part.Length == 0 || part.Length > 63 || part[0] == '-' || part[part.Length - 1] == '-') return false;
                foreach (char c in part)
                    if (!(c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '-')) return false;
            }
            return true;
        }
    }
}
