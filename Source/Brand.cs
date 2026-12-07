using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace CLIPTAV {
    public sealed class BrandDialog : Form {
        internal bool PreviewMode = false;
        protected override bool ShowWithoutActivation { get { return PreviewMode; } }
    }
    public static class Brand {
        public static readonly Color Ink = Color.FromArgb(25, 34, 59);
        public static readonly Color Muted = Color.FromArgb(104, 115, 139);
        public static readonly Color Purple = Color.FromArgb(91, 76, 246);
        public static readonly Color Mint = Color.FromArgb(53, 213, 176);
        public static readonly Color Background = Color.FromArgb(244, 246, 251);
        public static readonly Color Border = Color.FromArgb(224, 229, 240);
        public static GraphicsPath Round(RectangleF r, float radius) {
            float d = radius * 2; var p = new GraphicsPath();
            p.AddArc(r.X,r.Y,d,d,180,90); p.AddArc(r.Right-d,r.Y,d,d,270,90);
            p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90); p.AddArc(r.X,r.Bottom-d,d,d,90,90); p.CloseFigure(); return p;
        }
        static void Fill(Graphics g, Color color, RectangleF bounds, float radius) {
            using(var path = Round(bounds,radius)) using(var brush = new SolidBrush(color)) g.FillPath(brush,path);
        }
        public static void DrawMark(Graphics g, RectangleF bounds) {
            var state = g.Save(); g.TranslateTransform(bounds.X,bounds.Y); g.ScaleTransform(bounds.Width/256f,bounds.Height/256f);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Fill(g,Purple,new RectangleF(0,0,256,256),58);
            Fill(g,Color.FromArgb(196,191,255),new RectangleF(54,81,118,139),18);
            Fill(g,Color.White,new RectangleF(84,54,118,148),18);
            Fill(g,Mint,new RectangleF(116,44,54,27),10);
            using(var pen = new Pen(Purple,13)) {
                pen.StartCap = pen.EndCap = LineCap.Round;
                g.DrawLine(pen,115,101,171,101); g.DrawLine(pen,143,101,143,157);
            }
            g.Restore(state);
        }
        public static Icon LoadIcon() {
            using(var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("CLIPTAV.ico"))
                return stream == null ? (Icon)SystemIcons.Application.Clone() : new Icon(stream);
        }
        public static void StyleDialog(Form form) {
            form.BackColor = Background; form.ForeColor = Ink;
            form.Text = "CLIPTAV • " + form.Text;
            using(var icon = LoadIcon()) form.Icon = (Icon)icon.Clone();
        }
    }
    public sealed class Surface : Panel {
        public Color FillColor = Color.White;
        public Surface() { DoubleBuffered = true; Padding = new Padding(14,10,14,10); }
        protected override void OnPaintBackground(PaintEventArgs e) {
            e.Graphics.Clear(Parent == null ? Brand.Background : Parent.BackColor);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using(var path = Brand.Round(new RectangleF(0,0,Width-1,Height-1),12)) {
                using(var brush = new SolidBrush(FillColor)) e.Graphics.FillPath(brush,path);
                using(var pen = new Pen(Brand.Border)) e.Graphics.DrawPath(pen,path);
            }
        }
    }
    public sealed class BrandButton : Button {
        public bool Primary;
        bool hover;
        public BrandButton() {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw,true);
            AutoSize = true; Padding = new Padding(15,6,15,6); Margin = new Padding(4,4,4,4); Cursor = Cursors.Hand;
            FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0; UseVisualStyleBackColor = false;
        }
        public override Size GetPreferredSize(Size proposedSize) {
            var text = TextRenderer.MeasureText(Text,Font); return new Size(Math.Max(76,text.Width+30),Math.Max(36,text.Height+14));
        }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnPaint(PaintEventArgs e) {
            var g = e.Graphics; g.Clear(Parent == null ? Brand.Background : Parent.BackColor); g.SmoothingMode = SmoothingMode.AntiAlias;
            Color fill = Primary ? (hover ? Color.FromArgb(73,60,216) : Brand.Purple) : (hover ? Color.FromArgb(235,237,249) : Color.White);
            using(var path = Brand.Round(new RectangleF(0,0,Width-1,Height-1),9)) {
                using(var brush = new SolidBrush(fill)) g.FillPath(brush,path);
                if (!Primary) using(var pen = new Pen(Brand.Border)) g.DrawPath(pen,path);
            }
            TextRenderer.DrawText(g,Text,Font,ClientRectangle,Enabled ? (Primary ? Color.White : Brand.Ink) : Brand.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            if(Focused) ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-5,-5),Primary ? Color.White : Brand.Purple,fill);
        }
    }
    public sealed class BrandHeader : Control {
        public BrandHeader() { DoubleBuffered = true; Dock = DockStyle.Fill; }
        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e); var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            Brand.DrawMark(g,new RectangleF(I18n.IsRtl ? Width-76 : 12,8,64,64));
            var titleBounds = new Rectangle(I18n.IsRtl ? 0 : 94,5,Width-94,46);
            var taglineBounds = new Rectangle(I18n.IsRtl ? 0 : 94,51,Width-94,26);
            var align = I18n.IsRtl ? TextFormatFlags.Right | TextFormatFlags.RightToLeft : TextFormatFlags.Left;
            using(var font = new Font("Segoe UI",25,FontStyle.Bold))
                TextRenderer.DrawText(g,"CLIPTAV",font,titleBounds,Brand.Ink,
                    (I18n.IsRtl ? TextFormatFlags.Right : TextFormatFlags.Left) | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            using(var font = new Font("Segoe UI",10))
                TextRenderer.DrawText(g,I18n.T("כל מה שהעתקת. בדיוק כשצריך."),font,taglineBounds,Brand.Muted,
                    align | TextFormatFlags.SingleLine);
        }
    }
}
