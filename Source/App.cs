using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace CLIPTAV {
    public sealed class MainForm : Form {
        internal const string PartnerUrl = "https://www.perfumeisaweapon.com/";
        readonly bool testMode;
        readonly Store store;
        readonly State state;
        readonly NotifyIcon tray;
        readonly TextBox search = new TextBox();
        readonly ListBox list = new ListBox();
        readonly TextBox preview = new TextBox();
        readonly CheckBox pinnedOnly = new CheckBox();
        readonly Label status = new Label();
        readonly Button previous = new BrandButton(), next = new BrandButton(), pause = new BrandButton();
        readonly Dictionary<int, Clip> hotkeys = new Dictionary<int, Clip>();
        readonly System.Windows.Forms.Timer clipboardRetry = new System.Windows.Forms.Timer();
        readonly System.Windows.Forms.Timer pasteTimer = new System.Windows.Forms.Timer();
        readonly System.Windows.Forms.Timer signalTimer = new System.Windows.Forms.Timer();
        readonly EventWaitHandle signal;
        int page, retries, pasteAttempts;
        uint ignoredSequence, capturedSequence;
        bool ignoreSequence, hasCapturedSequence, exiting, dialogOpen, listener, popupRegistered;
        IntPtr target, pasteTarget;
        List<Clip> filtered = new List<Clip>();
        string hotkeyProblems = "";
        public MainForm(Store dataStore, State data, EventWaitHandle openSignal, bool isolatedTest = false) {
            store = dataStore; state = data; signal = openSignal; testMode = isolatedTest;
            Text = I18n.T("CLIPTAV • לוח ההעתקות שלך"); Font = new Font("Segoe UI", 10);
            RightToLeft = I18n.Rtl; RightToLeftLayout = I18n.IsRtl;
            Size = new Size(860, 860); MinimumSize = new Size(740, 720);
            StartPosition = FormStartPosition.CenterScreen; KeyPreview = true; ShowInTaskbar = false;
            BackColor = Brand.Background; ForeColor = Brand.Ink; Icon = Brand.LoadIcon();
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(22,10,22,6), ColumnCount = 1, RowCount = 7 };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 134));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            Controls.Add(root);
            root.Controls.Add(new BrandHeader(), 0, 0);
            search.Dock = DockStyle.Fill; search.BorderStyle = BorderStyle.None; search.Font = new Font("Segoe UI",12);
            search.AccessibleName = I18n.T("חיפוש בהיסטוריה"); search.BackColor = Color.White;
            var searchHost = new Surface { Dock = DockStyle.Fill, Margin = new Padding(0,2,0,4), Padding = new Padding(16,10,16,8) };
            searchHost.Controls.Add(search);
            searchHost.Controls.Add(new Label { Text = I18n.T("חיפוש"), Dock = I18n.IsRtl ? DockStyle.Right : DockStyle.Left, Width = 90, BackColor = Color.White, ForeColor = Brand.Muted, TextAlign = I18n.IsRtl ? ContentAlignment.MiddleRight : ContentAlignment.MiddleLeft });
            root.Controls.Add(searchHost, 0, 1);
            pinnedOnly.Text = I18n.T("נעוצים בלבד"); pinnedOnly.AutoSize = true; pinnedOnly.ForeColor = Brand.Purple;
            var filterBar = new Panel { Dock = DockStyle.Fill, Padding = new Padding(2,4,2,4) };
            pinnedOnly.Dock = I18n.IsRtl ? DockStyle.Right : DockStyle.Left; filterBar.Controls.Add(pinnedOnly);
            filterBar.Controls.Add(new Label { Text = I18n.T("קליק ימני לנעיצה ולקיצור מקשים"), Dock = I18n.IsRtl ? DockStyle.Left : DockStyle.Right, Width = 390, ForeColor = Brand.Muted, TextAlign = I18n.IsRtl ? ContentAlignment.MiddleLeft : ContentAlignment.MiddleRight, Font = new Font("Segoe UI",9) });
            root.Controls.Add(filterBar, 0, 2);
            list.Dock = DockStyle.Fill; list.DrawMode = DrawMode.OwnerDrawFixed; list.ItemHeight = 76;
            list.BackColor = Brand.Background; list.Margin = new Padding(0,2,0,10);
            list.IntegralHeight = false; list.BorderStyle = BorderStyle.None; list.AccessibleName = I18n.T("פריטי לוח ההעתקות");
            list.DrawItem += DrawClip;
            list.SelectedIndexChanged += delegate { preview.Text = Selected == null ? "" : Selected.Text; };
            list.DoubleClick += delegate { SelectClip(Selected, state.AutoPaste); };
            root.Controls.Add(list, 0, 3);
            preview.Multiline = true; preview.ReadOnly = true; preview.ScrollBars = ScrollBars.Both;
            preview.Dock = DockStyle.Fill; preview.BackColor = Color.White; preview.BorderStyle = BorderStyle.None;
            preview.ForeColor = Brand.Ink; preview.AccessibleName = I18n.T("תצוגת הטקסט המלא");
            var previewHost = new Surface { Dock = DockStyle.Fill, Margin = new Padding(0,2,0,7), Padding = new Padding(16,10,16,10) };
            previewHost.Controls.Add(preview);
            previewHost.Controls.Add(new Label { Text = I18n.T("תצוגה מלאה"), Dock = DockStyle.Top, Height = 26, BackColor = Color.White, ForeColor = Brand.Muted, Font = new Font("Segoe UI",9) });
            root.Controls.Add(previewHost, 0, 4);
            var pager = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = I18n.Direction };
            previous.Text = I18n.T("הקודם"); next.Text = I18n.T("הבא"); previous.AutoSize = next.AutoSize = true;
            pager.Controls.Add(previous); pager.Controls.Add(next);
            var use = Button(I18n.T("בחירת הפריט  ↵"), delegate { SelectClip(Selected, state.AutoPaste); }); ((BrandButton)use).Primary = true; pager.Controls.Add(use);
            root.Controls.Add(pager, 0, 5);
            status.Dock = DockStyle.Fill; status.ForeColor = Brand.Muted; status.Font = new Font("Segoe UI",9); status.AutoEllipsis = true;
            root.Controls.Add(status, 0, 6);
            var toolbar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 58, Padding = new Padding(18, 4, 18, 4), FlowDirection = I18n.Direction };
            toolbar.Controls.Add(Button(I18n.T("הגדרות"), delegate { ShowSettings(); }));
            pause.AutoSize = true; pause.Click += delegate { TogglePause(); }; toolbar.Controls.Add(pause);
            toolbar.Controls.Add(Button(I18n.T("ניקוי היסטוריה"), delegate { ClearHistory(); }));
            toolbar.Controls.Add(Button(I18n.T("הסתרה"), delegate { Hide(); }));
            Controls.Add(toolbar); root.BringToFront();
            search.TextChanged += delegate { page = 0; RefreshItems(null); };
            pinnedOnly.CheckedChanged += delegate { page = 0; RefreshItems(null); };
            previous.Click += delegate { page--; RefreshItems(null); };
            next.Click += delegate { page++; RefreshItems(null); };
            var menu = new ContextMenuStrip { RightToLeft = I18n.Rtl };
            var pin = new ToolStripMenuItem(I18n.T("נעיצה")); var shortcut = new ToolStripMenuItem(I18n.T("קיצור מקשים לפריט"));
            menu.Items.Add(pin); menu.Items.Add(shortcut);
            menu.Items.Add(I18n.T("העתקה בלבד"), null, delegate { SelectClip(Selected, false); });
            menu.Items.Add(I18n.T("מחיקת הפריט"), null, delegate { DeleteSelected(); });
            menu.Opening += delegate(object sender, System.ComponentModel.CancelEventArgs e) {
                e.Cancel = Selected == null; if (Selected == null) return;
                pin.Text = Selected.Pinned ? I18n.T("ביטול נעיצה") : I18n.T("נעיצה לתמיד"); shortcut.Enabled = Selected.Pinned;
            };
            pin.Click += delegate {
                if (Selected == null) return; Clip item = Selected; state.SetPinned(item, !item.Pinned);
                ApplyHotkeys(); Save(); RefreshItems(item.Id);
            };
            shortcut.Click += delegate { EditItemShortcut(); };
            list.MouseDown += delegate(object sender, MouseEventArgs e) {
                if (e.Button == MouseButtons.Right) list.SelectedIndex = list.IndexFromPoint(e.Location);
            };
            list.ContextMenuStrip = menu;
            tray = new NotifyIcon { Icon = Icon, Text = I18n.T("CLIPTAV — לוח העתקות"), Visible = true };
            var trayMenu = new ContextMenuStrip { RightToLeft = I18n.Rtl };
            trayMenu.Items.Add(I18n.T("פתיחת הלוח"), null, delegate { OpenPopup(); });
            trayMenu.Items.Add(I18n.T("הגדרות"), null, delegate { ShowSettings(); });
            trayMenu.Items.Add(I18n.T("השהיה / חידוש איסוף"), null, delegate { TogglePause(); });
            trayMenu.Items.Add(I18n.T("יציאה"), null, delegate { exiting = true; Close(); });
            tray.ContextMenuStrip = trayMenu; tray.DoubleClick += delegate { OpenPopup(); };
            clipboardRetry.Interval = 75; clipboardRetry.Tick += delegate { CaptureClipboard(); };
            pasteTimer.Interval = 40; pasteTimer.Tick += delegate { TryPaste(); };
            signalTimer.Interval = 200; signalTimer.Tick += delegate { if (signal != null && signal.WaitOne(0)) OpenPopup(); }; signalTimer.Start();
            FormClosing += delegate(object sender, FormClosingEventArgs e) {
                if (!exiting && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); }
            };
            FormClosed += delegate { Application.ExitThread(); };
            Deactivate += delegate { if (!dialogOpen && !list.ContextMenuStrip.Visible) Hide(); };
            RefreshItems(null);
        }
        static Button Button(string text, EventHandler click) {
            var button = new BrandButton { Text = text };
            button.Click += click; return button;
        }
        Clip Selected { get { return list.SelectedItem as Clip; } }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override void OnHandleCreated(EventArgs e) {
            base.OnHandleCreated(e); if(testMode) return;
            listener = Native.AddClipboardFormatListener(Handle); ApplyHotkeys();
            if (!listener) BeginInvoke(new Action(delegate { Warn(I18n.T("לא ניתן להאזין ללוח ההעתקות. נסו להפעיל מחדש.")); }));
        }
        public void Initialize(bool background) {
            IntPtr unused = Handle;
            if (hotkeyProblems.Length > 0) Warn(hotkeyProblems);
            if (store.Recovered) Warn(I18n.T("קובץ ההיסטוריה שוחזר מהגיבוי המקומי."));
            BeginCapture(); if (!background) OpenPopup();
        }
        protected override void WndProc(ref Message message) {
            if (message.Msg == 0x031D) BeginCapture();
            if (message.Msg == 0x0312) {
                int id = message.WParam.ToInt32();
                if (id == 1) { if (Visible) Hide(); else OpenPopup(); }
                else if (hotkeys.ContainsKey(id)) { RememberTarget(); SelectClip(hotkeys[id], state.AutoPaste); }
            }
            base.WndProc(ref message);
        }
        void BeginCapture() { if (state.Paused) return; retries = 0; CaptureClipboard(); }
        void CaptureClipboard() {
            clipboardRetry.Stop(); if (state.Paused) return;
            try {
                uint seq = Native.GetClipboardSequenceNumber();
                if (ignoreSequence && seq == ignoredSequence) return;
                if (hasCapturedSequence && seq == capturedSequence) return;
                if (!Clipboard.ContainsText(TextDataFormat.UnicodeText)) return;
                string value = Clipboard.GetText(TextDataFormat.UnicodeText);
                if (seq != Native.GetClipboardSequenceNumber()) { clipboardRetry.Start(); return; }
                Clip item = state.Capture(value, DateTime.UtcNow); capturedSequence = seq; hasCapturedSequence = true;
                Save(); RefreshItems(item.Id);
            } catch (System.Runtime.InteropServices.ExternalException) {
                if (++retries <= 15) clipboardRetry.Start();
                else Warn(I18n.T("לוח ההעתקות נעול ביישום אחר. הטקסט הנוכחי לא נשמר."));
            } catch (Exception ex) { state.Paused = true; Warn(I18n.T("איסוף הושהה: ") + ex.Message); }
        }
        bool Save() {
            try { store.Save(state, true); return true; }
            catch (Exception ex) { state.Paused = true; Warn(I18n.T("השמירה נכשלה; האיסוף הושהה. ") + ex.Message); return false; }
        }
        void Warn(string message) {
            status.Text = message;
            tray.ShowBalloonTip(6000, "CLIPTAV", message, ToolTipIcon.Warning);
        }
        void RememberTarget() {
            IntPtr window = Native.GetForegroundWindow(); uint pid; Native.GetWindowThreadProcessId(window, out pid);
            if (pid != (uint)Process.GetCurrentProcess().Id && window != IntPtr.Zero) target = window;
        }
        public void OpenPopup() {
            RememberTarget(); pasteTimer.Stop();
            Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
            Location = new Point(area.Left + Math.Max(0, (area.Width - Width) / 2), area.Top + Math.Max(0, (area.Height - Height) / 2));
            page = 0; search.Text = ""; list.SelectedIndex = -1; RefreshItems(null); Show(); Activate(); Native.SetForegroundWindow(Handle); search.Focus();
        }
        void RefreshItems(string selectId) {
            if (selectId == null && Selected != null) selectId = Selected.Id;
            filtered = state.Ranked(search.Text, pinnedOnly.Checked, DateTime.UtcNow);
            page = Math.Max(0, Math.Min(page, Math.Max(0, (filtered.Count - 1) / 40)));
            list.BeginUpdate(); list.Items.Clear();
            foreach (Clip item in filtered.Skip(page * 40).Take(40)) list.Items.Add(item);
            int selected = -1;
            for (int i = 0; i < list.Items.Count; i++) if (((Clip)list.Items[i]).Id == selectId) selected = i;
            if (list.Items.Count > 0) list.SelectedIndex = Math.Max(0, selected);
            else preview.Text = "";
            list.EndUpdate(); previous.Enabled = page > 0; next.Enabled = (page + 1) * 40 < filtered.Count;
            pause.Text = state.Paused ? I18n.T("חידוש איסוף") : I18n.T("השהיית איסוף");
            status.Text = string.Format(I18n.T("{0} פריטים • עמוד {1}/{2} • {3} • Enter לבחירה, Esc להסתרה"), filtered.Count, page + 1,
                Math.Max(1, (filtered.Count + 39) / 40), state.Paused ? I18n.T("איסוף מושהה") : state.PopupHotkey);
        }
        void DrawClip(object sender, DrawItemEventArgs e) {
            if (e.Index < 0 || e.Index >= list.Items.Count) return;
            Clip item = (Clip)list.Items[e.Index]; bool selected = (e.State & DrawItemState.Selected) != 0;
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using(var background = new SolidBrush(Brand.Background)) e.Graphics.FillRectangle(background,e.Bounds);
            var card = new RectangleF(e.Bounds.X+2,e.Bounds.Y+3,e.Bounds.Width-5,e.Bounds.Height-7);
            using(var path = Brand.Round(card,11)) {
                using(var brush = new SolidBrush(selected ? Color.FromArgb(237,234,255) : Color.White)) e.Graphics.FillPath(brush,path);
                using(var pen = new Pen(selected ? Brand.Purple : Brand.Border,selected ? 1.5f : 1f)) e.Graphics.DrawPath(pen,path);
            }
            string text = item.Text.Replace("\r", " ").Replace("\n", " ").Replace("\t", " ");
            var flags = (I18n.IsRtl ? TextFormatFlags.Right | TextFormatFlags.RightToLeft : TextFormatFlags.Left) | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
            using(var titleFont = new Font("Segoe UI",11,selected ? FontStyle.Bold : FontStyle.Regular))
                TextRenderer.DrawText(e.Graphics, text, titleFont, new Rectangle(e.Bounds.X + 16, e.Bounds.Y + 9, e.Bounds.Width - 32, 29), Brand.Ink, flags);
            string detail = (item.Pinned ? I18n.T("◆ נעוץ  ·  ") : "") + I18n.T("שימושים: ") + item.Uses + "  ·  \u200E" + item.LastUsed.ToLocalTime().ToString("dd/MM  HH:mm") + "\u200E" +
                (string.IsNullOrEmpty(item.Hotkey) ? "" : "  ·  \u200E" + item.Hotkey + "\u200E");
            using (var small = new Font(Font.FontFamily, 9)) TextRenderer.DrawText(e.Graphics, detail, small,
                new Rectangle(e.Bounds.X + 16, e.Bounds.Y + 41, e.Bounds.Width - 32, 22), selected ? Brand.Purple : Brand.Muted, flags);
        }
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData) {
            if (dialogOpen) return base.ProcessCmdKey(ref msg, keyData);
            if (keyData == Keys.Escape) { Hide(); return true; }
            if (keyData == Keys.Enter) { SelectClip(Selected, state.AutoPaste); return true; }
            if (keyData == Keys.Down || keyData == Keys.Up) {
                int index = list.SelectedIndex + (keyData == Keys.Down ? 1 : -1);
                if (index >= list.Items.Count && next.Enabled) { page++; RefreshItems(null); list.SelectedIndex = 0; }
                else if (index < 0 && previous.Enabled) { page--; RefreshItems(null); list.SelectedIndex = list.Items.Count - 1; }
                else if (list.Items.Count > 0) list.SelectedIndex = Math.Max(0, Math.Min(index, list.Items.Count - 1));
                return true;
            }
            if (keyData == (Keys.Control | Keys.F)) { search.Focus(); search.SelectAll(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }
        void SelectClip(Clip item, bool paste) {
            if (item == null) return;
            pasteTimer.Stop();
            try {
                // No text normalization: copied text is byte-for-byte equivalent as a .NET Unicode string.
                if (item.Text.Length == 0) Clipboard.Clear(); else Clipboard.SetText(item.Text, TextDataFormat.UnicodeText);
                ignoredSequence = Native.GetClipboardSequenceNumber(); ignoreSequence = true;
            } catch (Exception ex) { Warn(I18n.T("לא ניתן להעתיק כרגע. נסו שוב. ") + ex.Message); return; }
            state.Touch(item, DateTime.UtcNow); Save(); RefreshItems(item.Id); Hide();
            if (!paste) return;
            if (target == IntPtr.Zero || !Native.IsWindow(target)) { Warn(I18n.T("הטקסט הועתק. הדביקו בעזרת Ctrl+V ביישום הרצוי.")); return; }
            pasteTarget = target; pasteAttempts = 0;
            Native.SetForegroundWindow(pasteTarget); pasteTimer.Start();
        }
        void TryPaste() {
            if (++pasteAttempts > 40) { pasteTimer.Stop(); Warn(I18n.T("הטקסט הועתק. ההדבקה לא בוצעה; השתמשו ב־Ctrl+V.")); return; }
            if (!Native.ModifiersReleased()) return;
            pasteTimer.Stop();
            // Never inject keys into a different foreground window or paste a clipboard changed in the meantime.
            if (Native.GetForegroundWindow() != pasteTarget || Native.GetClipboardSequenceNumber() != ignoredSequence) {
                Warn(I18n.T("הטקסט הועתק; ההדבקה בוטלה בעקבות שינוי בחלון או בלוח.")); return;
            }
            if (!Native.Paste()) Warn(I18n.T("הטקסט הועתק. ייתכן שיישום היעד דורש הרשאות גבוהות יותר; השתמשו ב־Ctrl+V."));
        }
        void TogglePause() { state.Paused = !state.Paused; clipboardRetry.Stop(); Save(); RefreshItems(null); }
        void DeleteSelected() {
            Clip item = Selected; if (item == null) return;
            dialogOpen = true;
            try {
                if (UiMessage.Show(this, item.Pinned ? I18n.T("למחוק את הפריט הנעוץ מההיסטוריה?") : I18n.T("למחוק את הפריט מההיסטוריה?"), I18n.T("מחיקה"), MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                    MessageBoxDefaultButton.Button2, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign) != DialogResult.Yes) return;
                state.Items.Remove(item); ApplyHotkeys(); Save(); RefreshItems(null);
            } finally { dialogOpen = false; }
        }
        void ClearHistory() {
            dialogOpen = true;
            try {
                using (var dialog = new Form { Text = I18n.T("ניקוי היסטוריה"), Width = 500, Height = 240, StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, RightToLeft = I18n.Rtl, RightToLeftLayout = I18n.IsRtl, Font = Font }) {
                    Brand.StyleDialog(dialog);
                    var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18), FlowDirection = FlowDirection.TopDown };
                    flow.Controls.Add(new Label { Text = I18n.T("מחיקת ההיסטוריה השמורה במחשב זה"), AutoSize = true });
                    var include = new CheckBox { Text = I18n.T("מחיקת פריטים נעוצים גם כן"), AutoSize = true }; flow.Controls.Add(include);
                    var clearSystem = new CheckBox { Text = I18n.T("ניקוי לוח ההעתקות של Windows גם כן"), AutoSize = true }; flow.Controls.Add(clearSystem);
                    flow.Controls.Add(Button(I18n.T("מחיקה"), delegate { dialog.DialogResult = DialogResult.OK; })); dialog.Controls.Add(flow);
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;
                    if (clearSystem.Checked) { try { Clipboard.Clear(); ignoredSequence = Native.GetClipboardSequenceNumber(); ignoreSequence = true; } catch { Warn(I18n.T("לוח Windows נעול ולא נוקה.")); } }
                    state.Items.RemoveAll(x => include.Checked || !x.Pinned); ApplyHotkeys(); Save(); RefreshItems(null);
                }
            } finally { dialogOpen = false; }
        }
        void ApplyHotkeys() {
            Native.UnregisterHotKey(Handle, 1); foreach (int id in hotkeys.Keys) Native.UnregisterHotKey(Handle, id); hotkeys.Clear();
            hotkeyProblems = ""; popupRegistered = false; var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try {
                Shortcut shortcut = Shortcut.Parse(state.PopupHotkey); used.Add(shortcut.Name);
                popupRegistered = Native.RegisterHotKey(Handle, 1, shortcut.Modifiers | 0x4000, shortcut.Key);
                if (!popupRegistered) hotkeyProblems += I18n.T("קיצור פתיחת הלוח תפוס: ") + shortcut.Name + I18n.T(". פתחו דרך סמל המגש ושנו בהגדרות.\n");
            } catch (Exception ex) { hotkeyProblems += ex.Message + "\n"; }
            int nextId = 100;
            foreach (Clip item in state.Items.Where(x => x.Pinned && !string.IsNullOrEmpty(x.Hotkey))) {
                try {
                    Shortcut shortcut = Shortcut.Parse(item.Hotkey);
                    if (!used.Add(shortcut.Name) || !Native.RegisterHotKey(Handle, nextId, shortcut.Modifiers | 0x4000, shortcut.Key))
                        hotkeyProblems += I18n.T("קיצור פריט תפוס: ") + shortcut.Name + "\n";
                    else hotkeys.Add(nextId++, item);
                } catch (Exception ex) { hotkeyProblems += ex.Message + "\n"; }
            }
        }
        bool CheckShortcut(string value, Clip owner, out string normalized) {
            normalized = "";
            if (owner != null && string.IsNullOrWhiteSpace(value)) return true;
            try {
                Shortcut proposed = Shortcut.Parse(value); normalized = proposed.Name;
                var others = state.Items.Where(x => x != owner && x.Pinned && !string.IsNullOrEmpty(x.Hotkey)).Select(x => Shortcut.Parse(x.Hotkey).Name).ToList();
                if (owner != null) others.Add(Shortcut.Parse(state.PopupHotkey).Name);
                if (others.Contains(normalized)) throw new ArgumentException(I18n.T("הקיצור כבר משויך לפריט אחר או לפתיחת הלוח."));
                string current = owner == null ? state.PopupHotkey : owner.Hotkey;
                if (!string.IsNullOrEmpty(current) && Shortcut.Parse(current).Name == normalized) {
                    // Existing bindings were already checked when registered.
                    if (owner == null && popupRegistered) return true;
                    if (owner != null && hotkeys.Values.Contains(owner)) return true;
                }
                if (!Native.RegisterHotKey(Handle, 9000, proposed.Modifiers | 0x4000, proposed.Key)) throw new ArgumentException(I18n.T("הקיצור תפוס על ידי Windows או יישום אחר. בחרו קיצור אחר."));
                Native.UnregisterHotKey(Handle, 9000); return true;
            } catch (Exception ex) { UiMessage.Show(this, ex.Message, I18n.T("קיצור לא זמין"), MessageBoxButtons.OK, MessageBoxIcon.Warning); return false; }
        }
        void EditItemShortcut() {
            Clip item = Selected; if (item == null || !item.Pinned) return;
            dialogOpen = true;
            try {
                using (var dialog = new Form { Text = I18n.T("קיצור מקשים לפריט נעוץ"), Width = 540, Height = 240, StartPosition = FormStartPosition.CenterParent,
                    RightToLeft = I18n.Rtl, RightToLeftLayout = I18n.IsRtl, Font = Font, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false }) {
                    Brand.StyleDialog(dialog);
                    var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18), FlowDirection = FlowDirection.TopDown };
                    flow.Controls.Add(new Label { Text = I18n.T("לדוגמה Ctrl+Alt+1. השאירו ריק לביטול הקיצור."), AutoSize = true });
                    var input = new TextBox { Text = item.Hotkey, Width = 420, RightToLeft = RightToLeft.No }; flow.Controls.Add(input);
                    flow.Controls.Add(Button(I18n.T("שמירה"), delegate {
                        string normalized; if (!CheckShortcut(input.Text, item, out normalized)) return;
                        string old = item.Hotkey; item.Hotkey = normalized; ApplyHotkeys();
                        if (normalized.Length > 0 && !hotkeys.Values.Contains(item)) { item.Hotkey = old; ApplyHotkeys(); UiMessage.Show(dialog, I18n.T("הקיצור אינו זמין. בחרו אחר.")); return; }
                        Save(); RefreshItems(item.Id); dialog.Close();
                    })); dialog.Controls.Add(flow); dialog.ShowDialog(this);
                }
            } finally { dialogOpen = false; }
        }
        public static bool StartupEnabled() {
            using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
                return key != null && (key.GetValue("CLIPTAV") != null || key.GetValue("ClipboardMate") != null);
        }
        public static void SetStartup(bool enabled) {
            using (var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")) {
                if (enabled) key.SetValue("CLIPTAV", "\"" + Application.ExecutablePath + "\" --background"); else key.DeleteValue("CLIPTAV", false);
                key.DeleteValue("ClipboardMate", false); // Replace a legacy startup entry only when the user saves settings.
            }
        }
        internal Form BuildSettingsDialog(bool readStartup) {
            string originalLanguage = state.Language ?? "auto";
            var dialog = new BrandDialog { Text = I18n.T("הגדרות ופרטיות"), Width = 680, Height = 760, StartPosition = FormStartPosition.CenterScreen,
                RightToLeft = I18n.Rtl, RightToLeftLayout = I18n.IsRtl, Font = Font, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false };
            Brand.StyleDialog(dialog);
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(22) };
            root.RowStyles.Add(new RowStyle(SizeType.Percent,100)); root.RowStyles.Add(new RowStyle(SizeType.Absolute,54));
            var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(0,0,8,0) };
            Action<string> label = text => flow.Controls.Add(new Label { Text = text, AutoSize = true, MaximumSize = new Size(570,0), Margin = new Padding(3,6,3,5) });
            label(I18n.T("שפת הממשק"));
            var language = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 560, Name = "language-choice" };
            foreach(var choice in I18n.LanguageNames) language.Items.Add(choice);
            language.SelectedIndex = Math.Max(0,Array.IndexOf(I18n.LanguageCodes,state.Language ?? "auto")); flow.Controls.Add(language);
            label(I18n.T("בחירה אוטומטית לפי שפת Windows; שינוי שפה מפעיל מחדש את CLIPTAV."));
            label(I18n.T("קיצור לפתיחת הלוח (למשל Ctrl+M)"));
            var shortcut = new TextBox { Text = state.PopupHotkey, Width = 560, RightToLeft = RightToLeft.No }; flow.Controls.Add(shortcut);
            label(I18n.T("כמות פריטים לא נעוצים לשמירה (40–2000)"));
            var limit = new NumericUpDown { Minimum = 40, Maximum = 2000, Value = Math.Max(40,state.HistoryLimit), Width = 140 }; flow.Controls.Add(limit);
            var autoPaste = new CheckBox { Text = I18n.T("הדבקה אוטומטית ליישום הקודם לאחר בחירה"), AutoSize = true, Checked = state.AutoPaste, Margin = new Padding(3,10,3,4) }; flow.Controls.Add(autoPaste);
            var startup = new CheckBox { Text = I18n.T("הפעלה עם הכניסה ל־Windows"), AutoSize = true, Checked = readStartup && StartupEnabled() }; flow.Controls.Add(startup);
            label(I18n.T("המידע מוצפן מקומית לחשבון Windows שלך. אין שליחה לרשת.\nגם טקסט רגיש עלול להישמר — ניתן להשהות את האיסוף.\nפריטים נעוצים אינם נמחקים כשמכסת ההיסטוריה מתמלאת."));
            flow.Controls.Add(new Label { Text = I18n.T("עזור לנו להמשיך"), AutoSize = true, ForeColor = Brand.Purple, Font = new Font("Segoe UI",13,FontStyle.Bold), Margin = new Padding(3,18,3,5) });
            label(I18n.T("עמלנו קשה כדי ליצור את CLIPTAV. כדי שנוכל להמשיך לתחזק ולשפר אותה, רכשו פריטים משתלמים מהשותפים שלנו:"));
            var partner = new LinkLabel { Text = "www.perfumeisaweapon.com", AutoSize = true, LinkColor = Brand.Purple, ActiveLinkColor = Brand.Purple, VisitedLinkColor = Brand.Purple,
                RightToLeft = RightToLeft.No, Name = "partner-link", Margin = new Padding(3,8,3,12) };
            partner.Links.Clear(); partner.Links.Add(0,partner.Text.Length,PartnerUrl);
            partner.LinkClicked += delegate {
                try { Process.Start(new ProcessStartInfo(PartnerUrl) { UseShellExecute = true }); }
                catch(Exception ex) { UiMessage.Show(dialog,I18n.T("לא ניתן לפתוח את הקישור. פתחו בדפדפן: https://www.perfumeisaweapon.com/\n") + ex.Message); }
            }; flow.Controls.Add(partner);
            var save = Button(I18n.T("שמירת הגדרות"),delegate {
                string normalized; if(!CheckShortcut(shortcut.Text,null,out normalized)) return;
                string old = state.PopupHotkey; state.PopupHotkey = normalized; ApplyHotkeys();
                if(!popupRegistered) { string problem = hotkeyProblems; state.PopupHotkey = old; ApplyHotkeys(); UiMessage.Show(dialog,problem); return; }
                try { SetStartup(startup.Checked); }
                catch(Exception ex) { state.PopupHotkey = old; ApplyHotkeys(); UiMessage.Show(dialog,I18n.T("לא ניתן לשנות הפעלה אוטומטית: ") + ex.Message); return; }
                string chosen = I18n.LanguageCodes[language.SelectedIndex]; bool restart = chosen != originalLanguage;
                state.Language = chosen; state.AutoPaste = autoPaste.Checked; state.HistoryLimit = (int)limit.Value; state.Trim();
                if(Save()) { RefreshItems(null); dialog.Close(); if(restart) { Program.RestartRequested = true; exiting = true; Close(); } }
            }); ((BrandButton)save).Primary = true;
            var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = I18n.Direction, Padding = new Padding(0,8,0,0) }; footer.Controls.Add(save);
            root.Controls.Add(flow,0,0); root.Controls.Add(footer,0,1); dialog.Controls.Add(root); return dialog;
        }
        void ShowSettings() {
            if(dialogOpen) return; dialogOpen = true;
            try { using(var dialog = BuildSettingsDialog(true)) dialog.ShowDialog(Visible ? this : null); }
            finally { dialogOpen = false; }
        }
        protected override void Dispose(bool disposing) {
            if (disposing) {
                clipboardRetry.Dispose(); pasteTimer.Dispose(); signalTimer.Dispose();
                if (IsHandleCreated) { if (listener) Native.RemoveClipboardFormatListener(Handle); Native.UnregisterHotKey(Handle, 1); foreach (int id in hotkeys.Keys) Native.UnregisterHotKey(Handle, id); }
                tray.Visible = false; tray.Dispose();
            }
            base.Dispose(disposing);
        }
    }
    static class Program {
        public static bool RestartRequested;
        [STAThread] static int Main(string[] args) {
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); Native.SetProcessDPIAware();
            if (args.Length > 0 && args[0] == "--self-test") return Tests.Run(args.Length > 1 ? args[1] : "test-results.txt");
            I18n.SetLanguage("auto");
            string sid = System.Security.Principal.WindowsIdentity.GetCurrent().User.Value;
            bool first;
            // Share the lock and open signal with the previous release to prevent two clipboard collectors.
            using (var mutex = new Mutex(true, "Local\\ClipboardMate-" + sid, out first))
            using (var signal = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\ClipboardMateOpen-" + sid)) {
                if (!first) { signal.Set(); return 0; }
                try {
                    var store = new Store(Store.ResolveHistoryPath(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)));
                    var data = store.Load(); I18n.SetLanguage(data.Language);
                    using (var form = new MainForm(store, data, signal)) {
                        form.Initialize(args.Contains("--background")); Application.Run();
                    }
                } catch (Exception ex) {
                    UiMessage.Show(I18n.T("לא ניתן לפתוח את לוח ההעתקות. הקבצים הקיימים לא יימחקו.\n") + ex.Message, "CLIPTAV", MessageBoxButtons.OK, MessageBoxIcon.Error); return 1;
                } finally { mutex.ReleaseMutex(); }
            }
            if(RestartRequested) {
                try { Process.Start(new ProcessStartInfo(Application.ExecutablePath) { UseShellExecute = true }); }
                catch(Exception ex) { UiMessage.Show(I18n.T("לא ניתן להפעיל מחדש. פתחו שוב את CLIPTAV.\n") + ex.Message,"CLIPTAV"); }
            }
            return 0;
        }
    }
}
