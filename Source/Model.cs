using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;

namespace CLIPTAV {
    [DataContract] public sealed class Clip {
        [DataMember] public string Id = Guid.NewGuid().ToString("N");
        [DataMember] public string Text;
        [DataMember] public bool Pinned;
        [DataMember] public string Hotkey = "";
        [DataMember] public DateTime LastUsed;
        [DataMember] public long Uses;
        [DataMember] public long Order;
    }
    [DataContract] public sealed class State {
        [DataMember] public List<Clip> Items = new List<Clip>();
        [DataMember] public string PopupHotkey = "Ctrl+M";
        [DataMember] public int HistoryLimit = 40;
        [DataMember] public bool AutoPaste = true;
        [DataMember] public bool Paused;
        [DataMember] public string Language = "auto";
        [DataMember] public long Sequence;
        public Clip Capture(string text, DateTime now) {
            if (text == null) throw new ArgumentNullException("text");
            Clip item = Items.FirstOrDefault(x => string.Equals(x.Text, text, StringComparison.Ordinal));
            if (item == null) { item = new Clip { Text = text }; Items.Add(item); }
            Touch(item, now); Trim(); return item;
        }
        public void Touch(Clip item, DateTime now) {
            item.Uses = Math.Min(long.MaxValue - 1, item.Uses) + 1;
            item.LastUsed = now; item.Order = ++Sequence;
        }
        public void SetPinned(Clip item, bool pinned) {
            item.Pinned = pinned; if (!pinned) item.Hotkey = ""; Trim();
        }
        public void Trim() {
            var remove = Items.Where(x => !x.Pinned).OrderByDescending(x => x.Order)
                .Skip(HistoryLimit).ToList();
            foreach (var item in remove) Items.Remove(item);
        }
        public List<Clip> Ranked(string query, bool pinnedOnly, DateTime now) {
            // Latest activity always wins. Remaining entries balance frequency and a 24-hour half-life.
            long newest = Items.Count == 0 ? -1 : Items.Max(x => x.Order);
            return Items.Where(x => (!pinnedOnly || x.Pinned) &&
                (string.IsNullOrEmpty(query) || x.Text.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0))
                .OrderByDescending(x => x.Order == newest)
                .ThenByDescending(x => Score(x, now)).ThenByDescending(x => x.Order).ToList();
        }
        public static double Score(Clip item, DateTime now) {
            return (1 + Math.Log(1 + Math.Max(0, item.Uses), 2)) *
                Math.Pow(0.5, Math.Max(0, (now - item.LastUsed).TotalHours) / 24);
        }
    }
    public sealed class Store {
        public static string ResolveHistoryPath(string localRoot) {
            string current = System.IO.Path.Combine(localRoot,"CLIPTAV","history.dat");
            string legacy = System.IO.Path.Combine(localRoot,"ClipboardMate","history.dat");
            if (File.Exists(current) || File.Exists(current+".bak")) return current;
            return File.Exists(legacy) || File.Exists(legacy+".bak") ? legacy : current;
        }
        public readonly string Path;
        public bool Recovered;
        readonly Func<byte[], byte[]> protect, unprotect;
        public Store(string path) : this(path,
            bytes => ProtectedData.Protect(bytes, null, DataProtectionScope.CurrentUser),
            bytes => ProtectedData.Unprotect(bytes, null, DataProtectionScope.CurrentUser)) { }
        // Internal injection isolates file/serialization tests when the test account has no usable DPAPI profile.
        internal Store(string path, Func<byte[],byte[]> encode, Func<byte[],byte[]> decode) {
            Path = path; protect = encode; unprotect = decode;
        }
        public State Load() {
            if (!File.Exists(Path)) {
                if (File.Exists(Path + ".bak")) { Recovered = true; return Read(Path + ".bak"); }
                return new State();
            }
            try { return Read(Path); }
            catch {
                if (!File.Exists(Path + ".bak")) throw;
                Recovered = true; return Read(Path + ".bak");
            }
        }
        State Read(string path) {
            byte[] bytes = unprotect(File.ReadAllBytes(path));
            using (var ms = new MemoryStream(bytes)) {
                State state = (State)new DataContractJsonSerializer(typeof(State)).ReadObject(ms);
                if (state == null || state.Items == null || state.HistoryLimit < 1 || state.HistoryLimit > 2000 ||
                    state.Items.Any(x => x == null || x.Text == null || string.IsNullOrEmpty(x.Id)) ||
                    state.Items.Select(x => x.Id).Distinct().Count() != state.Items.Count ||
                    state.Items.Select(x => x.Text).Distinct(StringComparer.Ordinal).Count() != state.Items.Count)
                    throw new InvalidDataException(I18n.T("קובץ ההיסטוריה אינו תקין."));
                state.Sequence = Math.Max(state.Sequence, state.Items.Count == 0 ? 0 : state.Items.Max(x => x.Order));
                return state;
            }
        }
        public void Save(State state, bool scrubBackup) {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));
            byte[] encrypted;
            using (var ms = new MemoryStream()) {
                new DataContractJsonSerializer(typeof(State)).WriteObject(ms, state);
                encrypted = protect(ms.ToArray());
            }
            string temp = Path + ".tmp";
            using (var file = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None)) {
                file.Write(encrypted, 0, encrypted.Length); file.Flush(true);
            }
            if (File.Exists(Path)) File.Replace(temp, Path, Path + ".bak");
            else File.Move(temp, Path);
            // Backup is also the current state: deletion must not survive in an older backup.
            if (scrubBackup || !File.Exists(Path + ".bak")) File.Copy(Path, Path + ".bak", true);
        }
    }
}
