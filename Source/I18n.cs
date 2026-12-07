using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace CLIPTAV {
    public static class I18n {
        public static readonly string[] LanguageCodes = { "auto", "he", "en", "ar", "ru", "fr", "es" };
        public static readonly string WindowsLanguage = CultureInfo.CurrentUICulture.Name;
        public static readonly Dictionary<string,string[]> Translations = new Dictionary<string,string[]>(StringComparer.Ordinal);
        public static readonly HashSet<string> MissingKeys = new HashSet<string>();
        public static string CurrentLanguage = "he";
        public static bool IsRtl { get { return CurrentLanguage == "he" || CurrentLanguage == "ar"; } }
        public static RightToLeft Rtl { get { return IsRtl ? RightToLeft.Yes : RightToLeft.No; } }
        public static FlowDirection Direction { get { return IsRtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight; } }
        public static string[] LanguageNames { get { return new[] { T("אוטומטי — שפת Windows"), "עברית", "English", "العربية", "Русский", "Français", "Español" }; } }
        static I18n() {
            using(var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("CLIPTAV.translations")) {
                if(stream == null) return;
                using(var reader = new StreamReader(stream,System.Text.Encoding.UTF8)) {
                    string line;
                    while((line=reader.ReadLine())!=null) {
                        if(line.Length==0 || line.StartsWith("#")) continue;
                        var columns = line.Split('|').Select(x=>x.Replace("\\n","\n")).ToArray();
                        if(columns.Length!=6) throw new InvalidDataException("Invalid translation row: " + columns[0]);
                        Translations.Add(columns[0],columns.Skip(1).ToArray());
                    }
                }
            }
        }
        public static string ResolveLanguage(string preference,string systemLanguage) {
            string code = string.IsNullOrEmpty(preference) || preference=="auto" ? systemLanguage : preference;
            code = (code ?? "en").Split('-','_')[0].ToLowerInvariant();
            return LanguageCodes.Skip(1).Contains(code) ? code : "en";
        }
        public static void SetLanguage(string preference) {
            CurrentLanguage = ResolveLanguage(preference,WindowsLanguage);
            string[] codes = { "he", "en", "ar", "ru", "fr", "es" };
            string[] cultures = { "he-IL", "en-US", "ar-EG", "ru-RU", "fr-FR", "es-ES" };
            var culture = CultureInfo.GetCultureInfo(cultures[Array.IndexOf(codes,CurrentLanguage)]);
            Thread.CurrentThread.CurrentUICulture = culture; Thread.CurrentThread.CurrentCulture = culture;
        }
        public static string T(string key) {
            string[] values;
            if(!Translations.TryGetValue(key,out values)) { MissingKeys.Add(key); return key; }
            if(CurrentLanguage=="he") return key;
            int index = Array.IndexOf(new[] { "en","ar","ru","fr","es" },CurrentLanguage);
            return values[index<0 ? 0 : index];
        }
    }
    public static class UiMessage {
        public static DialogResult Show(string text,string caption="CLIPTAV",MessageBoxButtons buttons=MessageBoxButtons.OK,MessageBoxIcon icon=MessageBoxIcon.None) {
            return Show(null,text,caption,buttons,icon);
        }
        public static DialogResult Show(IWin32Window owner,string text,string caption="CLIPTAV",MessageBoxButtons buttons=MessageBoxButtons.OK,MessageBoxIcon icon=MessageBoxIcon.None,
            MessageBoxDefaultButton defaultButton=MessageBoxDefaultButton.Button1,MessageBoxOptions options=0) {
            using(var dialog = new Form { Text=caption,Width=560,Height=290,StartPosition=owner==null ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent,
                FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false,Font=new Font("Segoe UI",10),RightToLeft=I18n.Rtl,RightToLeftLayout=I18n.IsRtl }) {
                Brand.StyleDialog(dialog);
                var body = new TextBox { Text=text,Multiline=true,ReadOnly=true,BorderStyle=BorderStyle.None,BackColor=Brand.Background,ForeColor=Brand.Ink,
                    Dock=DockStyle.Fill,ScrollBars=ScrollBars.Vertical,RightToLeft=I18n.Rtl };
                var footer = new FlowLayoutPanel { Dock=DockStyle.Bottom,Height=50,FlowDirection=I18n.Direction };
                Action<string,DialogResult> add = (label,result)=> {
                    var button = new BrandButton { Text=I18n.T(label),DialogResult=result }; footer.Controls.Add(button);
                    if(result==DialogResult.OK || result==DialogResult.Yes) dialog.AcceptButton=button;
                    if(result==DialogResult.No || result==DialogResult.Cancel) dialog.CancelButton=button;
                };
                if(buttons==MessageBoxButtons.YesNo) { add("כן",DialogResult.Yes); add("לא",DialogResult.No); }
                else add("אישור",DialogResult.OK);
                dialog.Padding=new Padding(20); dialog.Controls.Add(body); dialog.Controls.Add(footer);
                if(defaultButton==MessageBoxDefaultButton.Button2 && footer.Controls.Count>1) {
                    dialog.ActiveControl=footer.Controls[1]; dialog.AcceptButton=(IButtonControl)footer.Controls[1];
                }
                return dialog.ShowDialog(owner);
            }
        }
    }
}
