using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace PictureInfo
{
    /// <summary>
    /// 앨범을 백업 폴더에 똑같이 맞추거나(Save), 백업을 읽어 온다(Read). 화면과 무관하며 작업 스레드에서 돈다.
    /// 폴더 모양: data-(시각).json + photos/ thumbs/ faces/.
    /// data 파일은 덮어쓰지 않고 새로 쓴 뒤 옛것을 지우므로, 도중에 앱이 꺼져도 온전한 백업이 하나는 남는다.
    /// </summary>
    public static class BackupSync
    {
        public const string FolderName = "기억앨범 백업";
        const string DataPrefix = "data-";
        static readonly string[] ImageDirs = { "photos", "thumbs", "faces" };

        /// <param name="files">앨범이 쓰는 이미지의 상대 경로 (photos/abc.jpg)</param>
        /// <param name="lastBackupUtc">지난번 성공한 백업의 시작 시각. 그 뒤에 바뀐 이미지는 다시 복사한다.</param>
        public static void Save(IBackupFolder folder, string albumRoot, string json, IEnumerable<string> files, DateTime lastBackupUtc)
        {
            var top = folder.List("");
            var wanted = files.Where(IsSafe).Distinct().ToLookup(f => f.Split('/')[0], f => f.Split('/')[1]);
            var tmp = Path.Combine(albumRoot, "backup.tmp");

            try
            {
                if (!top.ContainsKey(".nomedia")) // 갤러리에 같은 사진이 두 번 보이지 않게
                {
                    File.WriteAllText(tmp, "");
                    folder.Write("", ".nomedia", tmp);
                }

                var stale = new List<(string dir, string name)>();
                foreach (var dir in ImageDirs)
                {
                    var existing = folder.List(dir);
                    foreach (var name in wanted[dir])
                    {
                        var info = new FileInfo(Path.Combine(albumRoot, dir, name));
                        if (!info.Exists) continue;
                        if (existing.TryGetValue(name, out var size) && size == info.Length && info.LastWriteTimeUtc < lastBackupUtc) continue;
                        folder.Write(dir, name, info.FullName);
                    }
                    var keep = new HashSet<string>(wanted[dir]);
                    stale.AddRange(existing.Keys.Where(n => n.EndsWith(".jpg") && !keep.Contains(n)).Select(n => (dir, n)));
                }

                long last = DataFiles(top).Select(Stamp).DefaultIfEmpty(0).Max();
                long stamp = Math.Max(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), last + 1); // 시계가 뒤로 가도 늘 가장 새것
                File.WriteAllText(tmp, json);
                folder.Write("", $"{DataPrefix}{stamp}.json", tmp);

                // 새 목록이 안전하게 저장된 다음에만 옛것을 지운다.
                foreach (var name in DataFiles(top)) folder.Delete("", name);
                foreach (var (dir, name) in stale) folder.Delete(dir, name);
            }
            finally { File.Delete(tmp); }
        }

        /// <summary>
        /// 백업의 목록을 돌려주고, 기기에 없는 이미지를 앨범 폴더로 복사한다. 백업이 없으면 null.
        /// 읽기에 실패하면 예외 (이때 앨범 목록은 아직 바뀌지 않은 상태).
        /// </summary>
        public static AppDatabase Read(IBackupFolder folder, string albumRoot, Action<float> onProgress)
        {
            if (!folder.Exists) return null;
            var names = DataFiles(folder.List("")).OrderByDescending(Stamp).ToList();
            if (names.Count == 0) return null;

            AppDatabase db = null;
            var tmp = Path.Combine(albumRoot, "restore.tmp");
            try
            {
                foreach (var name in names)
                {
                    folder.Read("", name, tmp);
                    try { db = JsonUtility.FromJson<AppDatabase>(File.ReadAllText(tmp)); }
                    catch (ArgumentException) { } // 쓰다 만 파일 → 그 전 것을 본다
                    if (db != null) break;
                }
                if (db == null) throw new IOException("백업 목록이 깨져 있음");
                DataStore.Normalize(db);

                var existing = ImageDirs.ToDictionary(d => d, folder.List);
                bool InBackup(string rel) => IsSafe(rel) && existing[rel.Split('/')[0]].ContainsKey(rel.Split('/')[1]);

                // 사진 파일이 없는 항목은 열 수 없으므로 뺀다.
                db.photos.RemoveAll(p => !InBackup(p.file) && !(IsSafe(p.file) && File.Exists(Path.Combine(albumRoot, p.file))));
                foreach (var p in db.people)
                    if (!IsSafe(p.thumbFile)) p.thumbFile = null;

                var files = FilesOf(db).Where(InBackup).ToList();
                for (int i = 0; i < files.Count; i++)
                {
                    var target = Path.Combine(albumRoot, files[i]);
                    if (!File.Exists(target))
                    {
                        var parts = files[i].Split('/');
                        folder.Read(parts[0], parts[1], tmp);
                        File.Move(tmp, target);
                    }
                    onProgress?.Invoke((i + 1f) / files.Count);
                }
                return db;
            }
            finally { File.Delete(tmp); }
        }

        public static List<string> FilesOf(AppDatabase db) =>
            db.photos.SelectMany(p => new[] { p.file, p.thumbFile }).Concat(db.people.Select(p => p.thumbFile))
                .Where(f => !string.IsNullOrEmpty(f)).Distinct().ToList();

        /// <summary>"photos/이름.jpg" 꼴만 허용 (폴더 밖을 가리키는 경로 막기).</summary>
        static bool IsSafe(string rel)
        {
            if (string.IsNullOrEmpty(rel)) return false;
            var parts = rel.Split('/');
            return parts.Length == 2 && ImageDirs.Contains(parts[0]) && parts[1].EndsWith(".jpg") && Path.GetFileName(parts[1]) == parts[1];
        }

        static IEnumerable<string> DataFiles(Dictionary<string, long> top) =>
            top.Keys.Where(n => n.StartsWith(DataPrefix) && n.EndsWith(".json") && Stamp(n) > 0);

        static long Stamp(string name) =>
            long.TryParse(name.Substring(DataPrefix.Length, name.Length - DataPrefix.Length - ".json".Length),
                NumberStyles.None, CultureInfo.InvariantCulture, out var v) ? v : 0;
    }
}
