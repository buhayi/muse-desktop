using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace MuseDesktop
{
    internal sealed class AccountPopover : Form
    {
        private const int CardWidth = 276;
        private const int RowStride = 48;
        private const int ListLimit = 190;
        private const int FormHeight = 62;
        private const int Pad = 10;
        private readonly AccountStore store;
        private readonly Func<bool> canSwitch;
        private readonly Control anchor;
        private readonly HashSet<string> names;
        private readonly Panel addForm;
        private readonly TextBox alias;
        private readonly Label note;
        private readonly CardButton create;
        private readonly CardButton add;
        private bool showAddForm;
        private readonly int closedHeight;
        private const string AddHint = "仅本机显示，下一步请在 Muse 官网登录。";

        internal event Action<AccountProfile> ProfileRequested;

        internal AccountPopover(AccountStore store, AccountProfile active, Func<bool> canSwitch, Control anchor)
        {
            this.store = store;
            this.canSwitch = canSwitch;
            this.anchor = anchor;
            var profiles = store.List();
            names = new HashSet<string>(profiles.Select(p => p.Name), StringComparer.OrdinalIgnoreCase);
            bool enabled = canSwitch();

            Text = "切换账号";
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = AccountStyle.Surface;
            ForeColor = AccountStyle.Text;
            Font = SystemFonts.MessageBoxFont;
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            Controls.Add(new Label
            {
                AutoSize = false, Location = new Point(18, 11), Size = new Size(172, 25),
                Text = enabled ? "本机会话隔离仓" : "请先关闭登录窗口", BackColor = Color.Transparent,
                ForeColor = AccountStyle.Subtle, TextAlign = ContentAlignment.MiddleLeft
            });
            Controls.Add(new EngineTag { Location = new Point(206, 13), Size = new Size(52, 20) });

            int listHeight = Math.Min(ListLimit, profiles.Count * RowStride);
            const int listTop = 46;
            const int innerWidth = CardWidth - Pad * 2;
            var list = new Panel
            {
                AutoScroll = true, Location = new Point(Pad, listTop), Size = new Size(innerWidth, listHeight), BackColor = AccountStyle.Surface,
                TabIndex = 0
            };
            int rowWidth = innerWidth - (profiles.Count * RowStride > ListLimit ? 19 : 0);
            CardButton selected = null;
            for (int i = 0; i < profiles.Count; i++)
            {
                var profile = profiles[i];
                bool current = profile.Id == active.Id;
                var row = new CardButton(profile, current)
                {
                    Enabled = enabled, Location = new Point(0, i * RowStride), Size = new Size(rowWidth, 44), TabIndex = i
                };
                row.Click += (sender, args) => SelectProfile(profile);
                list.Controls.Add(row);
                if (current) selected = row;
            }
            if (profiles.Count * RowStride > ListLimit)
                list.AutoScrollMinSize = new Size(0, profiles.Count * RowStride - 4);
            Controls.Add(list);

            int footerTop = listTop + listHeight + 9;
            add = new CardButton("＋ 添加新账号", CardButtonStyle.Add)
            {
                Enabled = enabled, Location = new Point(Pad, footerTop), Size = new Size(innerWidth, 33), TabIndex = 1
            };
            add.Click += (sender, args) => SetAddFormVisible(!showAddForm);
            Controls.Add(add);
            closedHeight = footerTop + add.Height + Pad;

            addForm = new Panel
            {
                Location = new Point(Pad, footerTop + add.Height + 7), Size = new Size(innerWidth, FormHeight),
                BackColor = Color.Transparent, Visible = false, TabIndex = 2
            };
            const int aliasWidth = 185;
            var inputBox = new AliasFrame { Location = Point.Empty, Size = new Size(aliasWidth, 32), TabIndex = 0 };
            alias = new TextBox
            {
                Location = new Point(9, 7), Width = aliasWidth - 18, BorderStyle = BorderStyle.None,
                BackColor = AccountStyle.Input, ForeColor = AccountStyle.Text, MaxLength = AccountStore.MaxNameLength,
                AccessibleName = "账号名称（仅本机显示）", TabIndex = 0
            };
            inputBox.Controls.Add(alias);
            create = new CardButton("创建", CardButtonStyle.Confirm)
            {
                Location = new Point(aliasWidth + 6, 0), Size = new Size(innerWidth - aliasWidth - 6, 32), TabIndex = 1
            };
            create.Click += (sender, args) => CreateProfile();
            note = new Label
            {
                Location = new Point(1, 36), Size = new Size(innerWidth - 2, 24), Text = AddHint,
                ForeColor = AccountStyle.Subtle, BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true
            };
            alias.TextChanged += (sender, args) => ValidateAlias();
            alias.KeyDown += (sender, args) =>
            {
                if (args.KeyCode != Keys.Enter) return;
                args.SuppressKeyPress = true;
                if (create.Enabled) CreateProfile();
            };
            addForm.Controls.AddRange(new Control[] { inputBox, create, note });
            Controls.Add(addForm);

            int index = profiles.Count + 1;
            while (names.Contains($"账号 {index}")) index++;
            alias.Text = $"账号 {index}";
            ClientSize = new Size(CardWidth, closedHeight);
            Location = anchor.PointToScreen(new Point(0, anchor.Height + 6));
            if (enabled) ActiveControl = (Control)selected ?? add;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var parameters = base.CreateParams;
                parameters.ClassStyle |= 0x00020000; // CS_DROPSHADOW
                return parameters;
            }
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            PlaceBelowOrb();
            UpdateOutline();
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            UpdateOutline();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keys)
        {
            if (keys == Keys.Escape)
            {
                Close();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keys);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            float scale = DeviceDpi / 96f;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var outline = AccountStyle.Rounded(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), 14 * scale))
            using (var edge = new Pen(AccountStyle.Edge))
            using (var line = new Pen(AccountStyle.Line))
            {
                g.DrawPath(edge, outline);
                g.DrawLine(line, 10 * scale, 38 * scale, Width - 10 * scale, 38 * scale);
                float separator = add.Top - 5 * scale;
                g.DrawLine(line, 10 * scale, separator, Width - 10 * scale, separator);
            }
        }

        private void UpdateOutline()
        {
            if (Width < 2 || Height < 2) return;
            using (var path = AccountStyle.Rounded(new RectangleF(0, 0, Width, Height), 14 * DeviceDpi / 96f))
                Region = new Region(path);
        }

        private void PlaceBelowOrb()
        {
            var target = anchor.PointToScreen(new Point(0, anchor.Height + (int)Math.Round(6 * DeviceDpi / 96f)));
            var area = Screen.FromPoint(target).WorkingArea;
            Location = new Point(Math.Max(area.Left, Math.Min(target.X, area.Right - Width)),
                Math.Max(area.Top, Math.Min(target.Y, area.Bottom - Height)));
        }

        private void SetAddFormVisible(bool visible)
        {
            if (visible && !canSwitch()) { Close(); return; }
            showAddForm = visible;
            addForm.Visible = visible;
            ClientSize = new Size(ClientSize.Width, (int)Math.Round((closedHeight + (visible ? FormHeight : 0)) * DeviceDpi / 96f));
            PlaceBelowOrb();
            if (visible)
            {
                ValidateAlias();
                alias.Focus();
                alias.SelectAll();
            }
            else add.Focus();
        }

        private void ValidateAlias()
        {
            string name = alias.Text.Trim();
            bool duplicate = names.Contains(name);
            create.Enabled = AccountStore.IsValidName(name) && !duplicate;
            SetNote(duplicate ? "这个名称已被使用，请换一个。" : AddHint, duplicate);
        }

        private void SetNote(string text, bool error)
        {
            note.Text = text;
            note.ForeColor = error && !SystemInformation.HighContrast ? AccountStyle.Rgb(0xa82942) : AccountStyle.Subtle;
        }

        private void CreateProfile()
        {
            if (!canSwitch()) { Close(); return; }
            AccountProfile profile;
            try { profile = store.Add(alias.Text); }
            catch (ArgumentException) { SetNote("名称无效或已被使用，请换一个。", true); return; }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            { SetNote("无法保存，请检查本机目录权限。", true); return; }
            SelectProfile(profile);
        }

        private void SelectProfile(AccountProfile profile)
        {
            bool allowed = canSwitch();
            Close();
            if (allowed) ProfileRequested?.Invoke(profile);
        }

        private sealed class EngineTag : Control
        {
            internal EngineTag()
            {
                Text = "WebView2";
                AccessibleRole = AccessibleRole.StaticText;
                TabStop = false;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var path = AccountStyle.Rounded(ClientRectangle, 4 * DeviceDpi / 96f))
                using (var fill = new SolidBrush(AccountStyle.Tint))
                using (var ink = new Font("Consolas", 7.5f, FontStyle.Regular))
                {
                    e.Graphics.FillPath(fill, path);
                    TextRenderer.DrawText(e.Graphics, Text, ink, ClientRectangle, AccountStyle.Light, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            }
        }

        private sealed class AliasFrame : Panel
        {
            internal AliasFrame() { BackColor = AccountStyle.Surface; }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var path = AccountStyle.Rounded(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), 8 * DeviceDpi / 96f))
                using (var fill = new SolidBrush(AccountStyle.Input))
                using (var pen = new Pen(AccountStyle.Edge))
                {
                    e.Graphics.FillPath(fill, path);
                    e.Graphics.DrawPath(pen, path);
                }
            }
        }

        private enum CardButtonStyle { Profile, Add, Confirm }

        private sealed class CardButton : Button
        {
            private static readonly int[] Avatars = { 0x1d4ed8, 0x5b50bf, 0x047857, 0x0e7490, 0xb44376 };
            private readonly AccountProfile profile;
            private readonly bool current;
            private readonly CardButtonStyle style;

            internal CardButton(AccountProfile profile, bool current) : this(profile.Name, CardButtonStyle.Profile)
            {
                this.profile = profile;
                this.current = current;
                AccessibleDescription = current ? "当前账号" : "切换到此账号";
            }

            internal CardButton(string text, CardButtonStyle style)
            {
                this.style = style;
                Text = text;
                AccessibleName = text;
                FlatStyle = FlatStyle.Flat;
                FlatAppearance.BorderSize = 0;
                UseMnemonic = false;
                BackColor = AccountStyle.Surface;
                Cursor = Cursors.Hand;
                SetStyle(ControlStyles.OptimizedDoubleBuffer, true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.Clear(AccountStyle.Surface);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float scale = DeviceDpi / 96f;
                int Px(float size) => (int)Math.Round(size * scale);
                bool hover = Enabled && ClientRectangle.Contains(PointToClient(MousePosition));
                bool keyboard = Enabled && Focused && ShowFocusCues;
                var frame = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
                using (var framePath = AccountStyle.Rounded(frame, Px(9)))
                {
                    Color fill = style == CardButtonStyle.Confirm && Enabled ? (hover ? AccountStyle.ActionHover : AccountStyle.Action) :
                        (current ? AccountStyle.Selected : hover || keyboard ? AccountStyle.Tint : style == CardButtonStyle.Add ? AccountStyle.AddFill : AccountStyle.Surface);
                    using (var ink = new SolidBrush(fill)) g.FillPath(ink, framePath);
                    if (style == CardButtonStyle.Add || current || keyboard)
                    {
                        using (var pen = new Pen(keyboard ? AccountStyle.Text : AccountStyle.Edge)
                        { DashStyle = style == CardButtonStyle.Add && !keyboard ? DashStyle.Dash : DashStyle.Solid })
                            g.DrawPath(pen, framePath);
                    }
                }

                if (style != CardButtonStyle.Profile)
                {
                    var color = Enabled ? style == CardButtonStyle.Confirm ? AccountStyle.ActionText : AccountStyle.Light : AccountStyle.Subtle;
                    using (var font = new Font(Font, FontStyle.Bold))
                        TextRenderer.DrawText(g, Text, font, ClientRectangle, color,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                    return;
                }

                var avatar = new Rectangle(Px(10), Px(9), Px(26), Px(26));
                int hash = 0;
                foreach (char c in profile.Id) hash = (hash * 31 + c) % Avatars.Length;
                using (var path = AccountStyle.Rounded(avatar, Px(8)))
                using (var ink = new SolidBrush(SystemInformation.HighContrast ? SystemColors.Highlight : AccountStyle.Rgb(Avatars[hash])))
                    g.FillPath(ink, path);
                using (var font = new Font(Font, FontStyle.Bold))
                    TextRenderer.DrawText(g, StringInfo.GetNextTextElement(profile.Name), font, avatar,
                        SystemInformation.HighContrast ? SystemColors.HighlightText : Color.White,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);

                const TextFormatFlags textFlags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
                int textX = Px(46);
                int textWidth = Math.Max(1, Width - textX - Px(34));
                TextRenderer.DrawText(g, profile.Name, Font, new Rectangle(textX, Px(6), textWidth, Px(17)), Enabled ? AccountStyle.Text : AccountStyle.Subtle, textFlags);
                string detail = profile.Id == AccountProfile.Default.Id ? "默认会话" : "独立本机会话";
                using (var font = new Font(Font.FontFamily, Math.Max(7.5f, Font.Size - 1.25f)))
                    TextRenderer.DrawText(g, detail, font, new Rectangle(textX, Px(23), textWidth, Px(15)), AccountStyle.Subtle, textFlags);
                if (current)
                {
                    g.TranslateTransform(Width - Px(24), Px(17));
                    g.ScaleTransform(scale, scale);
                    using (var tick = new Pen(AccountStyle.Check, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                        g.DrawLines(tick, new[] { new PointF(0, 5), new PointF(3.5f, 8.5f), new PointF(10, 1.5f) });
                }
            }

            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Invalidate(); }
        }
    }

    internal static class AccountStyle
    {
        private static bool Hc => SystemInformation.HighContrast;
        internal static Color Surface => Hc ? SystemColors.Window : Color.White;
        internal static Color Input => Hc ? SystemColors.Window : Rgb(0xf8fafc);
        internal static Color Text => Hc ? SystemColors.WindowText : Rgb(0x182235);
        internal static Color Subtle => Hc ? SystemColors.WindowText : Rgb(0x526176);
        internal static Color Edge => Hc ? SystemColors.WindowText : Rgb(0x95aac3);
        internal static Color Line => Hc ? SystemColors.WindowText : Rgb(0xe2e8f0);
        internal static Color Light => Hc ? SystemColors.WindowText : Rgb(0x17559a);
        internal static Color Tint => Hc ? SystemColors.Control : Rgb(0xedf5fc);
        internal static Color Selected => Hc ? SystemColors.Control : Rgb(0xe8f2fd);
        internal static Color AddFill => Hc ? SystemColors.Window : Rgb(0xf8fbfe);
        internal static Color Action => Hc ? SystemColors.Highlight : Rgb(0x1d5f9f);
        internal static Color ActionHover => Hc ? SystemColors.Highlight : Rgb(0x194e85);
        internal static Color ActionText => Hc ? SystemColors.HighlightText : Color.White;
        internal static Color Check => Hc ? SystemColors.WindowText : Rgb(0x1767a8);

        internal static Color Rgb(int value) => Color.FromArgb(unchecked((int)0xff000000) | value);

        internal static GraphicsPath Rounded(RectangleF rect, float radius)
        {
            float d = Math.Min(radius * 2, Math.Min(rect.Width, rect.Height));
            var path = new GraphicsPath();
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
