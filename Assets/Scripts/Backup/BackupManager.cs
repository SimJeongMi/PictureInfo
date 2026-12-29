using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Threading;
using UnityEngine;

namespace PictureInfo
{
    public enum BackupState
    {
        Off,         // 아직 폴더를 고르지 않음
        On,
        NeedsFolder, // 폴더 권한이 없어짐 → 다시 골라야 함
        Failed,      // 마지막 백업 실패 (다음에 자동으로 다시 시도)
    }

    /// <summary>
    /// 자동 백업. 한 번 폴더를 고르면 앨범이 바뀔 때마다 뒤에서 그 폴더에 저장한다.
    /// 고른 폴더에 이미 백업이 있으면 먼저 앨범에 합친 다음 백업하므로, 새로 설치한 빈 앨범이 백업을 지우는 일은 없다.
    /// </summary>
    public class BackupManager : MonoBehaviour
    {
        const string FolderKey = "backup.folder", DirtyKey = "backup.dirty", LastKey = "backup.last", RelinkKey = "backup.relink";
        const float SaveDelay = 2f; // 연달아 바꿀 때 한 번에 모아서

        public static BackupManager Instance { get; private set; }
        public static bool IsSupported => Application.isEditor
            || Application.platform == RuntimePlatform.Android || Application.platform == RuntimePlatform.IPhonePlayer;

        public BackupState State { get; private set; }
        public bool Working => m_Running;
        /// <summary>마지막으로 성공한 백업 시각. 없으면 null.</summary>
        public DateTime? LastBackup => ReadLast() is var t && t > DateTime.MinValue ? t.ToLocalTime() : (DateTime?)null;
        public event Action Changed;

        string Folder => PlayerPrefs.GetString(FolderKey, "");
        bool m_Running;
        bool m_Dirty;
        float m_SaveAt;
        Action<string> m_OnPicked;

        void Awake()
        {
            Instance = this;
            DataStore.Saved += MarkDirty;
        }

        void OnDestroy()
        {
            DataStore.Saved -= MarkDirty;
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            if (!IsSupported || Folder == "") return;
#if UNITY_IOS && !UNITY_EDITOR
            PlayerPrefs.SetString(FolderKey, IosBackupFolder.Renew(Folder));
#endif
            if (!HasAccess(Folder)) { SetState(BackupState.NeedsFolder); return; }
            SetState(BackupState.On);
            // 앨범 목록이 없거나 깨졌으면 빈 앨범을 백업하지 말고 백업에서 되살린다.
            // 되살리기에 실패한 채 앱이 다시 켜져도 이어서 하도록 표시를 남긴다.
            if (DataStore.NeedsRecovery) PlayerPrefs.SetInt(RelinkKey, 1);
            if (PlayerPrefs.GetInt(RelinkKey, 0) == 1) StartCoroutine(LinkRoutine(Folder, false));
            else if (PlayerPrefs.GetInt(DirtyKey, 0) == 1) MarkDirty();
        }

        void Update()
        {
            if (m_Dirty && !m_Running && Time.unscaledTime >= m_SaveAt) BeginSave();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused && m_Dirty && !m_Running) BeginSave(); // 앱을 나갈 때는 기다리지 않고 바로
        }

        void MarkDirty()
        {
            if (Folder == "") return;
            PlayerPrefs.SetInt(DirtyKey, 1); // 백업 전에 앱이 꺼져도 다음에 켤 때 이어서
            m_Dirty = State == BackupState.On || State == BackupState.Failed;
            m_SaveAt = Time.unscaledTime + SaveDelay;
        }

        public void BackupNow()
        {
            MarkDirty();
            m_SaveAt = 0;
        }

        /// <summary>자동 백업만 멈춘다. 이미 저장된 백업은 폴더에 남는다.</summary>
        public void TurnOff()
        {
            PlayerPrefs.DeleteKey(FolderKey);
            PlayerPrefs.DeleteKey(DirtyKey);
            PlayerPrefs.DeleteKey(LastKey);
            PlayerPrefs.DeleteKey(RelinkKey);
            PlayerPrefs.Save();
            m_Dirty = false;
            SetState(BackupState.Off);
        }

        void BeginSave()
        {
            m_Dirty = false;
            var folder = Folder;
            var root = DataStore.Root;
            var json = JsonUtility.ToJson(DataStore.Db, true);
            var files = BackupSync.FilesOf(DataStore.Db);
            var last = ReadLast();
            var started = DateTime.UtcNow;
            StartCoroutine(Run(() =>
            {
                using var f = Open(folder, create: true);
                BackupSync.Save(f, root, json, files, last);
            }, error =>
            {
                if (Folder != folder) return; // 그 사이 끄거나 폴더를 바꿈
                if (error != null)
                {
                    SetState(HasAccess(folder) ? BackupState.Failed : BackupState.NeedsFolder);
                    return; // DirtyKey가 남아 있으니 다음 변경이나 다음 실행 때 다시 시도
                }
                PlayerPrefs.SetString(LastKey, started.Ticks.ToString(CultureInfo.InvariantCulture));
                if (!m_Dirty) PlayerPrefs.SetInt(DirtyKey, 0);
                PlayerPrefs.Save();
                SetState(BackupState.On);
            }));
        }

        // ---------------- 폴더 고르기 / 불러오기 ----------------

        /// <summary>폴더를 고르게 하고 백업을 켠다. restoreOnly면 그 폴더에 백업이 있을 때만 켠다.</summary>
        public void ChooseFolder(bool restoreOnly)
        {
            var app = AppController.Instance;
            var what = restoreOnly ? "전에 백업할 때 고른 폴더에서" : "'문서' 폴더가 열리면";
            var how = $"{what}\n아래쪽 '이 폴더 사용'을 누르고\n이어서 '허용'을 눌러 주세요.";
#if UNITY_IOS
            how = (restoreOnly ? "전에 백업할 때 고른 폴더를 열고" : "'나의 iPhone'에서\n저장할 폴더를 열고") + "\n오른쪽 위 '열기'를 눌러 주세요.";
#endif
            app.Confirm(restoreOnly ? "백업 불러오기" : "백업 폴더 고르기", how,
                "폴더 열기", Theme.Primary, () => Pick(uri => StartCoroutine(LinkRoutine(uri, restoreOnly))));
        }

        IEnumerator LinkRoutine(string folder, bool restoreOnly)
        {
            var app = AppController.Instance;
            var loading = app.ShowLoading("백업을 확인하고 있어요");
            while (m_Running) yield return null;

            var root = DataStore.Root;
            AppDatabase found = null;
            Exception failure = null;
            float progress = 0;
            var job = Run(() =>
            {
                using var f = Open(folder, create: false);
                found = BackupSync.Read(f, root, p => Volatile.Write(ref progress, p));
            }, e => failure = e);
            while (job.MoveNext())
            {
                if (progress > 0)
                {
                    loading.SetMessage("앨범을 불러오고 있어요");
                    loading.SetProgress(progress);
                }
                yield return job.Current;
            }
            loading.Close();

            if (failure != null)
            {
                // 읽지 못한 백업 위에 덮어쓰지 않도록 백업을 켜지 않는다.
                if (folder == Folder) SetState(BackupState.NeedsFolder);
                app.Toast("이 폴더의 백업을 읽지 못했어요.\n다시 하거나 다른 폴더를 골라 주세요.", 4f);
                yield break;
            }
            if (found == null && restoreOnly)
            {
                app.Toast("이 폴더에는 백업이 없어요.\n다른 폴더를 골라 주세요.", 4f);
                yield break;
            }

            PlayerPrefs.SetString(FolderKey, folder);
            PlayerPrefs.DeleteKey(LastKey);
            PlayerPrefs.DeleteKey(RelinkKey);
            SetState(BackupState.On);
            int photos = 0, people = 0;
            if (found != null) (photos, people) = DataStore.Merge(found);
            BackupNow();
            PlayerPrefs.Save();
            app.Top?.OnShow();
            app.Toast(photos + people > 0 ? $"사진 {photos}장, 사람 {people}명을\n불러왔어요." : "백업을 켰어요.\n이제 자동으로 저장돼요.", 4f);
        }

        void Pick(Action<string> onPicked)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            m_OnPicked = onPicked;
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var picker = new AndroidJavaClass("com.pictureinfo.backup.BackupFolderPickerFragment");
                picker.CallStatic("pick", activity, name, nameof(OnFolderResult));
            }
            catch (AndroidJavaException e)
            {
                Debug.LogException(e);
                OnFolderResult("error");
            }
#elif UNITY_IOS && !UNITY_EDITOR
            m_OnPicked = onPicked;
            IosBackupFolder.Pick(name, nameof(OnFolderResult));
#else
            m_OnPicked = onPicked;
            Directory.CreateDirectory(EditorFolder);
            OnFolderResult("ok|" + EditorFolder);
#endif
        }

        // 자바(안드로이드)나 Objective-C(아이폰) 쪽에서 UnitySendMessage로 부른다.
        void OnFolderResult(string result)
        {
            var onPicked = m_OnPicked;
            m_OnPicked = null;
            if (result.StartsWith("ok|")) onPicked?.Invoke(result.Substring(3));
            else if (result == "error") AppController.Instance.Toast("폴더를 열 수 없어요.\n다시 해 주세요.");
        }

        // ---------------- 작업 스레드 ----------------

        IEnumerator Run(Action work, Action<Exception> done)
        {
            m_Running = true;
            Changed?.Invoke();
            Exception error = null;
            var thread = new Thread(() =>
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                AndroidJNI.AttachCurrentThread();
#endif
                try { work(); }
                catch (Exception e) { error = e; }
#if UNITY_ANDROID && !UNITY_EDITOR
                AndroidJNI.DetachCurrentThread();
#endif
            }) { IsBackground = true, Name = "Backup" };
            thread.Start();
            while (thread.IsAlive) yield return null;
            m_Running = false;
            if (error != null) Debug.LogWarning("[Backup] " + error);
            done(error);
            Changed?.Invoke();
        }

        void SetState(BackupState s)
        {
            State = s;
            Changed?.Invoke();
        }

        static DateTime ReadLast() =>
            long.TryParse(PlayerPrefs.GetString(LastKey, ""), NumberStyles.None, CultureInfo.InvariantCulture, out var t)
                ? new DateTime(t, DateTimeKind.Utc) : DateTime.MinValue;

#if UNITY_ANDROID && !UNITY_EDITOR
        static IBackupFolder Open(string folder, bool create) => new AndroidBackupFolder(folder, create);
        static bool HasAccess(string folder) => AndroidBackupFolder.HasAccess(folder);
#elif UNITY_IOS && !UNITY_EDITOR
        static IBackupFolder Open(string folder, bool create) => new IosBackupFolder(folder, create);
        static bool HasAccess(string folder) => IosBackupFolder.HasAccess(folder);
#else
        // 에디터: 폴더 고르기 화면 대신 앨범 옆의 이 폴더를 쓴다.
        public static string EditorFolder => Path.Combine(Application.persistentDataPath, "backup-test");
        static IBackupFolder Open(string folder, bool create) => new LocalBackupFolder(folder, create);
        static bool HasAccess(string folder) => Directory.Exists(folder);
#endif
    }
}
