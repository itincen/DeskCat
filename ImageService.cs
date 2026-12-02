using System;

namespace PocketCat
{
    internal sealed class ImageService
    {
        public string Provider { get; private set; }
        public string Protocol { get; private set; }
        public string Model { get; private set; }
        public Uri Endpoint { get; private set; }
        public bool IsGemini { get { return Protocol == "gemini"; } }
        public bool IsOfficialOpenAI { get { return Provider == "openai"; } }

        public static string DefaultModel(string provider)
        {
            if (provider == "openai") return "gpt-image-2.6-sunburst";
            if (provider == "gemini") return "gemini-3.1-flash-image";
            return "";
        }

        public static string DefaultEndpoint(string provider, string model)
        {
            if (provider == "openai") return "https://api.openai.com/v1/images/edits";
            if (provider == "gemini")
                return "https://generativelanguage.googleapis.com/v1beta/models/" +
                    Uri.EscapeDataString((model ?? "").Trim()) + ":generateContent";
            return "";
        }

        public static bool TryCreate(string provider, string protocol, string endpoint, string model,
            out ImageService service, out string error)
        {
            service = null;
            model = (model ?? "").Trim();
            if (provider != "custom") protocol = provider;
            error = "请选择生图服务和接口格式。";
            if (protocol != "openai" && protocol != "gemini") return false;
            error = "请填写服务商提供的生图模型名称。";
            if (model.Length == 0 || model.Length > 256 || model == "." || model == "..") return false;
            foreach (char c in model)
                if (char.IsControl(c)) return false;

            string address = provider == "custom" ? (endpoint ?? "").Trim() : DefaultEndpoint(provider, model);
            error = "请输入完整的生图接口地址。";
            if (address.Length == 0 || address.Length > 4096) return false;
            // A model template belongs in the path. The receiving host must stay fixed.
            int template = address.IndexOf("{model}", StringComparison.Ordinal);
            if (template >= 0)
            {
                int schemeEnd = address.IndexOf("://", StringComparison.Ordinal);
                int pathStart = schemeEnd < 0 ? -1 : address.IndexOf('/', schemeEnd + 3);
                if (pathStart < 0 || template < pathStart) return false;
                address = address.Replace("{model}", Uri.EscapeDataString(model));
            }

            Uri uri;
            if (!Uri.TryCreate(address, UriKind.Absolute, out uri) || uri.Host.Length == 0) return false;
            error = "远程接口请使用 HTTPS，本机 localhost 接口也可以使用 HTTP。";
            if (uri.Scheme != Uri.UriSchemeHttps && !(uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback))
                return false;
            error = "请把密钥填在密钥框中，接口地址请去掉身份信息和片段标识。";
            if (!string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Fragment)) return false;
            foreach (string item in uri.Query.TrimStart('?').Split('&'))
            {
                string name = Uri.UnescapeDataString(item.Split('=')[0]).Replace("-", "").Replace("_", "").ToLowerInvariant();
                if (name.Contains("key") || name.Contains("token") || name.Contains("signature") ||
                    name.Contains("credential") || name.Contains("secret") || name == "sig") return false;
            }
            if (provider == "custom" && protocol == "gemini")
            {
                error = "Gemini 接口地址应包含 {model}，或以 /models/模型名:generateContent 结尾。";
                string suffix = "/models/" + Uri.EscapeDataString(model) + ":generateContent";
                if (template < 0 && !uri.AbsolutePath.EndsWith(suffix, StringComparison.Ordinal)) return false;
            }

            service = new ImageService { Provider = provider, Protocol = protocol, Model = model, Endpoint = uri };
            error = null;
            return true;
        }

        public static bool CanRememberCustomEndpoint(string protocol, string endpoint, string model)
        {
            string original = (endpoint ?? "").Trim();
            ImageService service;
            string error;
            if (original.IndexOfAny(new[] { '?', '#' }) >= 0 ||
                !TryCreate("custom", protocol, original, model, out service, out error))
                return false;

            int authority = original.IndexOf("://", StringComparison.Ordinal);
            if (authority < 0) return false;
            int pathStart = original.IndexOf('/', authority + 3);
            if (pathStart < 0) return false;
            // Match the entered path so URI normalization cannot hide extra segments.
            string path = original.Substring(pathStart);
            if (!service.IsGemini) return path == "/v1/images/edits";
            const string prefix = "/v1beta/models/";
            const string suffix = ":generateContent";
            return path == prefix + "{model}" + suffix ||
                path == prefix + Uri.EscapeDataString(service.Model) + suffix;
        }
    }
}
