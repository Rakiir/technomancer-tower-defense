using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace Technomancer.Core
{
    /// <summary>Abstract key/value text storage so persistence logic is testable without a device.</summary>
    public interface ISaveStorage
    {
        bool Exists(string name);
        string Read(string name);
        /// <summary>Writes atomically: readers see either the old or the new content.</summary>
        void Write(string name, string content);
        void Delete(string name);
        void Copy(string from, string to);
    }

    /// <summary>File-system storage (Application.persistentDataPath on device).</summary>
    public sealed class FileSaveStorage : ISaveStorage
    {
        private readonly string _directory;

        public FileSaveStorage(string directory)
        {
            _directory = directory;
            Directory.CreateDirectory(directory);
        }

        private string PathOf(string name) => Path.Combine(_directory, name);

        public bool Exists(string name) => File.Exists(PathOf(name));
        public string Read(string name) => File.ReadAllText(PathOf(name), Encoding.UTF8);

        public void Write(string name, string content)
        {
            string target = PathOf(name);
            string temp = target + ".tmp";
            File.WriteAllText(temp, content, Encoding.UTF8);
            if (File.Exists(target)) File.Delete(target);
            File.Move(temp, target);
        }

        public void Delete(string name)
        {
            string p = PathOf(name);
            if (File.Exists(p)) File.Delete(p);
        }

        public void Copy(string from, string to) => File.Copy(PathOf(from), PathOf(to), true);
    }

    public enum SaveLoadStatus
    {
        Loaded = 0,
        NoSaveFound = 1,
        RecoveredFromBackup = 2,
        CorruptedReset = 3,
    }

    /// <summary>
    /// Local persistence with integrity checking. File layout:
    ///   line 1: "TTDSAVE &lt;version&gt; &lt;fnv1a-hex&gt; &lt;payload-length&gt;"
    ///   rest  : JSON payload
    /// A copy of the previous good save is kept as a backup. Corrupted files are preserved
    /// with a ".corrupt" suffix and never crash the game.
    /// </summary>
    public sealed class SaveManager
    {
        public const string MainFile = "technomancer_save.dat";
        public const string BackupFile = "technomancer_save.bak";
        public const string CorruptFile = "technomancer_save.corrupt";
        private const string Magic = "TTDSAVE";

        private readonly ISaveStorage _storage;

        public SaveData Data { get; private set; } = SaveData.CreateDefault();
        public SaveLoadStatus LastLoadStatus { get; private set; } = SaveLoadStatus.NoSaveFound;
        public string LastError { get; private set; }

        public SaveManager(ISaveStorage storage)
        {
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
        }

        public SaveLoadStatus Load()
        {
            LastError = null;
            if (!_storage.Exists(MainFile) && !_storage.Exists(BackupFile))
            {
                Data = SaveData.CreateDefault();
                return LastLoadStatus = SaveLoadStatus.NoSaveFound;
            }
            if (TryLoadFile(MainFile, out var data, out string err))
            {
                Data = data;
                return LastLoadStatus = SaveLoadStatus.Loaded;
            }
            LastError = err;
            PreserveCorrupt();
            if (TryLoadFile(BackupFile, out data, out err))
            {
                Data = data;
                SafeSave();
                return LastLoadStatus = SaveLoadStatus.RecoveredFromBackup;
            }
            Data = SaveData.CreateDefault();
            return LastLoadStatus = SaveLoadStatus.CorruptedReset;
        }

        private void PreserveCorrupt()
        {
            try
            {
                if (_storage.Exists(MainFile)) _storage.Copy(MainFile, CorruptFile);
            }
            catch (Exception) { /* best effort */ }
        }

        private bool TryLoadFile(string name, out SaveData data, out string error)
        {
            data = null;
            error = null;
            try
            {
                if (!_storage.Exists(name)) { error = name + " missing"; return false; }
                string text = _storage.Read(name);
                data = Decode(text);
                return true;
            }
            catch (Exception e)
            {
                error = name + ": " + e.Message;
                return false;
            }
        }

        public static string Encode(SaveData data)
        {
            string payload = SaveSerializer.ToJson(data);
            return Magic + " " + SaveData.CurrentVersion.ToString(CultureInfo.InvariantCulture) + " " +
                   Fnv1a(payload).ToString("x8") + " " + payload.Length.ToString(CultureInfo.InvariantCulture) + "\n" + payload;
        }

        public static SaveData Decode(string text)
        {
            if (string.IsNullOrEmpty(text)) throw new FormatException("Empty save");
            int nl = text.IndexOf('\n');
            if (nl < 0) throw new FormatException("Missing header");
            string[] header = text.Substring(0, nl).Trim().Split(' ');
            if (header.Length != 4 || header[0] != Magic) throw new FormatException("Bad header");
            string payload = text.Substring(nl + 1);
            if (!int.TryParse(header[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int len) || len != payload.Length)
                throw new FormatException("Length mismatch (truncated save)");
            if (!uint.TryParse(header[2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint sum) || sum != Fnv1a(payload))
                throw new FormatException("Checksum mismatch");
            return SaveSerializer.FromJson(payload);
        }

        public static uint Fnv1a(string s)
        {
            uint hash = 2166136261;
            for (int i = 0; i < s.Length; i++)
            {
                hash ^= s[i];
                hash = unchecked(hash * 16777619);
            }
            return hash;
        }

        /// <summary>Saves; returns false (never throws) on I/O failure.</summary>
        public bool SafeSave()
        {
            try
            {
                string encoded = Encode(Data);
                if (_storage.Exists(MainFile) && TryLoadFile(MainFile, out _, out _))
                    _storage.Copy(MainFile, BackupFile);
                _storage.Write(MainFile, encoded);
                return true;
            }
            catch (Exception e)
            {
                LastError = e.Message;
                return false;
            }
        }

        /// <summary>Clears high scores and statistics but keeps settings.</summary>
        public void ResetRecordsAndStatistics()
        {
            var settings = Data.settings;
            Data = SaveData.CreateDefault();
            Data.settings = settings;
            SafeSave();
            try { _storage.Delete(BackupFile); } catch (Exception) { }
        }
    }
}
