using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

namespace CLIPTAV {
    static class Tests {
        static readonly List<string> lines = new List<string>();
        static int failures;
        static bool dpapiAvailable;
        static readonly Aes testCipher = Aes.Create();
        static Store TestStore(string path) {
            if (dpapiAvailable) return new Store(path);
            return new Store(path,
                bytes => testCipher.CreateEncryptor().TransformFinalBlock(bytes,0,bytes.Length),
                bytes => testCipher.CreateDecryptor().TransformFinalBlock(bytes,0,bytes.Length));
        }
        static void Check(bool condition, string name) {
            lines.Add((condition ? "PASS " : "FAIL ") + name); if (!condition) failures++;
        }
        static void Case(string name, Action action) {
            try { action(); } catch (Exception ex) { failures++; lines.Add("FAIL " + name + ": " + ex); }
        }
        static T Field<T>(object value, string name) { return (T)value.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(value); }
        static void Invoke(object value, string name, params object[] args) { value.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(value, args); }
        public static int Run(string reportPath) {
            I18n.SetLanguage("he");
            string temp = Path.Combine(Path.GetTempPath(), "CLIPTAV-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            DateTime now = DateTime.UtcNow;
            lines.Add("CLIPTAV verification — " + now.ToString("u"));
            lines.Add("OS: " + Environment.OSVersion + "; process bits: " + (IntPtr.Size * 8));
            try {
                byte[] sample = Encoding.UTF8.GetBytes("DPAPI probe");
                byte[] protectedBytes = ProtectedData.Protect(sample,null,DataProtectionScope.CurrentUser);
                dpapiAvailable = ProtectedData.Unprotect(protectedBytes,null,DataProtectionScope.CurrentUser).SequenceEqual(sample);
                Check(dpapiAvailable,"Native DPAPI current-user encryption round-trip");
            } catch (CryptographicException ex) {
                lines.Add("LIMIT: Native DPAPI is unavailable under this restricted execution account: " + ex.Message);
                lines.Add("File persistence tests use an injected AES test cipher. The shipped app always uses DPAPI and never falls back.");
            }
            Case("exact Unicode deduplication", delegate {
                var s = new State(); var a = s.Capture("שלום 🌸\r\nEnglish\tאב", now);
                var b = s.Capture("שלום 🌸\r\nEnglish\tאב", now.AddSeconds(1));
                Check(object.ReferenceEquals(a,b) && s.Items.Count == 1 && b.Uses == 2, "Exact Unicode text deduplicates and increments frequency");
                s.Capture("Text", now); s.Capture("text", now); s.Capture("Text ", now); s.Capture("Text\n", now);
                s.Capture("é", now); s.Capture("e\u0301", now); s.Capture("   ", now);
                Check(s.Items.Count == 8, "Case, whitespace, newline and Unicode normalization remain distinct");
            });
            Case("rolling pins", delegate {
                var s = new State();
                for (int i = 0; i < 75; i++) { var item = s.Capture("pinned " + i, now.AddSeconds(i)); s.SetPinned(item, true); }
                for (int i = 0; i < 100; i++) s.Capture("history " + i, now.AddMinutes(i));
                Check(s.Items.Count(x => x.Pinned) == 75 && s.Items.Count(x => !x.Pinned) == 40, "75 pins survive rolling eviction of 100 unpinned copies");
                Check(!s.Items.Any(x => x.Text == "history 0") && s.Items.Any(x => x.Text == "history 99"), "Oldest unpinned records evicted first");
                var pin = s.Items.First(x => x.Pinned); pin.Hotkey = "Ctrl+Alt+1"; s.SetPinned(pin, false);
                Check(pin.Hotkey == "" && s.Items.Count(x => x.Pinned) == 74 && s.Items.Count(x => !x.Pinned) == 40, "Unpin removes binding and obeys history limit");
                Check(s.Ranked("pinned", true, now).Count == 74, "Pinned search spans more than one page");
            });
            Case("ranking", delegate {
                var s = new State(); var frequent = s.Capture("frequent", now);
                for(int i=0;i<50;i++) s.Touch(frequent, now);
                var rare = s.Capture("rare", now); var newest = s.Capture("newest", now);
                var ordered = s.Ranked("", false, now);
                Check(ordered[0] == newest && ordered[1] == frequent && ordered[2] == rare, "Newest first, frequency ranks remaining comparable entries");
                s.Touch(rare, now.AddSeconds(1)); Check(s.Ranked("",false,now)[0] == rare, "Reused item immediately moves to top");
                frequent.LastUsed = now.AddDays(-90); newest.Order = ++s.Sequence;
                Check(s.Ranked("",false,now).Last() == frequent, "Old frequency decays with recency");
            });
            Case("encrypted atomic persistence", delegate {
                var path = Path.Combine(temp,"history.dat"); var store = TestStore(path); var s = new State();
                var item = s.Capture("SECRET-שלום-🌸\r\n\t",now); s.SetPinned(item,true); item.Hotkey = "Ctrl+Alt+1";
                s.PopupHotkey = "Ctrl+Alt+M"; s.HistoryLimit = 120; s.Paused = true; s.AutoPaste = false; s.Language = "fr";
                store.Save(s,true); var loaded = store.Load();
                Check(loaded.Items[0].Text == item.Text && loaded.Items[0].Pinned && loaded.Items[0].Hotkey == item.Hotkey && loaded.Paused && !loaded.AutoPaste && loaded.HistoryLimit == 120 && loaded.PopupHotkey == s.PopupHotkey, "Settings, Unicode, pin and shortcut round-trip");
                Check(loaded.Language=="fr","Language preference persists with history");
                Check(!Encoding.UTF8.GetString(File.ReadAllBytes(path)).Contains("SECRET"), "Persistence encryption boundary contains no plaintext marker");
                File.WriteAllText(path,"corrupt"); var recovered = TestStore(path); Check(recovered.Load().Items.Count == 1 && recovered.Recovered, "Corrupt main history recovers backup");
                recovered.Save(loaded,true); loaded.Items.Clear(); recovered.Save(loaded,true);
                File.WriteAllText(path,"corrupt"); Check(TestStore(path).Load().Items.Count == 0, "Deletion is scrubbed from backup");
                File.WriteAllText(path+".bak","corrupt"); bool threw = false;
                try { TestStore(path).Load(); } catch { threw = true; }
                Check(threw && File.ReadAllText(path) == "corrupt", "Both corrupt files cause failure without overwriting them");
                File.Delete(path); File.Delete(path+".bak"); Check(TestStore(path).Load().Items.Count == 0, "First run creates an empty state");
            });
            Case("shortcuts", delegate {
                Check(Shortcut.Parse("alt+control+1").Name == "Ctrl+Alt+1", "Shortcut canonicalization");
                Check(Shortcut.Parse("Win+Shift+F12").Modifiers == 12, "Windows and Shift modifiers");
                foreach(string invalid in new[] { "M", "Shift+M", "Ctrl+Ctrl+M", "Ctrl+A+B", "Ctrl+NoSuchKey", "Ctrl+0x41", "Ctrl+", "Ctrl+ControlKey" }) {
                    bool rejected = false; try { Shortcut.Parse(invalid); } catch { rejected = true; } Check(rejected,"Reject invalid binding: " + invalid);
                }
                Check(Marshal.SizeOf(typeof(Native.INPUT)) == (IntPtr.Size == 8 ? 40 : 28), "SendInput structure size matches native architecture");
            });
            Case("upgrade compatibility", delegate {
                string root = Path.Combine(temp,"profile");
                string current = Path.Combine(root,"CLIPTAV","history.dat");
                string legacy = Path.Combine(root,"ClipboardMate","history.dat");
                Check(Store.ResolveHistoryPath(root)==current,"New profiles use CLIPTAV data folder");
                Directory.CreateDirectory(Path.GetDirectoryName(legacy)); File.WriteAllText(legacy,"legacy sentinel");
                Check(Store.ResolveHistoryPath(root)==legacy,"Existing release history is reused without copying or overwriting");
                Directory.CreateDirectory(Path.GetDirectoryName(current)); File.WriteAllText(current,"new sentinel");
                Check(Store.ResolveHistoryPath(root)==current && File.ReadAllText(legacy)=="legacy sentinel","Existing CLIPTAV data takes priority and legacy data stays untouched");
            });
            Case("brand assets", delegate {
                Check(typeof(MainForm).Assembly.GetManifestResourceNames().Contains("CLIPTAV.ico"),"Application icon embedded as managed resource");
                using(var icon = Brand.LoadIcon()) Check(icon.Width > 0 && icon.Height > 0,"Embedded CLIPTAV icon decodes successfully");
                using(var icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath)) Check(icon!=null,"Windows executable icon resource can be extracted");
            });
            Case("native registrations", delegate {
                using (var f = new Form()) {
                    IntPtr h = f.Handle;
                    bool added = Native.AddClipboardFormatListener(h); Check(added, "Windows clipboard listener registration");
                    if (added) Check(Native.RemoveClipboardFormatListener(h), "Clipboard listener cleanup");
                    bool bound = Native.RegisterHotKey(h,6000,0x4007,0x87);
                    try {
                        Check(bound,"Global Ctrl+Alt+Shift+F24 registration");
                        if(bound) Check(!Native.RegisterHotKey(h,6001,0x4007,0x87),"Windows rejects duplicate global shortcut");
                    } finally { Native.UnregisterHotKey(h,6000); Native.UnregisterHotKey(h,6001); }
                }
            });
            Case("Windows Forms rendering and paging", delegate {
                var s = new State { PopupHotkey = "Ctrl+Alt+Shift+F23" };
                for(int i=0;i<65;i++) { var item = s.Capture("פריט נעוץ " + i + " — Unicode 🌸\r\nשורה נוספת",now.AddSeconds(i)); s.SetPinned(item,true); }
                s.Capture("טקסט שהועתק זה עתה — מופיע ראשון",now.AddMinutes(2));
                using(var f = new MainForm(TestStore(Path.Combine(temp,"ui.dat")),s,null,true)) {
                    f.CreateControl(); var h = f.Handle;
                    Invoke(f,"RefreshItems",new object[] { null });
                    var list = Field<ListBox>(f,"list"); Check(list.Items.Count == 40,"UI shows at most 40 records on a page");
                    Check(((Clip)list.Items[0]).Text.StartsWith("טקסט"),"UI first row is most recent");
                    var pinned = Field<CheckBox>(f,"pinnedOnly"); pinned.Checked = true;
                    Check(list.Items.Count == 40,"Pinned view paginates without truncating pins");
                    typeof(MainForm).GetField("page",BindingFlags.Instance | BindingFlags.NonPublic).SetValue(f,1);
                    Invoke(f,"RefreshItems",new object[] { null }); Check(list.Items.Count == 25,"Second pinned page contains remaining 25 entries");
                    var search = Field<TextBox>(f,"search"); search.Text = "פריט נעוץ 64";
                    Check(list.Items.Count == 1 && Field<TextBox>(f,"preview").Text.Contains("שורה נוספת"),"Hebrew search across all pages and full multiline preview");
                    search.Text = "no-match"; Check(list.Items.Count == 0,"Empty search results handled");
                    search.Text = ""; pinned.Checked = false;
                    // Synthetic demonstration content; never read the user's clipboard for screenshots.
                    s.Items.Clear();
                    string[] examples = {
                        "תודה על פנייתך. קיבלנו את הבקשה ונחזור אליך בהקדם.",
                        "https://example.com/project/overview",
                        "רשימת משימות לפגישה\r\nעדכון סטטוס · תיאום משימות · סיכום החלטות",
                        "יום שלישי, 10:00 — פגישת צוות שבועית",
                        "בברכה,\r\nצוות השירות\r\nנשמח לעזור בכל שאלה.",
                        "כל מה שהעתקת. בדיוק כשצריך."
                    };
                    for(int i=0;i<examples.Length;i++) {
                        var demo = s.Capture(examples[i],now.AddMinutes(i));
                        demo.Uses = i==4 ? 24 : i==1 ? 12 : 1+i;
                        if(i==1 || i==4) s.SetPinned(demo,true);
                        if(i==4) demo.Hotkey = "Ctrl+Alt+1";
                    }
                    s.PopupHotkey = "Ctrl+M";
                    list.SelectedIndex=-1; Invoke(f,"RefreshItems",new object[] { null });
                    f.StartPosition = FormStartPosition.Manual; f.Location = new Point(-20000,-20000);
                    f.Show(); f.PerformLayout(); Application.DoEvents();
                    using(var bitmap = new Bitmap(f.Width,f.Height)) {
                        f.DrawToBitmap(bitmap,new Rectangle(Point.Empty,f.Size));
                        bitmap.Save(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(reportPath)),"app-preview.png"));
                    }
                    Check(f.RightToLeft == RightToLeft.Yes && f.RightToLeftLayout,"RTL form renders successfully to bitmap");
                    f.Size = f.MinimumSize; f.PerformLayout(); Application.DoEvents();
                    Check(list.Height >= 100 && Field<TextBox>(f,"search").Width >= 300,"Compact layout preserves history and search space");
                    using(var bitmap = new Bitmap(f.Width,f.Height)) {
                        f.DrawToBitmap(bitmap,new Rectangle(Point.Empty,f.Size));
                        bitmap.Save(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(reportPath)),"app-preview-compact.png"));
                    }
                }
            });
            Case("multilingual interface and partner settings", delegate {
                Check(I18n.ResolveLanguage("auto","he-IL")=="he" && I18n.ResolveLanguage("auto","ar-SA")=="ar" && I18n.ResolveLanguage("auto","ru-RU")=="ru","Automatic language follows Windows primary display language");
                Check(I18n.ResolveLanguage("auto","de-DE")=="en" && I18n.ResolveLanguage(null,"es-MX")=="es" && I18n.ResolveLanguage("fr","he-IL")=="fr","Unsupported Windows language falls back to English; manual preference overrides auto");
                Check(I18n.Translations.Count>=80 && I18n.Translations.Values.All(x=>x.Length==5 && x.All(v=>!string.IsNullOrWhiteSpace(v))),"Translation table covers all six languages without empty entries");
                string previews=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(reportPath)),"Previews"); Directory.CreateDirectory(previews);
                foreach(string locale in I18n.LanguageCodes.Skip(1)) {
                    I18n.SetLanguage(locale);
                    var s=new State { Language=locale };
                    var pinned=s.Capture("https://example.com/project/overview",now); s.SetPinned(pinned,true);
                    s.Capture("CLIPTAV — Unicode: שלום · مرحباً · Привет · Bonjour · Hola",now.AddSeconds(1));
                    using(var f=new MainForm(TestStore(Path.Combine(temp,"locale-"+locale+".dat")),s,null,true)) {
                        f.StartPosition=FormStartPosition.Manual; f.Location=new Point(-20000,-20000); f.Show(); Application.DoEvents();
                        Check(f.RightToLeftLayout==(locale=="he" || locale=="ar") && Field<CheckBox>(f,"pinnedOnly").Text==I18n.T("נעוצים בלבד"),"Localized main window and direction: "+locale);
                        using(var bitmap=new Bitmap(f.Width,f.Height)) { f.DrawToBitmap(bitmap,new Rectangle(Point.Empty,f.Size)); bitmap.Save(Path.Combine(previews,"CLIPTAV-"+locale+".png")); }
                        using(var settings=f.BuildSettingsDialog(false)) {
                            ((BrandDialog)settings).PreviewMode=true; settings.StartPosition=FormStartPosition.Manual; settings.Location=new Point(-22000,-22000); settings.Show(); settings.PerformLayout(); Application.DoEvents();
                            var language=(ComboBox)settings.Controls.Find("language-choice",true)[0];
                            var link=(LinkLabel)settings.Controls.Find("partner-link",true)[0];
                            Check(language.Items.Count==7 && language.SelectedIndex==Array.IndexOf(I18n.LanguageCodes,locale) && (string)link.Links[0].LinkData==MainForm.PartnerUrl,"Language selector and requested partner link: "+locale);
                            using(var bitmap=new Bitmap(settings.Width,settings.Height)) { settings.DrawToBitmap(bitmap,new Rectangle(Point.Empty,settings.Size)); bitmap.Save(Path.Combine(previews,"Settings-"+locale+".png")); }
                        }
                    }
                }
                Check(I18n.MissingKeys.Count==0,"Rendered UI has no untranslated keys: "+string.Join(", ",I18n.MissingKeys));
                I18n.SetLanguage("he");
            });
            lines.Add("RESULT: " + (failures == 0 ? "ALL EXECUTABLE CHECKS PASSED" : failures + " FAILURE(S)") + (dpapiAvailable ? "" : "; native DPAPI verification remains blocked by test account"));
            lines.Add("Limits: tests did not modify the user's clipboard, startup registry, or inject keys into other apps.");
            lines.Add("End-to-end automatic paste into third-party apps, tray interaction and sign-in startup require manual verification.");
            File.WriteAllLines(reportPath,lines,Encoding.UTF8);
            // Only the unique directory created by this test run is removed.
            Directory.Delete(temp,true); return failures == 0 ? 0 : 1;
        }
    }
}
