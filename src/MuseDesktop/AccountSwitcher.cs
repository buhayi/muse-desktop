using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace MuseDesktop
{
    internal sealed class AccountSwitcher : Panel
    {
        private readonly AccountStore store;
        private readonly AccountButton button = new AccountButton();
        private readonly ToolTip tooltip = new ToolTip();
        private AccountProfile activeProfile;
        private AccountPopover popover;
        private int? dismissedByOrbAt;

        internal event Action<AccountProfile> ProfileRequested;
        internal Func<bool> IsLoginWindowOpen { get; set; }

        internal AccountProfile ActiveProfile
        {
            get => activeProfile;
            set
            {
                activeProfile = value;
                button.AccessibleDescription = "当前账号：" + value.Name;
                tooltip.SetToolTip(button, "切换账号 · " + value.Name);
            }
        }

        internal AccountSwitcher(AccountStore store)
        {
            this.store = store;
            Dock = DockStyle.Left;
            BackColor = SystemColors.Control;
            Width = 46;
            TabIndex = 0;
            ActiveProfile = AccountProfile.Default;
            button.Click += (sender, args) => TogglePopover();
            Controls.Add(button);
        }

        private void TogglePopover()
        {
            if (popover != null)
            {
                popover.Close();
                return;
            }
            // The popup can deactivate on mouse-down, before the orb raises Click on mouse-up.
            bool closingClick = dismissedByOrbAt.HasValue && unchecked(Environment.TickCount - dismissedByOrbAt.Value) < 350;
            dismissedByOrbAt = null;
            if (closingClick) return;

            try
            {
                var owner = FindForm();
                if (owner == null) return;
                var opened = new AccountPopover(store, ActiveProfile, () => IsLoginWindowOpen?.Invoke() != true, button);
                opened.ProfileRequested += profile => ProfileRequested?.Invoke(profile);
                opened.Deactivate += (sender, args) =>
                {
                    if (opened.Disposing || opened.IsDisposed || !opened.Visible) return;
                    if ((Control.MouseButtons & MouseButtons.Left) != 0 && button.RectangleToScreen(button.ClientRectangle).Contains(MousePosition))
                        dismissedByOrbAt = Environment.TickCount;
                    opened.Close();
                };
                opened.FormClosed += (sender, args) =>
                {
                    popover = null;
                    button.Expanded = false;
                };
                popover = opened;
                button.Expanded = true;
                opened.Show(owner);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                MessageBox.Show(this, "无法读取本地账号列表。请检查应用数据目录的访问权限。", "切换账号", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                var opened = popover;
                popover = null;
                opened?.Dispose();
                tooltip.Dispose();
            }
            base.Dispose(disposing);
        }

        private sealed class AccountButton : Button
        {
            private bool expanded;

            internal bool Expanded
            {
                get => expanded;
                set { expanded = value; Invalidate(); }
            }

            internal AccountButton()
            {
                AccessibleName = "切换账号";
                AccessibleRole = AccessibleRole.PushButton;
                Location = new Point(4, 7);
                Size = new Size(38, 38);
                Cursor = Cursors.Hand;
                FlatStyle = FlatStyle.Flat;
                FlatAppearance.BorderSize = 0;
                SetStyle(ControlStyles.OptimizedDoubleBuffer, true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.Clear(Parent?.BackColor ?? SystemColors.Control);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.ScaleTransform(Width / 38f, Height / 38f);
                bool emphasized = Enabled && (Expanded || ClientRectangle.Contains(PointToClient(MousePosition)));
                using (var tile = AccountStyle.Rounded(new RectangleF(0.5f, 0.5f, 37, 37), 10))
                using (var background = new SolidBrush(AccountStyle.Surface))
                using (var edge = new Pen(emphasized ? AccountStyle.Edge : AccountStyle.Line))
                {
                    g.FillPath(background, tile);
                    g.DrawPath(edge, tile);
                }

                float inset = emphasized ? 5.25f : 7f;
                var sphere = new RectangleF(inset, inset, 38 - inset * 2, 38 - inset * 2);
                if (Enabled && !SystemInformation.HighContrast)
                {
                    using (var halo = new GraphicsPath())
                    {
                        halo.AddEllipse(1, 1, 36, 36);
                        using (var glow = new PathGradientBrush(halo))
                        {
                            glow.CenterColor = Color.FromArgb(emphasized ? 205 : 128, AccountStyle.Rgb(0x87b9e7));
                            glow.SurroundColors = new[] { Color.Transparent };
                            glow.FocusScales = new PointF(0.42f, 0.42f);
                            g.FillPath(glow, halo);
                        }
                    }

                    using (var orb = new GraphicsPath())
                    {
                        orb.AddEllipse(sphere);
                        using (var gradient = new PathGradientBrush(orb))
                        {
                            gradient.CenterPoint = new PointF(sphere.X + sphere.Width * 0.32f, sphere.Y + sphere.Height * 0.30f);
                            gradient.InterpolationColors = new ColorBlend
                            {
                                Colors = new[] { AccountStyle.Rgb(0xbacbe0), AccountStyle.Rgb(0xe3edf8), AccountStyle.Rgb(0xf9fbff), Color.White },
                                Positions = new[] { 0f, 0.16f, 0.58f, 1f }
                            };
                            g.FillPath(gradient, orb);
                        }
                    }
                    using (var contour = new Pen(AccountStyle.Rgb(emphasized ? 0x789bc4 : 0x8da3bc), 0.9f))
                        g.DrawEllipse(contour, sphere);
                    using (var rim = new Pen(Color.FromArgb(205, Color.White), 0.8f))
                        g.DrawArc(rim, sphere, 186, 165);
                }
                else
                {
                    using (var fill = new SolidBrush(Enabled ? SystemColors.Highlight : SystemColors.GrayText))
                        g.FillEllipse(fill, sphere);
                }

                if (Focused && ShowFocusCues)
                {
                    using (var focus = new Pen(AccountStyle.Text, 1) { DashStyle = DashStyle.Dot })
                        g.DrawEllipse(focus, 2, 2, 34, 34);
                }
            }

            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Invalidate(); }
        }
    }
}
