using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;

namespace PictureInfo.EditorTools
{
    /// <summary>
    /// 프로젝트 초기 설정. 메뉴 PictureInfo > Setup Project 로 언제든 다시 실행할 수 있다 (이미 된 단계는 건너뜀).
    /// 1) TMP 기본 리소스  2) 한글 동적 폰트 에셋  3) 플레이어 설정(세로, 이름, Android)  4) 메인 씬
    /// </summary>
    public static class ProjectSetup
    {
        const string TmpEssentials = "Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage";
        const string FontDir = "Assets/Fonts";
        const string FontAssetDir = "Assets/Resources/Fonts";
        const string MainScene = "Assets/Scenes/Main.unity";
        const string AppId = "com.DefaultCompany.PictureInfo";

        [MenuItem("PictureInfo/Setup Project")]
        public static void SetupAll()
        {
            if (!ImportTmpEssentials())
            {
                Debug.Log("[Setup] TMP 기본 리소스를 가져오는 중입니다. 가져오기가 끝나면 Setup Project를 한 번 더 실행하세요.");
                return;
            }
            CreateFonts();
            ConfigurePlayer();
            CreateMainScene();
            Debug.Log("[Setup] 완료");
        }

        /// <summary>이미 있으면 true. 없으면 가져오기를 시작하고 false.</summary>
        public static bool ImportTmpEssentials()
        {
            if (AssetDatabase.LoadAssetAtPath<Object>("Assets/TextMesh Pro/Resources/TMP Settings.asset") != null) return true;
            AssetDatabase.ImportPackage(TmpEssentials, false);
            return false;
        }

        public static void CreateFonts()
        {
            Directory.CreateDirectory(FontDir);
            Directory.CreateDirectory(FontAssetDir);
            AssetDatabase.Refresh();

            foreach (var weight in new[] { "Regular", "Bold" })
            {
                var file = $"NotoSansKR-{weight}.otf";
                // 원본 글꼴은 Resources 밖으로 옮긴다 (폰트 에셋이 참조하므로 빌드에는 그대로 포함됨).
                var oldPath = $"{FontAssetDir}/{file}";
                var fontPath = $"{FontDir}/{file}";
                if (AssetDatabase.LoadAssetAtPath<Font>(oldPath) != null && AssetDatabase.LoadAssetAtPath<Font>(fontPath) == null)
                {
                    var err = AssetDatabase.MoveAsset(oldPath, fontPath);
                    if (!string.IsNullOrEmpty(err)) Debug.LogError(err);
                }

                var assetPath = $"{FontAssetDir}/NotoSansKR-{weight} SDF.asset";
                if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath) != null) continue;

                var font = AssetDatabase.LoadAssetAtPath<Font>(fontPath);
                if (font == null) { Debug.LogError($"[Setup] 글꼴 없음: {fontPath}"); continue; }

                // 한글은 글자 수가 많으므로 필요한 글자만 그때그때 그리는 동적 모드 + 여러 장 아틀라스
                var fa = TMP_FontAsset.CreateFontAsset(font, 64, 6, GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);
                fa.name = Path.GetFileNameWithoutExtension(assetPath);
                AssetDatabase.CreateAsset(fa, assetPath);
                fa.atlasTextures[0].name = fa.name + " Atlas";
                AssetDatabase.AddObjectToAsset(fa.atlasTextures[0], fa);
                fa.material.name = fa.name + " Material";
                AssetDatabase.AddObjectToAsset(fa.material, fa);
                EditorUtility.SetDirty(fa);
                Debug.Log($"[Setup] 폰트 에셋 생성: {assetPath}");
            }
            AssetDatabase.SaveAssets();
        }

        public static void ConfigurePlayer()
        {
            PlayerSettings.productName = Theme.AppName;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;

            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, AppId);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, AppId);
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            // 프로젝트 경로에 대괄호([Picture_Info])가 있으면 GameActivity/FramePacing의 CMake가
            // 소스 파일을 못 찾아 빌드가 실패한다 (CMake가 [ ]를 와일드카드로 해석).
            // 사진 앱에는 필요 없는 기능이라 일반 Activity를 쓰고 프레임 페이싱을 끈다.
            PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;
            PlayerSettings.Android.optimizedFramePacing = false;

            // iOS 사진 접근 안내 문구 (iOS 빌드 시 Info.plist에 들어감)
            var ng = NativeGalleryNamespace.Settings.Instance;
            ng.PhotoLibraryUsageDescription = "사진 속 얼굴에 이름을 붙이기 위해 사진을 불러옵니다.";
            ng.PhotoLibraryAdditionsUsageDescription = "사진을 앨범에 저장하기 위해 필요합니다.";
            ng.Save();

            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] 플레이어 설정 완료");
        }

        public static void CreateMainScene()
        {
            if (!File.Exists(MainScene))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
                camGo.tag = "MainCamera";
                var cam = camGo.GetComponent<Camera>();
                cam.orthographic = true;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Theme.Bg;
                camGo.transform.position = new Vector3(0, 0, -10);
                new GameObject("App", typeof(AppController));
                EditorSceneManager.SaveScene(scene, MainScene);
                Debug.Log($"[Setup] 씬 생성: {MainScene}");
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MainScene, true) };
        }
    }
}
