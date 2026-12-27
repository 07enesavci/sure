using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace Common
{
    /// <summary>Tek bir JSON dosyası. Yazma yarıda kalsa bile eski kayıt bozulmaz.</summary>
    public sealed class SettingsStore<T> where T : class, new()
    {
        private readonly string _path;
        private bool _unseen; // açılışta dosya vardı ama okunamadı

        public SettingsStore(string folder, string fileName)
        {
            _path = Path.Combine(folder, fileName);
        }

        public string FilePath => _path;
        private string BackupPath => _path + ".yedek";

        public T Load()
        {
            var main = TryRead(_path, out var locked);
            // Virüs tarayıcısı veya yedekleme programı dosyayı kısa süre kilitleyebilir.
            for (var i = 0; locked && i < 10; i++)
            {
                Thread.Sleep(100);
                main = TryRead(_path, out locked);
            }
            if (main != null) return main;

            _unseen = locked;
            var backup = TryRead(BackupPath, out _);
            if (!locked && File.Exists(_path))
            {
                // Okunamayan dosyayı silme: içinden elle kurtarılabilecek veri olabilir.
                try { File.Copy(_path, _path + ".bozuk", true); }
                catch (Exception e) when (IsFileProblem(e)) { }
            }
            return backup ?? new T();
        }

        public bool Save(T value)
        {
            var temp = _path + ".yeni";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
                var bytes = new UTF8Encoding(false).GetBytes(Serializer().Serialize(value));
                using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                if (_unseen && File.Exists(_path))
                {
                    // Görmediğimiz kaydın üstüne yazmadan önce onu kenara koy.
                    File.Copy(_path, _path + "." + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".eski", true);
                }
                _unseen = false;
                if (File.Exists(_path))
                {
                    // Bozuk ana dosya sağlam yedeğin üstüne geçmesin.
                    var keepBackup = TryRead(_path, out _) == null;
                    File.Replace(temp, _path, keepBackup ? null : BackupPath, true);
                }
                else File.Move(temp, _path);
                return true;
            }
            catch (Exception e) when (IsFileProblem(e))
            {
                return false;
            }
        }

        /// <param name="locked">Dosya var ama şu an okunamıyor.</param>
        private static T? TryRead(string path, out bool locked)
        {
            locked = false;
            string text;
            try
            {
                if (!File.Exists(path)) return null;
                text = File.ReadAllText(path, Encoding.UTF8);
            }
            catch (Exception e) when (IsFileProblem(e)) { locked = true; return null; }

            // Çözücü bozuk içerikte türü belirsiz hatalar atar (düz Exception dahil).
            try { return Serializer().Deserialize<T>(text); }
            catch (Exception) { return null; }
        }

        private static bool IsFileProblem(Exception e) => e is IOException || e is UnauthorizedAccessException;

        private static JavaScriptSerializer Serializer() => new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
    }
}
