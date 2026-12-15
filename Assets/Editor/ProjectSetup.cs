using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;

namespace PictureInfo.EditorTools
{
    /// <summary>
    /// 프로젝트 초기 설정. 메뉴 PictureInfo > Setup Project 로 언제든 다시 실행할 수 있다 (이미 된 단계는 건너뜀).
    /// 1) TMP 기본 리소스  2) 한글 동적 폰트 에셋  3) 플레이어 설정(세로, 이름, Android)  4) 앱 아이콘  5) 메인 씬
    /// </summary>
    public static class ProjectSetup
    {
        const string TmpEssentials = "Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage";
        const string FontDir = "Assets/Fonts";
        const string FontAssetDir = "Assets/Resources/Fonts";
        const string MainScene = "Assets/Scenes/Main.unity";
        const string AppId = "com.DefaultCompany.PictureInfo";
        const string IconDir = "Assets/Icons"; // Design/AppIcon/make_icons.py 가 만든 PNG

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
            ConfigureIcons();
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
                var file = $"{Theme.FontFamily}-{weight}.otf";
                // 원본 글꼴은 Resources 밖으로 옮긴다 (폰트 에셋이 참조하므로 빌드에는 그대로 포함됨).
                var oldPath = $"{FontAssetDir}/{file}";
                var fontPath = $"{FontDir}/{file}";
                if (AssetDatabase.LoadAssetAtPath<Font>(oldPath) != null && AssetDatabase.LoadAssetAtPath<Font>(fontPath) == null)
                {
                    var err = AssetDatabase.MoveAsset(oldPath, fontPath);
                    if (!string.IsNullOrEmpty(err)) Debug.LogError(err);
                }

                var assetPath = $"{FontAssetDir}/{Theme.FontFamily}-{weight} SDF.asset";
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
            // 전체 화면이 아니라 상태 표시줄과 내비게이션 바(뒤로·홈)가 늘 보이게 한다.
            // 막대에 가려지는 부분은 실행 중에 SystemBars가 재서 화면 내용을 비켜 놓는다.
            PlayerSettings.Android.fullscreenMode = FullScreenMode.Windowed;
            PlayerSettings.Android.startInFullscreen = false;
            // '안전 영역 밖까지 그리기'가 켜져 있으면 Unity가 상태 표시줄을 숨긴다 (안드로이드 11 이상).
            // 끄면 Unity가 앱 화면을 두 막대 사이에 놓는다.
            PlayerSettings.Android.renderOutsideSafeArea = false;

            // 시작 화면은 앱이 직접 그린다 (IntroOverlay). Unity 기본 로고 화면은 끄고, 혹시 보이더라도 같은 크림색.
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SplashScreen.backgroundColor = Theme.BrandCream;
            ConfigureSplashLogo();

            // iOS 사진 접근 안내 문구 (iOS 빌드 시 Info.plist에 들어감)
            var ng = NativeGalleryNamespace.Settings.Instance;
            ng.PhotoLibraryUsageDescription = "사진 속 얼굴에 이름을 붙이기 위해 사진을 불러옵니다.";
            ng.PhotoLibraryAdditionsUsageDescription = "사진을 앨범에 저장하기 위해 필요합니다.";
            ng.Save();

            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] 플레이어 설정 완료");
        }

        /// <summary>시작 화면 로고(Design/Splash/make_splash_logo.py 가 만든 PNG)의 가져오기 설정: 가장자리 번짐 없이, 줄여도 깔끔하게.</summary>
        static void ConfigureSplashLogo()
        {
            const string path = "Assets/Resources/Splash/AppLogo.png";
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) { Debug.LogWarning($"[Setup] 로고 없음: {path}"); return; }
            ti.textureType = TextureImporterType.Default;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.maxTextureSize = 1024;
            ti.SaveAndReimport();
        }

        /// <summary>
        /// Assets/Icons 의 PNG를 앱 아이콘으로 넣는다. 그림을 바꿨으면 make_icons.py 를 다시 실행한 뒤
        /// 메뉴 PictureInfo > Apply App Icon 을 실행한다.
        /// </summary>
        [MenuItem("PictureInfo/Apply App Icon")]
        public static void ConfigureIcons()
        {
            AssetDatabase.Refresh();
            var bg = LoadIcon("AppIcon_Background");
            var fg = LoadIcon("AppIcon_Foreground");
            var legacy = LoadIcon("AppIcon_Legacy");
            var round = LoadIcon("AppIcon_Round");
            if (bg == null || fg == null || legacy == null || round == null)
            {
                Debug.LogError($"[Setup] {IconDir} 에 아이콘 PNG가 없습니다. Design/AppIcon/make_icons.py 를 먼저 실행하세요.");
                return;
            }

            var android = NamedBuildTarget.Android;
            // 적응형 아이콘 (Android 8.0 이상): 레이어 0 = 배경, 1 = 전경. 모든 해상도 칸에 같은 원본을 넣으면 Unity가 줄여 쓴다.
            var adaptive = PlayerSettings.GetPlatformIcons(android, AndroidPlatformIconKind.Adaptive);
            foreach (var icon in adaptive) icon.SetTextures(new[] { bg, fg });
            PlayerSettings.SetPlatformIcons(android, AndroidPlatformIconKind.Adaptive, adaptive);
            // 그보다 오래된 안드로이드용
            SetAllSlots(android, AndroidPlatformIconKind.Round, round);
            SetAllSlots(android, AndroidPlatformIconKind.Legacy, legacy);
            // 기본 아이콘 (iOS 등 따로 지정하지 않은 플랫폼)
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { legacy }, IconKind.Application);

            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] 앱 아이콘 적용 완료");
        }

        static void SetAllSlots(NamedBuildTarget target, PlatformIconKind kind, Texture2D texture)
        {
            var icons = PlayerSettings.GetPlatformIcons(target, kind);
            foreach (var icon in icons) icon.SetTexture(texture);
            PlayerSettings.SetPlatformIcons(target, kind, icons);
        }

        /// <summary>아이콘은 압축·밉맵 없이 원본 크기 그대로 가져와야 줄였을 때 흐리지 않다.</summary>
        static Texture2D LoadIcon(string name)
        {
            var path = $"{IconDir}/{name}.png";
            if (AssetImporter.GetAtPath(path) is not TextureImporter imp) return null;
            if (imp.mipmapEnabled || imp.textureCompression != TextureImporterCompression.Uncompressed
                || imp.npotScale != TextureImporterNPOTScale.None || !imp.alphaIsTransparency || imp.maxTextureSize < 1024)
            {
                imp.textureType = TextureImporterType.Default;
                imp.mipmapEnabled = false;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.npotScale = TextureImporterNPOTScale.None;
                imp.alphaIsTransparency = true;
                imp.maxTextureSize = 1024;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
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
