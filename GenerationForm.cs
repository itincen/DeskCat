using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PocketCat
{
    internal sealed class GenerationForm : Form
    {
        private readonly CatLibrary library;
        private readonly IList<Cat> cats;
        private readonly IDictionary<string, string> sessionKeys;
        private readonly Action queueSave;
        private readonly Dictionary<string, Draft> drafts = new Dictionary<string, Draft>(StringComparer.Ordinal);
        private readonly ComboBox provider;
        private readonly ComboBox protocol;
        private readonly TextBox endpoint;
        private readonly TextBox model;
        private readonly TextBox key;
        private readonly Label keyLabel;
        private readonly Panel body;
        private readonly Label destination;
        private readonly Label notice;
        private readonly Label status;
        private readonly Button generate;
        private readonly Button cancel;
        private readonly ProgressBar progress;
        private CancellationTokenSource running;
        private bool configuring;
        private bool stopping;
        private string editorProvider;
        private string editorProtocol;
        private string keyScope;

        public int Completed { get; private set; }

        public GenerationForm(CatLibrary library, IList<Cat> cats, IDictionary<string, string> sessionKeys, Action queueSave)
        {
            this.library = library;
            this.cats = cats;
            this.sessionKeys = sessionKeys;
            this.queueSave = queueSave;
            Text = "从照片生成 AI 动画";
            Font = new Font("Microsoft YaHei UI", 10f);
            BackColor = Art.Paper;
            ForeColor = Art.Ink;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(568, 516);
            MinimumSize = new Size(390, 320);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = MinimizeBox = ShowInTaskbar = false;

            body = new Panel {
                Dock = DockStyle.Fill, AutoScroll = true, AutoScrollMinSize = new Size(0, 359),
                Size = new Size(568, 364)
            };
            var footer = new Panel { Dock = DockStyle.Bottom, Height = 152, BackColor = Art.Canvas };
            Controls.Add(body);
            Controls.Add(footer);
            var title = new Label {
                Text = cats.Count == 1 ? "为「" + cats[0].Name + "」生成动作" : "为 " + cats.Count + " 只宠物生成动作",
                Bounds = new Rectangle(22, 15, 520, 35), AutoEllipsis = true, UseMnemonic = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Font = new Font(Font.FontFamily, 15f, FontStyle.Bold)
            };
            body.Controls.Add(title);

            provider = Selector("图像服务", "OpenAI", "Gemini", "自定义兼容接口");
            protocol = Selector("请求协议", "OpenAI 图像编辑", "Gemini 图像生成");
            endpoint = new TextBox { MaxLength = 4096, AccessibleName = "API 完整地址" };
            model = new TextBox { MaxLength = 256, AccessibleName = "图像模型" };
            key = new TextBox { MaxLength = 2048, UseSystemPasswordChar = true, AccessibleName = "API 密钥" };
            AddField(body, provider, "图像服务", 65);
            AddField(body, protocol, "请求协议", 105);
            AddField(body, endpoint, "API 完整地址", 145);
            AddField(body, model, "图像模型", 185);
            keyLabel = AddField(body, key, "API 密钥", 225);

            destination = new Label {
                Bounds = new Rectangle(22, 9, 518, 32), BackColor = Art.Pale, Padding = new Padding(10, 4, 10, 2),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                UseMnemonic = false, AccessibleName = "实际接收主机"
            };
            notice = new Label {
                Bounds = new Rectangle(22, 47, 518, 55), ForeColor = Art.Muted,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, UseMnemonic = false
            };
            status = new Label {
                Bounds = new Rectangle(22, 268, 518, 70), ForeColor = Art.Muted, UseMnemonic = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Text = "动作包括左右爪敲键、使用鼠标、眨眼、走路和换班对峙。"
            };
            progress = new ProgressBar {
                Bounds = new Rectangle(22, 343, 518, 7), Visible = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            body.Controls.AddRange(new Control[] { status, progress });

            cancel = new Button { Text = "稍后再说", Bounds = new Rectangle(310, 107, 106, 36),
                Anchor = AnchorStyles.Top | AnchorStyles.Right };
            generate = new Button { Text = "开始生成", Bounds = new Rectangle(429, 107, 114, 36),
                FlatStyle = FlatStyle.Flat, BackColor = Art.Green, ForeColor = Color.White, Enabled = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Right };
            generate.FlatAppearance.BorderSize = 0;
            generate.Click += Generate;
            cancel.Click += delegate { Close(); };
            CancelButton = cancel;
            cancel.DialogResult = DialogResult.None;
            footer.Controls.AddRange(new Control[] { destination, notice, cancel, generate });

            string remembered = library.ImageProvider == "gemini" || library.ImageProvider == "custom" ? library.ImageProvider : "openai";
            if (!String.IsNullOrWhiteSpace(library.ImageModel) || !String.IsNullOrWhiteSpace(library.ImageEndpoint))
            {
                string requested = remembered == "custom" ? library.ImageProtocol : remembered;
                drafts[remembered] = new Draft {
                    Protocol = requested == "gemini" ? "gemini" : "openai",
                    Endpoint = library.ImageEndpoint ?? "",
                    Model = library.ImageModel ?? ""
                };
            }

            provider.SelectedIndexChanged += delegate { ApplyProvider(); };
            protocol.SelectedIndexChanged += delegate { ApplyProtocol(); };
            endpoint.TextChanged += delegate { UpdateDestination(); };
            model.TextChanged += delegate { UpdateDestination(); };
            key.TextChanged += delegate { if (!configuring) UpdateGenerate(); };
            provider.SelectedIndex = remembered == "gemini" ? 1 : remembered == "custom" ? 2 : 0;
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Rectangle usable = Screen.FromControl(Owner ?? this).WorkingArea;
            Size = new Size(Math.Min(Width, Math.Max(390, usable.Width - 26)),
                Math.Min(Height, Math.Max(320, usable.Height - 35)));
            Location = new Point(Math.Max(usable.Left, Math.Min(Left, usable.Right - Width)),
                Math.Max(usable.Top, Math.Min(Top, usable.Bottom - Height)));
        }

        private static ComboBox Selector(string accessibleName, params string[] values)
        {
            var selector = new ComboBox {
                DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = accessibleName
            };
            selector.Items.AddRange(values);
            return selector;
        }

        private static Label AddField(Panel body, Control input, string text, int top)
        {
            var label = new Label {
                Text = text, Bounds = new Rectangle(22, top + 5, 111, 25), UseMnemonic = false,
                TextAlign = ContentAlignment.TopLeft, AccessibleRole = AccessibleRole.StaticText
            };
            input.Bounds = new Rectangle(137, top, 403, 27);
            input.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            body.Controls.Add(label);
            body.Controls.Add(input);
            return label;
        }

        private string SelectedProvider
        {
            get { return provider.SelectedIndex == 2 ? "custom" : provider.SelectedIndex == 1 ? "gemini" : "openai"; }
        }

        private string SelectedProtocol
        {
            get { return protocol.SelectedIndex == 1 ? "gemini" : "openai"; }
        }

        private void ApplyProvider()
        {
            string nextProvider = SelectedProvider;
            if (editorProvider != null)
                drafts[editorProvider] = new Draft { Protocol = SelectedProtocol, Endpoint = endpoint.Text, Model = model.Text };

            configuring = true;
            editorProvider = nextProvider;
            Draft saved;
            if (!drafts.TryGetValue(nextProvider, out saved))
                saved = new Draft { Protocol = nextProvider == "gemini" ? "gemini" : "openai" };
            editorProtocol = saved.Protocol;
            protocol.SelectedIndex = saved.Protocol == "gemini" ? 1 : 0;
            endpoint.Text = saved.Endpoint ?? "";
            endpoint.ReadOnly = nextProvider != "custom";
            model.Text = String.IsNullOrWhiteSpace(saved.Model) ? ImageService.DefaultModel(editorProtocol) : saved.Model;
            keyLabel.Text = nextProvider == "custom" ? "密钥（可选）" : "密钥（必填）";
            configuring = false;
            SetEditable(true);
            UpdateDestination();
        }

        private void ApplyProtocol()
        {
            if (configuring) return;
            string next = SelectedProtocol;
            if (String.IsNullOrWhiteSpace(model.Text) || String.Equals(model.Text, ImageService.DefaultModel(editorProtocol), StringComparison.Ordinal))
            {
                configuring = true;
                model.Text = ImageService.DefaultModel(next);
                configuring = false;
            }
            editorProtocol = next;
            UpdateDestination();
        }

        private void UpdateDestination()
        {
            if (configuring) return;
            configuring = true;
            if (SelectedProvider != "custom")
                endpoint.Text = ImageService.DefaultEndpoint(SelectedProvider, model.Text.Trim()) ?? "";
            ImageService target;
            string error;
            bool valid = ImageService.TryCreate(SelectedProvider, SelectedProtocol, endpoint.Text, model.Text, out target, out error);
            string scope = valid ? Scope(target) : null;
            if (!String.Equals(scope, keyScope, StringComparison.Ordinal))
            {
                keyScope = scope;
                string saved;
                key.Text = scope == null ? "" : sessionKeys.TryGetValue(scope, out saved) ? saved : EnvironmentKey(target);
            }

            if (valid)
            {
                Uri address = target.Endpoint;
                string host = address.HostNameType == UriHostNameType.IPv6
                    ? "[" + address.IdnHost.Trim('[', ']') + "]" : address.IdnHost;
                if (!address.IsDefaultPort) host += ":" + address.Port;
                destination.Text = "接收主机  " + host + "（" + address.Scheme.ToUpperInvariant() + "）";
                destination.ForeColor = Art.Ink;
                notice.Text = "点击开始后，每只宠物的照片会发给该主机，服务方可能收费。动作保存在本机，密钥仅本次运行使用。";
            }
            else
            {
                destination.Text = "接收主机  待确认";
                destination.ForeColor = Art.Muted;
                notice.Text = error ?? "请先填入完整地址和模型。";
            }
            configuring = false;
            UpdateGenerate();
        }

        private static string Scope(ImageService service)
        {
            return service.Provider + "\u001f" + service.Protocol + "\u001f" + service.Endpoint.AbsoluteUri;
        }

        private static string EnvironmentKey(ImageService service)
        {
            if (service.Provider == "openai" && service.IsOfficialOpenAI)
                return Environment.GetEnvironmentVariable("OPENAI_API_KEY") ?? "";
            if (service.Provider == "gemini" && service.Endpoint.IsDefaultPort &&
                service.Endpoint.Scheme == Uri.UriSchemeHttps &&
                String.Equals(service.Endpoint.IdnHost, "generativelanguage.googleapis.com", StringComparison.OrdinalIgnoreCase))
                return Environment.GetEnvironmentVariable("GEMINI_API_KEY") ?? "";
            return "";
        }

        private static bool ContainsKey(string value, string apiKey)
        {
            string decoded = Uri.UnescapeDataString(value);
            if (apiKey.Length >= 8)
                return value.IndexOf(apiKey, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    decoded.IndexOf(apiKey, StringComparison.OrdinalIgnoreCase) >= 0;
            if (String.Equals(decoded, apiKey, StringComparison.OrdinalIgnoreCase)) return true;
            foreach (string part in decoded.Split('/', '?', '&', '=', ':', '.', '@'))
                if (String.Equals(part, apiKey, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private bool SettingsContainKey(ImageService service, string inputKey)
        {
            string enteredAddress = endpoint.Text.Trim();
            string resolvedAddress = service.Endpoint.AbsoluteUri;
            if (inputKey.Length != 0 && (ContainsKey(service.Model, inputKey) ||
                ContainsKey(enteredAddress, inputKey) || ContainsKey(resolvedAddress, inputKey)))
                return true;
            foreach (string knownKey in sessionKeys.Values)
                if (knownKey.Length != 0 && !String.Equals(knownKey, inputKey, StringComparison.Ordinal) &&
                    (ContainsKey(service.Model, knownKey) || ContainsKey(enteredAddress, knownKey) ||
                    ContainsKey(resolvedAddress, knownKey)))
                    return true;
            return false;
        }

        private void SetEditable(bool enabled)
        {
            provider.Enabled = endpoint.Enabled = model.Enabled = key.Enabled = enabled;
            protocol.Enabled = enabled && SelectedProvider == "custom";
        }

        private void UpdateGenerate()
        {
            generate.Enabled = running == null && Completed < cats.Count && keyScope != null &&
                (SelectedProvider == "custom" || !String.IsNullOrWhiteSpace(key.Text));
        }

        private async void Generate(object sender, EventArgs args)
        {
            if (running != null || Completed >= cats.Count) return;
            ImageService service;
            string validation;
            if (!ImageService.TryCreate(SelectedProvider, SelectedProtocol, endpoint.Text, model.Text, out service, out validation) ||
                !String.Equals(Scope(service), keyScope, StringComparison.Ordinal))
            {
                UpdateDestination();
                return;
            }
            string apiKey = key.Text.Trim();
            if (service.Provider != "custom" && apiKey.Length == 0) return;
            if (SettingsContainKey(service, apiKey))
            {
                status.Text = "请在密钥框中填写 API 密钥，并从接口地址或模型名中移除密钥。";
                body.ScrollControlIntoView(status);
                return;
            }

            var job = new CancellationTokenSource();
            CancellationToken token = job.Token;
            running = job;
            SetEditable(false);
            UpdateGenerate();
            progress.Style = ProgressBarStyle.Marquee;
            progress.Visible = true;
            cancel.Text = "取消生成";
            body.ScrollControlIntoView(progress);
            try
            {
                if (apiKey.Length == 0)
                    sessionKeys.Remove(keyScope);
                else
                    sessionKeys[keyScope] = apiKey;
                library.ImageProvider = service.Provider;
                library.ImageProtocol = service.Protocol;
                library.ImageEndpoint = service.Provider == "custom" ? endpoint.Text.Trim() : service.Endpoint.AbsoluteUri;
                library.ImageModel = service.Model;
                queueSave();
                while (Completed < cats.Count)
                {
                    Cat cat = cats[Completed];
                    status.Text = "正在生成「" + cat.Name + "」的九个姿势（" + (Completed + 1) + "/" + cats.Count + "）…";
                    using (Bitmap source = library.LoadOriginal(cat))
                    using (Bitmap raw = await AiGenerator.GenerateAsync(source, service, apiKey, token))
                    {
                        token.ThrowIfCancellationRequested();
                        status.Text = "正在对齐动作，保留耳朵、爪子和尾巴…";
                        using (Bitmap atlas = await Task.Run(() => SpriteAtlas.Normalize(raw), token))
                        {
                            token.ThrowIfCancellationRequested();
                            library.SaveAnimation(cat, atlas);
                        }
                    }
                    Completed++;
                }
            }
            catch (Exception error)
            {
                if (!job.IsCancellationRequested && !IsDisposed)
                {
                    status.Text = apiKey.Length == 0 ? error.Message : error.Message.Replace(apiKey, "••••");
                    generate.Text = "重新生成";
                    body.ScrollControlIntoView(status);
                }
            }
            finally
            {
                bool close = Completed == cats.Count || job.IsCancellationRequested;
                running = null;
                stopping = false;
                job.Dispose();
                if (!Disposing && !IsDisposed)
                {
                    if (close)
                        Close();
                    else
                    {
                        SetEditable(true);
                        UpdateGenerate();
                        cancel.Enabled = true;
                        progress.Visible = false;
                        cancel.Text = "关闭";
                    }
                }
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (running != null)
            {
                if (e.CloseReason == CloseReason.UserClosing)
                {
                    e.Cancel = true;
                    if (!stopping)
                    {
                        stopping = true;
                        cancel.Enabled = false;
                        status.Text = "正在停止生成。已完成的动作已保存。";
                        var job = running;
                        BeginInvoke(new Action(delegate { if (running == job) job.Cancel(); }));
                    }
                }
                else running.Cancel();
            }
            base.OnFormClosing(e);
        }

        private sealed class Draft
        {
            public string Protocol;
            public string Endpoint;
            public string Model;
        }
    }
}
