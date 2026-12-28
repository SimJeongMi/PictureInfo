using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace PictureInfo
{
    /// <summary>
    /// 모든 데이터는 기기 안(Application.persistentDataPath/album)에 저장된다. 앱을 지우면 사라지므로 BackupManager가 따로 백업한다.
    /// data.json 한 파일에 사람/사진/얼굴 정보를, 이미지 파일은 하위 폴더에 둔다.
    /// </summary>
    public static class DataStore
    {
        const string PhotosDir = "photos";
        const string ThumbsDir = "thumbs";
        const string FacesDir = "faces";
        const int ThumbMaxSize = 512;
        const int FaceThumbSize = 320;

        public static AppDatabase Db { get; private set; } = new AppDatabase();

        /// <summary>앨범이 바뀌어 저장될 때마다.</summary>
        public static event Action Saved;

        /// <summary>목록 파일이 없거나 깨져서 빈 앨범으로 시작했으면 true.</summary>
        public static bool NeedsRecovery { get; private set; }

        public static string Root => Path.Combine(Application.persistentDataPath, "album");
        static string DbPath => Path.Combine(Root, "data.json");

        public static string Abs(string relativePath) => Path.Combine(Root, relativePath);
        public static string NewId() => Guid.NewGuid().ToString("N").Substring(0, 16);
        public static long Now() => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        public static void Load()
        {
            Directory.CreateDirectory(Root);
            Directory.CreateDirectory(Abs(PhotosDir));
            Directory.CreateDirectory(Abs(ThumbsDir));
            Directory.CreateDirectory(Abs(FacesDir));

            Db = new AppDatabase();
            NeedsRecovery = !File.Exists(DbPath);
            if (NeedsRecovery) return;

            try
            {
                var loaded = JsonUtility.FromJson<AppDatabase>(File.ReadAllText(DbPath));
                if (loaded != null) Db = loaded;
                else NeedsRecovery = true;
                Normalize(Db);
            }
            catch (Exception e)
            {
                // 깨진 파일은 지우지 않고 옆에 보관한 뒤 새로 시작한다.
                Debug.LogException(e);
                var broken = DbPath + ".broken-" + Now();
                try { File.Copy(DbPath, broken, true); } catch { }
                Db = new AppDatabase();
                NeedsRecovery = true;
            }
        }

        public static void Normalize(AppDatabase db)
        {
            db.people ??= new List<Person>();
            db.photos ??= new List<PhotoEntry>();
            foreach (var p in db.photos) p.faces ??= new List<FaceTag>();
        }

        /// <summary>백업에서 읽은 앨범을 지금 앨범에 더한다. 이미 있는 사진/사람은 지금 것을 그대로 둔다. 더한 수를 돌려준다.</summary>
        public static (int photos, int people) Merge(AppDatabase other)
        {
            var photos = other.photos.Where(p => GetPhoto(p.id) == null).ToList();
            var people = other.people.Where(p => GetPerson(p.id) == null).ToList();
            Db.photos.AddRange(photos);
            Db.people.AddRange(people);
            NeedsRecovery = false;
            Save();
            return (photos.Count, people.Count);
        }

        public static void Save()
        {
            WriteDb();
            Saved?.Invoke();
        }

        static void WriteDb()
        {
            var json = JsonUtility.ToJson(Db, true);
            var tmp = DbPath + ".tmp";
            File.WriteAllText(tmp, json);
            if (File.Exists(DbPath))
            {
                try { File.Replace(tmp, DbPath, null); return; }
                catch { /* 일부 플랫폼은 Replace 미지원 → 아래 방식 */ }
            }
            File.Copy(tmp, DbPath, true);
            File.Delete(tmp);
        }

        // ---------- 조회 ----------

        public static Person GetPerson(string id) =>
            string.IsNullOrEmpty(id) ? null : Db.people.FirstOrDefault(p => p.id == id);

        public static PhotoEntry GetPhoto(string id) => Db.photos.FirstOrDefault(p => p.id == id);

        /// <summary>그 사람이 나온 사진들, 최근 추가순.</summary>
        public static List<PhotoEntry> PhotosOf(string personId) =>
            Db.photos.Where(ph => ph.faces.Any(f => f.personId == personId))
                     .OrderByDescending(ph => ph.addedAt).ToList();

        public static List<Person> PeopleSorted() =>
            Db.people.OrderBy(p => p.name, StringComparer.CurrentCulture).ToList();

        public static List<PhotoEntry> PhotosSorted() =>
            Db.photos.OrderByDescending(p => p.addedAt).ToList();

        // ---------- 사진 ----------

        /// <summary>읽기 가능한 텍스처를 받아 사진/썸네일 파일을 만들고 얼굴 목록과 함께 등록한다.</summary>
        public static PhotoEntry AddPhoto(Texture2D readableTexture, List<Rect> normalizedFaces)
        {
            var id = NewId();
            var entry = new PhotoEntry
            {
                id = id,
                file = Path.Combine(PhotosDir, id + ".jpg").Replace('\\', '/'),
                thumbFile = Path.Combine(ThumbsDir, id + ".jpg").Replace('\\', '/'),
                width = readableTexture.width,
                height = readableTexture.height,
                addedAt = Now(),
            };

            File.WriteAllBytes(Abs(entry.file), readableTexture.EncodeToJPG(90));

            var thumb = ImageUtil.ResizeToFit(readableTexture, ThumbMaxSize);
            File.WriteAllBytes(Abs(entry.thumbFile), thumb.EncodeToJPG(85));
            UnityEngine.Object.Destroy(thumb);

            if (normalizedFaces != null)
            {
                foreach (var r in normalizedFaces)
                    entry.faces.Add(new FaceTag { id = NewId(), x = r.x, y = r.y, w = r.width, h = r.height, score = 1f });
            }

            Db.photos.Add(entry);
            Save();
            return entry;
        }

        public static void DeletePhoto(PhotoEntry photo)
        {
            Db.photos.Remove(photo);
            TryDelete(photo.file);
            TryDelete(photo.thumbFile);
            TextureCache.Invalidate(photo.thumbFile);
            Save();
        }

        public static FaceTag AddManualFace(PhotoEntry photo, Rect normalized)
        {
            var face = new FaceTag
            {
                id = NewId(), x = normalized.x, y = normalized.y, w = normalized.width, h = normalized.height,
                score = 1f, manual = true,
            };
            photo.faces.Add(face);
            Save();
            return face;
        }

        public static void RemoveFace(PhotoEntry photo, FaceTag face)
        {
            photo.faces.Remove(face);
            Save();
        }

        // ---------- 사람 ----------

        public static Person CreatePerson(string name, string relation, string phone, string memo)
        {
            var p = new Person
            {
                id = NewId(), name = name.Trim(), relation = relation?.Trim(), phone = phone?.Trim(), memo = memo?.Trim(),
                createdAt = Now(), updatedAt = Now(),
            };
            Db.people.Add(p);
            Save();
            return p;
        }

        public static void UpdatePerson(Person p, string name, string relation, string phone, string memo)
        {
            p.name = name.Trim();
            p.relation = relation?.Trim();
            p.phone = phone?.Trim();
            p.memo = memo?.Trim();
            p.updatedAt = Now();
            Save();
        }

        /// <summary>사람을 지우면 사진 속 얼굴은 남기고 연결만 끊는다.</summary>
        public static void DeletePerson(Person p)
        {
            foreach (var ph in Db.photos)
                foreach (var f in ph.faces)
                    if (f.personId == p.id) f.personId = null;
            Db.people.Remove(p);
            if (!string.IsNullOrEmpty(p.thumbFile))
            {
                TextureCache.Invalidate(p.thumbFile);
                TryDelete(p.thumbFile);
            }
            Save();
        }

        /// <summary>얼굴을 사람과 연결한다. 그 사람의 대표 얼굴이 없으면 이 얼굴로 만든다.</summary>
        public static void LinkFace(PhotoEntry photo, FaceTag face, Person person, Texture photoTexture)
        {
            face.personId = person.id;
            if (string.IsNullOrEmpty(person.thumbFile) && photoTexture != null)
                SetPersonThumb(person, photo, face, photoTexture, save: false);
            Save();
        }

        public static void UnlinkFace(FaceTag face)
        {
            face.personId = null;
            Save();
        }

        public static void SetPersonThumb(Person person, PhotoEntry photo, FaceTag face, Texture photoTexture, bool save = true)
        {
            var crop = ImageUtil.CropFace(photoTexture, face, FaceThumbSize);
            var rel = Path.Combine(FacesDir, person.id + ".jpg").Replace('\\', '/');
            File.WriteAllBytes(Abs(rel), crop.EncodeToJPG(90));
            UnityEngine.Object.Destroy(crop);
            TextureCache.Invalidate(rel);
            person.thumbFile = rel;
            if (save) Save();
        }

        static void TryDelete(string rel)
        {
            if (string.IsNullOrEmpty(rel)) return;
            try { var path = Abs(rel); if (File.Exists(path)) File.Delete(path); }
            catch (Exception e) { Debug.LogWarning(e.Message); }
        }
    }
}
