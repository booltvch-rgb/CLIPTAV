namespace CLIPTAV {
    using System;
    using System.Drawing;
    using System.Drawing.Drawing2D;
    using System.Drawing.Imaging;
    using System.Drawing.Text;
    using System.IO;
    using System.Text;
    public static class AssetExporter {
        public static int Main(string[] args) {
            string dir = Path.GetFullPath(args[0]); Directory.CreateDirectory(dir);
            using(var bitmap = new Bitmap(1024,1024)) {
                using(var g = Graphics.FromImage(bitmap)) { g.Clear(Color.Transparent); Brand.DrawMark(g,new RectangleF(0,0,1024,1024)); }
                bitmap.Save(Path.Combine(dir,"CLIPTAV-symbol.png"),ImageFormat.Png);
            }
            foreach(bool preview in new[] {false,true}) {
                using(var bitmap = new Bitmap(820,360)) {
                    using(var g = Graphics.FromImage(bitmap)) {
                        g.Clear(preview ? Color.White : Color.Transparent); g.SmoothingMode = SmoothingMode.AntiAlias;
                        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                        Brand.DrawMark(g,new RectangleF(48,60,240,240));
                        using(var font = new Font("Segoe UI",98,FontStyle.Bold,GraphicsUnit.Pixel))
                        using(var brush = new SolidBrush(Brand.Ink)) g.DrawString("CLIPTAV",font,brush,new PointF(330,104));
                        if(preview) using(var font = new Font("Segoe UI",20,FontStyle.Regular,GraphicsUnit.Pixel))
                            using(var brush = new SolidBrush(Brand.Muted)) g.DrawString("YOUR WORDS. ALWAYS WITHIN REACH.",font,brush,new PointF(340,234));
                    }
                    bitmap.Save(Path.Combine(dir,preview ? "logo-preview.png" : "CLIPTAV-logo.png"),ImageFormat.Png);
                }
            }
            string mark = "<rect width=\"256\" height=\"256\" rx=\"58\" fill=\"#5B4CF6\"/>" +
                "<rect x=\"54\" y=\"81\" width=\"118\" height=\"139\" rx=\"18\" fill=\"#C4BFFF\"/>" +
                "<rect x=\"84\" y=\"54\" width=\"118\" height=\"148\" rx=\"18\" fill=\"white\"/>" +
                "<rect x=\"116\" y=\"44\" width=\"54\" height=\"27\" rx=\"10\" fill=\"#35D5B0\"/>" +
                "<path d=\"M115 101H171M143 101V157\" fill=\"none\" stroke=\"#5B4CF6\" stroke-width=\"13\" stroke-linecap=\"round\"/>";
            File.WriteAllText(Path.Combine(dir,"CLIPTAV-symbol.svg"),"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 256 256\" role=\"img\" aria-label=\"CLIPTAV\">"+mark+"</svg>",Encoding.UTF8);
            foreach(bool light in new[] {false,true}) {
                string svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 820 360\" role=\"img\" aria-label=\"CLIPTAV\"><g transform=\"translate(48 60) scale(.9375)\">" + mark + "</g>" +
                    "<text x=\"336\" y=\"216\" fill=\"" + (light ? "#FFFFFF" : "#19223B") + "\" font-family=\"Segoe UI,Arial,sans-serif\" font-size=\"98\" font-weight=\"700\" letter-spacing=\"1\">CLIPTAV</text></svg>";
                File.WriteAllText(Path.Combine(dir,light ? "CLIPTAV-logo-white.svg" : "CLIPTAV-logo.svg"),svg,Encoding.UTF8);
            }
            int[] sizes = new[] {16,20,24,32,40,48,64,128,256}; var frames = new byte[sizes.Length][];
            for(int i=0;i<sizes.Length;i++) {
                using(var bitmap = new Bitmap(sizes[i],sizes[i])) {
                    using(var g = Graphics.FromImage(bitmap)) { g.Clear(Color.Transparent); Brand.DrawMark(g,new RectangleF(0,0,sizes[i],sizes[i])); }
                    using(var memory = new MemoryStream()) { bitmap.Save(memory,ImageFormat.Png); frames[i] = memory.ToArray(); }
                }
            }
            using(var writer = new BinaryWriter(File.Create(Path.Combine(dir,"CLIPTAV.ico")))) {
                writer.Write((ushort)0); writer.Write((ushort)1); writer.Write((ushort)sizes.Length);
                int offset = 6 + sizes.Length * 16;
                for(int i=0;i<sizes.Length;i++) {
                    writer.Write((byte)(sizes[i]==256 ? 0 : sizes[i])); writer.Write((byte)(sizes[i]==256 ? 0 : sizes[i]));
                    writer.Write((byte)0); writer.Write((byte)0); writer.Write((ushort)1); writer.Write((ushort)32);
                    writer.Write(frames[i].Length); writer.Write(offset); offset += frames[i].Length;
                }
                foreach(var frame in frames) writer.Write(frame);
            }
            Console.WriteLine("Exported CLIPTAV brand assets to " + dir); return 0;
        }
    }
}
