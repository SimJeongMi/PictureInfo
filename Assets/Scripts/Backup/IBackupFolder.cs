using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace PictureInfo
{
    /// <summary>백업 폴더의 파일 읽기/쓰기. 작업 스레드에서 쓰며, 실패하면 예외를 던진다. dir이 ""이면 백업 폴더 바로 아래.</summary>
    public interface IBackupFolder : IDisposable
    {
        bool Exists { get; }
        Dictionary<string, long> List(string dir); // 이름 → 크기
        void Write(string dir, string name, string sourcePath);
        void Read(string dir, string name, string targetPath);
        void Delete(string dir, string name);
    }

    static class BackupListing
    {
        /// <summary>네이티브 쪽이 준 목록 (한 줄에 "크기\t이름")을 읽는다.</summary>
        public static Dictionary<string, long> Parse(string lines)
        {
            var result = new Dictionary<string, long>();
            foreach (var line in lines.Split('\n'))
            {
                int tab = line.IndexOf('\t');
                if (tab > 0) result[line.Substring(tab + 1)] = long.Parse(line.Substring(0, tab), System.Globalization.CultureInfo.InvariantCulture);
            }
            return result;
        }
    }

    /// <summary>보통 폴더. 에디터에서 확인할 때 쓴다.</summary>
    public class LocalBackupFolder : IBackupFolder
    {
        readonly string m_Base;

        public LocalBackupFolder(string parent, bool create)
        {
            m_Base = Path.Combine(parent, BackupSync.FolderName);
            if (create) Directory.CreateDirectory(m_Base);
        }

        public bool Exists => Directory.Exists(m_Base);

        public Dictionary<string, long> List(string dir)
        {
            var result = new Dictionary<string, long>();
            var path = Path.Combine(m_Base, dir);
            if (Directory.Exists(path))
                foreach (var f in new DirectoryInfo(path).GetFiles()) result[f.Name] = f.Length;
            return result;
        }

        public void Write(string dir, string name, string sourcePath)
        {
            Directory.CreateDirectory(Path.Combine(m_Base, dir));
            File.Copy(sourcePath, Path.Combine(m_Base, dir, name), true);
        }

        public void Read(string dir, string name, string targetPath) => File.Copy(Path.Combine(m_Base, dir, name), targetPath, true);
        public void Delete(string dir, string name) => File.Delete(Path.Combine(m_Base, dir, name));
        public void Dispose() { }
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    /// <summary>안드로이드: 사용자가 고른 폴더 (BackupFolder.java).</summary>
    public class AndroidBackupFolder : IBackupFolder
    {
        const string JavaClass = "com.pictureinfo.backup.BackupFolder";
        readonly AndroidJavaObject m_Java;

        public AndroidBackupFolder(string treeUri, bool create)
        {
            using var context = Context();
            m_Java = new AndroidJavaObject(JavaClass, context, treeUri, BackupSync.FolderName, create);
        }

        static AndroidJavaObject Context()
        {
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            return activity.Call<AndroidJavaObject>("getApplicationContext");
        }

        public static bool HasAccess(string treeUri)
        {
            using var context = Context();
            using var cls = new AndroidJavaClass(JavaClass);
            return cls.CallStatic<bool>("hasAccess", context, treeUri);
        }

        public bool Exists => m_Java.Call<bool>("exists");

        public Dictionary<string, long> List(string dir) => BackupListing.Parse(m_Java.Call<string>("list", dir));

        public void Write(string dir, string name, string sourcePath) => m_Java.Call("write", dir, name, sourcePath);
        public void Read(string dir, string name, string targetPath) => m_Java.Call("read", dir, name, targetPath);
        public void Delete(string dir, string name) => m_Java.Call("delete", dir, name);
        public void Dispose() => m_Java.Dispose();
    }
#endif

#if UNITY_IOS && !UNITY_EDITOR
    /// <summary>아이폰: 사용자가 '파일' 앱 화면에서 고른 폴더 (BackupFolder.mm). 폴더는 북마크 문자열로 기억한다.</summary>
    public class IosBackupFolder : IBackupFolder
    {
        [DllImport("__Internal")] static extern void _PIBackup_Pick(string obj, string method);
        [DllImport("__Internal")] static extern int _PIBackup_HasAccess(string bookmark);
        [DllImport("__Internal")] static extern string _PIBackup_Renew(string bookmark);
        [DllImport("__Internal")] static extern IntPtr _PIBackup_Open(string bookmark, string name, int create);
        [DllImport("__Internal")] static extern void _PIBackup_Close(IntPtr handle);
        [DllImport("__Internal")] static extern int _PIBackup_Exists(IntPtr handle);
        [DllImport("__Internal")] static extern string _PIBackup_List(IntPtr handle, string dir);
        [DllImport("__Internal")] static extern string _PIBackup_Write(IntPtr handle, string dir, string name, string source);
        [DllImport("__Internal")] static extern string _PIBackup_Read(IntPtr handle, string dir, string name, string target);
        [DllImport("__Internal")] static extern string _PIBackup_Delete(IntPtr handle, string dir, string name);

        IntPtr m_Handle;

        public IosBackupFolder(string bookmark, bool create)
        {
            m_Handle = _PIBackup_Open(bookmark, BackupSync.FolderName, create ? 1 : 0);
            if (m_Handle == IntPtr.Zero) throw new IOException("백업 폴더를 열 수 없음");
        }

        public static void Pick(string obj, string method) => _PIBackup_Pick(obj, method);
        public static bool HasAccess(string bookmark) => _PIBackup_HasAccess(bookmark) != 0;

        /// <summary>오래된 북마크면 새로 만든 것을, 아니면 그대로 돌려준다.</summary>
        public static string Renew(string bookmark) => _PIBackup_Renew(bookmark) is { Length: > 0 } renewed ? renewed : bookmark;

        public bool Exists => _PIBackup_Exists(m_Handle) != 0;

        public Dictionary<string, long> List(string dir)
        {
            var s = _PIBackup_List(m_Handle, dir);
            if (string.IsNullOrEmpty(s) || s[0] != 'K') throw new IOException(s);
            return BackupListing.Parse(s.Substring(1));
        }

        public void Write(string dir, string name, string sourcePath) => Check(_PIBackup_Write(m_Handle, dir, name, sourcePath));
        public void Read(string dir, string name, string targetPath) => Check(_PIBackup_Read(m_Handle, dir, name, targetPath));
        public void Delete(string dir, string name) => Check(_PIBackup_Delete(m_Handle, dir, name));

        static void Check(string error)
        {
            if (error != null) throw new IOException(error);
        }

        public void Dispose()
        {
            if (m_Handle == IntPtr.Zero) return;
            _PIBackup_Close(m_Handle);
            m_Handle = IntPtr.Zero;
        }
    }
#endif
}
