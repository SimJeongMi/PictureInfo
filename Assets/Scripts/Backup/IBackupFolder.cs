using System;
using System.Collections.Generic;
using System.IO;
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

        public Dictionary<string, long> List(string dir)
        {
            var result = new Dictionary<string, long>();
            foreach (var line in m_Java.Call<string>("list", dir).Split('\n'))
            {
                int tab = line.IndexOf('\t');
                if (tab > 0) result[line.Substring(tab + 1)] = long.Parse(line.Substring(0, tab));
            }
            return result;
        }

        public void Write(string dir, string name, string sourcePath) => m_Java.Call("write", dir, name, sourcePath);
        public void Read(string dir, string name, string targetPath) => m_Java.Call("read", dir, name, targetPath);
        public void Delete(string dir, string name) => m_Java.Call("delete", dir, name);
        public void Dispose() => m_Java.Dispose();
    }
#endif
}
