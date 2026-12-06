using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace MuseDesktop
{
    internal sealed class MainForm : Form
    {
        private readonly Panel workspace = new Panel { Dock = DockStyle.Fill, TabIndex = 1 };
        private WebView2 web = CreateWebView();
        private readonly TableLayoutPanel state = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = SystemColors.Window };
        private readonly Label stateTitle = new Label { AutoSize = true, Margin = new Padding(0, 0, 0, 8) };
        private readonly Label stateDetail = new Label { AutoSize = true, MaximumSize = new Size(420, 0), Margin = new Padding(0, 0, 0, 16) };
        private readonly Button stateAction = new Button { AutoSize = true, Margin = Padding.Empty, Padding = new Padding(10, 3, 10, 3) };
        private readonly LinkLabel stateBrowser = new LinkLabel { Text = "在浏览器中打开 ↗", AutoSize = true, Margin = new Padding(0, 8, 0, 0) };
        private static readonly string ProfileRoot = GetProfileRoot();
        private readonly bool isPopup;
        private readonly AccountStore accounts;
        private readonly AccountSwitcher switcher;
        private string profileName;
        private readonly TaskCompletionSource<bool> popupReady = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        private CoreWebView2Environment environment;
        private MainForm popup;
        private CoreWebView2 core;
        private string pendingAddress = NavigationPolicy.Home;
        private ulong pendingNavigationId;
        private bool contentVisible;
        private bool restartRequired;
        private Action recovery;
        private string browserFallbackAddress;

        internal MainForm(CoreWebView2Environment sharedEnvironment = null, string profileName = null)
        {
            isPopup = sharedEnvironment != null;
            environment = sharedEnvironment;
            this.profileName = profileName;
            Text = isPopup ? Program.AppName + " · 网页窗口" : Program.AppName;
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            StartPosition = isPopup ? FormStartPosition.CenterParent : FormStartPosition.CenterScreen;
            ShowInTaskbar = !isPopup;
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            MinimumSize = new Size(640, 490);
            ClientSize = isPopup ? new Size(760, 680) : new Size(1180, 760);

            state.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            state.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            stateTitle.Font = new Font("Microsoft YaHei UI", 16, FontStyle.Bold);
            stateDetail.ForeColor = SystemColors.ControlText;
            stateAction.Click += (sender, args) => recovery?.Invoke();
            stateBrowser.LinkClicked += (sender, args) => OpenInBrowser(browserFallbackAddress);
            var card = new FlowLayoutPanel
            {
                Anchor = AnchorStyles.None,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(24),
                Font = new Font("Microsoft YaHei UI", 10)
            };
            card.Controls.AddRange(new Control[] { stateTitle, stateDetail, stateAction, stateBrowser });
            state.Controls.Add(card, 0, 0);
            workspace.Controls.Add(web);
            workspace.Controls.Add(state);
            Controls.Add(workspace);
            if (!isPopup)
            {
                accounts = new AccountStore(ProfileRoot);
                switcher = new AccountSwitcher(accounts)
                {
                    Enabled = false,
                    IsLoginWindowOpen = () => popup != null
                };
                switcher.ProfileRequested += async account => await ActivateProfileAsync(account);
                Controls.Add(switcher);
            }
            ShowState(isPopup ? "正在打开网页窗口…" : "正在打开 Muse…", "请稍候。");
        }

        protected override async void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (!isPopup)
            {
                try
                {
                    switcher.ActiveProfile = accounts.LoadActive();
                    profileName = switcher.ActiveProfile.WebViewProfileName;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    WarnLater("无法读取上次使用的账号，将打开默认账号。");
                }
            }
            await InitializeBrowserAsync();
            if (switcher != null && !IsDisposed && !Disposing) switcher.Enabled = true;
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            popupReady.TrySetResult(false);
            base.OnFormClosed(e);
        }

        private static WebView2 CreateWebView()
        {
            return new WebView2 { Dock = DockStyle.Fill, AccessibleName = "Muse 网页", TabStop = false };
        }

        private async Task ActivateProfileAsync(AccountProfile account)
        {
            if (!switcher.Enabled || IsDisposed || Disposing) return;
            if (popup != null)
            {
                popup.Activate();
                return;
            }
            if (account.Id == switcher.ActiveProfile.Id && core != null && !restartRequired) return;

            switcher.Enabled = false;
            try
            {
                ShowState("正在切换账号…", $"正在打开 {account.Name}。");
                switcher.ActiveProfile = account;
                profileName = account.WebViewProfileName;
                // The profile of a WebView2 controller cannot change once it has been initialized.
                // Dispose only the view, leaving its WebView2 profile and sign-in state on disk.
                core = null;
                workspace.Controls.Remove(web);
                web.Dispose();
                web = CreateWebView();
                workspace.Controls.Add(web);
                pendingAddress = NavigationPolicy.Home;
                pendingNavigationId = 0;
                restartRequired = false;

                if (await InitializeBrowserAsync()) accounts.SaveActive(account);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                WarnLater("当前账号已打开，但无法记住本次选择。下次启动可能会打开之前的账号。");
            }
            finally
            {
                if (!IsDisposed && !Disposing) switcher.Enabled = true;
            }
        }

        private async Task<bool> InitializeBrowserAsync()
        {
            try
            {
                if (environment == null)
                {
                    environment = await CoreWebView2Environment.CreateAsync(userDataFolder: ProfileRoot);
                }
                if (IsDisposed || Disposing) return false;
                if (profileName == null)
                {
                    await web.EnsureCoreWebView2Async(environment);
                }
                else
                {
                    var options = environment.CreateCoreWebView2ControllerOptions();
                    options.ProfileName = profileName;
                    await web.EnsureCoreWebView2Async(environment, options);
                }
                if (IsDisposed || Disposing) return false;

                core = web.CoreWebView2;
                if (profileName != null && !string.Equals(core.Profile.ProfileName, profileName, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("WebView2 did not open the requested profile.");
                var settings = core.Settings;
                settings.AreHostObjectsAllowed = false;
                settings.IsWebMessageEnabled = false;
                settings.IsPasswordAutosaveEnabled = false;
                settings.IsGeneralAutofillEnabled = false;
                settings.IsBuiltInErrorPageEnabled = false;

                core.NavigationStarting += OnNavigationStarting;
                core.NavigationCompleted += OnNavigationCompleted;
                core.NewWindowRequested += OnNewWindowRequested;
                core.LaunchingExternalUriScheme += (sender, args) => { args.Cancel = true; };
                core.ProcessFailed += OnProcessFailed;
                if (isPopup) core.WindowCloseRequested += (sender, args) => BeginInvoke(new Action(Close));

                // A popup must stay un-navigated until the opener assigns it to NewWindow.
                if (isPopup)
                {
                    popupReady.TrySetResult(true);
                    return true;
                }
                core.Navigate(NavigationPolicy.Home);
                return true;
            }
            catch (WebView2RuntimeNotFoundException)
            {
                if (IsDisposed || Disposing) return false;
                ShowState("缺少 Microsoft Edge WebView2", "请从 Microsoft 安装 WebView2 运行时，然后关闭并重新打开本应用。", "前往 Microsoft 下载 ↗",
                    () => OpenInBrowser(NavigationPolicy.RuntimeDownload));
                return false;
            }
            catch (Exception ex)
            {
                if (IsDisposed || Disposing) return false;
                restartRequired = true;
                ShowState("无法启动网页组件", $"请重新启动客户端，或在浏览器中打开 muse.ai。错误代码：0x{ex.HResult:X8}", "重新启动", Application.Restart, NavigationPolicy.Home);
                return false;
            }
            finally
            {
                popupReady.TrySetResult(false);
            }
        }

        private static string GetProfileRoot()
        {
            // Use the same data folder as WebView2, including its standard environment override.
            var configured = Environment.GetEnvironmentVariable("WEBVIEW2_USER_DATA_FOLDER");
            return string.IsNullOrEmpty(configured)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MuseDesktop", "WebView2")
                : configured;
        }

        private void ShowState(string title, string detail, string button = null, Action action = null, string browserAddress = null)
        {
            contentVisible = false;
            stateTitle.Text = title;
            stateDetail.Text = detail;
            stateAction.Text = button ?? string.Empty;
            stateAction.Visible = action != null;
            recovery = action;
            browserFallbackAddress = browserAddress;
            stateBrowser.Visible = browserAddress != null;
            web.TabStop = false;
            state.Visible = true;
            state.BringToFront();
        }

        private void RevealPage()
        {
            contentVisible = true;
            web.TabStop = true;
            state.Visible = false;
            web.BringToFront();
        }

        private void OnNavigationStarting(object sender, CoreWebView2NavigationStartingEventArgs e)
        {
            if (!ReferenceEquals(sender, core))
            {
                e.Cancel = true;
                return;
            }
            // Some providers first open a blank child and navigate it after their async callback.
            if (isPopup && NavigationPolicy.IsBlank(e.Uri)) return;

            switch (NavigationPolicy.Route(e.Uri, e.IsUserInitiated, e.IsRedirected))
            {
                case NavigationRoute.App:
                    pendingAddress = e.Uri;
                    pendingNavigationId = e.NavigationId;
                    break;
                case NavigationRoute.Browser:
                    e.Cancel = true;
                    OpenInBrowser(e.Uri);
                    break;
                default:
                    e.Cancel = true;
                    if (!contentVisible && NavigationPolicy.TryGetWebUri(e.Uri, out var destination))
                    {
                        string fallbackAddress = NavigationPolicy.BrowserFallback(pendingAddress);
                        ShowState("需要在浏览器中继续", $"此页面尝试跳转到 {destination.IdnHost}。请使用系统浏览器继续。", "在浏览器中打开 ↗",
                            () => OpenInBrowser(fallbackAddress));
                    }
                    break;
            }
        }

        private void OnNavigationCompleted(object sender, CoreWebView2NavigationCompletedEventArgs e)
        {
            if (!ReferenceEquals(sender, core) || restartRequired || e.NavigationId != pendingNavigationId || e.WebErrorStatus == CoreWebView2WebErrorStatus.OperationCanceled)
                return;

            if (e.IsSuccess || e.HttpStatusCode >= 400)
            {
                // Keep any HTTP error page from the service (e.g. access restrictions) intact.
                RevealPage();
            }
            else
            {
                string host = new Uri(pendingAddress).IdnHost;
                if (isPopup)
                {
                    ShowState("登录窗口未加载", $"暂时无法连接到 {host}。请关闭此窗口，并在 Muse 中重试。", "关闭窗口", Close);
                }
                else
                {
                    string fallbackAddress = NavigationPolicy.BrowserFallback(pendingAddress);
                    ShowState("暂时无法打开 Muse", $"暂时无法连接到 {host}。请检查网络后重试，或在系统浏览器中打开。", "重试", () => RetryNavigation(fallbackAddress), fallbackAddress);
                }
            }
        }

        private async void OnNewWindowRequested(object sender, CoreWebView2NewWindowRequestedEventArgs e)
        {
            e.Handled = true;
            if (!ReferenceEquals(sender, core)) return;
            string address = string.IsNullOrEmpty(e.Uri) ? "about:blank" : e.Uri;
            if (NavigationPolicy.Route(address, e.IsUserInitiated, false) == NavigationRoute.Browser)
            {
                OpenInBrowser(address);
                return;
            }
            bool blank = NavigationPolicy.IsBlank(address);
            string opener = e.OriginalSourceFrameInfo?.Source;
            if (!NavigationPolicy.AllowAppPopup(opener, address, e.IsUserInitiated)) return;
            if (popup != null)
            {
                if (e.IsUserInitiated) popup.Activate();
                return;
            }

            using (var deferral = e.GetDeferral())
            {
                MainForm child = null;
                bool attached = false;
                try
                {
                    // The website's sign-in popup must use the opener's exact profile.
                    child = new MainForm(environment, core.Profile.ProfileName);
                    popup = child;
                    child.FormClosed += (s, args) => popup = null;
                    child.Show(this);
                    if (!await child.popupReady.Task || child.IsDisposed || IsDisposed || Disposing || !ReferenceEquals(sender, core)) return;
                    e.NewWindow = child.core;
                    attached = true;
                    if (blank) child.RevealPage();
                }
                catch (Exception ex)
                {
                    WarnLater($"无法打开网页窗口。请重试。错误代码：0x{ex.HResult:X8}");
                }
                finally
                {
                    if (!attached && child != null && !child.IsDisposed) child.Close();
                }
            }
        }

        private void OnProcessFailed(object sender, CoreWebView2ProcessFailedEventArgs e)
        {
            if (!ReferenceEquals(sender, core)) return;
            if (e.ProcessFailedKind != CoreWebView2ProcessFailedKind.BrowserProcessExited &&
                e.ProcessFailedKind != CoreWebView2ProcessFailedKind.RenderProcessExited) return;

            restartRequired = true;
            ShowState("网页组件已停止", "请重新启动客户端，或在系统浏览器中继续。", "重新启动", Application.Restart, NavigationPolicy.BrowserFallback(pendingAddress));
        }

        private void RetryNavigation(string address)
        {
            if (core == null || restartRequired) return;
            ShowState("正在重新连接…", "请稍候。");
            core.Navigate(address);
        }

        private void OpenInBrowser(string address)
        {
            Uri uri;
            if (!NavigationPolicy.TryGetWebUri(address, out uri)) return;
            try
            {
                using (Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true })) { }
            }
            catch (Win32Exception)
            {
                WarnLater("无法打开系统默认浏览器。");
            }
        }

        private void WarnLater(string message)
        {
            // Avoid a nested modal message loop in a WebView2 event callback.
            if (IsDisposed || Disposing) return;
            BeginInvoke(new Action(() =>
            {
                if (!IsDisposed && !Disposing)
                    MessageBox.Show(this, message, Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }));
        }
    }
}
