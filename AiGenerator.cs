using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Authentication;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace PocketCat
{
    internal static class AiGenerator
    {
        private const string InvalidImage = "无法读取生图服务返回的图片。请使用返回 PNG 或 JPEG 的服务。";
        private const int SheetSize = 1024;
        private const int MaximumResponseBytes = 32 * 1024 * 1024;
        private const int MinimumImageSide = 96;
        private const int MaximumImageSide = 4096;
        private const int MaximumAtlasSide = 3072;
        private static readonly HttpClient Client = CreateClient();

        private const string Prompt = @"Use the uploaded photo as a strict identity reference for this individual pet. Determine whether the subject is a cat or a dog, and draw the same individual and species in all nine poses.
Create one square 3-by-3 sprite sheet for a desktop pet, preferably 1024 by 1024 pixels.
Redraw the whole animal in original, hand-inked 2D animation style. Use confident graphite contours, broad graphic fur shapes, two-level cel shading and expressive eyes. Keep the character readable at 125 pixels. Avoid photographic textures and individual rendered hairs.
Preserve the reference pet's face shape, coat colors, unusual markings, cheek and chest patches, eye color, ears, paws, and tail across every pose. Keep asymmetric markings on the anatomically correct side. When the reference shows a dog, preserve its actual muzzle length, head shape, natural ear shape or droop, canine paws, and body proportions. When it shows a cat, preserve its feline face, whiskers, body, and paws. If the reference pet wears a collar or tag, preserve that exact accessory consistently. Never add a collar, tag, or generic accessory if the reference pet has none.

Layout: an invisible, regular 3-column by 3-row grid filling the entire square canvas. Each pose must be in its own equally sized cell. Each cell contains exactly one fully visible pet, including the ears, paws and tail. Leave generous clear padding around each pose and between cells. Center the torso horizontally in its cell and align the lowest grounded paws consistently near the bottom of each cell. Maintain the same scale, proportions and art style throughout. The nine poses must be separate. Do not draw gridlines, text, additional accessories, props, clothes, keyboard, mouse, floor, shadows, borders, or a checkerboard.

Row 1, left to right:
1. Front-facing seated idle, looking at the viewer, with both forepaws visible and ready.
2. Same front-facing seated pose, with the forepaw on the viewer's LEFT pressing slightly down and left, toes flattening on an imaginary keyboard. Keep the target within one paw's width of the resting foot. Other paw remains in the idle position.
3. Same front-facing seated pose, with the forepaw on the viewer's RIGHT pressing slightly down and right. Keep the target within one paw's width of the resting foot. Other paw remains in the idle position.

Row 2, left to right:
4. Seated, leaning slightly toward screen RIGHT with the corresponding forepaw resting on an imaginary computer mouse on the same tabletop as the feet. Keep the elbow low and the wrist only one paw-height above the floor.
5. Same mouse-reaching pose and camera as pose 4, with that forepaw bending and pressing slightly downward as if clicking, still toward screen RIGHT.
6. Full-body side profile facing screen RIGHT, making an open-mouth reaction with all feet grounded. For a cat, draw a defensive feline hiss with ears swept back, a raised tail and arched back. For a dog, draw an alert bark with a breed-appropriate muzzle, natural ear carriage, a slight lean forward, and a canine body silhouette. Draw only the pet, with no sound marks.

Row 3, left to right:
7. Full-body side profile facing screen RIGHT, walking on four paws. Near front paw and far hind paw step forward.
8. Same side walking view and scale as pose 7, now with the far front paw stepping well forward and the near front paw planted under the shoulder, and opposite hind legs extended. Use visibly different toe locations and elbow silhouettes. Keep the head and torso aligned with pose 7.
9. Same front-facing seated idle pose as pose 1, with both eyes gently closed for a blink.";

        public static Task<Bitmap> GenerateAsync(Bitmap referencePhoto, ImageService service, string apiKey, CancellationToken token)
        {
            return GenerateAsync(Client, referencePhoto, service, apiKey, token);
        }

        private static HttpClient CreateClient()
        {
            var handler = new HttpClientHandler {
                AllowAutoRedirect = false,
                UseCookies = false,
                SslProtocols = SslProtocols.Tls12
            };
            return new HttpClient(handler) {
                Timeout = Timeout.InfiniteTimeSpan,
                MaxResponseContentBufferSize = MaximumResponseBytes
            };
        }

        internal static async Task<Bitmap> GenerateAsync(HttpClient client, Bitmap referencePhoto,
            ImageService service, string apiKey, CancellationToken token)
        {
            if (referencePhoto == null)
                throw new ArgumentNullException("referencePhoto");
            if (service == null)
                throw new ArgumentNullException("service");
            string key = (apiKey ?? "").Trim();
            if ((key.Length == 0 && service.Provider != "custom") ||
                (key.Length != 0 && !IsHeaderToken(key)))
                throw new ArgumentException("请输入有效的 API 密钥。", "apiKey");
            token.ThrowIfCancellationRequested();

            byte[] photo = EncodeReference(referencePhoto);
            using (var deadline = CancellationTokenSource.CreateLinkedTokenSource(token))
            using (var request = new HttpRequestMessage(HttpMethod.Post, service.Endpoint))
            {
                deadline.CancelAfter(TimeSpan.FromMinutes(5));
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                if (service.IsGemini)
                {
                    if (key.Length != 0)
                        request.Headers.Add("x-goog-api-key", key);
                    request.Content = BuildGeminiContent(photo);
                }
                else
                {
                    if (key.Length != 0)
                        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
                    request.Content = BuildEditContent(photo, service);
                }

                try
                {
                    using (HttpResponseMessage response = await client.SendAsync(request,
                        HttpCompletionOption.ResponseContentRead, deadline.Token).ConfigureAwait(false))
                    {
                        deadline.Token.ThrowIfCancellationRequested();
                        if (!response.IsSuccessStatusCode)
                            throw new InvalidOperationException(StatusMessage((int)response.StatusCode));

                        if (response.Content == null)
                            throw new InvalidOperationException("生图服务没有返回动作图。");
                        byte[] content = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                        deadline.Token.ThrowIfCancellationRequested();
                        if (content.Length > MaximumResponseBytes)
                            throw new InvalidOperationException("生图服务返回的数据过大。请降低输出分辨率。");
                        string download;
                        Bitmap sheet = DecodeSheet(content, service.IsGemini, out download);
                        if (sheet == null)
                            sheet = await DownloadSheetAsync(download, service, key, deadline.Token).ConfigureAwait(false);
                        if (deadline.IsCancellationRequested)
                        {
                            sheet.Dispose();
                            deadline.Token.ThrowIfCancellationRequested();
                        }
                        return sheet;
                    }
                }
                catch (OperationCanceledException)
                {
                    token.ThrowIfCancellationRequested();
                    throw new TimeoutException("等待生图结果超时。请求可能已提交，请先检查 API 用量。");
                }
                catch (HttpRequestException)
                {
                    token.ThrowIfCancellationRequested();
                    if (deadline.IsCancellationRequested)
                        throw new TimeoutException("等待生图结果超时。请求可能已提交，请先检查 API 用量。");
                    throw new InvalidOperationException("无法读取生图服务的响应。请检查网络、服务地址和 API 用量。");
                }
                catch (IOException)
                {
                    token.ThrowIfCancellationRequested();
                    if (deadline.IsCancellationRequested)
                        throw new TimeoutException("等待生图结果超时。请求可能已提交，请先检查 API 用量。");
                    throw new InvalidOperationException("读取生图结果时连接中断。请检查网络和 API 用量。");
                }
            }
        }

        private static string ImagePrompt(bool transparent, bool gemini)
        {
            const string magenta = "a single completely uniform, solid #FF00FF (pure magenta) background in all outside spaces and gutters, with no tint, shading, texture, or glow. Do not use this exact key color in the pet or its collar.";
            string background = transparent
                ? "Use true transparent alpha around the pets and throughout the gutters."
                : gemini ? "Use " + magenta
                : "Use true transparent alpha if available. Otherwise use " + magenta;
            return Prompt + "\n\nBackground: " + background;
        }

        private static MultipartFormDataContent BuildEditContent(byte[] photo, ImageService service)
        {
            var form = new MultipartFormDataContent();
            form.Add(new StringContent(service.Model), "model");
            form.Add(new StringContent(ImagePrompt(service.IsOfficialOpenAI, false)), "prompt");
            if (service.IsOfficialOpenAI)
            {
                form.Add(new StringContent("1024x1024"), "size");
                form.Add(new StringContent("high"), "quality");
                form.Add(new StringContent("transparent"), "background");
                form.Add(new StringContent("png"), "output_format");
            }
            var image = new ByteArrayContent(photo);
            image.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            form.Add(image, "image", "pet-reference.png");
            return form;
        }

        private static StringContent BuildGeminiContent(byte[] photo)
        {
            var request = new {
                contents = new[] { new {
                    role = "user",
                    parts = new object[] {
                        new { text = ImagePrompt(false, true) },
                        new { inlineData = new { mimeType = "image/png", data = Convert.ToBase64String(photo) } }
                    }
                } },
                generationConfig = new {
                    responseModalities = new[] { "TEXT", "IMAGE" },
                    imageConfig = new { aspectRatio = "1:1" }
                }
            };
            string json = new JavaScriptSerializer { MaxJsonLength = MaximumResponseBytes }.Serialize(request);
            return new StringContent(json, Encoding.UTF8, "application/json");
        }

        private static bool IsHeaderToken(string token)
        {
            if (token.Length > 2048)
                return false;

            foreach (char c in token)
                if (!(c >= 'a' && c <= 'z') && !(c >= 'A' && c <= 'Z') &&
                    !(c >= '0' && c <= '9') && "-_.~+/=".IndexOf(c) < 0)
                    return false;
            return true;
        }

        private static byte[] EncodeReference(Bitmap photo)
        {
            double scale = Math.Min(1.0, SheetSize / (double)Math.Max(photo.Width, photo.Height));
            int width = Math.Max(1, (int)Math.Round(photo.Width * scale));
            int height = Math.Max(1, (int)Math.Round(photo.Height * scale));
            using (var clean = new Bitmap(width, height, PixelFormat.Format32bppArgb))
            using (var encoded = new MemoryStream())
            {
                using (Graphics g = Graphics.FromImage(clean))
                {
                    g.CompositingMode = CompositingMode.SourceCopy;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(photo, new Rectangle(0, 0, width, height),
                        0, 0, photo.Width, photo.Height, GraphicsUnit.Pixel);
                }
                clean.Save(encoded, ImageFormat.Png);
                return encoded.ToArray();
            }
        }

        private static Bitmap DecodeSheet(byte[] response, bool gemini, out string download)
        {
            download = null;
            try
            {
                if (IsPng(response) || IsJpeg(response))
                    return DecodeImage(response);

                string json = Encoding.UTF8.GetString(response).TrimStart('\uFEFF');
                var serializer = new JavaScriptSerializer { MaxJsonLength = MaximumResponseBytes, RecursionLimit = 16 };
                object result = serializer.DeserializeObject(json);
                string encoded = gemini ? FindGeminiImage(result) : FindEditImage(result, out download);
                if (!string.IsNullOrWhiteSpace(encoded))
                    return DecodeImage(Convert.FromBase64String(encoded));
            }
            catch (ArgumentException) { throw new InvalidOperationException(InvalidImage); }
            catch (FormatException) { throw new InvalidOperationException(InvalidImage); }
            catch (InvalidOperationException) { throw new InvalidOperationException(InvalidImage); }
            catch (OutOfMemoryException) { throw new InvalidOperationException(InvalidImage); }
            catch (ExternalException) { throw new InvalidOperationException(InvalidImage); }

            if (download != null)
                return null;
            throw new InvalidOperationException("生图服务没有返回图片。请确认所选模型支持根据照片生图。");
        }

        private static string FindEditImage(object result, out string download)
        {
            download = null;
            var images = Member(result, "data") as IList;
            if (images == null) return null;
            foreach (object image in images)
            {
                string encoded = Member(image, "b64_json") as string;
                if (!string.IsNullOrWhiteSpace(encoded))
                    return PhotoDataUri(encoded) ?? encoded;

                string location = Member(image, "url") as string;
                string inline = PhotoDataUri(location);
                if (inline != null)
                    return inline;
                if (download == null && !string.IsNullOrWhiteSpace(location))
                    download = location;
            }
            return null;
        }

        private static async Task<Bitmap> DownloadSheetAsync(string location, ImageService service,
            string generationKey, CancellationToken token)
        {
            const string blocked = "生图服务返回了无法下载的地址。请使用公网 HTTPS 图片链接或与本机自建接口同源的链接。";
            Uri address;
            if (location.Length > 16384 || !Uri.TryCreate(service.Endpoint, location, out address) ||
                string.IsNullOrEmpty(address.Host) || !string.IsNullOrEmpty(address.UserInfo) ||
                !string.IsNullOrEmpty(address.Fragment) ||
                ContainsGenerationKey(address, generationKey))
                throw new InvalidOperationException(blocked);

            bool local = IsExplicitLocalOrigin(service, address);
            if (address.Scheme != Uri.UriSchemeHttps && !(local && address.Scheme == Uri.UriSchemeHttp))
                throw new InvalidOperationException(blocked);

            IPAddress[] addresses;
            try { addresses = await ResolveHostAsync(address.IdnHost, token).ConfigureAwait(false); }
            catch (SocketException) { throw new InvalidOperationException("无法解析生图服务返回的图片地址。"); }
            var eligible = new List<IPAddress>();
            foreach (IPAddress ip in addresses)
            {
                if (local ? IsLocalAddress(ip) && (!address.IsLoopback || IPAddress.IsLoopback(Unmap(ip))) :
                    IsPublicAddress(ip) && !IsOwnInterface(ip))
                    eligible.Add(ip);
            }
            if (eligible.Count == 0)
                throw new InvalidOperationException(blocked);

            for (int index = 0; index < Math.Min(eligible.Count, 3); index++)
            {
                token.ThrowIfCancellationRequested();
                HttpWebRequest request = CreateDownloadRequest(address, eligible[index]);
                try
                {
                    using (token.Register(request.Abort))
                    using (var response = (HttpWebResponse)await request.GetResponseAsync().ConfigureAwait(false))
                    {
                        int status = (int)response.StatusCode;
                        if (status < 200 || status >= 300)
                            throw new InvalidOperationException("图片下载未成功（HTTP " + status.ToString() + "）。");
                        byte[] bytes = await ReadDownloadAsync(response, token).ConfigureAwait(false);
                        // Only direct raster data is eligible. Never follow links from this response.
                        if (!IsPng(bytes) && !IsJpeg(bytes))
                            throw new InvalidOperationException(InvalidImage);
                        string unusedDownload;
                        return DecodeSheet(bytes, false, out unusedDownload);
                    }
                }
                catch (WebException error)
                {
                    using (var rejected = error.Response as HttpWebResponse)
                    {
                        token.ThrowIfCancellationRequested();
                        // Try another verified IP only if the socket never connected.
                        if (error.Status == WebExceptionStatus.ConnectFailure &&
                            index + 1 < Math.Min(eligible.Count, 3))
                            continue;
                        if (rejected != null)
                            throw new InvalidOperationException("图片下载未成功（HTTP " +
                                ((int)rejected.StatusCode).ToString() + "）。");
                        throw new InvalidOperationException("无法下载生图服务返回的图片。请检查网络和图片链接是否有效。");
                    }
                }
                finally { request.ServicePoint.CloseConnectionGroup(request.ConnectionGroupName); }
            }
            throw new InvalidOperationException("无法下载生图服务返回的图片。");
        }

        private static HttpWebRequest CreateDownloadRequest(Uri address, IPAddress ip)
        {
            // Bare CLR 4 builds can expose only the legacy compatibility protocols.
            // Use TLS 1.2 in that case and leave stronger or system-default policies alone.
            SecurityProtocolType protocols = ServicePointManager.SecurityProtocol;
            if (address.Scheme == Uri.UriSchemeHttps && protocols != SecurityProtocolType.SystemDefault &&
                (protocols & ~(SecurityProtocolType.Ssl3 | SecurityProtocolType.Tls)) == 0)
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;

            // Pin the reviewed address. The original Host still supplies HTTP authority and
            // .NET Framework's normal TLS SNI and certificate hostname validation.
            var destination = new UriBuilder(address) { Host = ip.ToString() }.Uri;
            var request = WebRequest.CreateHttp(destination);
            request.Host = address.Authority;
            request.Method = "GET";
            request.Proxy = null;
            request.AllowAutoRedirect = false;
            request.UseDefaultCredentials = false;
            request.KeepAlive = false;
            request.ConnectionGroupName = Guid.NewGuid().ToString("N");
            request.MaximumResponseHeadersLength = 16;
            request.Accept = "image/png, image/jpeg";
            return request;
        }

        private static bool ContainsGenerationKey(Uri address, string key)
        {
            if (key.Length == 0) return false;
            string resource = Uri.UnescapeDataString(address.PathAndQuery);
            if (key.Length >= 8)
                return resource.IndexOf(key, StringComparison.Ordinal) >= 0 ||
                    address.IdnHost.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0;
            foreach (string segment in resource.Split('/', '?', '&', '='))
                if (string.Equals(segment, key, StringComparison.Ordinal))
                    return true;
            foreach (string label in address.IdnHost.Split('.'))
                if (string.Equals(label, key, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        private static async Task<IPAddress[]> ResolveHostAsync(string host, CancellationToken token)
        {
            IPAddress literal;
            if (IPAddress.TryParse(host, out literal))
                return new[] { literal };

            Task<IPAddress[]> resolution = Dns.GetHostAddressesAsync(host);
            var canceled = new TaskCompletionSource<bool>();
            using (token.Register(delegate { canceled.TrySetResult(true); }))
            {
                if (await Task.WhenAny(resolution, canceled.Task).ConfigureAwait(false) != resolution)
                {
                    GC.KeepAlive(resolution.ContinueWith(t => GC.KeepAlive(t.Exception), CancellationToken.None,
                        TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default));
                    token.ThrowIfCancellationRequested();
                }
                return await resolution.ConfigureAwait(false);
            }
        }

        private static async Task<byte[]> ReadDownloadAsync(HttpWebResponse response, CancellationToken token)
        {
            const string tooLarge = "图片下载超过大小限制。请降低生图输出分辨率。";
            if (response.ContentLength > MaximumResponseBytes)
                throw new InvalidOperationException(tooLarge);
            int capacity = response.ContentLength > 0 ? (int)response.ContentLength : 16384;
            using (Stream source = response.GetResponseStream())
            using (var bytes = new MemoryStream(capacity))
            {
                var buffer = new byte[16384];
                int read;
                while ((read = await source.ReadAsync(buffer, 0, buffer.Length, token).ConfigureAwait(false)) > 0)
                {
                    if (bytes.Length + read > MaximumResponseBytes)
                        throw new InvalidOperationException(tooLarge);
                    bytes.Write(buffer, 0, read);
                }
                return bytes.ToArray();
            }
        }

        private static bool IsExplicitLocalOrigin(ImageService service, Uri address)
        {
            Uri origin = service.Endpoint;
            if (service.Provider != "custom" || origin.Scheme != address.Scheme ||
                origin.Port != address.Port || !string.Equals(origin.IdnHost, address.IdnHost, StringComparison.OrdinalIgnoreCase))
                return false;
            IPAddress ip;
            return origin.IsLoopback || (IPAddress.TryParse(origin.IdnHost, out ip) && IsLocalAddress(ip)) ||
                origin.IdnHost.EndsWith(".local", StringComparison.OrdinalIgnoreCase);
        }

        private static IPAddress Unmap(IPAddress ip)
        {
            return ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip;
        }

        private static bool IsLocalAddress(IPAddress ip)
        {
            ip = Unmap(ip);
            if (IPAddress.IsLoopback(ip)) return true;
            byte[] b = ip.GetAddressBytes();
            if (b.Length == 16)
                return (b[0] & 0xfe) == 0xfc || ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal;
            return b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] < 32) ||
                (b[0] == 192 && b[1] == 168) || (b[0] == 169 && b[1] == 254) ||
                (b[0] == 100 && b[1] >= 64 && b[1] < 128);
        }

        private static bool IsPublicAddress(IPAddress ip)
        {
            ip = Unmap(ip);
            if (IsLocalAddress(ip)) return false;
            byte[] b = ip.GetAddressBytes();
            if (b.Length == 16)
                return (b[0] & 0xe0) == 0x20 &&
                    !(b[0] == 0x20 && (b[1] == 2 || (b[1] == 1 && b[2] < 2))) &&
                    !(b[0] == 0x20 && b[1] == 1 && b[2] == 0x0d && b[3] == 0xb8) &&
                    !(b[0] == 0x3f && b[1] == 0xff);
            return b[0] != 0 && b[0] < 224 &&
                !(b[0] == 192 && ((b[1] == 0 && (b[2] == 0 || b[2] == 2)) || (b[1] == 88 && b[2] == 99))) &&
                !(b[0] == 198 && (b[1] == 18 || b[1] == 19 || (b[1] == 51 && b[2] == 100))) &&
                !(b[0] == 203 && b[1] == 0 && b[2] == 113) &&
                !(b[0] == 168 && b[1] == 63 && b[2] == 129 && b[3] == 16);
        }

        private static bool IsOwnInterface(IPAddress ip)
        {
            IPAddress address = Unmap(ip);
            foreach (NetworkInterface network in NetworkInterface.GetAllNetworkInterfaces())
                foreach (UnicastIPAddressInformation local in network.GetIPProperties().UnicastAddresses)
                    if (address.Equals(Unmap(local.Address)))
                        return true;
            return false;
        }

        private static string FindGeminiImage(object result)
        {
            var candidates = Member(result, "candidates") as IList;
            if (candidates == null) return null;
            foreach (object candidate in candidates)
            {
                var parts = Member(Member(candidate, "content"), "parts") as IList;
                if (parts == null) continue;
                foreach (object part in parts)
                {
                    if (object.Equals(Member(part, "thought"), true))
                        continue;

                    object inline = Member(part, "inlineData") ?? Member(part, "inline_data");
                    string mime = (Member(inline, "mimeType") ?? Member(inline, "mime_type")) as string;
                    string encoded = Member(inline, "data") as string;
                    if (!string.IsNullOrWhiteSpace(encoded) && (string.IsNullOrEmpty(mime) || IsImageMime(mime)))
                        return encoded;
                }
            }
            return null;
        }

        private static object Member(object value, string name)
        {
            var record = value as Dictionary<string, object>;
            object member;
            return record != null && record.TryGetValue(name, out member) ? member : null;
        }

        private static bool IsImageMime(string mime)
        {
            return mime.Equals("image/png", StringComparison.OrdinalIgnoreCase) ||
                mime.Equals("image/jpeg", StringComparison.OrdinalIgnoreCase) ||
                mime.Equals("image/jpg", StringComparison.OrdinalIgnoreCase);
        }

        private static string PhotoDataUri(string address)
        {
            const string suffix = ";base64";
            if (address == null || !address.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                return null;
            int comma = address.IndexOf(',');
            if (comma <= 5 || comma > 40)
                return null;
            string declaration = address.Substring(5, comma - 5);
            if (!declaration.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) ||
                !IsImageMime(declaration.Substring(0, declaration.Length - suffix.Length)))
                return null;
            return address.Substring(comma + 1);
        }

        private static Bitmap DecodeImage(byte[] data)
        {
            Size expected = GetImageSize(data);
            if (expected.Width < MinimumImageSide || expected.Height < MinimumImageSide ||
                expected.Width > MaximumImageSide || expected.Height > MaximumImageSide)
                throw new FormatException();

            using (var stream = new MemoryStream(data, false))
            using (Image decoded = Image.FromStream(stream, false, true))
            {
                if (decoded.Size != expected)
                    throw new FormatException();
                if (expected.Width <= MaximumAtlasSide && expected.Height <= MaximumAtlasSide)
                    return new Bitmap(decoded);

                double scale = MaximumAtlasSide / (double)Math.Max(expected.Width, expected.Height);
                int width = (int)Math.Round(expected.Width * scale);
                int height = (int)Math.Round(expected.Height * scale);
                if (width < MinimumImageSide || height < MinimumImageSide)
                    throw new FormatException();
                var reduced = new Bitmap(width, height, PixelFormat.Format32bppArgb);
                try
                {
                    using (Graphics g = Graphics.FromImage(reduced))
                    using (var attributes = new ImageAttributes())
                    {
                        g.CompositingMode = CompositingMode.SourceCopy;
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        attributes.SetWrapMode(WrapMode.TileFlipXY);
                        g.DrawImage(decoded, new Rectangle(0, 0, width, height), 0, 0,
                            decoded.Width, decoded.Height, GraphicsUnit.Pixel, attributes);
                    }
                    return reduced;
                }
                catch
                {
                    reduced.Dispose();
                    throw;
                }
            }
        }

        private static bool IsPng(byte[] data)
        {
            return data.Length >= 8 &&
                data[0] == 137 && data[1] == 80 && data[2] == 78 && data[3] == 71 &&
                data[4] == 13 && data[5] == 10 && data[6] == 26 && data[7] == 10;
        }

        private static bool IsJpeg(byte[] data)
        {
            return data.Length >= 3 && data[0] == 0xff && data[1] == 0xd8 && data[2] == 0xff;
        }

        private static Size GetImageSize(byte[] data)
        {
            // Read headers before passing the data to GDI+ to bound decoded memory use.
            if (IsPng(data) && data.Length >= 33 && ReadBigEndian(data, 8) == 13 &&
                data[12] == 'I' && data[13] == 'H' && data[14] == 'D' && data[15] == 'R')
                return new Size(unchecked((int)ReadBigEndian(data, 16)), unchecked((int)ReadBigEndian(data, 20)));
            if (!IsJpeg(data))
                return Size.Empty;

            int index = 2;
            while (index < data.Length && data[index++] == 0xff)
            {
                while (index < data.Length && data[index] == 0xff) index++;
                if (index == data.Length) break;
                int marker = data[index++];
                if (marker == 0xda || marker == 0xd9) break;
                if (marker == 0x01 || (marker >= 0xd0 && marker <= 0xd7)) continue;
                if (index + 1 >= data.Length) break;
                int length = (data[index] << 8) | data[index + 1];
                if (length < 2 || length > data.Length - index) break;
                if (marker >= 0xc0 && marker <= 0xcf && marker != 0xc4 && marker != 0xc8 &&
                    marker != 0xcc && length >= 8)
                    return new Size((data[index + 5] << 8) | data[index + 6], (data[index + 3] << 8) | data[index + 4]);
                index += length;
            }
            return Size.Empty;
        }

        private static uint ReadBigEndian(byte[] data, int i)
        {
            return ((uint)data[i] << 24) | ((uint)data[i + 1] << 16) |
                ((uint)data[i + 2] << 8) | data[i + 3];
        }

        private static string StatusMessage(int status)
        {
            if (status >= 300 && status < 400)
                return "生图服务要求重定向。请填写服务实际使用的 API 地址。";
            switch (status)
            {
                case 400:
                    return "生图服务拒绝了请求（HTTP 400）。请检查模型是否支持用照片生图。";
                case 401:
                    return "生图服务验证失败（HTTP 401）。请检查 API 密钥。";
                case 403:
                    return "生图服务未授权（HTTP 403）。请检查密钥和项目权限。";
                case 404:
                    return "生图端点或模型不存在（HTTP 404）。请检查服务地址和模型名称。";
                case 413:
                    return "生图服务判定照片过大（HTTP 413）。请裁剪照片后重试。";
                case 429:
                    return "生图服务达到用量或请求频率限制（HTTP 429）。请检查余额和额度。";
                default:
                    return "生图请求未成功（HTTP " + status.ToString() + "）。";
            }
        }
    }
}
