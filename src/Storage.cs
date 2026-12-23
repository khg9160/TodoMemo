using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace TodoMemo
{
    public class Settings
    {
        public string Color { get; set; }
        public int Transparency { get; set; }
        public bool Topmost { get; set; }
        /// 왼쪽 위 위치는 실제 픽셀, 크기는 배율과 무관한 단위(DIP).
        public bool HasBounds { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public double W { get; set; }
        public double H { get; set; }
        public Settings() { Color = "yellow"; W = 320; H = 510; }
    }

    /// 저장은 항상 임시 파일에 먼저 쓴 뒤 바꿔치기한다. 도중에 꺼져도 이전 파일이 온전히 남는다.
    public class Storage
    {
        public readonly string Dir;
        public string Notice;   // 불러오기 중 사용자에게 알려야 할 일
        readonly string dataPath, settingsPath, backupDir;

        public Storage(string dir)
        {
            Dir = dir;
            dataPath = Path.Combine(dir, "data.json");
            settingsPath = Path.Combine(dir, "settings.json");
            backupDir = Path.Combine(dir, "backups");
            Directory.CreateDirectory(dir);
        }

        public static string DefaultDir()
        {
            var o = Environment.GetEnvironmentVariable("TODOMEMO_DIR");
            return string.IsNullOrEmpty(o)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TodoMemo") : o;
        }

        static JavaScriptSerializer Json() { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }; }

        static T Read<T>(string path) where T : class
        {
            var v = Json().Deserialize<T>(File.ReadAllText(path, Encoding.UTF8));
            if (v == null) throw new InvalidDataException("비어 있는 파일");
            return v;
        }

        static void WriteAtomic(string path, object value)
        {
            var bytes = new UTF8Encoding(false).GetBytes(Json().Serialize(value));
            var tmp = path + ".tmp";
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    using (var f = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        f.Write(bytes, 0, bytes.Length);
                        f.Flush(true);
                    }
                    if (File.Exists(path)) File.Replace(tmp, path, path + ".prev", true);
                    else File.Move(tmp, path);
                    return;
                }
                catch (Exception ex)
                {
                    // 백신이나 동기화 프로그램이 잠깐 잡고 있을 수 있다.
                    if (!(ex is IOException || ex is UnauthorizedAccessException) || attempt >= 5) throw;
                    Thread.Sleep(30);
                }
            }
        }

        IEnumerable<string> Backups()
        {
            return Directory.Exists(backupDir)
                ? Directory.GetFiles(backupDir, "data-*.json").OrderByDescending(p => p, StringComparer.Ordinal)
                : Enumerable.Empty<string>();
        }

        public AppData LoadData()
        {
            var candidates = new List<string> { dataPath, dataPath + ".prev" };
            candidates.AddRange(Backups());
            bool sawBroken = false;
            foreach (var p in candidates)
            {
                if (!File.Exists(p)) continue;
                try
                {
                    var d = Read<AppData>(p);
                    d.Normalize();
                    if (sawBroken) Notice = "저장 파일이 손상되어 가장 최근 사본에서 복구했어요.";
                    return d;
                }
                catch (IOException) when (!(sawBroken)) { throw; }   // 읽기 자체가 막힌 것은 손상이 아니다
                catch (Exception)
                {
                    sawBroken = true;
                    if (p == dataPath)
                        File.Copy(p, Path.Combine(Dir, "data.broken-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".json"), true);
                }
            }
            if (sawBroken) Notice = "저장 파일을 읽을 수 없어 빈 목록으로 시작했어요. 원본은 data.broken 파일로 남겨 두었어요.";
            return new AppData();
        }

        public void SaveData(AppData d) { WriteAtomic(dataPath, d); }

        public Settings LoadSettings()
        {
            foreach (var p in new[] { settingsPath, settingsPath + ".prev" })
                try { if (File.Exists(p)) return Read<Settings>(p); } catch (Exception) { }
            return new Settings();
        }

        public void SaveSettings(Settings s) { WriteAtomic(settingsPath, s); }

        /// 하루 한 번 백업하고 최근 7개만 남긴다.
        public void BackupDaily()
        {
            if (!File.Exists(dataPath)) return;
            Directory.CreateDirectory(backupDir);
            var target = Path.Combine(backupDir, "data-" + Dates.Key(Clock.Today) + ".json");
            if (File.Exists(target)) return;
            File.Copy(dataPath, target + ".tmp", true);
            File.Move(target + ".tmp", target);
            foreach (var old in Backups().Skip(7).ToList()) File.Delete(old);
        }
    }
}
